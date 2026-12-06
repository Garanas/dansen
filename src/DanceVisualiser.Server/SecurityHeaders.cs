namespace DanceVisualiser.Server;

/// <summary>The browser's own defences, on every response: what a page may load and run (CSP), that no
/// other site may show it in a frame (clickjacking, e.g. of /beheer), what a link tells the site it leads
/// to, and which device features the page never needs. Traefik adds HSTS on the VPS.</summary>
public static class SecurityHeaders
{
    /// <summary>
    /// The app's scripts only, no inline script and no eval; WebAssembly needs 'wasm-unsafe-eval'.
    /// Styles allow 'unsafe-inline' because Blazor writes style attributes. The map draws tiles from
    /// OpenStreetMap and looks up addresses at Nominatim, both from the browser; music plays in the
    /// players of YouTube (without cookies), Spotify and Tidal (MusicLink.EmbedUrl). Page views go to the
    /// GoatCounter on the VPS (Viewer's AnalyticsService, endpoint in its wwwroot/appsettings.Production.json). Keep in step with
    /// what the app loads: a blocked request shows up in the browser console as a CSP violation.
    /// </summary>
    public const string ContentSecurityPolicy =
        "default-src 'self'; " +
        "script-src 'self' 'wasm-unsafe-eval'; " +
        "style-src 'self' 'unsafe-inline'; " +
        "img-src 'self' data: blob: https://tile.openstreetmap.org; " +
        "font-src 'self'; " +
        "connect-src 'self' https://nominatim.openstreetmap.org https://stats.jipwijnia.nl; " +
        "frame-src https://www.youtube-nocookie.com https://open.spotify.com https://embed.tidal.com; " +
        "object-src 'none'; " +
        "base-uri 'self'; " +
        "form-action 'self'; " +
        "frame-ancestors 'none'";

    public const string PermissionsPolicy = "camera=(), microphone=(), geolocation=(), payment=(), usb=()";

    /// <summary>In Development the policy only reports, so `dotnet watch` (its refresh script and
    /// web socket) keeps working while violations still show in the console.</summary>
    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app, bool reportOnly) =>
        app.Use(async (context, next) =>
        {
            IHeaderDictionary headers = context.Response.Headers;
            headers[reportOnly ? "Content-Security-Policy-Report-Only" : "Content-Security-Policy"] = ContentSecurityPolicy;
            headers.XFrameOptions = "DENY";
            headers.XContentTypeOptions = "nosniff";
            headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
            headers["Permissions-Policy"] = PermissionsPolicy;
            await next();
        });
}
