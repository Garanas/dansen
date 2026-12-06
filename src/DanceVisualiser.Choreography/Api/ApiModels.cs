using System.Text.Json;
using System.Text.Json.Serialization;
using DanceVisualiser.Choreography.Engine;
using DanceVisualiser.Choreography.Model;

namespace DanceVisualiser.Choreography.Api;

// What the server sends the app and the app sends back. Shared, so both sides agree on every field.

/// <summary>Everything in content/, as the app needs it: GET /api/catalog.</summary>
public sealed record CatalogDto(IReadOnlyList<DanceStyle> Dances, IReadOnlyList<Figure> Figures, IReadOnlyList<Routine> Routines)
{
    public static CatalogDto From(Catalog catalog) => new(
        catalog.Dances.OrderBy(d => d.Name).ToList(),
        catalog.Figures.OrderBy(f => f.Dance).ThenBy(f => f.Name, StringComparer.CurrentCulture).ToList(),
        catalog.Routines);

    public Catalog ToCatalog() => new(Dances, Figures, Routines);
}

public static class TipRoles
{
    public const string Both = "beide";
    public const string Lead = "leider";
    public const string Follow = "volger";
    public static readonly string[] All = [Both, Lead, Follow];
}

public sealed record TipDto(int Id, int LessonId, string? Figure, int? Count, string Role, string Category, string Text);

public sealed record LessonDto(int Id, int CourseId, int Number, DateOnly? Date, string Title, string Notes, IReadOnlyList<string> Figures, IReadOnlyList<TipDto> Tips);

public sealed record CourseDto(int Id, string Name, string Dance, string School, string Description, IReadOnlyList<LessonDto> Lessons);

public sealed record CourseInput(string Name, string Dance, string School, string Description);

public sealed record LessonInput(int CourseId, int Number, DateOnly? Date, string Title, string Notes, IReadOnlyList<string> Figures);

public sealed record TipInput(int LessonId, string? Figure, int? Count, string Role, string Category, string Text);

public sealed record LoginInput(string Password);

public sealed record SessionDto(bool IsAdmin, bool LoginAvailable);

/// <summary>A refused edit: the field and what is wrong, in Dutch.</summary>
public sealed record ProblemDto(string Message, IReadOnlyDictionary<string, string>? Fields = null);

/// <summary>A piece of a timeline for the canvas (wwwroot/js/stage.js): what was added since the previous piece.</summary>
public sealed record TimelineChunk(
    int End,
    IReadOnlyList<Segment> Segments,
    IReadOnlyDictionary<int, CountNote> Notes,
    DancerChunk Lead,
    DancerChunk Follow);

public sealed record DancerChunk(
    IReadOnlyList<Move> Left,
    IReadOnlyList<Move> Right,
    IReadOnlyList<WeightMove> Weight,
    IReadOnlyList<BalanceMove> Balance,
    IReadOnlyList<TapMark> Taps,
    IReadOnlyList<HipPulse> Hips);

/// <summary>The start of a timeline for the canvas: where the feet stand and the dance's floor.</summary>
public sealed record TimelineStart(
    double Separation,
    bool Slot,
    IReadOnlyDictionary<int, string> Marks,
    FootStart LeadLeft, FootStart LeadRight, double LeadWeight,
    FootStart FollowLeft, FootStart FollowRight, double FollowWeight);

/// <summary>Source-generated JSON (safe to trim in WebAssembly), camelCase, enums as text.</summary>
[JsonSourceGenerationOptions(
    JsonSerializerDefaults.Web,
    UseStringEnumConverter = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(CatalogDto))]
[JsonSerializable(typeof(Figure))]
[JsonSerializable(typeof(List<CourseDto>))]
[JsonSerializable(typeof(CourseDto))]
[JsonSerializable(typeof(LessonDto))]
[JsonSerializable(typeof(TipDto))]
[JsonSerializable(typeof(CourseInput))]
[JsonSerializable(typeof(LessonInput))]
[JsonSerializable(typeof(TipInput))]
[JsonSerializable(typeof(LoginInput))]
[JsonSerializable(typeof(SessionDto))]
[JsonSerializable(typeof(ProblemDto))]
[JsonSerializable(typeof(TimelineChunk))]
[JsonSerializable(typeof(TimelineStart))]
public sealed partial class ApiJson : JsonSerializerContext;
