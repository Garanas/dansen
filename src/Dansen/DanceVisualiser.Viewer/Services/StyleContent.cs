using DanceVisualiser.Choreography.Api;
using DanceVisualiser.Choreography.Model;

namespace DanceVisualiser.Viewer.Services;

/// <summary>Everything the site holds about one dance style: its figures, courses, routines and diary moments.
/// The styles page, the hub of a style and its figure and lesson pages read from this.</summary>
public sealed class StyleContent
{
    private static readonly string[] Levels = ["beginner", "gemiddeld", "gevorderd"];

    public StyleContent(DanceStyle dance, Catalog catalog, IReadOnlyList<CourseDto> courses, IReadOnlyList<MomentDto> moments)
    {
        Dance = dance;
        Catalog = catalog;
        Figures = catalog.Figures.Where(f => f.Dance == dance.Id)
            .OrderBy(f => Array.IndexOf(Levels, f.Level) is var i && i < 0 ? Levels.Length : i)
            .ThenBy(f => f.Name, StringComparer.CurrentCulture)
            .ToList();
        Courses = courses.Where(c => c.Dance == dance.Id).ToList();
        Routines = catalog.Routines.Where(r => r.Dance == dance.Id).ToList();
        Moments = moments.Where(m => m.Dance == dance.Id).OrderByDescending(m => m.Date).ThenByDescending(m => m.Id).ToList();
    }

    /// <summary>The style at an address (/salsa), or null when no dance has that slug.</summary>
    public static async Task<StyleContent?> LoadAsync(string slug, CatalogService catalogs, LessonsService lessons, DiaryService diary)
    {
        Task<IReadOnlyList<CourseDto>> courses = lessons.GetAsync();
        Task<IReadOnlyList<MomentDto>> moments = diary.MomentsAsync();
        Catalog catalog = await catalogs.GetAsync();
        IReadOnlyList<CourseDto> loadedCourses = await courses;
        IReadOnlyList<MomentDto> loadedMoments = await moments;
        return catalog.FindDanceBySlug(slug) is { } dance ? new StyleContent(dance, catalog, loadedCourses, loadedMoments) : null;
    }

    public DanceStyle Dance { get; }

    public Catalog Catalog { get; }

    /// <summary>Beginner first, then by name.</summary>
    public IReadOnlyList<Figure> Figures { get; }

    public IReadOnlyList<CourseDto> Courses { get; }

    public IReadOnlyList<Routine> Routines { get; }

    /// <summary>Newest first.</summary>
    public IReadOnlyList<MomentDto> Moments { get; }

    public int LessonCount => Courses.Sum(c => c.Lessons.Count);

    /// <summary>The figure that shows the style: its basic step, else its first figure.</summary>
    public Figure? Showcase => Catalog.FindFigure(Dance.Id, "basisstap") ?? Figures.FirstOrDefault();

    /// <summary>"pauze op 4 en 8": what the counts without a step are called.</summary>
    public string MarksText => string.Join(", ", Dance.Marks.GroupBy(m => m.Value)
        .Select(g => $"{g.Key} op {JoinAnd(g.Select(m => m.Key).Order().Select(c => c.ToString()))}"));

    /// <summary>The lessons a figure was taught in, oldest first.</summary>
    public IEnumerable<(CourseDto Course, LessonDto Lesson)> LessonsWith(string figure) =>
        AllLessons().Where(x => x.Lesson.Figures.Contains(figure));

    /// <summary>Every tip about a figure, with the lesson it was given in.</summary>
    public IEnumerable<(TipDto Tip, CourseDto Course, LessonDto Lesson)> TipsFor(string figure) =>
        AllLessons().SelectMany(x => x.Lesson.Tips.Where(t => t.Figure == figure).Select(t => (t, x.Course, x.Lesson)));

    public int TipCount(string figure) => TipsFor(figure).Count();

    public IEnumerable<MomentDto> MomentsWith(string figure) => Moments.Where(m => m.Figures.Contains(figure));

    public IEnumerable<Routine> RoutinesWith(string figure) => Routines.Where(r => r.Items.Any(i => i.Figure == figure));

    public (CourseDto Course, LessonDto Lesson)? FindLesson(int id) =>
        AllLessons().Where(x => x.Lesson.Id == id).Cast<(CourseDto, LessonDto)?>().FirstOrDefault();

    /// <summary>Every lesson of every course of this style, by date and number.</summary>
    public IEnumerable<(CourseDto Course, LessonDto Lesson)> AllLessons() =>
        Courses.SelectMany(c => c.Lessons.Select(l => (c, l)))
            .OrderBy(x => x.l.Date ?? DateOnly.MaxValue).ThenBy(x => x.c.Id).ThenBy(x => x.l.Number);

    private static string JoinAnd(IEnumerable<string> parts)
    {
        List<string> list = parts.ToList();
        return list.Count <= 1 ? string.Join("", list) : $"{string.Join(", ", list[..^1])} en {list[^1]}";
    }
}
