using System.Threading;
using System.Threading.Tasks;
using System.IO;
using Dalamud.Interface.WebView;
using Dalamud.Interface.Windowing;

namespace Umbra.WebUi.Internal;

/// <summary>
/// Creates WebUI windows on top of Soil's <see cref="Dalamud.Plugin.Services.IWebViewProvider"/>. All windows load the same
/// build from <c>&lt;plugin dir&gt;/UIRoot</c> and pick their view through the URL hash.
/// Set <c>UMBRA_WEBUI_DEV_URL</c> (e.g. <c>http://localhost:5173/</c>) to load the Vite dev server instead.
/// </summary>
internal sealed class WebUiHost : IWebUiHost
{
    private const string VirtualHost = "umbra.dalamud";

    private readonly IWebViewProvider      _web;
    private readonly IconResourceHandler   _icons;
    private readonly GameFontResourceHandler _fonts;
    private readonly UldResourceHandler    _uld;
    private readonly string                _uiRoot;
    private readonly string?               _devUrl;
    private readonly List<WebUiWindow>     _windows = [];

    public WebUiHost(IWebViewProvider web, IDataManager data, ITextureProvider textures)
    {
        _web    = web;
        _icons  = new IconResourceHandler(textures, data);
        _fonts  = new GameFontResourceHandler(data);
        _uld    = new UldResourceHandler(data);
        _uiRoot = Path.Combine(Framework.DalamudPlugin.AssemblyLocation.DirectoryName!, "UIRoot");
        _devUrl = Environment.GetEnvironmentVariable("UMBRA_WEBUI_DEV_URL");

        if (_devUrl is null && !File.Exists(Path.Combine(_uiRoot, "index.html"))) {
            throw new FileNotFoundException($"WebUI build not found at {_uiRoot}");
        }

        Theming.WebUiThemeKit.Start(_uiRoot);
    }

    public IUmbraWebWindow CreateWindow(WebUiWindowSpec spec)
    {
        bool bare = spec.Popup || spec.Overlay;

        var options = new WebWindowOptions(
            $"{spec.Title}###umbra_webui_{spec.Key}",
            spec.Size,
            new WindowSizeConstraints { MinimumSize = spec.MinSize, MaximumSize = spec.MaxSize },
            VirtualHost,
            _uiRoot
        ) {
            ShowTitleBar          = false,
            ShowBorder            = false,
            TransparentBackground = true,
            AllowBackgroundBlur   = false,
            RememberLayout        = !bare,
            AllowResize           = !bare,
            ShowResizeGrip        = bare ? false : null,
            DisableFadeInFadeOut  = bare,
        };

        IWebWindow web = _web.CreateWindow(options);
        if (bare) {
            web.IsTopMost         = spec.Popup;
            web.AllowPinning      = false;
            web.AllowClickthrough = false;
        }
        foreach ((string route, ResourceHandler handler) in Handlers()) web.RegisterResourceHandler(route, handler.Invoke);

        string baseUrl = _devUrl ?? $"https://{VirtualHost}/index.html";
        web.Navigate($"{baseUrl.TrimEnd('/')}{(_devUrl is null ? "" : "/")}#/{spec.Route}");

        var window = new WebUiWindow(spec.Key, web);
        window.Disposed += () => _windows.Remove(window);
        _windows.Add(window);
        return window;
    }

    private delegate ValueTask<WebResourceResponse?> ResourceHandler(WebResourceRequest request, CancellationToken ct);

    private IEnumerable<(string Route, ResourceHandler Handler)> Handlers() => [
        ("icon", _icons.HandleAsync),
        ("glyph", _fonts.HandleGlyphAsync),
        ("bitmap", _fonts.HandleBitmapAsync),
        ("fa", _fonts.HandleFontAwesomeAsync),
        ("uld", _uld.HandleAsync),
        ("ufont", Bars.WebUiToolbarHost.HandleFontAsync),
        ("data", Pickers.PickerData.HandleAsync),
    ];

    public async Task<byte[]?> GetResourceAsync(string path)
    {
        string clean = path.TrimStart('/');
        int    query = clean.IndexOf('?');
        string q     = query < 0 ? "" : clean[(query + 1)..];
        if (query >= 0) clean = clean[..query];

        int    slash = clean.IndexOf('/');
        string route = slash < 0 ? clean : clean[..slash];
        string rest  = slash < 0 ? "" : clean[(slash + 1)..];

        foreach ((string r, ResourceHandler handler) in Handlers()) {
            if (r != route) continue;
            WebResourceResponse? response = await handler(new WebResourceRequest("/" + rest, q, "GET"), CancellationToken.None);
            return response is { StatusCode: 200 } ? response.Content.ToArray() : null;
        }

        return null;
    }

    public void Dispose()
    {
        foreach (var window in _windows.ToArray()) window.Dispose();
        _windows.Clear();
        Theming.WebUiThemeKit.Stop();
    }
}
