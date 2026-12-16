using DanceVisualiser.Choreography.Model;

namespace DanceVisualiser.Choreography.Engine;

/// <summary>Builds a timeline from a list of figures, played in a loop, pass after pass.</summary>
/// <remarks>
/// Timing: a foot moves during the last 80% of the gap to the previous count and lands on its count;
/// the weight shifts during the last 35%. Each figure is placed in the frame the previous one ended in,
/// taken from the written positions (the midpoint of the leader's feet and their mean angle), so human
/// variation never accumulates: two cross body leads bring the couple back to where they started.
/// </remarks>
public sealed class TimelineBuilder
{
    /// <summary>Closest two feet of one dancer may come: a varied step is pushed out to this distance.</summary>
    public const double MinFootDistance = 0.12;

    private readonly Catalog catalog;
    private readonly IReadOnlyList<RoutineItem> items;
    private readonly int seed;
    private readonly double variation;
    private readonly Dictionary<Role, DancerState> state = [];
    private Frame frame = new(0, 0, 0);
    private int figureCount;

    /// <param name="items">Figures by key ("salsa-la/basisstap"), all of one dance.</param>
    /// <param name="variation">0 is the figure exactly as written; 1 is the full human variation.</param>
    public TimelineBuilder(Catalog catalog, IReadOnlyList<RoutineItem> items, int seed = 7, double variation = 0.35)
    {
        if (items.Count == 0 || items.All(i => i.Repeat < 1))
        {
            throw new ArgumentException("A timeline needs at least one figure.", nameof(items));
        }

        this.catalog = catalog;
        this.items = items.Where(i => i.Repeat > 0).ToList();
        this.seed = seed;
        this.variation = Math.Clamp(variation, 0, 1);

        Figure first = catalog.Figure(this.items[0].Figure);
        DanceStyle dance = catalog.Dance(first.Dance);
        foreach (RoutineItem item in this.items)
        {
            if (catalog.Figure(item.Figure).Dance != dance.Id)
            {
                throw new ArgumentException($"'{item.Figure}' is not a {dance.Name} figure; a timeline holds one dance.", nameof(items));
            }
        }

        Timeline = new Timeline
        {
            Dance = dance,
            Lead = StartDancer(Role.Lead, frame, catalog.LeadSteps(first)),
            Follow = StartDancer(Role.Follow, frame.Compose(0, dance.Separation, 180), catalog.FollowSteps(first)),
            PerPass = this.items.Sum(i => i.Repeat),
        };
    }

    public Timeline Timeline { get; }

    /// <summary>Builds a timeline of whole passes until it reaches at least <paramref name="until"/>.</summary>
    public static Timeline Build(Catalog catalog, IReadOnlyList<RoutineItem> items, double until, int seed = 7, double variation = 0.35)
    {
        TimelineBuilder builder = new(catalog, items, seed, variation);
        builder.EnsureUntil(until);
        return builder.Timeline;
    }

    /// <summary>Adds passes until the timeline reaches <paramref name="t"/>.</summary>
    public void EnsureUntil(double t)
    {
        while (Timeline.End < t)
        {
            AddPass();
        }
    }

    /// <summary>Adds the routine once more.</summary>
    public void AddPass()
    {
        foreach (RoutineItem item in items)
        {
            for (int i = 0; i < item.Repeat; i++)
            {
                AddFigure(catalog.Figure(item.Figure));
            }
        }
    }

    private DancerTrack StartDancer(Role role, Frame start, IReadOnlyList<CountStep> steps)
    {
        Vec2 left = start.ToFloor(new Vec2(-0.09, 0)), right = start.ToFloor(new Vec2(0.09, 0));
        // The weight starts on the foot that does not take the first step.
        Foot? firstStep = steps
            .SelectMany(s => new[] { (Foot.Left, s.Left), (Foot.Right, s.Right) })
            .Where(a => a.Item2?.Kind == FootActionKind.Step)
            .Select(a => (Foot?)a.Item1)
            .FirstOrDefault();
        double weight = firstStep == Foot.Left ? 0 : 1;
        state[role] = new DancerState(left, right, start.H, weight);
        return new DancerTrack
        {
            Left = new FootTrack { Start = new FootStart(left.X, left.Y, start.H) },
            Right = new FootTrack { Start = new FootStart(right.X, right.Y, start.H) },
            StartWeight = weight,
        };
    }

