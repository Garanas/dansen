using DanceVisualiser.Choreography.Model;

namespace DanceVisualiser.Choreography.Engine;

// The timeline: what every foot does when, on the floor, in metres. Time is counted in counts: count 1
// of the first figure lands at t = 1, the next figure starts at t = 8. The browser draws from this data
// (wwwroot/js/stage.js samples it the way Sampler does here); keep both in step.

/// <summary>A foot moving from one place to another, landing at <see cref="T1"/>.</summary>
/// <param name="Vx">Control point of a curved path (quadratic Bézier), when the step has a 'via'.</param>
/// <param name="Half0">On the ball before the move.</param>
/// <param name="Half1">On the ball after the move.</param>
public sealed record Move(
    double T0, double T1,
    double X0, double Y0, double A0,
    double X1, double Y1, double A1,
    FootActionKind Kind, int Count,
    bool Half0, bool Half1,
    double? Vx = null, double? Vy = null);

/// <summary>The weight shifting: the share on the left foot, from <see cref="W0"/> to <see cref="W1"/>.</summary>
public sealed record WeightMove(double T0, double T1, double W0, double W1);

/// <summary>The balance point moving to a point on the floor, or back to following the weight (null).</summary>
public sealed record BalanceMove(double T0, double T1, Vec2? From, Vec2? To);

/// <summary>A foot touching the floor without weight, at time <see cref="T"/>.</summary>
public sealed record TapMark(double T, double X, double Y);

/// <summary>A hip accent around time <see cref="T"/>: the balance point swings out by (X, Y).</summary>
public sealed record HipPulse(double T, double X, double Y);

public sealed record FootStart(double X, double Y, double A);

public sealed class FootTrack
{
    public required FootStart Start { get; init; }

    public List<Move> Moves { get; } = [];
}

public sealed class DancerTrack
{
    public required FootTrack Left { get; init; }

    public required FootTrack Right { get; init; }

    /// <summary>The share of the weight on the left foot at the start: 0 or 1.</summary>
    public double StartWeight { get; set; }

    public List<WeightMove> Weight { get; } = [];

    public List<BalanceMove> Balance { get; } = [];

    public List<TapMark> Taps { get; } = [];

    public List<HipPulse> Hips { get; } = [];

    public FootTrack Foot(Foot foot) => foot == Model.Foot.Left ? Left : Right;
}

/// <summary>One figure in the timeline: counts <see cref="Start"/> + 1 to <see cref="Start"/> + 8.</summary>
/// <param name="Index">Position of the figure in the whole timeline, counting every repetition.</param>
public sealed record Segment(string FigureKey, string Name, bool Sketch, int Start, int Index);

/// <summary>What each dancer does on one count, in words.</summary>
public sealed record CountNote(string Lead, string Follow);

public sealed class Timeline
{
    public required DanceStyle Dance { get; init; }

    public required DancerTrack Lead { get; init; }

    public required DancerTrack Follow { get; init; }

    public List<Segment> Segments { get; } = [];

    /// <summary>By landing time (a whole count).</summary>
    public Dictionary<int, CountNote> Notes { get; } = [];

    /// <summary>Figures in one pass of the routine.</summary>
    public required int PerPass { get; init; }

    /// <summary>The time the last figure ends.</summary>
    public int End { get; set; }

    public DancerTrack Dancer(Role role) => role == Role.Lead ? Lead : Follow;
}
