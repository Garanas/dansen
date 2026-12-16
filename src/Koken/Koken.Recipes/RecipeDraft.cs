using System.Globalization;
using Koken.Recipes.Api;
using Sites.Api;

namespace Koken.Recipes;

/// <summary>A recipe while it is being written: what stands in the form, as typed.</summary>
public sealed class RecipeDraft
{
    public int? Id { get; set; }
    public string Title { get; set; } = "";
    public string Intro { get; set; } = "";
    public string Story { get; set; } = "";
    public string Category { get; set; } = "diner";
    public List<string> Labels { get; set; } = [];
    public string Servings { get; set; } = "4";
    public string Minutes { get; set; } = "";
    public string? Photo { get; set; }
    public List<DraftLine> Lines { get; set; } = [];

    /// <summary>The herbs: lines as well, in a list of their own.</summary>
    public List<DraftLine> Herbs { get; set; } = [];

    public List<DraftTool> Tools { get; set; } = [];
    public List<DraftStep> Steps { get; set; } = [];

    public static RecipeDraft New() => new() { Lines = [new(), new(), new()], Herbs = [DraftLine.NewHerb()], Tools = [new()], Steps = [new()] };

    public static RecipeDraft From(RecipeDto recipe) => new()
    {
        Id = recipe.Id,
        Title = recipe.Title,
        Intro = recipe.Intro,
        Story = recipe.Story,
        Category = recipe.Category,
        Labels = [.. recipe.Labels],
        Servings = recipe.Servings.ToString(CultureInfo.InvariantCulture),
        Minutes = recipe.Minutes?.ToString(CultureInfo.InvariantCulture) ?? "",
        Photo = recipe.Photo,
        Lines = [.. recipe.Lines.Where(l => !l.Ingredient.Herb).Select(DraftLine.From)],
        Herbs = [.. recipe.Lines.Where(l => l.Ingredient.Herb).Select(DraftLine.From)],
        Tools = [.. recipe.Tools.Select(t => new DraftTool { Name = t.Name })],
        Steps = [.. recipe.Steps.Select(s => new DraftStep { Id = s.Id, Text = s.Text, Photo = s.Photo, Tip = s.Tip, Optional = s.Optional })],
    };

    /// <summary>The ingredients and herbs that do not exist yet, each once: they are made before the recipe is saved.</summary>
    public IReadOnlyList<IngredientInput> NewIngredients(IReadOnlyCollection<IngredientDto> known) =>
        [.. Lines.Concat(Herbs).Where(l => l.IsNew(known)).DistinctBy(l => PlainText.Fold(l.Name))
            .Select(l => new IngredientInput(l.Name.Trim(), "", l.Aisle, Herbs.Contains(l)))];

    /// <summary>The tools that do not exist yet, each once; made before the recipe is saved, as the ingredients.</summary>
    public IReadOnlyList<ToolInput> NewTools(IReadOnlyCollection<ToolDto> known) =>
        [.. Tools.Where(t => !t.IsEmpty && t.Find(known) is null).DistinctBy(t => PlainText.Fold(t.Name)).Select(t => new ToolInput(t.Name.Trim()))];

