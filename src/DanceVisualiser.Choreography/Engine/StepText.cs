using DanceVisualiser.Choreography.Model;

namespace DanceVisualiser.Choreography.Engine;

/// <summary>Writes what a foot does on a count in plain Dutch ("links voor", "rechts sluit, ¼ draai linksom"),
/// from the written positions. Tracks where each foot was written last, in the dancer's start frame.</summary>
public sealed class StepText
{
    private readonly Dictionary<Foot, Vec2> position = new() { [Foot.Left] = new(-0.09, 0), [Foot.Right] = new(0.09, 0) };
    private readonly Dictionary<Foot, double> angle = new() { [Foot.Left] = 0, [Foot.Right] = 0 };

    public static string Name(Foot foot) => foot == Foot.Left ? "links" : "rechts";

    private static Foot Other(Foot foot) => foot == Foot.Left ? Foot.Right : Foot.Left;

    /// <summary>The written position and angle of a foot so far.</summary>
    public (Vec2 Position, double Angle) Written(Foot foot) => (position[foot], angle[foot]);

    /// <summary>Describes the action and moves the written foot along.</summary>
    public string Describe(Foot foot, FootAction action)
    {
        string text = Text(foot, action);
        switch (action.Kind)
        {
            case FootActionKind.Step or FootActionKind.Tap:
                position[foot] = action.To!.Value;
                angle[foot] = action.Angle ?? angle[foot];
                break;
            case FootActionKind.Pivot:
                angle[foot] = action.Angle!.Value;
                break;
        }

        return text;
    }

    /// <summary>The text of a whole count: its own words when it has them, else every foot's action.</summary>
    public string DescribeCount(CountStep step)
    {
        List<(bool Moves, string Text)> parts = [];
        foreach ((Foot foot, FootAction action) in TimelineBuilder.Actions(step))
        {
            parts.Add((action.Kind is FootActionKind.Step or FootActionKind.Tap, Describe(foot, action)));
        }

        if (!string.IsNullOrWhiteSpace(step.Say))
        {
            return step.Say;
        }

        if (parts.Count == 0 && step.Balance is { } balance)
        {
            return balance.Auto ? "terug boven je voeten" : "evenwicht verplaatsen";
        }

        return string.Join(", ", parts.OrderByDescending(p => p.Moves).Select(p => p.Text));
    }

    private string Text(Foot foot, FootAction action)
    {
        string f = Name(foot);
        switch (action.Kind)
        {
            case FootActionKind.Replace:
                return $"gewicht terug op {f}";
            case FootActionKind.Half:
                return $"{f} op de bal (halve voet)";
            case FootActionKind.Pivot:
                return $"draai op {f}{Turn(action.Angle!.Value - angle[foot])}";
        }

        Vec2 p = position[foot], to = action.To!.Value, other = position[Other(foot)];
        double dx = to.X - p.X, dy = to.Y - p.Y;
        Vec2 b = Geometry.Rotate(new Vec2(dx, dy), -(angle[Foot.Left] + angle[Foot.Right]) / 2);
        string s;
        if (action.Kind == FootActionKind.Tap)
        {
            s = $"tik {f} naast {Name(Other(foot))}";
        }
        else if (Geometry.Length(dx, dy) < 0.06)
        {
            s = $"{f} op de plek";
        }
        else if (Geometry.Distance(to, other) < 0.24)
        {
            s = $"{f} sluit";
        }
        else
        {
            double a = Math.Abs(Math.Atan2(b.X, b.Y) / Geometry.DegreesToRadians);
            string direction = a < 30 ? "voor" : a > 150 ? "achter" : a is >= 60 and <= 120 ? "opzij" : a < 60 ? "schuin voor" : "schuin achter";
            s = $"{f} {direction}";
        }

        if (action.Angle is { } target)
        {
            s += Turn(target - angle[foot]);
        }

        if (action.Half && action.Kind == FootActionKind.Step)
        {
            s += ", op de bal";
        }

        return s;
    }

    private static string Turn(double degrees)
    {
        int quarters = (int)Math.Round(Math.Abs(degrees) / 90);
        if (quarters == 0)
        {
            return "";
        }

        string[] amounts = ["", "¼", "½", "¾", "hele"];
        return $", {amounts[Math.Min(quarters, 4)]} draai {(degrees < 0 ? "linksom" : "rechtsom")}";
    }
}
