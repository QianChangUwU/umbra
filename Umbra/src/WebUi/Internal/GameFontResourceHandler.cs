using System.Collections.Concurrent;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Dalamud.Interface.GameFonts;
using Dalamud.Interface.WebView;
using Lumina.Data.Files;

namespace Umbra.WebUi.Internal;

/// <summary>
/// Serves images the pages cannot draw themselves, as PNG, read from the game files and cached:
/// <list type="bullet">
/// <item><c>glyph/&lt;codepoint&gt;</c>: a game font glyph (<c>SeIconChar</c>), white on transparent, from AXIS_36.</item>
/// <item><c>bitmap/&lt;id&gt;</c>: a <c>BitmapFontIcon</c> from <c>gfdata.gfd</c> and <c>fonticon_ps5.tex</c>.</item>
/// </list>
/// Also <c>fa/font.otf</c>: Dalamud's FontAwesome font, so the pages render the same icons as ImGui.
/// </summary>
internal sealed class GameFontResourceHandler(IDataManager data)
{
    private const string GlyphFont      = "common/font/AXIS_36.fdt";
    private const string GlyphTexFormat = "common/font/font{0}.tex";
    private const string BitmapTex      = "common/font/fonticon_ps5.tex";
    private const string BitmapTable    = "common/font/gfdata.gfd";

    private readonly ConcurrentDictionary<string, byte[]?> _cache = new(StringComparer.Ordinal);
    private readonly Lock                                  _load  = new();

    private FdtReader?             _fdt;
    private readonly Dictionary<int, TexFile> _fontTex = [];
    private TexFile?               _bitmapTex;
    private byte[]?                _gfd;

    public ValueTask<WebResourceResponse?> HandleGlyphAsync(WebResourceRequest request, CancellationToken ct) =>
        Respond(request, "glyph", int.TryParse(request.Path.Trim('/'), out int cp) ? () => RenderGlyph(cp) : null);

    public ValueTask<WebResourceResponse?> HandleBitmapAsync(WebResourceRequest request, CancellationToken ct) =>
        Respond(request, "bitmap", uint.TryParse(request.Path.Trim('/'), out uint id) ? () => RenderBitmapIcon(id) : null);

    public ValueTask<WebResourceResponse?> HandleFontAwesomeAsync(WebResourceRequest request, CancellationToken ct)
    {
        byte[]? font = _cache.GetOrAdd("fa", _ => {
            DirectoryInfo dir  = new(Path.Combine(Framework.DalamudPlugin.DalamudAssetDirectory.FullName, "UIRes"));
            FileInfo?     file = dir.Exists ? dir.GetFiles("FontAwesome*FreeSolid.otf").OrderByDescending(f => f.Name).FirstOrDefault() : null;
            return file is null ? null : File.ReadAllBytes(file.FullName);
        });

        return ValueTask.FromResult(font is null ? null : new WebResourceResponse(font, "font/otf", 200, "public, max-age=86400"));
    }

    private ValueTask<WebResourceResponse?> Respond(WebResourceRequest request, string kind, Func<byte[]?>? render)
    {
        if (render is null) return ValueTask.FromResult<WebResourceResponse?>(null);

        byte[]? png;
        try {
            png = _cache.GetOrAdd($"{kind}:{request.Path.Trim('/')}", _ => render());
        } catch (Exception e) {
            Logger.Warning($"[WebUI] Failed to render {kind} {request.Path}: {e.Message}");
            return ValueTask.FromResult<WebResourceResponse?>(null);
        }

        return ValueTask.FromResult(png is null ? null : new WebResourceResponse(png, "image/png", 200, "public, max-age=86400"));
    }

    private byte[]? RenderGlyph(int codepoint)
    {
        FdtReader.FontTableEntry glyph;
        TexFile                  tex;

        lock (_load) {
            _fdt ??= new FdtReader(data.GetFile(GlyphFont)!.Data);
            if (_fdt.FindGlyph(codepoint) is not { } g || g.BoundingWidth == 0 || g.BoundingHeight == 0) return null;
            glyph = g;

            if (!_fontTex.TryGetValue(g.TextureFileIndex, out tex!)) {
                tex = data.GetFile<TexFile>(string.Format(GlyphTexFormat, g.TextureFileIndex + 1))!;
                _fontTex[g.TextureFileIndex] = tex;
            }
        }

        int    w       = glyph.BoundingWidth;
        int    h       = glyph.BoundingHeight;
        int    texW    = tex.Header.Width;
        int    channel = glyph.TextureChannelByteIndex;
        byte[] src     = tex.ImageData;
        byte[] bgra    = new byte[w * h * 4];

        for (int y = 0; y < h; y++) {
            for (int x = 0; x < w; x++) {
                byte a = src[((glyph.TextureOffsetY + y) * texW + glyph.TextureOffsetX + x) * 4 + channel];
                int  o = (y * w + x) * 4;
                bgra[o] = bgra[o + 1] = bgra[o + 2] = 0xFF;
                bgra[o + 3] = a;
            }
        }

        return IconResourceHandler.EncodePng(bgra, w, h);
    }

    private byte[]? RenderBitmapIcon(uint id)
    {
        TexFile tex;
        GfdEntry entry;

        lock (_load) {
            _gfd       ??= data.GetFile(BitmapTable)!.Data;
            _bitmapTex ??= data.GetFile<TexFile>(BitmapTex)!;
            tex        =   _bitmapTex;
            if (!TryGetGfdEntry(_gfd, id, out entry)) return null;
        }

        // fonticon_ps5.tex is the high-resolution sheet: gfd coordinates are doubled and offset by 170 rows (as Una.Drawing does).
        int x0   = entry.Left * 2;
        int y0   = (entry.Top + 170) * 2;
        int w    = entry.Width * 2;
        int h    = entry.Height * 2;
        int texW = tex.Header.Width;
        if (w <= 0 || h <= 0 || x0 + w > texW || y0 + h > tex.Header.Height) return null;

        byte[] src  = tex.ImageData;
        byte[] bgra = new byte[w * h * 4];
        for (int y = 0; y < h; y++) {
            Buffer.BlockCopy(src, ((y0 + y) * texW + x0) * 4, bgra, y * w * 4, w * 4);
        }

        return IconResourceHandler.EncodePng(bgra, w, h);
    }

    [StructLayout(LayoutKind.Sequential, Size = 0x10)]
    private struct GfdEntry
    {
        public ushort Id;
        public ushort Left;
        public ushort Top;
        public ushort Width;
        public ushort Height;
        public ushort Unk0A;
        public ushort Redirect;
        public ushort Unk0E;
    }

    /// <summary>gfdata.gfd: 16-byte header (signature, count, padding), then 16-byte entries sorted by id; follows redirects.</summary>
    private static bool TryGetGfdEntry(byte[] gfd, uint id, out GfdEntry entry)
    {
        var entries = MemoryMarshal.Cast<byte, GfdEntry>(gfd.AsSpan(16));
        int count   = Math.Min(BitConverter.ToInt32(gfd, 8), entries.Length);

        for (int hop = 0; hop < 4; hop++) {
            int lo = 0, hi = count - 1, found = -1;
            while (lo <= hi) {
                int mid = (lo + hi) >> 1;
                if (entries[mid].Id == id) { found = mid; break; }
                if (entries[mid].Id < id) lo = mid + 1; else hi = mid - 1;
            }

            if (found < 0) break;
            entry = entries[found];
            if (entry.Redirect != 0 && entry.Redirect != id) {
                id = entry.Redirect;
                continue;
            }

            return entry.Width > 0 && entry.Height > 0;
        }

        entry = default;
        return false;
    }
}
