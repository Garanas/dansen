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

/// <summary>What a tip is: advice in my own words, or a quote, someone's words as they said them.</summary>
public static class TipKinds
{
    public const string Tip = "tip";
    public const string Quote = "quote";
    public static readonly string[] All = [Tip, Quote];
}

/// <summary>Someone a tip comes from: a teacher, a dance partner, a DJ. Shown with their tips, never as a list
/// to visitors (GET /api/people is for the administrator).</summary>
public sealed record PersonDto(int Id, string Name, string Role);

public sealed record PersonInput(string Name, string Role);

/// <summary>A tip or a quote (<see cref="TipKinds"/>), on its own: lessons and moments link to it, each to a list.
/// <paramref name="Dance"/>, <paramref name="Figure"/> and <paramref name="Count"/> say what it is about, if
/// anything; <paramref name="Featured"/> puts it on the home page. <paramref name="Lessons"/> and
/// <paramref name="Moments"/> are the ids it is linked to, given by GET /api/tips and left out where a tip is
/// part of a lesson or a moment.</summary>
public sealed record TipDto(int Id, string Kind, string Text, PersonDto? Person, string? Dance, string? Figure, int? Count, string Role, string Category,
    bool Featured = false, IReadOnlyList<int>? Lessons = null, IReadOnlyList<int>? Moments = null);

/// <summary>A lesson; <paramref name="Tips"/> are the tips linked to it, in the order they were written.</summary>
/// <param name="Draft">A concept: only the administrator sees it, anywhere on the site.</param>
public sealed record LessonDto(int Id, int CourseId, int Number, DateOnly? Date, string Title, string Notes, IReadOnlyList<string> Figures, IReadOnlyList<TipDto> Tips,
    bool Draft = false);

/// <summary>A course; <paramref name="LocationId"/> is where it is taught (the dance school), if known;
/// <paramref name="Music"/> the ids of the music played in its lessons.</summary>
public sealed record CourseDto(int Id, string Name, string Dance, string School, string Description, IReadOnlyList<LessonDto> Lessons, int? LocationId = null,
    IReadOnlyList<int>? Music = null);

public sealed record CourseInput(string Name, string Dance, string School, string Description, int? LocationId = null, IReadOnlyList<int>? Music = null);

/// <summary>A place where I dance: a school, a hall, a café. Latitude and longitude in degrees (WGS 84).</summary>
public sealed record LocationDto(int Id, string Name, string City, double Latitude, double Longitude);

public sealed record LocationInput(string Name, string City, double Latitude, double Longitude);

/// <summary>A song, album or playlist to dance to, on YouTube, Spotify or Tidal (<see cref="MusicLink"/>).
/// <paramref name="Dance"/> is a dance from content/dances.yaml or none (any dance); <paramref name="Tags"/> are
/// my own labels ("feest", "om te leren tellen"), lower case; <paramref name="Thumbnail"/> a photo name, the
/// cover or video still, copied from the service when the link was saved.</summary>
public sealed record MusicDto(int Id, string Url, string Provider, string Kind, string Title, string Artist, string? Dance,
    IReadOnlyList<string> Tags, string Note, string? Thumbnail);

public sealed record MusicInput(string Url, string Title, string Artist, string? Dance, IReadOnlyList<string> Tags, string Note);

/// <summary>A pasted link, to look up before saving: POST /api/music/lookup.</summary>
public sealed record MusicLookupInput(string Url);

/// <summary>What the service tells about a link. Title and artist are empty when it does not say (Tidal);
/// <paramref name="ThumbnailUrl"/> is the service's own picture, only to show while editing.</summary>
public sealed record MusicLookupDto(string Url, string Provider, string Kind, string Title, string Artist, string? ThumbnailUrl);

/// <summary>A lesson to save; <paramref name="Tips"/> are the ids of its tips, or null to leave them as they are.</summary>
public sealed record LessonInput(int CourseId, int Number, DateOnly? Date, string Title, string Notes, IReadOnlyList<string> Figures,
    IReadOnlyList<int>? Tips = null, bool Draft = false);

/// <summary>A tip to save. <paramref name="Lessons"/> and <paramref name="Moments"/> link it, or null to leave its
/// links as they are (none, for a new tip).</summary>
public sealed record TipInput(string Kind, string Text, int? PersonId, string? Dance, string? Figure, int? Count, string Role, string Category,
    bool Featured = false, IReadOnlyList<int>? Lessons = null, IReadOnlyList<int>? Moments = null);

