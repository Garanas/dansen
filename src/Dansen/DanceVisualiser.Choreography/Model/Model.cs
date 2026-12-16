namespace DanceVisualiser.Choreography.Model;

/// <summary>A point or offset on the floor in metres. In a figure: in the dancer's own start frame, x to the right, y forward.</summary>
public readonly record struct Vec2(double X, double Y)
{
    public static Vec2 operator -(Vec2 a) => new(-a.X, -a.Y);
}

/// <summary>A dance style: its tempo, the hold distance and what happens on the counts without a step.</summary>
/// <param name="Marks">Text under a count without steps, such as "pauze" on 4 and 8 in salsa or "tik" in bachata.</param>
/// <param name="Slot">Danced in a line (salsa LA): the floor shows the slot.</param>
/// <param name="Slug">The style's address on the site (<c>/salsa</c>); the id when not set.</param>
public sealed record DanceStyle(
    string Id,
    string Name,
    double Bpm,
    double Separation,
    IReadOnlyDictionary<int, string> Marks,
    bool Slot,
    string Description,
    string Slug);

public enum FootActionKind
{
    /// <summary>The foot moves and lands on the count; flat, it takes the weight.</summary>
    Step,
    /// <summary>The foot stays and the weight rolls back onto it.</summary>
    Replace,
    /// <summary>The foot touches the floor without weight.</summary>
    Tap,
    /// <summary>The heel comes up: on the ball of the foot, never carrying weight.</summary>
    Half,
    /// <summary>The foot turns on the ball to an angle; the weight stays.</summary>
    Pivot,
}

/// <summary>What one foot does on a count.</summary>
/// <param name="To">Target (step, tap), in the dancer's start frame.</param>
/// <param name="Angle">Heading of the foot in degrees, clockwise, cumulative (step, tap; the target of a pivot).</param>
/// <param name="Via">A control point the foot curves through (step, tap).</param>
/// <param name="Half">On the ball: the foot carries no weight (step; a tap is half unless written otherwise).</param>
public sealed record FootAction(FootActionKind Kind, Vec2? To = null, double? Angle = null, Vec2? Via = null, bool Half = false)
{
    public static FootAction Replace { get; } = new(FootActionKind.Replace);
    public static FootAction HalfFoot { get; } = new(FootActionKind.Half);
}

/// <summary>The balance point: following the weight (<see cref="Auto"/>) or held at a point, such as behind the heels in a lean.</summary>
public sealed record Balance(bool Auto, Vec2 Point = default)
{
    public static Balance AutoBalance { get; } = new(true);
}

/// <summary>Everything that happens for one dancer on one count.</summary>
/// <param name="Hip">A hip accent: the balance point swings out by this offset around the count.</param>
/// <param name="Say">Own description of the count; without it the engine writes one ("links voor").</param>
public sealed record CountStep(
    int Count,
    FootAction? Left = null,
    FootAction? Right = null,
    Balance? Balance = null,
    Vec2? Hip = null,
    string? Say = null);

public enum RolePartKind
{
    /// <summary>The counts are written out.</summary>
    Steps,
    /// <summary>The same counts as this role in another figure of the same dance.</summary>
    SameAs,
    /// <summary>The follower: the leader's natural opposite (other foot, mirrored).</summary>
    Opposite,
}

/// <summary>The counts of one role in a figure.</summary>
public sealed record RolePart(RolePartKind Kind, IReadOnlyList<CountStep> Steps, string? Reference = null)
{
    public static RolePart Opposite { get; } = new(RolePartKind.Opposite, []);
    public static RolePart Of(IReadOnlyList<CountStep> steps) => new(RolePartKind.Steps, steps);
    public static RolePart SameAs(string figureId) => new(RolePartKind.SameAs, [], figureId);
}

/// <summary>A paragraph of a figure's explanation.</summary>
public sealed record TranscriptParagraph(string Heading, string Text);

/// <summary>A figure ("pasje"): eight counts for the leader and the follower, with its texts.</summary>
/// <param name="Id">Unique within its dance; the file is content/figures/&lt;dance&gt;/&lt;id&gt;.yaml.</param>
/// <param name="Summary">One or two sentences for the overview.</param>
/// <param name="Transcript">The full explanation, in paragraphs with a heading.</param>
/// <param name="Sketch">Not yet checked by a teacher.</param>
/// <param name="Spread">Human variation: the radius in metres of where a foot lands, at full variation.</param>
public sealed record Figure(
    string Id,
    string Name,
    string Dance,
    string Level,
    string Summary,
    IReadOnlyList<TranscriptParagraph> Transcript,
    bool Sketch,
    double Spread,
    RolePart Lead,
    RolePart Follow)
{
    public const double DefaultSpread = 0.035;

    /// <summary>The key across dances: "&lt;dance&gt;/&lt;id&gt;".</summary>
    public string Key => $"{Dance}/{Id}";
}

/// <summary>A figure in a routine, repeated.</summary>
public sealed record RoutineItem(string Figure, int Repeat);

/// <summary>A fixed combination of figures of one dance, played in a loop.</summary>
public sealed record Routine(string Id, string Name, string Dance, string Description, IReadOnlyList<RoutineItem> Items);

public enum Role
{
    Lead,
    Follow,
}

public enum Foot
{
    Left,
    Right,
}
