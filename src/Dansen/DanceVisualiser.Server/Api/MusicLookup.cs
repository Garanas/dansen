using System.Text.Json;
using DanceVisualiser.Choreography.Api;

namespace DanceVisualiser.Server.Api;

/// <summary>Asks YouTube and Spotify (oEmbed, no key needed) for the title, artist and picture of a link, and
/// fetches that picture. Tidal's oEmbed gives only a player, so there title and artist are typed by hand.
/// Every failure is quiet: music can always be saved without what the service would have told.</summary>
public sealed class MusicLookup(HttpClient http, ILogger<MusicLookup> log)
{
    public const int MaxPictureBytes = 2 * 1024 * 1024;

    public sealed record Found(string Title, string Artist, string? ThumbnailUrl);

    public async Task<Found?> FindAsync(MusicLink link, CancellationToken ct)
    {
        string? endpoint = link.Provider switch
        {
            MusicProviders.YouTube => $"https://www.youtube.com/oembed?format=json&url={Uri.EscapeDataString(link.Url)}",
            MusicProviders.Spotify => $"https://open.spotify.com/oembed?url={Uri.EscapeDataString(link.Url)}",
            _ => null,
        };
        if (endpoint is null)
        {
            return null;
        }

        try
        {
            using HttpResponseMessage response = await http.GetAsync(endpoint, ct);
            if (!response.IsSuccessStatusCode)
            {
                log.LogInformation("oEmbed for {Url} answered {Status}", link.Url, (int)response.StatusCode);
                return null;
            }

            using JsonDocument json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            string title = Text(json.RootElement, "title");
            string artist = Text(json.RootElement, "author_name");
            string? picture = Text(json.RootElement, "thumbnail_url") is { Length: > 0 } url && IsPictureHost(url) ? url : null;
            return new Found(Clip(title), Clip(artist), picture);
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or JsonException)
        {
            log.LogInformation("oEmbed for {Url} failed: {Message}", link.Url, exception.Message);
            return null;
        }
    }

    /// <summary>The picture's bytes, or null. Only from the services' own image hosts: the address comes from
    /// their answer, but is still checked, so the server never fetches anything else.</summary>
    public async Task<Stream?> PictureAsync(string url, CancellationToken ct)
    {
        if (!IsPictureHost(url))
        {
            return null;
        }

        try
        {
            using HttpResponseMessage response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
            if (!response.IsSuccessStatusCode || response.Content.Headers.ContentLength > MaxPictureBytes)
            {
                return null;
            }

            MemoryStream buffer = new();
            await response.Content.CopyToAsync(buffer, ct);
            if (buffer.Length > MaxPictureBytes)
            {
                return null;
            }

            buffer.Position = 0;
            return buffer;
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            log.LogInformation("Picture {Url} failed: {Message}", url, exception.Message);
            return null;
        }
    }

    internal static bool IsPictureHost(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) && uri.Scheme == "https"
        && (uri.Host is "i.ytimg.com" || uri.Host.EndsWith(".scdn.co", StringComparison.Ordinal) || uri.Host.EndsWith(".spotifycdn.com", StringComparison.Ordinal));

    private static string Text(JsonElement root, string name) =>
        root.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String ? value.GetString()!.Trim() : "";

    private static string Clip(string text) => text.Length <= Data.Limits.Name ? text : text[..Data.Limits.Name].TrimEnd();
}
