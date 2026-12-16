using System.Net.Http.Json;
using DanceVisualiser.Choreography.Api;

namespace DanceVisualiser.Viewer.Services;

/// <summary>Courses with their lessons and tips (GET /api/courses). Reloaded after the administrator changes them.</summary>
public sealed class LessonsService(HttpClient http)
{
    private Task<IReadOnlyList<CourseDto>>? loading;

    public Task<IReadOnlyList<CourseDto>> GetAsync() => loading ??= LoadAsync();

    public void Invalidate() => loading = null;

    /// <summary>Whether the last load failed (the courses then read as none): see <see cref="DiaryService.Failed"/>.</summary>
    public bool Failed { get; private set; }

    /// <summary>Every tip about a figure, with the lesson it was given in.</summary>
    public async Task<IReadOnlyList<(TipDto Tip, CourseDto Course, LessonDto Lesson)>> TipsForAsync(string dance, string figure)
    {
        IReadOnlyList<CourseDto> courses = await GetAsync();
        return courses.Where(c => c.Dance == dance)
            .SelectMany(c => c.Lessons.SelectMany(l => l.Tips.Where(t => t.Figure == figure).Select(t => (t, c, l))))
            .ToList();
    }

    private async Task<IReadOnlyList<CourseDto>> LoadAsync()
    {
        try
        {
            IReadOnlyList<CourseDto> loaded = await http.GetFromJsonAsync(ApiRoutes.Courses.Base, ApiJson.Default.ListCourseDto) ?? [];
            Failed = false;
            return loaded;
        }
        catch (HttpRequestException)
        {
            Failed = true;
            loading = null;
            return [];
        }
    }
}
