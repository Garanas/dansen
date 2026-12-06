using System.Text.Json;
using System.Text.Json.Serialization;
using DanceVisualiser.Choreography.Model;

namespace DanceVisualiser.Viewer.Services;

/// <summary>A figure as the editor's form holds it: mutable, with every field a form control can bind to.
/// <see cref="ToFigure"/> and <see cref="From"/> convert to and from the engine's records.</summary>
public sealed class FigureDraft
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Dance { get; set; } = "salsa-la";
    public string Level { get; set; } = "beginner";
    public bool Sketch { get; set; } = true;
    public string Summary { get; set; } = "";
    public double Spread { get; set; } = Figure.DefaultSpread;
    public List<ParagraphDraft> Transcript { get; set; } = [];
    public PartDraft Lead { get; set; } = new() { Mode = "steps" };
    public PartDraft Follow { get; set; } = new() { Mode = "opposite" };

    public PartDraft Part(Role role) => role == Role.Lead ? Lead : Follow;

    public Figure ToFigure() => new(
        Id.Trim(), Name.Trim(), Dance, Level, Summary.Trim(),
        Transcript.Where(p => !string.IsNullOrWhiteSpace(p.Text) || !string.IsNullOrWhiteSpace(p.Heading))
            .Select(p => new TranscriptParagraph(p.Heading.Trim(), p.Text.Trim())).ToList(),
        Sketch, Spread, Lead.ToPart(), Follow.ToPart());

    public static FigureDraft From(Figure figure) => new()
    {
        Id = figure.Id,
        Name = figure.Name,
        Dance = figure.Dance,
        Level = figure.Level,
        Sketch = figure.Sketch,
        Summary = figure.Summary,
        Spread = figure.Spread,
        Transcript = figure.Transcript.Select(p => new ParagraphDraft { Heading = p.Heading, Text = p.Text }).ToList(),
        Lead = PartDraft.From(figure.Lead),
        Follow = PartDraft.From(figure.Follow),
    };

    /// <summary>A start for a new figure: the salsa basic step for the leader, mirrored for the follower.</summary>
    public static FigureDraft New(string dance) => new()
    {
        Id = "nieuw-pasje",
        Name = "Nieuw pasje",
        Dance = dance,
        Summary = "Schrijf hier in een of twee zinnen wat het pasje is.",
        Transcript = [new ParagraphDraft { Heading = "Tel 1 tot 4", Text = "Wat doen leider en volger op de eerste helft?" }],
        Lead = new PartDraft
        {
            Mode = "steps",
            Counts =
            [
                new CountDraft { Count = 1, Left = FootDraft.StepTo(-0.09, 0.22) },
                new CountDraft { Count = 2, Right = new FootDraft { Kind = "replace" } },
                new CountDraft { Count = 3, Left = FootDraft.StepTo(-0.09, 0) },
                new CountDraft { Count = 5, Right = FootDraft.StepTo(0.09, -0.22) },
                new CountDraft { Count = 6, Left = new FootDraft { Kind = "replace" } },
                new CountDraft { Count = 7, Right = FootDraft.StepTo(0.09, 0) },
            ],
        },
        Follow = new PartDraft { Mode = "opposite" },
    };
}

public sealed class ParagraphDraft
{
    public string Heading { get; set; } = "";
    public string Text { get; set; } = "";
}

/// <summary>One role: "steps" (written out), "same" (as in another figure) or "opposite" (the follower only).</summary>
public sealed class PartDraft
{
    public string Mode { get; set; } = "steps";
    public string Reference { get; set; } = "";
    public List<CountDraft> Counts { get; set; } = [];

    public RolePart ToPart() => Mode switch
    {
        "opposite" => RolePart.Opposite,
        "same" => RolePart.SameAs(Reference.Trim()),
        _ => RolePart.Of(Counts.Where(c => !c.IsEmpty).OrderBy(c => c.Count).Select(c => c.ToStep()).ToList()),
    };

    /// <summary>Written out, with a row for each of the eight counts (empty rows are left out of the figure).</summary>
    public void EnsureCounts()
    {
        for (int count = 1; count <= 8; count++)
        {
            if (Counts.All(c => c.Count != count))
            {
                Counts.Add(new CountDraft { Count = count });
            }
        }

        Counts.Sort((a, b) => a.Count.CompareTo(b.Count));
    }

    public static PartDraft From(RolePart part) => part.Kind switch
    {
        RolePartKind.Opposite => new PartDraft { Mode = "opposite" },
        RolePartKind.SameAs => new PartDraft { Mode = "same", Reference = part.Reference ?? "" },
        _ => FromSteps(part.Steps),
    };

