using DanceVisualiser.Choreography.Api;

namespace DanceVisualiser.Choreography.Tests;

[TestClass]
public class MusicLinkTests
{
    [TestMethod]
    [DataRow("https://www.youtube.com/watch?v=jNQXAC9IVRw", "youtube", "nummer", "jNQXAC9IVRw")]
    [DataRow("https://youtu.be/jNQXAC9IVRw?si=abc123", "youtube", "nummer", "jNQXAC9IVRw")]
    [DataRow("youtube.com/watch?v=jNQXAC9IVRw&list=PL1234567890&t=42", "youtube", "nummer", "jNQXAC9IVRw")]
    [DataRow("https://m.youtube.com/shorts/jNQXAC9IVRw", "youtube", "nummer", "jNQXAC9IVRw")]
    [DataRow("https://music.youtube.com/watch?v=jNQXAC9IVRw&feature=share", "youtube", "nummer", "jNQXAC9IVRw")]
    [DataRow("https://www.youtube.com/playlist?list=PLx0sYbCqOb8TBPRdmBHs5Iftvv9TPboYG", "youtube", "playlist", "PLx0sYbCqOb8TBPRdmBHs5Iftvv9TPboYG")]
    [DataRow("https://open.spotify.com/playlist/37i9dQZF1DX7SeoIaFyTmA?si=0f9c2e", "spotify", "playlist", "37i9dQZF1DX7SeoIaFyTmA")]
    [DataRow("https://open.spotify.com/intl-nl/track/4uLU6hMCjMI75M1A2tKUQC", "spotify", "nummer", "4uLU6hMCjMI75M1A2tKUQC")]
    [DataRow("spotify:album:1DFixLWuPkv3KT3TnV35m3", "spotify", "album", "1DFixLWuPkv3KT3TnV35m3")]
    [DataRow("https://tidal.com/browse/track/77646169", "tidal", "nummer", "77646169")]
    [DataRow("https://tidal.com/track/77646169/u", "tidal", "nummer", "77646169")]
    [DataRow("https://listen.tidal.com/album/77646168", "tidal", "album", "77646168")]
    [DataRow("https://tidal.com/browse/playlist/0D5E2F6A-1B3C-4D5E-8F90-123456789ABC", "tidal", "playlist", "0d5e2f6a-1b3c-4d5e-8f90-123456789abc")]
    public void Links_from_the_three_services_are_understood(string text, string provider, string kind, string id)
    {
        MusicLink? link = MusicLink.Parse(text);
        Assert.AreEqual(new MusicLink(provider, kind, id), link);
        // The clean link reads back as the same music.
        Assert.AreEqual(link, MusicLink.Parse(link!.Url));
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("salsa")]
    [DataRow("https://example.com/watch?v=jNQXAC9IVRw")]
    [DataRow("https://www.youtube.com/@salsa")]
    [DataRow("https://www.youtube.com/watch?v=kort")]
    [DataRow("https://open.spotify.com/artist/4uLU6hMCjMI75M1A2tKUQC")]
    [DataRow("https://open.spotify.com/track/te-kort")]
    [DataRow("https://tidal.com/browse/artist/123")]
    [DataRow("https://tidal.com/browse/playlist/123")]
    [DataRow("javascript:alert(1)")]
    [DataRow("ftp://youtube.com/watch?v=jNQXAC9IVRw")]
    public void Other_links_are_refused(string text) => Assert.IsNull(MusicLink.Parse(text));

    [TestMethod]
    public void The_players_are_the_services_own()
    {
        Assert.AreEqual("https://www.youtube-nocookie.com/embed/jNQXAC9IVRw?autoplay=1", MusicLink.Parse("https://youtu.be/jNQXAC9IVRw")!.EmbedUrl);
        Assert.AreEqual("https://open.spotify.com/embed/playlist/37i9dQZF1DX7SeoIaFyTmA", MusicLink.Parse("https://open.spotify.com/playlist/37i9dQZF1DX7SeoIaFyTmA")!.EmbedUrl);
        Assert.AreEqual("https://embed.tidal.com/tracks/77646169", MusicLink.Parse("https://tidal.com/browse/track/77646169")!.EmbedUrl);
        Assert.AreEqual("https://www.youtube.com/watch?v=jNQXAC9IVRw", MusicLink.Parse("youtu.be/jNQXAC9IVRw?si=abc")!.Url);
    }
}