    private void AddFigure(Figure figure)
    {
        DanceStyle dance = Timeline.Dance;
        Frame figureFrame = frame;
        int start = Timeline.End, index = figureCount++;
        Func<double> random = SeededRandom.Create(seed, index);
        double v = variation;
        double Gauss() => (random() + random() + random() - 1.5) / 1.5;
        (double X, double Y, double H) exit = (0, 0, 0);

        foreach (Role role in new[] { Role.Lead, Role.Follow })
        {
            Frame f = role == Role.Lead ? figureFrame : figureFrame.Compose(0, dance.Separation, 180);
            IReadOnlyList<CountStep> steps = catalog.Steps(figure, role);
            DancerTrack track = Timeline.Dancer(role);
            DancerState s = state[role];
            StepText written = new();
            double stride = 1 + 0.05 * v * Gauss();
            double previous = start;

            foreach (CountStep step in steps.OrderBy(c => c.Count))
            {
                int t = start + step.Count;
                double gap = Math.Clamp(t - previous, 0.25, 1), duration = 0.8 * gap;
                List<(bool Moves, string Text)> texts = [];

                foreach ((Foot foot, FootAction action) in Actions(step))
                {
                    FootState ft = s.Foot(foot), other = s.Foot(foot == Foot.Left ? Foot.Right : Foot.Left);
                    (Vec2 p, double writtenAngle) = written.Written(foot);
                    texts.Add((action.Kind is FootActionKind.Step or FootActionKind.Tap, written.Describe(foot, action)));

                    bool half1 = action.Kind switch
                    {
                        FootActionKind.Half => true,
                        FootActionKind.Pivot => ft.Half,
                        _ => action.Half,
                    };
                    double x1 = ft.X, y1 = ft.Y, a1 = ft.A;
                    double? vx = null, vy = null;

                    if (action.Kind is FootActionKind.Step or FootActionKind.Tap)
                    {
                        Vec2 to = action.To!.Value;
                        double dx = to.X - p.X, dy = to.Y - p.Y, len = Geometry.Length(dx, dy);
                        double tx = p.X + stride * dx, ty = p.Y + stride * dy;
                        if (v > 0)
                        {
                            double ux = len > 0.02 ? dx / len : 0, uy = len > 0.02 ? dy / len : 1;
                            double along = figure.Spread * v * Gauss(), across = figure.Spread * 0.5 * v * Gauss();
                            tx += ux * along - uy * across;
                            ty += uy * along + ux * across;
                        }

                        Vec2 world = f.ToFloor(new Vec2(tx, ty));
                        double ox = world.X - other.X, oy = world.Y - other.Y, od = Geometry.Length(ox, oy);
                        if (od < MinFootDistance && od > 1e-6)
                        {
                            world = new Vec2(other.X + ox / od * MinFootDistance, other.Y + oy / od * MinFootDistance);
                        }

                        double angle = action.Angle ?? writtenAngle;
                        x1 = world.X;
                        y1 = world.Y;
                        a1 = f.H + angle + (v > 0 ? 6 * v * Gauss() : 0);
                        if (action.Via is { } via)
                        {
                            Vec2 control = f.ToFloor(via);
                            vx = control.X;
                            vy = control.Y;
                        }

                        if (action.Kind == FootActionKind.Tap)
                        {
                            track.Taps.Add(new TapMark(t, x1, y1));
                        }
                    }
                    else if (action.Kind == FootActionKind.Pivot)
                    {
                        a1 = f.H + action.Angle!.Value;
                    }

                    track.Foot(foot).Moves.Add(new Move(t - duration, t, ft.X, ft.Y, ft.A, x1, y1, a1, action.Kind, step.Count, ft.Half, half1, vx, vy));
                    ft.X = x1;
                    ft.Y = y1;
                    ft.A = a1;
                    ft.Half = half1;

                    // A half foot (on the ball) never carries weight: a flat step or a replace takes the weight,
                    // a foot that goes onto the ball hands it to the other foot.
                    bool weightOnThis = foot == Foot.Left ? s.Weight > 0.5 : s.Weight < 0.5;
                    double? w1 = null;
                    if ((action.Kind == FootActionKind.Step && !action.Half) || action.Kind == FootActionKind.Replace)
                    {
                        w1 = foot == Foot.Left ? 1 : 0;
                    }
                    else if (half1 && weightOnThis)
                    {
                        w1 = foot == Foot.Left ? 0 : 1;
                    }

                    if (w1 is { } w && w != s.Weight)
                    {
                        track.Weight.Add(new WeightMove(t - 0.35 * gap, t, s.Weight, w));
                        s.Weight = w;
                    }
                }

                if (step.Balance is { } balance)
                {
                    Vec2? to = balance.Auto ? null : f.ToFloor(balance.Point);
                    track.Balance.Add(new BalanceMove(t - duration, t, s.Balance, to));
                    s.Balance = to;
                }

                if (step.Hip is { } hip)
                {
                    Vec2 offset = Geometry.Rotate(hip, f.H);
                    track.Hips.Add(new HipPulse(t, offset.X, offset.Y));
                }

                string note = !string.IsNullOrWhiteSpace(step.Say)
                    ? step.Say
                    : texts.Count > 0
                        // The foot that moves first: "rechts achter, links op de bal".
                        ? string.Join(", ", texts.OrderByDescending(x => x.Moves).Select(x => x.Text))
                        : step.Balance is { } b ? (b.Auto ? "terug boven je voeten" : "evenwicht verplaatsen") : "";
                CountNote current = Timeline.Notes.GetValueOrDefault(t) ?? new CountNote("", "");
                Timeline.Notes[t] = role == Role.Lead ? current with { Lead = note } : current with { Follow = note };
                previous = t;
            }

            if (role == Role.Lead)
            {
                (Vec2 l, double la) = written.Written(Foot.Left);
                (Vec2 r, double ra) = written.Written(Foot.Right);
                exit = ((l.X + r.X) / 2, (l.Y + r.Y) / 2, (la + ra) / 2);
            }
        }

        Timeline.Segments.Add(new Segment(figure.Key, figure.Name, figure.Sketch, start, index));
        Timeline.End = start + 8;
        frame = figureFrame.Compose(exit.X, exit.Y, exit.H);
    }

    internal static IEnumerable<(Foot Foot, FootAction Action)> Actions(CountStep step)
    {
        if (step.Left is { } left)
        {
            yield return (Foot.Left, left);
        }

        if (step.Right is { } right)
        {
            yield return (Foot.Right, right);
        }
    }

    private sealed class FootState(Vec2 position, double angle)
    {
        public double X { get; set; } = position.X;
        public double Y { get; set; } = position.Y;
        public double A { get; set; } = angle;
        public bool Half { get; set; }
    }

    private sealed class DancerState(Vec2 left, Vec2 right, double heading, double weight)
    {
        private readonly FootState l = new(left, heading), r = new(right, heading);

        public double Weight { get; set; } = weight;

        /// <summary>Where the balance point is held, or null when it follows the weight.</summary>
        public Vec2? Balance { get; set; }

        public FootState Foot(Foot foot) => foot == Model.Foot.Left ? l : r;
    }
}
