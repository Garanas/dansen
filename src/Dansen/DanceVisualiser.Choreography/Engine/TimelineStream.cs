using DanceVisualiser.Choreography.Api;
using DanceVisualiser.Choreography.Model;

namespace DanceVisualiser.Choreography.Engine;

/// <summary>Hands a growing timeline to the canvas in pieces: the start once, then whatever was added since
/// the previous piece. The canvas asks for more while it plays, so a loop can run for as long as it likes.</summary>
public sealed class TimelineStream(TimelineBuilder builder)
{
    private int segments, leadLeft, leadRight, leadWeight, leadBalance, leadTaps, leadHips;
    private int followLeft, followRight, followWeight, followBalance, followTaps, followHips;
    private int notesFrom;

    public Timeline Timeline => builder.Timeline;

    public TimelineStart Start()
    {
        Timeline t = builder.Timeline;
        return new TimelineStart(
            t.Dance.Separation, t.Dance.Slot, t.Dance.Marks,
            t.Lead.Left.Start, t.Lead.Right.Start, t.Lead.StartWeight,
            t.Follow.Left.Start, t.Follow.Right.Start, t.Follow.StartWeight);
    }

    /// <summary>Grows the timeline to at least <paramref name="until"/> and returns what is new.</summary>
    public TimelineChunk Next(double until)
    {
        builder.EnsureUntil(until);
        Timeline t = builder.Timeline;
        Dictionary<int, CountNote> notes = t.Notes.Where(n => n.Key > notesFrom).ToDictionary();
        notesFrom = t.End;
        TimelineChunk chunk = new(
            t.End,
            Take(t.Segments, ref segments),
            notes,
            new DancerChunk(
                Take(t.Lead.Left.Moves, ref leadLeft), Take(t.Lead.Right.Moves, ref leadRight),
                Take(t.Lead.Weight, ref leadWeight), Take(t.Lead.Balance, ref leadBalance),
                Take(t.Lead.Taps, ref leadTaps), Take(t.Lead.Hips, ref leadHips)),
            new DancerChunk(
                Take(t.Follow.Left.Moves, ref followLeft), Take(t.Follow.Right.Moves, ref followRight),
                Take(t.Follow.Weight, ref followWeight), Take(t.Follow.Balance, ref followBalance),
                Take(t.Follow.Taps, ref followTaps), Take(t.Follow.Hips, ref followHips)));
        return chunk;
    }

    private static List<T> Take<T>(List<T> items, ref int from)
    {
        List<T> taken = items.GetRange(from, items.Count - from);
        from = items.Count;
        return taken;
    }
}
