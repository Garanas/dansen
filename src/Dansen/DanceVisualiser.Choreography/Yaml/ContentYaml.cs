using DanceVisualiser.Choreography.Model;
using YamlDotNet.RepresentationModel;

namespace DanceVisualiser.Choreography.Yaml;

/// <summary>Reads the files under content/: dances.yaml, routines.yaml and one file per figure.
/// The format is described in content/README.md.</summary>
public static class ContentYaml
{
    public static Figure ParseFigure(string text, string source = "figure.yaml")
    {
        YamlReader r = new(source);
        YamlMappingNode root = r.LoadRoot(text);
        r.OnlyKeys(root, "id", "name", "dance", "level", "summary", "transcript", "sketch", "spread", "lead", "follow");

        List<TranscriptParagraph> transcript = [];
        if (r.Optional(root, "transcript") is { } transcriptNode)
        {
            foreach (YamlNode item in r.Sequence(transcriptNode))
            {
                YamlMappingNode paragraph = r.Mapping(item);
                r.OnlyKeys(paragraph, "heading", "text");
                transcript.Add(new TranscriptParagraph(r.RequiredString(paragraph, "heading"), r.RequiredString(paragraph, "text")));
            }
        }

        RolePart lead = ParseRole(r, r.Required(root, "lead"), allowOpposite: false);
        RolePart follow = r.Optional(root, "follow") is { } followNode ? ParseRole(r, followNode, allowOpposite: true) : RolePart.Opposite;

        return new Figure(
            Id: r.RequiredString(root, "id"),
            Name: r.RequiredString(root, "name"),
            Dance: r.RequiredString(root, "dance"),
            Level: r.OptionalString(root, "level") ?? "beginner",
            Summary: r.OptionalString(root, "summary") ?? "",
            Transcript: transcript,
            Sketch: r.Optional(root, "sketch") is { } sketch && r.Boolean(sketch),
            Spread: r.Optional(root, "spread") is { } spread ? r.Number(spread) : Figure.DefaultSpread,
            Lead: lead,
            Follow: follow);
    }

    private static RolePart ParseRole(YamlReader r, YamlNode node, bool allowOpposite)
    {
        if (node is YamlScalarNode)
        {
            string value = r.String(node);
            if (value == "opposite")
            {
                return allowOpposite ? RolePart.Opposite : throw r.Error(node, "the leader cannot be 'opposite'.");
            }

            return RolePart.SameAs(value);
        }

        List<CountStep> steps = [];
        foreach (YamlNode item in r.Sequence(node))
        {
            steps.Add(ParseCount(r, r.Mapping(item)));
        }

        return RolePart.Of(steps);
    }

    private static CountStep ParseCount(YamlReader r, YamlMappingNode map)
    {
        r.OnlyKeys(map, "count", "left", "right", "balance", "hip", "say");
        Balance? balance = null;
        if (r.Optional(map, "balance") is { } balanceNode)
        {
            balance = balanceNode is YamlScalarNode { Value: "auto" } ? Balance.AutoBalance : new Balance(false, r.Point(balanceNode));
        }

        return new CountStep(
            Count: r.Integer(r.Required(map, "count")),
            Left: r.Optional(map, "left") is { } left ? ParseFoot(r, left) : null,
            Right: r.Optional(map, "right") is { } right ? ParseFoot(r, right) : null,
            Balance: balance,
            Hip: r.Optional(map, "hip") is { } hip ? r.Point(hip) : null,
            Say: r.OptionalString(map, "say"));
    }

