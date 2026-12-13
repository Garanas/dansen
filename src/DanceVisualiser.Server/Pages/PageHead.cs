using System.Net;
using System.Text;
using DanceVisualiser.Choreography.Model;
using DanceVisualiser.Server.Data;
using Microsoft.EntityFrameworkCore;

namespace DanceVisualiser.Server.Pages;

/// <summary>What a page is about, for the head of index.html: its title (as the page's own PageTitle sets it
/// once the app runs), a description, the picture to share it with, and whether search engines may list it.
/// A crawler or a chat app that previews a link reads this without running the app.</summary>
/// <param name="Found">False for a figure, lesson, moment or page that does not exist: served as a 404.</param>
internal sealed record PageHead(string Title, string Description, string? Image = null, bool Article = false, bool Index = true, bool Found = true)
{
    public const string SiteName = "Dansen";

    public const string DefaultDescription =
        "Mijn ervaringen met dansen: een dagboek van lessen, feesten en workshops, en de pasjes van salsa en bachata tel voor tel.";

    private const int DescriptionLength = 200;

    /// <summary>The head of the page at <paramref name="path"/> (no leading slash, no query).</summary>
    public static async Task<PageHead> ForAsync(string path, DanceDb db, Catalog catalog, CancellationToken ct)
    {
        string[] parts = path.Trim('/').Split('/', StringSplitOptions.RemoveEmptyEntries).Select(Uri.UnescapeDataString).ToArray();
        switch (parts)
        {
            case []:
                Profile? profile = await db.Profiles.AsNoTracking().OrderBy(p => p.Id).FirstOrDefaultAsync(ct);
                return new PageHead(profile is { Name.Length: > 0 } ? $"{profile.Name} · {SiteName}" : SiteName,
                    Short(profile is { Intro.Length: > 0 } ? profile.Intro : DefaultDescription), profile?.Photo);
            case ["dagboek"]:
                return Page("Dagboek", "Wat ik leerde en meemaakte: lessen, feesten, workshops en avonden oefenen.");
            case ["dagboek", string slug]:
                Moment? moment = await db.Moments.AsNoTracking().FirstOrDefaultAsync(m => m.Slug == slug, ct);
                return moment is null ? Missing("Dagboek")
                    : new PageHead($"{moment.Title} · {SiteName}", Short(moment.Text.Length > 0 ? moment.Text : moment.Title), moment.Photo, Article: true);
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
                return new PageHead($"{dance.Name} · {SiteName}", Short(dance.Description.Length > 0 ? dance.Description : $"De pasjes van {dance.Name}, tel voor tel."));
            case [_, "pasjes", string id]:
                Figure? figure = catalog.FindFigure(dance.Id, id);
                return figure is null ? Missing("Niet gevonden")
                    : new PageHead($"{figure.Name} · {dance.Name} · {SiteName}", Short(figure.Summary), Article: true);
            case [_, "lessen", string number] when int.TryParse(number, out int lessonId):
                Lesson? lesson = await db.Lessons.AsNoTracking().Include(l => l.Course).FirstOrDefaultAsync(l => l.Id == lessonId, ct);
                return lesson?.Course is null || lesson.Course.Dance != dance.Id ? Missing("Niet gevonden")
                    : new PageHead($"Les {lesson.Number}: {lesson.Title} · {dance.Name} · {SiteName}",
                        Short(lesson.Notes.Length > 0 ? lesson.Notes : $"Les {lesson.Number} van {lesson.Course.Name}: wat ik leerde, tel voor tel."), Article: true);
            default:
                return Missing("Niet gevonden");
        }
    }

    /// <summary>index.html with this head: the title and description replaced, the rest added before &lt;/head&gt;.</summary>
    public string Apply(string html, string site, string path)
    {
        string title = WebUtility.HtmlEncode(Title);
        string description = WebUtility.HtmlEncode(Description);
        html = html.Replace("<title>Dansen</title>", $"<title>{title}</title>");
        html = html.Replace($"<meta name=\"description\" content=\"{WebUtility.HtmlEncode(DefaultDescription)}\" />",
            $"<meta name=\"description\" content=\"{description}\" />");

        string url = site + path.TrimStart('/');
        StringBuilder head = new();
        if (!Index || !Found)
        {
            head.Append("    <meta name=\"robots\" content=\"noindex\" />\n");
        }
        else
        {
            head.Append($"    <link rel=\"canonical\" href=\"{WebUtility.HtmlEncode(url)}\" />\n");
        }

        head.Append($"    <meta property=\"og:site_name\" content=\"{SiteName}\" />\n");
        head.Append("    <meta property=\"og:locale\" content=\"nl_NL\" />\n");
        head.Append($"    <meta property=\"og:type\" content=\"{(Article ? "article" : "website")}\" />\n");
        head.Append($"    <meta property=\"og:title\" content=\"{title}\" />\n");
        head.Append($"    <meta property=\"og:description\" content=\"{description}\" />\n");
        head.Append($"    <meta property=\"og:url\" content=\"{WebUtility.HtmlEncode(url)}\" />\n");
        if (Image is not null)
        {
            head.Append($"    <meta property=\"og:image\" content=\"{WebUtility.HtmlEncode($"{site}api/photos/{Uri.EscapeDataString(Image)}")}\" />\n");
        }

        head.Append($"    <meta name=\"twitter:card\" content=\"{(Image is null ? "summary" : "summary_large_image")}\" />\n");
        return html.Replace("</head>", head + "</head>");
    }

    private static PageHead Page(string name, string description) => new($"{name} · {SiteName}", description);

    private static PageHead Missing(string name) => new($"{name} · {SiteName}", DefaultDescription, Index: false, Found: false);

    /// <summary>The first paragraph, cut at a word near <see cref="DescriptionLength"/> characters.</summary>
    private static string Short(string text)
    {
        string first = text.Split(["\r\n\r\n", "\n\n"], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault() ?? "";
        first = string.Join(' ', first.Split((char[])['\r', '\n', ' ', '\t'], StringSplitOptions.RemoveEmptyEntries));
        if (first.Length <= DescriptionLength)
        {
            return first;
        }

        int cut = first.LastIndexOf(' ', DescriptionLength);
        return first[..(cut > 80 ? cut : DescriptionLength)].TrimEnd(',', ';', ':', '.') + "…";
    }
}
