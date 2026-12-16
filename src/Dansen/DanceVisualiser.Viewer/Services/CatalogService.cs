using System.Net.Http.Json;
using DanceVisualiser.Choreography.Api;
using DanceVisualiser.Choreography.Model;

namespace DanceVisualiser.Viewer.Services;

/// <summary>The dances, figures and routines from the server (GET /api/catalog), loaded once per visit.</summary>
public sealed class CatalogService(HttpClient http)
{
    private Task<Catalog>? loading;

    public Task<Catalog> GetAsync() => loading ??= LoadAsync();

    private async Task<Catalog> LoadAsync()
    {
        CatalogDto dto = await http.GetFromJsonAsync(ApiRoutes.Catalog.Base, ApiJson.Default.CatalogDto)
            ?? throw new InvalidOperationException("The catalog is empty.");
        return dto.ToCatalog();
    }
}

/// <summary>Addresses of the app's pages, in one place.</summary>
public static class Links
{
    public static string Styles() => "stijlen";

    /// <summary>The hub of a dance style: /salsa.</summary>
    public static string Style(DanceStyle dance) => Uri.EscapeDataString(dance.Slug);

    public static string Style(Catalog catalog, string dance) => catalog.FindDance(dance) is { } style ? Style(style) : Styles();

    /// <summary>The page of one figure: /salsa/pasjes/rechtsdraai.</summary>
    public static string Figure(Catalog catalog, Figure figure) => $"{Style(catalog, figure.Dance)}/pasjes/{Uri.EscapeDataString(figure.Id)}";

    /// <summary>The page of one lesson: /salsa/lessen/7, by the lesson's id (numbers repeat across courses).</summary>
    public static string Lesson(Catalog catalog, CourseDto course, LessonDto lesson) => $"{Style(catalog, course.Dance)}/lessen/{lesson.Id}";

    /// <summary>One figure on the practice page.</summary>
    public static string Practice(Figure figure) => $"oefenen?pasje={Uri.EscapeDataString(figure.Key)}";

    public static string Routine(Routine routine) => $"oefenen?combinatie={Uri.EscapeDataString(routine.Id)}";

    /// <summary>The figures of a lesson, one after the other, on the practice page.</summary>
    public static string PlayLesson(int lessonId) => $"oefenen?les={lessonId}";

    public static string Edit(Figure figure) => $"editor?pasje={Uri.EscapeDataString(figure.Key)}";

    public static string Moment(MomentDto moment) => $"dagboek/{Uri.EscapeDataString(moment.Slug)}";

    public static string Diary(string? kind = null) => kind is null ? "dagboek" : $"dagboek?soort={Uri.EscapeDataString(kind)}";

    public static string Places(int? id = null) => id is null ? "plekken" : $"plekken#plek-{id}";

    public static string Photo(string name) => ApiRoutes.Photos.For(name);

    /// <summary>The small version of a photo (at most 640 pixels), for lists and thumbnails; the server
    /// gives the photo itself while it has none.</summary>
    public static string SmallPhoto(string name) => ApiRoutes.Photos.SmallFor(name);

    /// <summary>The music page, filtered by dance and label (muziek?dans=bachata&amp;label=feest).</summary>
    public static string Music(string? dance = null, string? tag = null)
    {
        List<string> query = [];
        if (dance is not null)
        {
            query.Add($"dans={Uri.EscapeDataString(dance)}");
        }

        if (tag is not null)
        {
            query.Add($"label={Uri.EscapeDataString(tag)}");
        }

        return query.Count == 0 ? "muziek" : $"muziek?{string.Join("&", query)}";
    }

    /// <summary>One piece of music on the music page.</summary>
    public static string MusicItem(int id) => $"muziek#muziek-{id}";

    /// <summary>Beheer, or one of its screens: beheer/lessen, beheer/dagboek, … (<see cref="AdminParts"/>).</summary>
    public static string Admin(string? part = null) => part is null ? "beheer" : $"beheer/{part}";

    /// <summary>Beheer's Tips screen, with a new tip for this lesson.</summary>
    public static string AdminTipForLesson(int lessonId) => $"beheer/tips?les={lessonId}";

    /// <summary>The screens of Beheer, in the order of its menu: address, name and what is kept there.</summary>
    public static readonly IReadOnlyList<(string Part, string Name, string About)> AdminParts =
    [
        ("lessen", "Lessen", "Cursussen en hun lessen: datum, pasjes en tips. Een les met een datum staat in het dagboek."),
        ("dagboek", "Dagboek", "Feesten, workshops en avonden oefenen, met een foto en een verhaal."),
        ("tips", "Tips", "Tips en quotes, en de mensen van wie ze komen."),
        ("plekken", "Plekken", "Dansscholen, zalen en cafés op de kaart."),
        ("muziek", "Muziek", "Nummers, albums en afspeellijsten om op te dansen."),
        ("over-mij", "Over mij", "De kop van de voorpagina: naam, foto en een paar zinnen."),
    ];

    /// <summary>All tips, filtered by dance and kind (tips?dans=bachata&amp;soort=quote).</summary>
    public static string Tips(string? dance = null, string? kind = null)
    {
        List<string> query = [];
        if (dance is not null)
        {
            query.Add($"dans={Uri.EscapeDataString(dance)}");
        }

        if (kind is not null)
        {
            query.Add($"soort={Uri.EscapeDataString(kind)}");
        }

        return query.Count == 0 ? "tips" : $"tips?{string.Join("&", query)}";
    }
}
