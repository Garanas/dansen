using System.Net.Http.Json;
using DanceVisualiser.Choreography.Api;
using DanceVisualiser.Choreography.Model;

namespace DanceVisualiser.Viewer.Services;

/// <summary>The diary's moments (GET /api/moments), the places (GET /api/locations), the music
/// (GET /api/music), the tips (GET /api/tips) and the profile (GET /api/profile). Reloaded after the administrator changes them.</summary>
public sealed class DiaryService(HttpClient http)
{
    private Task<IReadOnlyList<MomentDto>>? moments;
    private Task<IReadOnlyList<LocationDto>>? locations;
    private Task<IReadOnlyList<MusicDto>>? music;
    private Task<ProfileDto>? profile;
    private Task<IReadOnlyList<TipDto>>? tips;

    public Task<IReadOnlyList<MomentDto>> MomentsAsync() => moments ??= LoadMomentsAsync();

    public Task<IReadOnlyList<LocationDto>> LocationsAsync() => locations ??= LoadLocationsAsync();

    public Task<IReadOnlyList<MusicDto>> MusicAsync() => music ??= LoadMusicAsync();

    public Task<ProfileDto> ProfileAsync() => profile ??= LoadProfileAsync();

    /// <summary>Every tip, newest first, with the lessons and moments it is linked to.</summary>
    public Task<IReadOnlyList<TipDto>> TipsAsync() => tips ??= LoadTipsAsync();

    public void Invalidate() => (moments, locations, music, profile, tips) = (null, null, null, null, null);

    /// <summary>Whether the last load of any list failed. A failed list reads as empty, so a page that only
    /// borrows from it still shows; a page built on it asks this and shows the error instead.</summary>
    public bool Failed { get; private set; }

    private async Task<IReadOnlyList<TipDto>> LoadTipsAsync()
    {
        try
        {
            var loaded = await http.GetFromJsonAsync(ApiRoutes.Tips.Base, ApiJson.Default.ListTipDto) ?? [];
            Failed = false;
            return loaded;
        }
        catch (HttpRequestException)
        {
            Failed = true;
            tips = null;
            return [];
        }
    }

    private async Task<IReadOnlyList<MusicDto>> LoadMusicAsync()
    {
        try
        {
            var loaded = await http.GetFromJsonAsync(ApiRoutes.Music.Base, ApiJson.Default.ListMusicDto) ?? [];
            Failed = false;
            return loaded;
        }
        catch (HttpRequestException)
        {
            Failed = true;
            music = null;
            return [];
        }
    }

    private async Task<IReadOnlyList<LocationDto>> LoadLocationsAsync()
    {
        try
        {
            var loaded = await http.GetFromJsonAsync(ApiRoutes.Locations.Base, ApiJson.Default.ListLocationDto) ?? [];
            Failed = false;
            return loaded;
        }
        catch (HttpRequestException)
        {
            Failed = true;
            locations = null;
            return [];
        }
    }

    private async Task<IReadOnlyList<MomentDto>> LoadMomentsAsync()
    {
        try
        {
            var loaded = await http.GetFromJsonAsync(ApiRoutes.Moments.Base, ApiJson.Default.ListMomentDto) ?? [];
            Failed = false;
            return loaded;
        }
        catch (HttpRequestException)
        {
            Failed = true;
            moments = null;
            return [];
        }
    }

    private async Task<ProfileDto> LoadProfileAsync()
    {
        try
        {
            var loaded = await http.GetFromJsonAsync(ApiRoutes.Profile.Base, ApiJson.Default.ProfileDto) ?? ProfileDto.Empty;
            Failed = false;
            return loaded;
        }
        catch (HttpRequestException)
        {
            Failed = true;
            profile = null;
            return ProfileDto.Empty;
        }
    }
}

/// <summary>One line of the diary: a moment, or a dated lesson of a course.</summary>
public sealed record DiaryEntry(DateOnly Date, string Kind, string Title, string Href, MomentDto? Moment, CourseDto? Course, LessonDto? Lesson)
{
    /// <summary>"Les 3 · Salsa LA" for a lesson, the place for a moment.</summary>
    public string Where(Catalog catalog) => Lesson is not null && Course is not null
        ? $"Les {Lesson.Number} · {catalog.FindDance(Course.Dance)?.Name ?? Course.Name}"
        : Moment?.Place ?? "";

    /// <summary>The place on the map: the moment's, or for a lesson its course's (the dance school).</summary>
    public int? LocationId => Moment?.LocationId ?? Course?.LocationId;

    /// <summary>The name of the place on the map, else the moment's free text ("thuis").</summary>
    public string PlaceName(IReadOnlyList<LocationDto> locations) =>
        locations.FirstOrDefault(l => l.Id == LocationId)?.Name ?? Moment?.Place ?? "";

    /// <summary>The first paragraph of a moment, or the first tip or notes of a lesson.</summary>
    public string Summary => Moment is not null
        ? Moment.Text.Split("\n\n", 2)[0]
        : Lesson?.Tips.FirstOrDefault()?.Text ?? Lesson?.Notes ?? "";

    /// <summary>Every moment and every dated lesson, newest first.</summary>
    public static IReadOnlyList<DiaryEntry> Build(Catalog catalog, IReadOnlyList<MomentDto> moments, IReadOnlyList<CourseDto> courses) =>
        moments.Select(m => new DiaryEntry(m.Date, m.Kind, m.Title, Links.Moment(m), m, null, null))
            .Concat(courses.SelectMany(c => c.Lessons.Where(l => l.Date is not null)
                .Select(l => new DiaryEntry(l.Date!.Value, MomentKinds.Lesson, l.Title, Links.Lesson(catalog, c, l), null, c, l))))
            .OrderByDescending(e => e.Date).ThenBy(e => e.Lesson is null ? 0 : 1).ThenByDescending(e => e.Moment?.Id ?? e.Lesson?.Number ?? 0)
            .ToList();
}
