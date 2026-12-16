using System.Globalization;
using System.Text;
using DanceVisualiser.Choreography.Engine;
using DanceVisualiser.Choreography.Model;

namespace DanceVisualiser.Choreography.Yaml;

/// <summary>Writes a figure as YAML in the house style of content/figures: fixed key order, one count per
/// block, each foot on one line with what it does as a comment. The editor exports with it, so a figure
/// made in the browser reads like one written by hand; <see cref="ContentYaml.ParseFigure"/> reads it back.</summary>
public static class FigureYamlWriter
{
    private const int Wrap = 92;
    private const int CommentColumn = 44;

    public static string Write(Figure figure)
    {
        StringBuilder b = new();
        b.Append("# ").Append(figure.Name).Append(" (").Append(figure.Dance).AppendLine("). Format: content/README.md.");
        Line(b, 0, "id", Scalar(figure.Id));
        Line(b, 0, "name", Scalar(figure.Name));
        Line(b, 0, "dance", Scalar(figure.Dance));
        Line(b, 0, "level", Scalar(figure.Level));
        if (figure.Sketch)
        {
            Line(b, 0, "sketch", "true");
        }

        if (Math.Abs(figure.Spread - Figure.DefaultSpread) > 1e-9)
        {
            Line(b, 0, "spread", Number(figure.Spread));
        }

        Text(b, 0, "summary", figure.Summary);
        if (figure.Transcript.Count > 0)
        {
            b.AppendLine("transcript:");
            foreach (TranscriptParagraph paragraph in figure.Transcript)
            {
                b.Append("  - heading: ").AppendLine(Scalar(paragraph.Heading));
                Text(b, 4, "text", paragraph.Text);
            }
        }

        b.AppendLine();
        Role(b, "lead", figure.Lead, null);
        b.AppendLine();
        Role(b, "follow", figure.Follow, "opposite");
        return b.ToString();
    }

    private static void Role(StringBuilder b, string key, RolePart part, string? oppositeText)
    {
        switch (part.Kind)
        {
            case RolePartKind.Opposite:
                b.Append(key).Append(": ").Append(oppositeText).AppendLine("    # spiegelbeeld van de leider: andere voet, zelfde kant op in de zaal");
                return;
            case RolePartKind.SameAs:
                b.Append(key).Append(": ").Append(Scalar(part.Reference ?? "")).AppendLine("    # dezelfde tellen als in dat pasje");
                return;
        }

        b.Append(key).AppendLine(":");
        StepText written = new();
        foreach (CountStep step in part.Steps.OrderBy(s => s.Count))
        {
            b.Append("  - count: ").AppendLine(step.Count.ToString(CultureInfo.InvariantCulture));
            if (step.Left is { } left)
            {
                Commented(b, "    left: " + Foot(left), written.Describe(Model.Foot.Left, left));
            }

            if (step.Right is { } right)
            {
                Commented(b, "    right: " + Foot(right), written.Describe(Model.Foot.Right, right));
            }

            if (step.Balance is { } balance)
            {
                Commented(b, "    balance: " + (balance.Auto ? "auto" : Point(balance.Point)),
                    balance.Auto ? "evenwicht volgt weer het gewicht" : "evenwichtspunt los van de voeten");
            }

            if (step.Hip is { } hip)
            {
                Commented(b, "    hip: " + Point(hip), "heupaccent");
            }

            if (!string.IsNullOrWhiteSpace(step.Say))
            {
                Line(b, 4, "say", Scalar(step.Say));
            }
        }
    }

    private static string Foot(FootAction action)
    {
        List<string> parts = [];
        switch (action.Kind)
        {
            case FootActionKind.Replace:
                return "replace";
            case FootActionKind.Half:
                return "half";
            case FootActionKind.Pivot:
                return $"{{ pivot: {Number(action.Angle ?? 0)} }}";
            case FootActionKind.Tap:
                parts.Add($"tap: {Point(action.To ?? default)}");
                break;
            default:
                parts.Add($"to: {Point(action.To ?? default)}");
                break;
        }

        if (action.Angle is { } angle)
        {
            parts.Add($"angle: {Number(angle)}");
        }

        if (action.Via is { } via)
        {
            parts.Add($"via: {Point(via)}");
        }

        // A tap is on the ball unless written otherwise; a step is flat unless written otherwise.
        if (action.Kind == FootActionKind.Tap && !action.Half)
        {
            parts.Add("half: false");
        }
        else if (action.Kind == FootActionKind.Step && action.Half)
        {
            parts.Add("half: true");
        }

        return "{ " + string.Join(", ", parts) + " }";
    }

    private static void Commented(StringBuilder b, string line, string comment)
    {
        b.Append(line);
        if (!string.IsNullOrEmpty(comment))
        {
            b.Append(' ', Math.Max(1, CommentColumn - line.Length)).Append("# ").Append(comment);
        }

        b.AppendLine();
    }

    private static void Line(StringBuilder b, int indent, string key, string value) =>
        b.Append(' ', indent).Append(key).Append(": ").AppendLine(value);

    /// <summary>Long prose as a folded block (lines joined with spaces when read), short text on one line.</summary>
    private static void Text(StringBuilder b, int indent, string key, string text)
    {
        text = text.Trim();
        bool foldable = text.Length > Wrap - indent - key.Length - 2
            && !text.Contains('\n') && !text.Contains("  ") && !text.Contains('\t');
        if (!foldable)
        {
            Line(b, indent, key, Scalar(text));
            return;
        }

        b.Append(' ', indent).Append(key).AppendLine(": >-");
        StringBuilder line = new();
        foreach (string word in text.Split(' '))
        {
            if (line.Length > 0 && indent + 2 + line.Length + 1 + word.Length > Wrap)
            {
                b.Append(' ', indent + 2).AppendLine(line.ToString());
                line.Clear();
            }

            if (line.Length > 0)
            {
                line.Append(' ');
            }

            line.Append(word);
        }

        b.Append(' ', indent + 2).AppendLine(line.ToString());
    }

    internal static string Number(double value) => Math.Round(value, 3).ToString("0.###", CultureInfo.InvariantCulture);

    private static string Point(Vec2 p) => $"[{Number(p.X)}, {Number(p.Y)}]";

    /// <summary>Plain when YAML reads it back as the same text, else double-quoted.</summary>
    internal static string Scalar(string value)
    {
        bool plain = value.Length > 0
            && value == value.Trim()
            && "-?:,[]{}#&*!|>'\"%@`".IndexOf(value[0]) < 0
            && !value.Contains(": ") && !value.Contains(" #") && !value.EndsWith(':')
            && !value.Any(char.IsControl)
            && value is not ("true" or "false" or "null" or "yes" or "no" or "on" or "off" or "~")
            && !double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out _);
        if (plain)
        {
            return value;
        }

        return "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n") + "\"";
    }
}
