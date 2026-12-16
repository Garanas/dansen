namespace Sites.Server;

/// <summary>The browser's own defences, on every response: what a page may load and run (CSP), that no
/// other site may show it in a frame (clickjacking, e.g. of /beheer), what a link tells the site it leads
/// to, and which device features the page never needs. Traefik adds HSTS on the VPS.</summary>
public static class SecurityHeaders
{
    /// <summary>
    /// What a page may load and run. The app's scripts only, no inline script and no eval; WebAssembly needs
    /// 'wasm-unsafe-eval'. Styles allow 'unsafe-inline' because Blazor writes style attributes. Everything comes
    /// from the site itself, plus the hosts a site names here. Keep in step with what the app loads: a blocked
    /// request shows up in the browser console as a CSP violation.
    /// </summary>
    /// <param name="images">Hosts to show images from, besides the site itself.</param>
    /// <param name="connections">Hosts the app calls, besides the site itself.</param>
    /// <param name="frames">Sites that may be shown in a frame; none when left out.</param>
    public static string Policy(string[]? images = null, string[]? connections = null, string[]? frames = null) =>
        "default-src 'self'; " +
        "script-src 'self' 'wasm-unsafe-eval'; " +
        "style-src 'self' 'unsafe-inline'; " +
        $"img-src {string.Join(' ', ["'self'", "data:", "blob:", .. images ?? []])}; " +
        "font-src 'self'; " +
        $"connect-src {string.Join(' ', ["'self'", .. connections ?? []])}; " +
        $"frame-src {(frames is { Length: > 0 } ? string.Join(' ', frames) : "'none'")}; " +
        "object-src 'none'; " +
        "base-uri 'self'; " +
        "form-action 'self'; " +
        "frame-ancestors 'none'";

    public const string PermissionsPolicy = "camera=(), microphone=(), geolocation=(), payment=(), usb=()";

    /// <summary>In Development the policy only reports, so `dotnet watch` (its refresh script and
    /// web socket) keeps working while violations still show in the console.</summary>
    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app, string policy, bool reportOnly) =>
        app.Use(async (context, next) =>
        {
            IHeaderDictionary headers = context.Response.Headers;
            headers[reportOnly ? "Content-Security-Policy-Report-Only" : "Content-Security-Policy"] = policy;
            headers.XFrameOptions = "DENY";
            headers.XContentTypeOptions = "nosniff";
            headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
            headers["Permissions-Policy"] = PermissionsPolicy;
            await next();
        });
}
