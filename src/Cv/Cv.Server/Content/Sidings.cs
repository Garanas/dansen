namespace Cv.Server.Content;

/// <summary>Jobs that ran at the same time, drawn as side tracks beside the main line of the cv.</summary>
/// <remarks>Row i is item i of the list, newest first. A job's track runs from its row down to the last row of a job
/// that ended after it began, and joins the main line below that row. A job that still runs comes from the top of
/// the line; one that ended starts at its own station. Each job takes the first lane that is free along its whole
/// track; lane 0 is the main line itself.</remarks>
public sealed class Sidings
{
    private readonly int[] laneOf;

    private Sidings(int[] laneOf, IReadOnlyList<Siding> all)
    {
        this.laneOf = laneOf;
        All = all;
        Lanes = laneOf.Length == 0 ? 1 : laneOf.Max() + 1;
    }

    /// <summary>The number of lanes, the main line included.</summary>
    public int Lanes { get; }

    /// <summary>The tracks beside the main line.</summary>
    public IReadOnlyList<Siding> All { get; }

    /// <summary>Those that still run, and so pass the head of the line.</summary>
    public IEnumerable<Siding> Running => All.Where(siding => siding.Running);

    public int LaneOf(int row) => laneOf[row];

    /// <summary>The side tracks that pass along a row.</summary>
    public IEnumerable<Siding> At(int row) => All.Where(siding => siding.Top <= row && row <= siding.Bottom);

    /// <param name="items">Sorted as <see cref="Resume"/> sorts them: what still runs first, then by the last month.</param>
    public static Sidings Of(IReadOnlyList<ResumeItem> items)
    {
        var spans = new (int Top, int Bottom, bool Running)[items.Count];
        for (int row = 0; row < items.Count; row++)
        {
            ResumeItem item = items[row];
            string? start = item.Earlier.Select(period => period.From).Append(item.From).OfType<string>().Min(StringComparer.Ordinal);
            int bottom = row;
            while (start is not null && bottom + 1 < items.Count && string.CompareOrdinal(items[bottom + 1].To ?? "9999", start) > 0)
            {
                bottom++;
            }

            bool running = item.From is not null && item.To is null;
            spans[row] = (running ? 0 : row, bottom, running);
        }

        int[] lanes = new int[items.Count];
        List<Siding> sidings = [];
        for (int row = 0; row < items.Count; row++)
        {
            HashSet<int> taken = [];
            for (int other = 0; other < row; other++)
            {
                if (spans[other].Top <= spans[row].Bottom && spans[row].Top <= spans[other].Bottom)
                {
                    taken.Add(lanes[other]);
                }
            }

            int lane = 0;
            while (taken.Contains(lane))
            {
                lane++;
            }

            lanes[row] = lane;
            if (lane > 0)
            {
                sidings.Add(new Siding(lane, row, spans[row].Top, spans[row].Bottom, spans[row].Running));
            }
        }

        return new Sidings(lanes, sidings);
    }
}

/// <param name="Lane">1 is the first lane beside the main line.</param>
/// <param name="Row">The row of its job.</param>
/// <param name="Top">The first row it passes: 0 when it still runs, else <paramref name="Row"/>.</param>
/// <param name="Bottom">The last row it passes; below it, it joins the main line.</param>
/// <param name="Running">The job still runs: the track comes from the top of the line instead of at its station.</param>
public sealed record Siding(int Lane, int Row, int Top, int Bottom, bool Running);