    public static PartDraft FromSteps(IEnumerable<CountStep> steps) =>
        new() { Mode = "steps", Counts = steps.Select(CountDraft.From).ToList() };
}

public sealed class CountDraft
{
    public int Count { get; set; } = 1;
    public FootDraft Left { get; set; } = new();
    public FootDraft Right { get; set; } = new();
    /// <summary>"" (leave as it is), "auto" (follow the weight again) or "point".</summary>
    public string Balance { get; set; } = "";
    public double BalanceX { get; set; }
    public double BalanceY { get; set; }
    public bool Hip { get; set; }
    public double HipX { get; set; }
    public double HipY { get; set; }
    public string Say { get; set; } = "";

    public bool IsEmpty => Left.Kind == "" && Right.Kind == "" && Balance == "" && !Hip && string.IsNullOrWhiteSpace(Say);

    public FootDraft Foot(Foot foot) => foot == Choreography.Model.Foot.Left ? Left : Right;

    public CountStep ToStep() => new(
        Count,
        Left.ToAction(),
        Right.ToAction(),
        Balance switch
        {
            "auto" => Choreography.Model.Balance.AutoBalance,
            "point" => new Balance(false, new Vec2(BalanceX, BalanceY)),
            _ => null,
        },
        Hip ? new Vec2(HipX, HipY) : null,
        string.IsNullOrWhiteSpace(Say) ? null : Say.Trim());

    public static CountDraft From(CountStep step) => new()
    {
        Count = step.Count,
        Left = FootDraft.From(step.Left),
        Right = FootDraft.From(step.Right),
        Balance = step.Balance is null ? "" : step.Balance.Auto ? "auto" : "point",
        BalanceX = step.Balance?.Point.X ?? 0,
        BalanceY = step.Balance?.Point.Y ?? 0,
        Hip = step.Hip is not null,
        HipX = step.Hip?.X ?? 0,
        HipY = step.Hip?.Y ?? 0,
        Say = step.Say ?? "",
    };
}

/// <summary>A foot on a count. Kind "" is no action; step, tap, replace, half or pivot otherwise.</summary>
public sealed class FootDraft
{
    public string Kind { get; set; } = "";
    public double X { get; set; }
    public double Y { get; set; }
    public bool HasAngle { get; set; }
    public double Angle { get; set; }
    public bool HasVia { get; set; }
    public double ViaX { get; set; }
    public double ViaY { get; set; }
    public bool Half { get; set; }

    public bool Moves => Kind is "step" or "tap";

    public static FootDraft StepTo(double x, double y) => new() { Kind = "step", X = x, Y = y };

    public FootAction? ToAction() => Kind switch
    {
        "step" => new FootAction(FootActionKind.Step, new Vec2(X, Y), HasAngle ? Angle : null, HasVia ? new Vec2(ViaX, ViaY) : null, Half),
        "tap" => new FootAction(FootActionKind.Tap, new Vec2(X, Y), HasAngle ? Angle : null, HasVia ? new Vec2(ViaX, ViaY) : null, Half),
        "replace" => FootAction.Replace,
        "half" => FootAction.HalfFoot,
        "pivot" => new FootAction(FootActionKind.Pivot, Angle: Angle),
        _ => null,
    };

    public static FootDraft From(FootAction? action) => action is null ? new FootDraft() : new FootDraft
    {
        Kind = action.Kind switch
        {
            FootActionKind.Step => "step",
            FootActionKind.Tap => "tap",
            FootActionKind.Replace => "replace",
            FootActionKind.Half => "half",
            _ => "pivot",
        },
        X = action.To?.X ?? 0,
        Y = action.To?.Y ?? 0,
        HasAngle = action.Angle is not null && action.Kind != FootActionKind.Pivot,
        Angle = action.Angle ?? 0,
        HasVia = action.Via is not null,
        ViaX = action.Via?.X ?? 0,
        ViaY = action.Via?.Y ?? 0,
        Half = action.Half,
    };
}

[JsonSerializable(typeof(FigureDraft))]
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
internal sealed partial class DraftJson : JsonSerializerContext;

/// <summary>The editor's work in progress, kept in localStorage so a reload loses nothing.</summary>
public sealed class DraftStore(BrowserStorage storage)
{
    public const string Key = "dansen.editor.concept.v1";

    public async Task<FigureDraft?> LoadAsync()
    {
        string? json = await storage.GetAsync(Key);
        if (string.IsNullOrEmpty(json))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize(json, DraftJson.Default.FigureDraft);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public Task SaveAsync(FigureDraft draft) => storage.SetAsync(Key, JsonSerializer.Serialize(draft, DraftJson.Default.FigureDraft));

    public Task ClearAsync() => storage.RemoveAsync(Key);
}
