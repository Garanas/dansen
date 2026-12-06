namespace DanceVisualiser.Choreography.Api;

/// <summary>The music services a link may come from.</summary>
public static class MusicProviders
{
    public const string YouTube = "youtube";
    public const string Spotify = "spotify";
    public const string Tidal = "tidal";
    public static readonly string[] All = [YouTube, Spotify, Tidal];

    public static string Name(string provider) => provider switch
    {
        YouTube => "YouTube",
        Spotify => "Spotify",
        Tidal => "Tidal",
        _ => provider,
    };
}

/// <summary>What a link points at: one piece of music (a song or a video), an album or a playlist.</summary>
public static class MusicKinds
{
    public const string Track = "nummer";
    public const string Album = "album";
    public const string Playlist = "playlist";
    public static readonly string[] All = [Track, Album, Playlist];
}

/// <summary>A YouTube, Spotify or Tidal link, understood: the service, what it points at and its id there.
/// <see cref="Url"/> is the link without tracking parameters (<c>?si=</c>); <see cref="EmbedUrl"/> the
/// service's own player. Runs in the browser (feedback while pasting) and on the server (the real check).</summary>
public sealed record MusicLink(string Provider, string Kind, string Id)
{
    public const int MaxLength = 400;

    public string Url => Provider switch
    {
        MusicProviders.YouTube when Kind == MusicKinds.Playlist => $"https://www.youtube.com/playlist?list={Id}",
        MusicProviders.YouTube => $"https://www.youtube.com/watch?v={Id}",
        MusicProviders.Spotify => $"https://open.spotify.com/{SpotifyKind}/{Id}",
        _ => $"https://tidal.com/browse/{TidalKind}/{Id}",
    };

    /// <summary>The player to put in an iframe. YouTube's privacy-enhanced mode sets no cookies until played.</summary>
    public string EmbedUrl => Provider switch
    {
        MusicProviders.YouTube when Kind == MusicKinds.Playlist => $"https://www.youtube-nocookie.com/embed/videoseries?list={Id}&autoplay=1",
        MusicProviders.YouTube => $"https://www.youtube-nocookie.com/embed/{Id}?autoplay=1",
        MusicProviders.Spotify => $"https://open.spotify.com/embed/{SpotifyKind}/{Id}",
        _ => $"https://embed.tidal.com/{TidalKind}s/{Id}",
    };

    /// <summary>The height the player wants, in pixels: a video is wide, a song a strip, a list taller.</summary>
    public int EmbedHeight => (Provider, Kind) switch
    {
        (MusicProviders.YouTube, _) => 0,
        (MusicProviders.Spotify, MusicKinds.Track) => 152,
        (MusicProviders.Tidal, MusicKinds.Track) => 120,
        _ => 352,
    };

    private string SpotifyKind => Kind switch { MusicKinds.Album => "album", MusicKinds.Playlist => "playlist", _ => "track" };

    private string TidalKind => SpotifyKind;

    /// <summary>The link understood, or null when it is not a song, album or playlist on one of the three services.</summary>
    public static MusicLink? Parse(string? text)
    {
        text = text?.Trim();
        if (string.IsNullOrEmpty(text) || text.Length > MaxLength)
        {
            return null;
        }

        // spotify:track:4uLU6hMCjMI75M1A2tKUQC, as the desktop app copies it.
        if (text.StartsWith("spotify:", StringComparison.OrdinalIgnoreCase))
        {
            string[] parts = text.Split(':');
            return parts.Length == 3 ? Spotify(parts[1], parts[2]) : null;
        }

        if (!text.Contains("://"))
        {
            text = "https://" + text;
        }

        if (!Uri.TryCreate(text, UriKind.Absolute, out Uri? uri) || uri.Scheme is not ("https" or "http"))
        {
            return null;
        }

        string host = uri.Host.ToLowerInvariant();
        string[] path = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        return host switch
        {
            "youtu.be" => path.Length >= 1 ? YouTubeVideo(path[0]) : null,
            "youtube.com" or "www.youtube.com" or "m.youtube.com" or "music.youtube.com" => YouTube(path, uri.Query),
            "open.spotify.com" or "play.spotify.com" => SpotifyPath(path),
            "tidal.com" or "www.tidal.com" or "listen.tidal.com" => TidalPath(path),
            _ => null,
        };
    }

    private static MusicLink? YouTube(string[] path, string query)
    {
        string? video = Query(query, "v");
        string? list = Query(query, "list");
        return path switch
        {
            ["watch"] when video is not null => YouTubeVideo(video),
            ["watch"] or ["playlist"] when list is not null => IsToken(list, 10, 64) ? new MusicLink(MusicProviders.YouTube, MusicKinds.Playlist, list) : null,
            ["shorts" or "embed" or "live" or "v", string id, ..] => YouTubeVideo(id),
            _ => null,
        };
    }

    private static MusicLink? YouTubeVideo(string id) =>
        id.Length == 11 && IsToken(id, 11, 11) ? new MusicLink(MusicProviders.YouTube, MusicKinds.Track, id) : null;

    /// <summary>open.spotify.com/track/…, also with a language in front (/intl-nl/track/…).</summary>
    private static MusicLink? SpotifyPath(string[] path)
    {
        if (path.Length > 0 && path[0].StartsWith("intl-", StringComparison.OrdinalIgnoreCase))
        {
            path = path[1..];
        }

        if (path is ["embed", ..])
        {
            path = path[1..];
        }

        return path.Length >= 2 ? Spotify(path[0], path[1]) : null;
    }

    private static MusicLink? Spotify(string kind, string id)
    {
        string? ours = kind.ToLowerInvariant() switch
        {
            "track" => MusicKinds.Track,
            "album" => MusicKinds.Album,
            "playlist" => MusicKinds.Playlist,
            _ => null,
        };
        return ours is not null && id.Length == 22 && id.All(char.IsAsciiLetterOrDigit) ? new MusicLink(MusicProviders.Spotify, ours, id) : null;
    }

    /// <summary>tidal.com/browse/track/123, tidal.com/track/123/u, listen.tidal.com/album/123; playlists have a UUID.</summary>
    private static MusicLink? TidalPath(string[] path)
    {
        if (path is ["browse", ..])
        {
            path = path[1..];
        }

        if (path.Length < 2)
        {
            return null;
        }

        string id = path[1].ToLowerInvariant();
        return path[0].ToLowerInvariant() switch
        {
            "track" when IsNumber(id) => new MusicLink(MusicProviders.Tidal, MusicKinds.Track, id),
            "album" when IsNumber(id) => new MusicLink(MusicProviders.Tidal, MusicKinds.Album, id),
            "playlist" when Guid.TryParseExact(id, "D", out _) => new MusicLink(MusicProviders.Tidal, MusicKinds.Playlist, id),
            _ => null,
        };
    }

    private static bool IsNumber(string id) => id.Length is > 0 and <= 15 && id.All(char.IsAsciiDigit);

    private static bool IsToken(string id, int min, int max) =>
        id.Length >= min && id.Length <= max && id.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');

    private static string? Query(string query, string name)
    {
        foreach (string pair in query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            int eq = pair.IndexOf('=');
            if (eq > 0 && pair[..eq] == name)
            {
                return Uri.UnescapeDataString(pair[(eq + 1)..]);
            }
        }

        return null;
    }
}