/// <summary>What a diary moment is. A lesson is not a moment: the diary shows the lessons of the courses
/// beside the moments, as "les".</summary>
public static class MomentKinds
{
    public const string Party = "feest";
    public const string Workshop = "workshop";
    public const string Practice = "oefenen";
    public const string Other = "anders";
    public const string Lesson = "les";
    public static readonly string[] All = [Party, Workshop, Practice, Other];
}

/// <summary>A moment in the diary: an evening out, a workshop, practice at home. <paramref name="Slug"/> is
/// its address (dagboek/{slug}), fixed when it is made; <paramref name="Photo"/> a name from POST /api/photos.</summary>
/// <paramref name="Place"/> is free text ("thuis"); <paramref name="LocationId"/> a place on the map; <paramref name="Music"/>
/// the ids of the music of that day.
/// <paramref name="Tips"/> are the tips linked to it.
public sealed record MomentDto(int Id, string Slug, DateOnly Date, string Kind, string Place, string Title, string Text,
    string? Dance, IReadOnlyList<string> Figures, string? Photo, int? LocationId = null, IReadOnlyList<int>? Music = null,
    IReadOnlyList<TipDto>? Tips = null, bool Draft = false);

/// <summary>A moment to save; <paramref name="Tips"/> are the ids of its tips, or null to leave them as they are.</summary>
public sealed record MomentInput(DateOnly Date, string Kind, string Place, string Title, string Text,
    string? Dance, IReadOnlyList<string> Figures, string? Photo, int? LocationId = null, IReadOnlyList<int>? Music = null,
    IReadOnlyList<int>? Tips = null, bool Draft = false);

/// <summary>Who the site is about: the head of the home page. Empty until the administrator fills it in.</summary>
public sealed record ProfileDto(string Name, string Headline, string Intro, IReadOnlyList<string> Facts, string? Photo)
{
    public static readonly ProfileDto Empty = new("", "", "", [], null);

    [JsonIgnore]
    public bool IsEmpty => Name.Length == 0 && Headline.Length == 0 && Intro.Length == 0;
}

/// <summary>An uploaded photo: its name, served at api/photos/{name}.</summary>
public sealed record PhotoDto(string Name);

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
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    // A null where the type allows none ("title": null) is a 400 at the door, not a NullReferenceException later.
    RespectNullableAnnotations = true)]
[JsonSerializable(typeof(CatalogDto))]
[JsonSerializable(typeof(Figure))]
[JsonSerializable(typeof(List<CourseDto>))]
[JsonSerializable(typeof(CourseDto))]
[JsonSerializable(typeof(LessonDto))]
[JsonSerializable(typeof(TipDto))]
[JsonSerializable(typeof(List<TipDto>))]
[JsonSerializable(typeof(PersonDto))]
[JsonSerializable(typeof(List<PersonDto>))]
[JsonSerializable(typeof(PersonInput))]
[JsonSerializable(typeof(CourseInput))]
[JsonSerializable(typeof(LessonInput))]
[JsonSerializable(typeof(TipInput))]
[JsonSerializable(typeof(List<MomentDto>))]
[JsonSerializable(typeof(MomentDto))]
[JsonSerializable(typeof(MomentInput))]
[JsonSerializable(typeof(ProfileDto))]
[JsonSerializable(typeof(List<LocationDto>))]
[JsonSerializable(typeof(LocationDto))]
[JsonSerializable(typeof(LocationInput))]
[JsonSerializable(typeof(List<MusicDto>))]
[JsonSerializable(typeof(MusicDto))]
[JsonSerializable(typeof(MusicInput))]
[JsonSerializable(typeof(MusicLookupInput))]
[JsonSerializable(typeof(MusicLookupDto))]
[JsonSerializable(typeof(PhotoDto))]
[JsonSerializable(typeof(LoginInput))]
[JsonSerializable(typeof(SessionDto))]
[JsonSerializable(typeof(ProblemDto))]
[JsonSerializable(typeof(TimelineChunk))]
[JsonSerializable(typeof(TimelineStart))]
public sealed partial class ApiJson : JsonSerializerContext;
