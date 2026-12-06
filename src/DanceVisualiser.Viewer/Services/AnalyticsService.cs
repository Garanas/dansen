using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.JSInterop;

namespace DanceVisualiser.Viewer.Services;

/// <summary>
/// Counts visits with the self-hosted GoatCounter on the VPS (compose.yaml in Garanas/jipwijnia-vps),
/// when <c>Analytics:GoatCounter</c> is configured: only <c>wwwroot/appsettings.Production.json</c> does,
/// so nothing is counted during development. GoatCounter sets no cookies and stores no personal data.
///
/// The site is shared with the replay vault, so every path gets the prefix <c>/dansen</c>. A page view is
/// counted when the path changes (the query left out). Not counted: <c>/beheer</c>, and any browser in
/// which the administrator has signed in once (it gets GoatCounter's own <c>skipgc</c> flag), so the owner's
/// own visits stay out of the numbers. <c>window.dansen.count</c> in <c>js/app.js</c> sends the hit.
/// </summary>
public sealed class AnalyticsService(IJSRuntime js, NavigationManager navigation, SessionService sessions, IConfiguration configuration) : IDisposable
{
    public const string PathPrefix = "/dansen";

    private string? endpoint;
    private string? countedPath;
    private bool firstCount = true;

    public async Task InitializeAsync()
    {
        endpoint = configuration["Analytics:GoatCounter"];
        if (string.IsNullOrWhiteSpace(endpoint))
        {
            endpoint = null;
            return;
        }

        sessions.Changed += OnSessionChanged;
        navigation.LocationChanged += OnLocationChanged;
        await CountAsync(navigation.Uri);
    }

    private async void OnLocationChanged(object? sender, LocationChangedEventArgs args) => await CountAsync(args.Location);

    private async void OnSessionChanged()
    {
        if (sessions.Session.IsAdmin)
        {
            await Safe(js.InvokeVoidAsync("dansen.setItem", "skipgc", "t").AsTask());
        }
    }

    private async Task CountAsync(string location)
    {
        Uri uri = new(location);
        string path = "/" + navigation.ToBaseRelativePath(uri.GetLeftPart(UriPartial.Path));
        if (path == countedPath)
        {
            return;
        }

        countedPath = path;
        bool first = firstCount;
        firstCount = false;
        if (sessions.Session.IsAdmin || path == "/beheer" || path.StartsWith("/beheer/", StringComparison.Ordinal))
        {
            return;
        }

        // Only the first page view of a visit has a referrer from outside; later ones are this site itself.
        await Safe(js.InvokeVoidAsync("dansen.count", endpoint, PathPrefix + path.TrimEnd('/'), first).AsTask());
    }

    /// <summary>Counting must never break the app (the request blocked, the page closing).</summary>
    private static async Task Safe(Task task)
    {
        try
        {
            await task;
        }
        catch (JSException)
        {
        }
        catch (JSDisconnectedException)
        {
        }
    }

    public void Dispose()
    {
        if (endpoint is not null)
        {
            sessions.Changed -= OnSessionChanged;
            navigation.LocationChanged -= OnLocationChanged;
        }
    }
}
