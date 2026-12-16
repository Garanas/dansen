using Sites.Server;

namespace DanceVisualiser.Server;

/// <summary>What sets Dansen apart for the shared server code (src/Shared/Sites.Server).</summary>
public static class DansenSite
{
    /// <summary>The map draws tiles from OpenStreetMap and looks up addresses at Nominatim, both from the
    /// browser; music plays in the players of YouTube (without cookies), Spotify and Tidal
    /// (MusicLink.EmbedUrl). Page views go to the GoatCounter on the VPS (Viewer's AnalyticsService, endpoint
    /// in its wwwroot/appsettings.Production.json).</summary>
    public static readonly Site Site = new("dansen", "Dansen", "oefenen-thuis", SecurityHeaders.Policy(
        images: ["https://tile.openstreetmap.org"],
        connections: ["https://nominatim.openstreetmap.org", "https://stats.jipwijnia.nl"],
        frames: ["https://www.youtube-nocookie.com", "https://open.spotify.com", "https://embed.tidal.com"]));
}
