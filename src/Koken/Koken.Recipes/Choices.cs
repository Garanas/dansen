namespace Koken.Recipes;

/// <summary>The moment of the day a recipe is for; each recipe has one.</summary>
public static class Categories
{
    public static readonly IReadOnlyList<string> All = ["ontbijt", "lunch", "diner", "snack", "overig"];
}

/// <summary>What a recipe is, besides its category. These are offered first; a recipe may carry any other.</summary>
public static class StartLabels
{
    public static readonly IReadOnlyList<string> All = ["hoofdgerecht", "bijgerecht", "voorgerecht", "nagerecht", "vegetarisch"];
}

/// <summary>The shelves of the shop, in the order you walk past them: the shopping list is grouped by these.</summary>
public static class Aisles
{
    public const string Other = "Huishouden & overig";

    /// <summary>Where a new herb is, unless another shelf is chosen.</summary>
    public const string Herbs = "Kruiden & sauzen";

    public static readonly IReadOnlyList<string> All =
    [
        "Groente & fruit", "Vlees, vis & vega", "Zuivel & eieren", "Brood & ontbijt", "Houdbaar",
        Herbs, "Diepvries", "Drinken", Other,
    ];

    /// <summary>Its place on the walk; an unknown one is last, with <see cref="Other"/>.</summary>
    public static int IndexOf(string aisle)
    {
        for (int i = 0; i < All.Count; i++)
        {
            if (All[i] == aisle)
            {
                return i;
            }
        }

        return All.Count - 1;
    }
}

/// <summary>What a unit measures. Weight and volume convert (<c>Factor</c>: grams or millilitres); a count
/// such as a clove or a tin does not.</summary>
public static class UnitKinds
{
    public const string Weight = "gewicht";
    public const string Volume = "inhoud";
    public const string Count = "aantal";

    public static readonly IReadOnlyList<string> All = [Weight, Volume, Count];
}

/// <summary>The most a field may hold: the database columns, the server's checks and the forms.</summary>
public static class Limits
{
    public const int Title = 120;
    public const int Slug = 80;
    public const int Intro = 500;
    public const int Story = 10_000;
    public const int Servings = 50;
    public const int Minutes = 2880;
    public const int Labels = 8;
    public const int Label = 30;
    public const int Lines = 60;
    public const int Tools = 30;
    public const int Note = 120;
    public const int Steps = 40;
    public const int StepText = 2000;
    public const int Name = 60;
    public const int Photo = 64;
    public const double Amount = 100_000;
}
