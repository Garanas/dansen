namespace DanceVisualiser.Choreography.Model;

/// <summary>All dances, figures and routines: what content/ holds.</summary>
public sealed class Catalog
{
    private readonly Dictionary<string, DanceStyle> dances;
    private readonly Dictionary<string, Figure> figures;

    public Catalog(IEnumerable<DanceStyle> dances, IEnumerable<Figure> figures, IEnumerable<Routine> routines)
    {
        this.dances = dances.ToDictionary(d => d.Id, StringComparer.Ordinal);
        this.figures = figures.ToDictionary(f => f.Key, StringComparer.Ordinal);
        Routines = routines.ToList();
    }

    public IReadOnlyCollection<DanceStyle> Dances => dances.Values;

    public IReadOnlyCollection<Figure> Figures => figures.Values;

    public IReadOnlyList<Routine> Routines { get; }

    public DanceStyle? FindDance(string id) => dances.GetValueOrDefault(id);

    /// <summary>The dance at an address on the site, such as "salsa" for /salsa.</summary>
    public DanceStyle? FindDanceBySlug(string slug) =>
        dances.Values.FirstOrDefault(d => string.Equals(d.Slug, slug, StringComparison.OrdinalIgnoreCase));

    public Figure? FindFigure(string dance, string id) => figures.GetValueOrDefault($"{dance}/{id}");

    public Figure? FindFigure(string key) => figures.GetValueOrDefault(key);

    public DanceStyle Dance(string id) =>
        FindDance(id) ?? throw new KeyNotFoundException($"Unknown dance '{id}'.");

    public Figure Figure(string key) =>
        FindFigure(key) ?? throw new KeyNotFoundException($"Unknown figure '{key}'.");

    /// <summary>A copy with this figure added or replaced: the editor previews a figure that is not in content/ yet.</summary>
    public Catalog With(Figure figure)
    {
        Dictionary<string, Figure> copy = new(figures) { [figure.Key] = figure };
        return new Catalog(dances.Values, copy.Values, Routines);
    }

    /// <summary>The leader's counts of a figure, following a reference to another figure.</summary>
    public IReadOnlyList<CountStep> LeadSteps(Figure figure) => Resolve(figure, Role.Lead, 0);

    /// <summary>The follower's counts of a figure: written, referenced or the leader's natural opposite.</summary>
    public IReadOnlyList<CountStep> FollowSteps(Figure figure) => Resolve(figure, Role.Follow, 0);

    public IReadOnlyList<CountStep> Steps(Figure figure, Role role) => Resolve(figure, role, 0);

    private IReadOnlyList<CountStep> Resolve(Figure figure, Role role, int depth)
    {
        if (depth > 8)
        {
            throw new InvalidOperationException($"Figure '{figure.Key}' refers to itself through other figures.");
        }

        RolePart part = role == Role.Lead ? figure.Lead : figure.Follow;
        return part.Kind switch
        {
            RolePartKind.Steps => part.Steps,
            RolePartKind.SameAs => Resolve(Figure($"{figure.Dance}/{part.Reference}"), role, depth + 1),
            RolePartKind.Opposite when role == Role.Follow => Mirror.Opposite(Resolve(figure, Role.Lead, depth + 1)),
            _ => throw new InvalidOperationException($"Figure '{figure.Key}': the leader cannot be the opposite of himself."),
        };
    }
}

/// <summary>The natural opposite of a role: the other foot, mirrored in the partner's own frame, the same angles.
/// Both dancers then move the same way across the floor.</summary>
public static class Mirror
{
    public static IReadOnlyList<CountStep> Opposite(IReadOnlyList<CountStep> steps) => steps.Select(Opposite).ToList();

    public static CountStep Opposite(CountStep step) => step with
    {
        Left = Opposite(step.Right),
        Right = Opposite(step.Left),
        Hip = step.Hip is { } hip ? -hip : null,
        Balance = step.Balance is { Auto: false } balance ? balance with { Point = -balance.Point } : step.Balance,
    };

    private static FootAction? Opposite(FootAction? action) => action is null
        ? null
        : action with
        {
            To = action.To is { } to ? -to : null,
            Via = action.Via is { } via ? -via : null,
        };
}