    /// <summary>What to send, or the first problem in Dutch. Lines, tools and steps left empty are skipped.</summary>
    /// <param name="known">Every ingredient, or null to check only what was typed, before the new ones are made.</param>
    /// <param name="tools">Every tool; not needed for that check.</param>
    public (RecipeInput? Input, string? Problem) Read(IReadOnlyCollection<IngredientDto>? known, IReadOnlyCollection<ToolDto>? tools = null)
    {
        if (string.IsNullOrWhiteSpace(Title))
        {
            return (null, "Geef het recept een naam.");
        }

        if (!int.TryParse(Servings.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int servings) || servings is < 1 or > Limits.Servings)
        {
            return (null, $"Vul bij personen een getal van 1 tot {Limits.Servings} in.");
        }

        int? minutes = null;
        if (Minutes.Trim().Length > 0)
        {
            if (!int.TryParse(Minutes.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int typed) || typed is < 1 or > Limits.Minutes)
            {
                return (null, "Vul de tijd in hele minuten in, of laat hem leeg.");
            }

            minutes = typed;
        }

        List<RecipeLineInput> lines = [];
        foreach (DraftLine line in Lines.Concat(Herbs).Where(l => !l.IsEmpty))
        {
            string name = line.Name.Trim();
            if (name.Length == 0)
            {
                return (null, $"Bij '{$"{line.Amount} {line.Note}".Trim()}' staat geen {(Herbs.Contains(line) ? "kruid" : "ingrediënt")}.");
            }

            double? amount = null;
            if (line.Amount.Trim().Length > 0 && (amount = ItemText.ReadAmount(line.Amount)) is null)
            {
                return (null, $"De hoeveelheid bij {name} begrijp ik niet. Schrijf bijvoorbeeld 2, 1,5 of ½.");
            }

            lines.Add(new RecipeLineInput(line.Id, known is null ? 0 : line.Find(known)!.Id, line.UnitId, amount, line.Note.Trim()));
        }

        List<RecipeStepInput> steps = [];
        foreach (DraftStep step in Steps.Where(s => !s.IsEmpty))
        {
            if (string.IsNullOrWhiteSpace(step.Text))
            {
                return (null, $"Stap {Steps.IndexOf(step) + 1} heeft wel een foto, maar geen tekst.");
            }

            steps.Add(new RecipeStepInput(step.Id, step.Text.Trim(), step.Photo, step.Tip, step.Optional));
        }

        List<int> toolIds = [.. Tools.Where(t => !t.IsEmpty).Select(t => tools is null ? 0 : t.Find(tools)!.Id).Distinct()];
        return (new RecipeInput(Title.Trim(), Intro.Trim(), Category, Labels, servings, minutes, Photo, lines, steps, toolIds, Story.Trim()), null);
    }
}

public sealed class DraftLine
{
    public int? Id { get; set; }
    public string Amount { get; set; } = "";
    public int? UnitId { get; set; }
    public string Name { get; set; } = "";
    public string Note { get; set; } = "";

    /// <summary>Where a new ingredient is in the shop.</summary>
    public string Aisle { get; set; } = Aisles.Other;

    public static DraftLine NewHerb() => new() { Aisle = Aisles.Herbs };

    public static DraftLine From(RecipeLineDto line) => new()
    {
        Id = line.Id,
        Amount = line.Amount is double amount ? ItemText.WriteAmount(amount) : "",
        UnitId = line.Unit?.Id,
        Name = Amounts.Name(line.Ingredient.Name, line.Ingredient.Plural, line.Amount, line.Unit),
        Note = line.Note,
        Aisle = line.Ingredient.Aisle,
    };

    public bool IsEmpty => string.IsNullOrWhiteSpace(Amount + Name + Note);

    public IngredientDto? Find(IReadOnlyCollection<IngredientDto> known)
    {
        string name = PlainText.Fold(Name);
        return known.FirstOrDefault(i => PlainText.Fold(i.Name) == name || PlainText.Fold(i.Plural) == name);
    }

    public bool IsNew(IReadOnlyCollection<IngredientDto> known) => !string.IsNullOrWhiteSpace(Name) && Find(known) is null;
}

public sealed class DraftTool
{
    public string Name { get; set; } = "";

    public bool IsEmpty => string.IsNullOrWhiteSpace(Name);

    public ToolDto? Find(IReadOnlyCollection<ToolDto> known) => known.FirstOrDefault(t => PlainText.Fold(t.Name) == PlainText.Fold(Name));
}

public sealed class DraftStep
{
    public int? Id { get; set; }
    public string Text { get; set; } = "";
    public string? Photo { get; set; }
    public bool Tip { get; set; }
    public bool Optional { get; set; }

    public bool IsEmpty => string.IsNullOrWhiteSpace(Text) && Photo is null;
}
