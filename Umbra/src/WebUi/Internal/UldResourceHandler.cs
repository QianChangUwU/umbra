using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using Dalamud.Interface.WebView;
using Dalamud.Plugin.Services;
using Lumina.Data.Files;

namespace Umbra.WebUi.Internal;

/// <summary>
/// Serves one part of a game ULD texture as PNG: <c>uld/&lt;uld path with ~ for /&gt;/&lt;parts id&gt;/&lt;part index&gt;</c>,
/// e.g. <c>uld/ui~uld~Character/13/2</c>. Uses the high-resolution (<c>_hr1</c>) texture when there is one, like
/// Una.Drawing does. Read from the game files and encoded once, on the CEF request thread.
/// </summary>
internal sealed class UldResourceHandler(IDataManager data)
{
    private readonly ConcurrentDictionary<string, byte[]?> _cache = new(StringComparer.Ordinal);

    public ValueTask<WebResourceResponse?> HandleAsync(WebResourceRequest request, CancellationToken ct)
    {
        string key = request.Path.Trim('/');
        byte[]? png = _cache.GetOrAdd(key, Load);

        return ValueTask.FromResult(png is null ? null : new WebResourceResponse(png, "image/png", 200, "public, max-age=86400"));
    }

    private byte[]? Load(string key)
    {
        string[] parts = key.Split('/');
        if (parts.Length != 3 || !int.TryParse(parts[1], out int partsId) || !int.TryParse(parts[2], out int partIndex)) return null;

        string uldPath = parts[0].Replace('~', '/');
        if (!uldPath.EndsWith(".uld", StringComparison.Ordinal)) uldPath += ".uld";

        try {
            UldFile? uld = data.GetFile<UldFile>(uldPath);
            if (uld is null) return null;

            var list = uld.Parts.FirstOrDefault(p => p.Id == partsId);
            if (list.Parts is null || partIndex < 0 || partIndex >= list.Parts.Length) return null;

            var    part    = list.Parts[partIndex];
            string texPath = new string(uld.AssetData.First(a => a.Id == part.TextureId).Path).TrimEnd('\0');

            int      scale = 2;
            TexFile? tex   = data.GetFile<TexFile>(texPath[..^4] + "_hr1.tex");
            if (tex is null) {
                scale = 1;
                tex   = data.GetFile<TexFile>(texPath);
            }
            if (tex is null) return null;

            int x = part.U * scale, y = part.V * scale, w = part.W * scale, h = part.H * scale;
            int texW = tex.Header.Width, texH = tex.Header.Height;
            if (w <= 0 || h <= 0 || x < 0 || y < 0 || x + w > texW || y + h > texH) return null;

            byte[] src  = tex.ImageData;
            byte[] crop = new byte[w * h * 4];
            for (int row = 0; row < h; row++) {
                Buffer.BlockCopy(src, ((y + row) * texW + x) * 4, crop, row * w * 4, w * 4);
            }

            return IconResourceHandler.EncodePng(crop, w, h);
        } catch (Exception e) {
            Logger.Warning($"[WebUi] ULD part {key} failed: {e.Message}");
            return null;
        }
    }
}
