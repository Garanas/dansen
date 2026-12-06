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
    public static string Figure(Figure figure) => $"oefenen?pasje={Uri.EscapeDataString(figure.Key)}";

    public static string Figure(string dance, string id) => $"oefenen?pasje={Uri.EscapeDataString($"{dance}/{id}")}";

    public static string Routine(Routine routine) => $"oefenen?combinatie={Uri.EscapeDataString(routine.Id)}";

    public static string Lesson(int lessonId) => $"oefenen?les={lessonId}";

    public static string Dance(string dance) => $"pasjes/{Uri.EscapeDataString(dance)}";

    public static string Edit(Figure figure) => $"editor?pasje={Uri.EscapeDataString(figure.Key)}";

    public static string Moment(MomentDto moment) => $"dagboek/{Uri.EscapeDataString(moment.Slug)}";

    /// <summary>A lesson on the Lessons page.</summary>
    public static string LessonPage(LessonDto lesson) => $"lessen#les-{lesson.Id}";

    public static string Diary(string? kind = null) => kind is null ? "dagboek" : $"dagboek?soort={Uri.EscapeDataString(kind)}";

    public static string Places(int? id = null) => id is null ? "plekken" : $"plekken#plek-{id}";

    public static string Photo(string name) => ApiRoutes.Photos.For(name);
}
