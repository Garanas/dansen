using System.Globalization;
using System.Net;
using System.Text;
using System.Xml;
using DanceVisualiser.Choreography.Api;
using DanceVisualiser.Choreography.Model;
using DanceVisualiser.Server.Data;
using Microsoft.EntityFrameworkCore;

namespace DanceVisualiser.Server.Api;

/// <summary>The diary as RSS 2.0 (<see cref="ApiRoutes.Feed"/>): every moment and every dated lesson, newest
/// first, linked to its page on the site. A moment brings its photo and its story, a lesson its notes and the
/// figures it taught.</summary>
internal static class FeedEndpoints
{
    private const int MaxItems = 50;
    private const string Atom = "http://www.w3.org/2005/Atom";

    public static void MapFeedEndpoints(this IEndpointRouteBuilder app) =>
        app.MapGet(ApiRoutes.Feed, async (HttpContext context, DanceDb db, Catalog catalog, CancellationToken ct) =>
        {
            // Behind the proxy the scheme and host come from X-Forwarded-* (Program.cs).
            string site = $"{context.Request.Scheme}://{context.Request.Host}{context.Request.PathBase}/";
            Profile? profile = await db.Profiles.AsNoTracking().OrderBy(p => p.Id).FirstOrDefaultAsync(ct);
            // Concepts never: a feed is read by others.
            List<Moment> moments = await db.Moments.AsNoTracking().Where(m => !m.Draft).ToListAsync(ct);
            List<Lesson> lessons = await db.Lessons.AsNoTracking().Include(l => l.Course).Where(l => l.Date != null && !l.Draft).ToListAsync(ct);

            List<Item> items = [
                .. moments.Select(m => MomentItem(m, site)),
                .. lessons.Select(l => LessonItem(l, catalog, site)),
            ];
            items = [.. items.OrderByDescending(i => i.Date).ThenByDescending(i => i.Created).Take(MaxItems)];

            context.Response.Headers.CacheControl = "public, max-age=900";
            return Results.Text(Write(profile, items, site), "application/rss+xml; charset=utf-8", Encoding.UTF8);
        });

    private sealed record Item(string Title, string Link, DateOnly Date, DateTimeOffset Created, string Category, string Html);

    private static Item MomentItem(Moment m, string site)
    {
        StringBuilder html = new();
        if (m.Photo is not null)
        {
            html.Append($"<p><img src=\"{site}api/photos/{Uri.EscapeDataString(m.Photo)}/small\" alt=\"\" /></p>");
        }

        Paragraphs(html, m.Text);
        string where = m.Place.Length > 0 ? $", {m.Place}" : "";
        return new Item(m.Title, $"{site}dagboek/{Uri.EscapeDataString(m.Slug)}", m.Date, m.CreatedAt, KindName(m.Kind) + where, html.ToString());
    }

    private static Item LessonItem(Lesson l, Catalog catalog, string site)
    {
        DanceStyle? dance = l.Course is null ? null : catalog.FindDance(l.Course.Dance);
        string link = dance is null ? $"{site}dagboek" : $"{site}{Uri.EscapeDataString(dance.Slug)}/lessen/{l.Id}";
        StringBuilder html = new();
        Paragraphs(html, l.Notes);
        List<string> figures = [.. l.Figures.Select(f => (l.Course is null ? null : catalog.FindFigure(l.Course.Dance, f))?.Name ?? f)];
        if (figures.Count > 0)
        {
            html.Append($"<p>Pasjes: {WebUtility.HtmlEncode(string.Join(", ", figures))}</p>");
        }

        string course = l.Course is null ? "" : $" · {l.Course.Name}";
        return new Item($"Les {l.Number}: {l.Title}{course}", link, l.Date!.Value, DateTimeOffset.MinValue, "Les", html.ToString());
    }

    private static void Paragraphs(StringBuilder html, string text)
    {
        foreach (string part in text.Split(["\r\n\r\n", "\n\n"], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            html.Append($"<p>{WebUtility.HtmlEncode(part).Replace("\n", "<br />")}</p>");
        }
    }

    private static string KindName(string kind) => kind switch
    {
        MomentKinds.Party => "Feest",
        "workshop" => "Workshop",
        "oefenen" => "Oefenen",
        _ => "Moment",
    };

    private static string Write(Profile? profile, List<Item> items, string site)
    {
        string title = profile is { Name.Length: > 0 } ? $"{profile.Name} · Dansen" : "Dansen";
        string about = profile is { Intro.Length: > 0 } ? profile.Intro
            : "Mijn ervaringen met dansen: een dagboek van lessen, feesten en workshops.";

        StringBuilder text = new();
        using (XmlWriter xml = XmlWriter.Create(text, new XmlWriterSettings { Indent = true, OmitXmlDeclaration = true }))
        {
            xml.WriteStartElement("rss");
            xml.WriteAttributeString("version", "2.0");
            xml.WriteAttributeString("xmlns", "atom", null, Atom);
            xml.WriteStartElement("channel");
            xml.WriteElementString("title", title);
            xml.WriteElementString("link", site);
            xml.WriteElementString("description", about);
            xml.WriteElementString("language", "nl-NL");
            if (items.Count > 0)
            {
                xml.WriteElementString("lastBuildDate", Rfc822(items[0].Date));
            }

            xml.WriteStartElement("atom", "link", Atom);
            xml.WriteAttributeString("href", $"{site}{ApiRoutes.Feed.TrimStart('/')}");
            xml.WriteAttributeString("rel", "self");
            xml.WriteAttributeString("type", "application/rss+xml");
            xml.WriteEndElement();

            foreach (Item item in items)
            {
                xml.WriteStartElement("item");
                xml.WriteElementString("title", item.Title);
                xml.WriteElementString("link", item.Link);
                xml.WriteStartElement("guid");
                xml.WriteAttributeString("isPermaLink", "true");
                xml.WriteString(item.Link);
                xml.WriteEndElement();
                xml.WriteElementString("pubDate", Rfc822(item.Date));
                xml.WriteElementString("category", item.Category);
                xml.WriteElementString("description", item.Html);
                xml.WriteEndElement();
            }

            xml.WriteEndElement();
            xml.WriteEndElement();
        }

        return "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n" + text;
    }

    // Noon in UTC, so no reader moves a day to the day before or after.
    private static string Rfc822(DateOnly date) =>
        date.ToDateTime(new TimeOnly(12, 0)).ToString("ddd, dd MMM yyyy HH:mm:ss 'GMT'", CultureInfo.InvariantCulture);
}
