using System.Text.RegularExpressions;
using DanceVisualiser.Choreography.Engine;
using DanceVisualiser.Choreography.Model;

namespace DanceVisualiser.Choreography.Yaml;

/// <summary>Checks a figure beyond what the file format enforces: the server refuses to start with a figure
/// that fails, the tests run it over content/, and the editor shows the messages while you type.</summary>
public static partial class FigureValidator
{
    public static readonly string[] Levels = ["beginner", "gemiddeld", "gevorderd"];

    private const double MaxCoordinate = 2.5;

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$")]
    private static partial Regex Slug();

    /// <summary>The problems with a figure, in Dutch; empty when it is fine.</summary>
    /// <param name="catalog">To check the dance and references to other figures; without it those are skipped.</param>
    public static IReadOnlyList<string> Validate(Figure figure, Catalog? catalog = null)
    {
        List<string> errors = [];
        if (!Slug().IsMatch(figure.Id))
        {
            errors.Add($"id '{figure.Id}': alleen kleine letters, cijfers en streepjes, zoals 'cross-body-lead'.");
        }

        if (string.IsNullOrWhiteSpace(figure.Name))
        {
            errors.Add("Geef het pasje een naam.");
        }

        if (string.IsNullOrWhiteSpace(figure.Summary))
        {
            errors.Add("Een samenvatting (summary) is verplicht: één of twee zinnen voor het overzicht.");
        }

        if (figure.Transcript.Count == 0)
        {
            errors.Add("Een uitleg (transcript) is verplicht: minstens één alinea met een kop.");
        }

        if (!Levels.Contains(figure.Level))
        {
            errors.Add($"level '{figure.Level}': kies uit {string.Join(", ", Levels)}.");
        }

        if (figure.Spread is < 0 or > 0.2)
        {
            errors.Add("spread ligt tussen 0 en 0,2 meter.");
        }

        if (catalog is not null && catalog.FindDance(figure.Dance) is null)
        {
            errors.Add($"Onbekende dans '{figure.Dance}' (zie content/dances.yaml).");
        }

        CheckRole(figure, figure.Lead, "leider", catalog, errors);
        CheckRole(figure, figure.Follow, "volger", catalog, errors);

        if (errors.Count == 0 && catalog is not null)
        {
            try
            {
                Catalog withFigure = catalog.With(figure);
                TimelineBuilder.Build(withFigure, [new RoutineItem(figure.Key, 1)], 8, variation: 0);
            }
            catch (Exception exception) when (exception is InvalidOperationException or KeyNotFoundException or ArgumentException)
            {
                errors.Add(exception.Message);
            }
        }

        return errors;
    }

    private static void CheckRole(Figure figure, RolePart part, string role, Catalog? catalog, List<string> errors)
    {
        switch (part.Kind)
        {
            case RolePartKind.SameAs:
                if (catalog is not null && catalog.FindFigure(figure.Dance, part.Reference ?? "") is null)
                {
                    errors.Add($"{role}: verwijst naar '{part.Reference}', maar dat pasje bestaat niet bij {figure.Dance}.");
                }

                if (part.Reference == figure.Id)
                {
                    errors.Add($"{role}: een pasje kan niet naar zichzelf verwijzen.");
                }

                return;
            case RolePartKind.Opposite:
                return;
        }

        if (part.Steps.Count == 0)
        {
            errors.Add($"{role}: geen tellen.");
        }

        HashSet<int> seen = [];
        foreach (CountStep step in part.Steps)
        {
            string at = $"{role}, tel {step.Count}";
            if (step.Count is < 1 or > 8)
            {
                errors.Add($"{at}: tellen lopen van 1 tot en met 8.");
            }

            if (!seen.Add(step.Count))
            {
                errors.Add($"{at}: deze tel staat er twee keer in.");
            }

            if (step.Left is null && step.Right is null && step.Balance is null && step.Hip is null)
            {
                errors.Add($"{at}: er gebeurt niets; laat de tel weg voor een pauze.");
            }

            CheckFoot(step.Left, $"{at}, links", errors);
            CheckFoot(step.Right, $"{at}, rechts", errors);
            if (step.Balance is { Auto: false, Point: var point })
            {
                CheckPoint(point, $"{at}, evenwichtspunt", errors);
            }

            if (step.Hip is { } hip && (Math.Abs(hip.X) > 0.2 || Math.Abs(hip.Y) > 0.2))
            {
                errors.Add($"{at}: een heupaccent is hooguit 0,2 meter.");
            }
        }
    }

    private static void CheckFoot(FootAction? action, string at, List<string> errors)
    {
        if (action is null)
        {
            return;
        }

        if (action.Kind is FootActionKind.Step or FootActionKind.Tap)
        {
            if (action.To is not { } to)
            {
                errors.Add($"{at}: waar gaat de voet heen? (to)");
            }
            else
            {
                CheckPoint(to, at, errors);
            }

            if (action.Via is { } via)
            {
                CheckPoint(via, $"{at}, bocht (via)", errors);
            }
        }

        if (action.Kind == FootActionKind.Pivot && action.Angle is null)
        {
            errors.Add($"{at}: een draai heeft een hoek nodig.");
        }

        if (action.Angle is { } angle && Math.Abs(angle) > 1080)
        {
            errors.Add($"{at}: hoek {angle} is meer dan drie hele draaien.");
        }
    }

    private static void CheckPoint(Vec2 point, string at, List<string> errors)
    {
        if (Math.Abs(point.X) > MaxCoordinate || Math.Abs(point.Y) > MaxCoordinate)
        {
            errors.Add($"{at}: [{point.X}, {point.Y}] ligt meer dan {MaxCoordinate} meter van de start.");
        }
    }
}
