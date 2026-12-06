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
        CatalogDto dto = await http.GetFromJsonAsync("api/catalog", ApiJson.Default.CatalogDto)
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
}
