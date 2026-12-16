using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.IO;
using System.IO.Compression;
using System.Threading;
using System.Threading.Tasks;
using Dalamud.Interface.Textures;
using Dalamud.Interface.WebView;
using Lumina.Data.Files;

namespace Umbra.WebUi.Internal;

/// <summary>
/// Serves game icons to the pages as PNG: <c>dalamud.resourceUrl('icon/&lt;id&gt;')</c>,
/// optionally with <c>?hq=1</c> / <c>?hr=1</c>. Icons are read from the game files and encoded once.
/// </summary>
internal sealed class IconResourceHandler(ITextureProvider textures, IDataManager data)
{
    private readonly ConcurrentDictionary<string, byte[]> _cache = new(StringComparer.Ordinal);

    public ValueTask<WebResourceResponse?> HandleAsync(WebResourceRequest request, CancellationToken ct)
    {
        if (!uint.TryParse(request.Path.Trim('/'), out uint iconId) || iconId == 0) {
            return ValueTask.FromResult<WebResourceResponse?>(null);
        }

        string query = request.Query ?? "";
        bool   hq    = query.Contains("hq=1", StringComparison.Ordinal);
        bool   hr    = query.Contains("hr=1", StringComparison.Ordinal);
        string key   = $"{iconId}:{hq}:{hr}";

        if (!_cache.TryGetValue(key, out byte[]? png)) {
            if (!textures.TryGetIconPath(new GameIconLookup(iconId, hq, hr), out string? path)) {
                return ValueTask.FromResult<WebResourceResponse?>(null);
            }

            TexFile? tex = data.GetFile<TexFile>(path);
            if (tex is null || tex.Header.Width == 0 || tex.Header.Height == 0) {
                return ValueTask.FromResult<WebResourceResponse?>(null);
            }

            png = EncodePng(tex.ImageData, tex.Header.Width, tex.Header.Height);
            _cache.TryAdd(key, png);
        }

        return ValueTask.FromResult<WebResourceResponse?>(new WebResourceResponse(png, "image/png", 200, "public, max-age=86400"));
    }

    /// <summary>Encodes BGRA8 pixels as an RGBA8 PNG (no filtering; icons are small).</summary>
    internal static byte[] EncodePng(byte[] bgra, int width, int height)
    {
        int    stride = width * 4;
        byte[] raw    = new byte[(stride + 1) * height];

        for (int y = 0; y < height; y++) {
            int src = y * stride;
            int dst = y * (stride + 1) + 1; // the byte before each row is filter type 0
            for (int x = 0; x < stride; x += 4) {
                raw[dst + x]     = bgra[src + x + 2];
                raw[dst + x + 1] = bgra[src + x + 1];
                raw[dst + x + 2] = bgra[src + x];
                raw[dst + x + 3] = bgra[src + x + 3];
            }
        }

        using var compressed = new MemoryStream();
        using (var z = new ZLibStream(compressed, CompressionLevel.Fastest, leaveOpen: true)) z.Write(raw);

        using var png = new MemoryStream();
        png.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);

        Span<byte> ihdr = stackalloc byte[13];
        BinaryPrimitives.WriteInt32BigEndian(ihdr, width);
        BinaryPrimitives.WriteInt32BigEndian(ihdr[4..], height);
        ihdr[8] = 8; // bit depth
        ihdr[9] = 6; // RGBA
        WriteChunk(png, "IHDR"u8, ihdr);
        WriteChunk(png, "IDAT"u8, compressed.GetBuffer().AsSpan(0, (int)compressed.Length));
        WriteChunk(png, "IEND"u8, []);
        return png.ToArray();
    }

    private static void WriteChunk(Stream s, ReadOnlySpan<byte> type, ReadOnlySpan<byte> body)
    {
        Span<byte> word = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(word, body.Length);
        s.Write(word);
        s.Write(type);
        s.Write(body);
        uint crc = Crc32(Crc32(0xFFFFFFFF, type), body) ^ 0xFFFFFFFF;
        BinaryPrimitives.WriteUInt32BigEndian(word, crc);
        s.Write(word);
    }

    private static readonly uint[] CrcTable = Enumerable.Range(0, 256).Select(n => {
        uint c = (uint)n;
        for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1;
        return c;
    }).ToArray();

    private static uint Crc32(uint crc, ReadOnlySpan<byte> bytes)
    {
        foreach (byte b in bytes) crc = CrcTable[(crc ^ b) & 0xFF] ^ (crc >> 8);
        return crc;
    }
}
