using System.Text.Json;
using DanceVisualiser.Choreography.Model;
using DanceVisualiser.Server.Data;
using Microsoft.EntityFrameworkCore;
using Sites.Server;

namespace DanceVisualiser.Server.Pages;

/// <summary>What every page of Dansen is about, for search engines and link previews.</summary>
internal static class DansenPages
{
    public const string SiteName = "Dansen";

    public const string DefaultDescription =
        "Mijn ervaringen met dansen: een dagboek van lessen, feesten en workshops, en de pasjes van salsa en bachata tel voor tel.";

    /// <summary>The head of the page at <paramref name="path"/> (no leading slash, no query).</summary>
    /// <param name="drafts">Whether the visitor is the administrator: a concept is then shown (not listed), else not found.</param>
    public static async Task<PageHead> ForAsync(string path, DanceDb db, Catalog catalog, bool drafts, CancellationToken ct)
    {
        string[] parts = SitePages.Parts(path);
        Profile? profile = await db.Profiles.AsNoTracking().OrderBy(p => p.Id).FirstOrDefaultAsync(ct);
        string? author = profile is { Name.Length: > 0 } ? profile.Name : null;
        switch (parts)
        {
            case []:
                string about = PageHead.Short(profile is { Intro.Length: > 0 } ? profile.Intro : DefaultDescription);
                return new PageHead(author is null ? SiteName : $"{author} · {SiteName}", about, profile?.Photo,
                    Data: (json, site) =>
                    {
                        json.WriteString("@type", "WebSite");
                        json.WriteString("name", SiteName);
                        json.WriteString("url", site);
                        json.WriteString("description", about);
                        json.WriteString("inLanguage", "nl-NL");
                        Author(json, author);
                    });
            case ["dagboek"]:
                return Page("Dagboek", "Wat ik leerde en meemaakte: lessen, feesten, workshops en avonden oefenen.");
            case ["dagboek", string slug]:
                Moment? moment = await db.Moments.AsNoTracking().FirstOrDefaultAsync(m => m.Slug == slug, ct);
                if (moment is null || (moment.Draft && !drafts))
                {
                    return Missing("Dagboek");
                }

                if (moment.Draft)
                {
                    return new PageHead($"{moment.Title} · {SiteName}", DefaultDescription, Index: false);
                }

                string story = PageHead.Short(moment.Text.Length > 0 ? moment.Text : moment.Title);
                return new PageHead($"{moment.Title} · {SiteName}", story, moment.Photo, Article: true,
                    Data: (json, site) => Post(json, site, moment.Title, story, moment.Date, moment.Photo, author));
            case ["stijlen"]:
                return Page("Stijlen", "De dansstijlen die ik leer, met hun pasjes van bovenaf gezien: waar je voeten op elke tel heen gaan.");
            case ["plekken"]:
                return Page("Plekken", "De dansscholen, zalen en cafés waar ik les had, feestte of oefende.");
            case ["muziek"]:
                return Page("Muziek", "Muziek om op te dansen: nummers, albums en afspeellijsten uit de lessen en van de dansvloer.");
            case ["tips"]:
                return Page("Tips", "Tips uit de lessen en van de dansvloer, en uitspraken die bleven hangen.");
            case ["oefenen"]:
                return Page("Oefenen", "Oefen pasjes van salsa en bachata tel voor tel, als leider of als volger.");
            case ["uitleg"]:
                return Page("Hoe werkt het?", "Zo lees je de voetjes: de dansvloer van bovenaf, tel voor tel.");
            case ["editor"]:
                return Page("Pasje maken", "Een pasje tekenen, tel voor tel.") with { Index = false };
            case ["beheer", ..]:
                return Page("Beheer", DefaultDescription) with { Index = false };
            case ["pasjes", ..] or ["lessen"]:
                // Old addresses: the app sends them on; nothing to list.
                return Page("Dansen", DefaultDescription) with { Index = false };
        }

        DanceStyle? dance = catalog.FindDanceBySlug(parts[0]);
        if (dance is null)
        {
            return Missing("Niet gevonden");
        }

        switch (parts)
        {
            case [_]:
                return new PageHead($"{dance.Name} · {SiteName}", PageHead.Short(dance.Description.Length > 0 ? dance.Description : $"De pasjes van {dance.Name}, tel voor tel."));
            case [_, "pasjes", string id]:
                Figure? figure = catalog.FindFigure(dance.Id, id);
                return figure is null ? Missing("Niet gevonden")
                    : new PageHead($"{figure.Name} · {dance.Name} · {SiteName}", PageHead.Short(figure.Summary), Article: true,
                        Data: (json, _) =>
                        {
                            // A figure is a how-to: its explanation's paragraphs are the steps.
                            json.WriteString("@type", "HowTo");
                            json.WriteString("name", $"{figure.Name} ({dance.Name})");
                            json.WriteString("description", figure.Summary);
                            json.WriteString("inLanguage", "nl-NL");
                            json.WriteStartArray("step");
                            foreach (TranscriptParagraph step in figure.Transcript)
                            {
                                json.WriteStartObject();
                                json.WriteString("@type", "HowToStep");
                                json.WriteString("name", step.Heading);
                                json.WriteString("text", step.Text);
                                json.WriteEndObject();
                            }

                            json.WriteEndArray();
                        });
            case [_, "lessen", string number] when int.TryParse(number, out int lessonId):
                Lesson? lesson = await db.Lessons.AsNoTracking().Include(l => l.Course).FirstOrDefaultAsync(l => l.Id == lessonId, ct);
                if (lesson?.Course is null || lesson.Course.Dance != dance.Id || (lesson.Draft && !drafts))
                {
                    return Missing("Niet gevonden");
                }

                if (lesson.Draft)
                {
                    return new PageHead($"Les {lesson.Number}: {lesson.Title} · {dance.Name} · {SiteName}", DefaultDescription, Index: false);
                }

                string notes = PageHead.Short(lesson.Notes.Length > 0 ? lesson.Notes : $"Les {lesson.Number} van {lesson.Course.Name}: wat ik leerde, tel voor tel.");
                string headline = $"Les {lesson.Number}: {lesson.Title}";
                return new PageHead($"{headline} · {dance.Name} · {SiteName}", notes, Article: true,
                    Data: (json, site) => Post(json, site, headline, notes, lesson.Date, null, author));
            default:
                return Missing("Niet gevonden");
        }
    }

    /// <summary>A diary post: a moment or a lesson.</summary>
    private static void Post(Utf8JsonWriter json, string site, string headline, string description, DateOnly? date, string? photo, string? author)
    {
        json.WriteString("@type", "BlogPosting");
        json.WriteString("headline", headline);
        json.WriteString("description", description);
        json.WriteString("inLanguage", "nl-NL");
        if (date is DateOnly published)
        {
            json.WriteString("datePublished", published.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));
        }

        if (photo is not null)
        {
            json.WriteString("image", PageHead.PhotoAddress(site, photo));
        }

        Author(json, author);
    }

    private static void Author(Utf8JsonWriter json, string? name)
    {
        if (name is null)
        {
            return;
        }

        json.WriteStartObject("author");
        json.WriteString("@type", "Person");
        json.WriteString("name", name);
        json.WriteEndObject();
    }

    private static PageHead Page(string name, string description) => new($"{name} · {SiteName}", description);

    private static PageHead Missing(string name) => new($"{name} · {SiteName}", DefaultDescription, Index: false, Found: false);
}