    private static FootAction ParseFoot(YamlReader r, YamlNode node)
    {
        if (node is YamlScalarNode)
        {
            return r.String(node) switch
            {
                "replace" => FootAction.Replace,
                "half" => FootAction.HalfFoot,
                string other => throw r.Error(node, $"unknown foot action '{other}' (replace, half, or a mapping with to, tap or pivot)."),
            };
        }

        YamlMappingNode map = r.Mapping(node);
        r.OnlyKeys(map, "to", "tap", "pivot", "angle", "via", "half");
        double? angle = r.Optional(map, "angle") is { } a ? r.Number(a) : null;
        Vec2? via = r.Optional(map, "via") is { } v ? r.Point(v) : null;
        bool? half = r.Optional(map, "half") is { } h ? r.Boolean(h) : null;

        if (r.Optional(map, "pivot") is { } pivot)
        {
            if (r.Optional(map, "to") is not null || r.Optional(map, "tap") is not null)
            {
                throw r.Error(node, "a pivot stays in place: no 'to' or 'tap' with it.");
            }

            return new FootAction(FootActionKind.Pivot, Angle: r.Number(pivot));
        }

        if (r.Optional(map, "tap") is { } tap)
        {
            if (r.Optional(map, "to") is not null)
            {
                throw r.Error(node, "write either 'to' (a step) or 'tap', not both.");
            }

            return new FootAction(FootActionKind.Tap, r.Point(tap), angle, via, half ?? true);
        }

        if (r.Optional(map, "to") is { } to)
        {
            return new FootAction(FootActionKind.Step, r.Point(to), angle, via, half ?? false);
        }

        throw r.Error(node, "a foot needs 'to' (a step), 'tap' or 'pivot'.");
    }

    public static IReadOnlyList<DanceStyle> ParseDances(string text, string source = "dances.yaml")
    {
        YamlReader r = new(source);
        YamlMappingNode root = r.LoadRoot(text);
        r.OnlyKeys(root, "dances");
        List<DanceStyle> dances = [];
        foreach (YamlNode item in r.Sequence(r.Required(root, "dances")))
        {
            YamlMappingNode map = r.Mapping(item);
            r.OnlyKeys(map, "id", "slug", "name", "bpm", "separation", "slot", "marks", "description");
            Dictionary<int, string> marks = [];
            if (r.Optional(map, "marks") is { } marksNode)
            {
                foreach ((YamlNode key, YamlNode value) in r.Mapping(marksNode).Children)
                {
                    marks[r.Integer(key)] = r.String(value);
                }
            }

            string id = r.RequiredString(map, "id");
            dances.Add(new DanceStyle(
                Id: id,
                Name: r.RequiredString(map, "name"),
                Bpm: r.Number(r.Required(map, "bpm")),
                Separation: r.Number(r.Required(map, "separation")),
                Marks: marks,
                Slot: r.Optional(map, "slot") is { } slot && r.Boolean(slot),
                Description: r.OptionalString(map, "description") ?? "",
                Slug: r.OptionalString(map, "slug") ?? id));
        }

        return dances;
    }

    public static IReadOnlyList<Routine> ParseRoutines(string text, string source = "routines.yaml")
    {
        YamlReader r = new(source);
        YamlMappingNode root = r.LoadRoot(text);
        r.OnlyKeys(root, "routines");
        List<Routine> routines = [];
        foreach (YamlNode item in r.Sequence(r.Required(root, "routines")))
        {
            YamlMappingNode map = r.Mapping(item);
            r.OnlyKeys(map, "id", "name", "dance", "description", "items");
            List<RoutineItem> items = [];
            foreach (YamlNode entry in r.Sequence(r.Required(map, "items")))
            {
                YamlMappingNode itemMap = r.Mapping(entry);
                r.OnlyKeys(itemMap, "figure", "repeat");
                items.Add(new RoutineItem(
                    r.RequiredString(itemMap, "figure"),
                    r.Optional(itemMap, "repeat") is { } repeat ? r.Integer(repeat) : 1));
            }

            routines.Add(new Routine(
                Id: r.RequiredString(map, "id"),
                Name: r.RequiredString(map, "name"),
                Dance: r.RequiredString(map, "dance"),
                Description: r.OptionalString(map, "description") ?? "",
                Items: items));
        }

        return routines;
    }
}
