using System.Text.Json;
using System.Text.Json.Serialization;
using Koken.Recipes.Api;
using Sites.Api;

namespace Koken.Recipes;

/// <summary>The shopping list as it is kept in the browser's localStorage under <see cref="Key"/>; the server never
/// sees it. The lines of a recipe are copied, so the list works without the server and stays what it was when the
/// recipe changes. Every change makes a new list.</summary>
/// <param name="ValidUntil">The last day it counts.</param>
/// <param name="Extras">What was typed in, apart from any recipe.</param>
/// <param name="Got">Per thing (<see cref="ListLine.Key"/>) how much of each kind is in the cart: when more is needed
/// later, it opens again.</param>
public sealed record ShoppingList(
    DateOnly ValidUntil, IReadOnlyList<ListMeal> Meals, IReadOnlyList<ListLine> Extras,
    IReadOnlyDictionary<string, IReadOnlyDictionary<string, double>> Got)
{
    public const string Key = "koken.boodschappen.v1";

    /// <summary>How many days a list counts unless another day is chosen.</summary>
    public const int Days = 7;

    private static readonly Dictionary<string, IReadOnlyDictionary<string, double>> Nothing = [];

    public static ShoppingList New(DateOnly today) => new(today.AddDays(Days), [], [], Nothing);

    public bool IsExpired(DateOnly today) => ValidUntil < today;

    public bool IsEmpty => Meals.Count == 0 && Extras.Count == 0;

    public ShoppingList Add(ListMeal meal) => (this with { Meals = [.. Meals, meal] }).Covering(meal.Day);

    public ShoppingList Add(ListLine extra) => this with { Extras = [.. Extras, extra] };

    public ShoppingList RemoveMeal(string id) => (this with { Meals = [.. Meals.Where(m => m.Id != id)] }).Tidy();

    public ShoppingList SetServings(string id, int servings) =>
        this with { Meals = [.. Meals.Select(m => m.Id == id ? m with { Servings = Math.Clamp(servings, 1, Limits.Servings) } : m)] };

    public ShoppingList SetDay(string id, DateOnly? day) =>
        (this with { Meals = [.. Meals.Select(m => m.Id == id ? m with { Day = day } : m)] }).Covering(day);

    /// <summary>Takes off what was typed in; what a recipe needs of the same thing stays.</summary>
    public ShoppingList RemoveExtras(string key) => (this with { Extras = [.. Extras.Where(e => e.Key != key)] }).Tidy();

    /// <summary>Into the cart, or back out of it.</summary>
    public ShoppingList Tick(ShoppingItem item, bool inCart)
    {
        Dictionary<string, IReadOnlyDictionary<string, double>> got = new(Got);
        got.Remove(item.Key);
        if (inCart)
        {
            got[item.Key] = item.Bought;
        }

        return this with { Got = got };
    }

    public ShoppingList ClearTicks() => this with { Got = Nothing };

    /// <summary>This list with another one added: what is on both (by its id) is there once, as the other has it.
    /// Scanning the same code twice changes nothing.</summary>
    public ShoppingList Merge(ShoppingList other)
    {
        Dictionary<string, IReadOnlyDictionary<string, double>> got = new(Got);
        foreach ((string key, IReadOnlyDictionary<string, double> amounts) in other.Got)
        {
            Dictionary<string, double> most = new(got.GetValueOrDefault(key) ?? new Dictionary<string, double>());
            foreach ((string kind, double amount) in amounts)
            {
                most[kind] = Math.Max(most.GetValueOrDefault(kind), amount);
            }

            got[key] = most;
        }

        return new ShoppingList(
            ValidUntil > other.ValidUntil ? ValidUntil : other.ValidUntil,
            [.. Meals.Where(m => other.Meals.All(o => o.Id != m.Id)), .. other.Meals],
            [.. Extras.Where(e => other.Extras.All(o => o.Id != e.Id)), .. other.Extras], got).Tidy();
    }

    /// <summary>What to buy, added up, in the order of the shelves and then by name.</summary>
    public IReadOnlyList<ShoppingItem> Items()
    {
        Dictionary<string, Gathering> items = [];
        foreach (ListMeal meal in Meals)
        {
            foreach (ListLine line in meal.Lines)
            {
                For(line).AddFrom(meal, line.Unit, Amounts.Scale(line.Amount, meal.Servings, meal.WrittenFor));
            }
        }

        foreach (ListLine extra in Extras)
        {
            For(extra).AddExtra(extra);
        }

        return [.. items.Select(i => i.Value.ToItem(i.Key, Got.GetValueOrDefault(i.Key)))
            .OrderBy(i => Aisles.IndexOf(i.Aisle)).ThenBy(i => PlainText.Fold(i.Name), StringComparer.Ordinal)];

        Gathering For(ListLine line)
        {
            if (!items.TryGetValue(line.Key, out Gathering? item))
            {
                items[line.Key] = item = new Gathering(line);
            }

            return item;
        }
    }

    /// <summary>A meal planned after the list's last day makes it last until then.</summary>
    private ShoppingList Covering(DateOnly? day) => day > ValidUntil ? this with { ValidUntil = day.Value } : this;

    /// <summary>Forgets the ticks of what is no longer on it.</summary>
    internal ShoppingList Tidy()
    {
        HashSet<string> keys = [.. Meals.SelectMany(m => m.Lines).Concat(Extras).Select(l => l.Key)];
        return this with { Got = Got.Where(g => keys.Contains(g.Key)).ToDictionary() };
    }

    public string ToJson() => JsonSerializer.Serialize(this, ShoppingJson.Default.ShoppingList);

    /// <summary>The stored list, or null when there is none that can be read.</summary>
    public static ShoppingList? FromJson(string? json)
    {
        if (string.IsNullOrEmpty(json))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize(json, ShoppingJson.Default.ShoppingList);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Adds one thing up while the list is read.</summary>
    private sealed class Gathering(ListLine first)
    {
        private readonly Total all = new(), extras = new();
        private readonly List<(ListMeal Meal, Total Total)> from = [];
        private bool hasExtra;

        public void AddFrom(ListMeal meal, UnitDto? unit, double? amount)
        {
            all.Add(amount, unit);
            if (from.Count == 0 || from[^1].Meal != meal)
            {
                from.Add((meal, new Total()));
            }

            from[^1].Total.Add(amount, unit);
        }

        public void AddExtra(ListLine extra)
        {
            all.Add(extra.Amount, extra.Unit);
            extras.Add(extra.Amount, extra.Unit);
            hasExtra = true;
        }

        public ShoppingItem ToItem(string key, IReadOnlyDictionary<string, double>? got)
        {
            // What is sold by the piece is bought by whole pieces: two onions cover both 1½ and 2.
            Dictionary<string, double> bought = all.Needed.ToDictionary(
                n => n.Key, n => n.Key is UnitKinds.Weight or UnitKinds.Volume ? n.Value : Math.Ceiling(n.Value - 1e-6));
            bool several = from.Count + (hasExtra ? 1 : 0) > 1;
            return new ShoppingItem(
                key, all.Name(first.Name, first.Plural, shop: true), all.Text(shop: true), first.Aisle,
                [.. from.Select(f => new ItemSource(f.Meal, several ? f.Total.Text() : ""))],
                hasExtra, several && hasExtra ? extras.Text() : "", bought,
                got is not null && bought.All(b => got.GetValueOrDefault(b.Key) >= b.Value - 0.01));
        }
    }
}

/// <summary>A recipe on the list.</summary>
/// <param name="Id">Made on the device: the same meal on two phones is recognised by it.</param>
/// <param name="Slug">The address of the recipe, for the way back.</param>
/// <param name="WrittenFor">How many people the amounts of the lines are for.</param>
/// <param name="Day">When it is eaten, if that is known.</param>
/// <param name="Lines">What has to be bought for it: what was already in the house is not here.</param>
public sealed record ListMeal(
    string Id, int RecipeId, string Slug, string Title, int Servings, int WrittenFor, DateOnly? Day, IReadOnlyList<ListLine> Lines)
{
    public static ListMeal From(RecipeDto recipe, int servings, DateOnly? day, IEnumerable<RecipeLineDto> lines) =>
        new(ListLine.NewId(), recipe.Id, recipe.Slug, recipe.Title, servings, recipe.Servings, day, [.. lines.Select(ListLine.From)]);
}

/// <summary>An amount of something to buy.</summary>
/// <param name="Id">Only for what was typed in, as for <see cref="ListMeal.Id"/>; empty for a line of a recipe.</param>
/// <param name="IngredientId">Null for what is in no recipe: batteries.</param>
public sealed record ListLine(string Id, int? IngredientId, string Name, string Plural, string Aisle, double? Amount, UnitDto? Unit)
{
    /// <summary>Lines with the same key add up.</summary>
    [JsonIgnore]
    public string Key => IngredientId is int id ? $"i{id}" : $"x{PlainText.Fold(Name)}";

    public static ListLine From(RecipeLineDto line) =>
        new("", line.Ingredient.Id, line.Ingredient.Name, line.Ingredient.Plural, line.Ingredient.Aisle, line.Amount, line.Unit);

    /// <summary>What was typed: "2 l melk", "batterijen".</summary>
    public static ListLine From(ItemText text) => new(
        NewId(), text.Ingredient?.Id, text.Name, text.Ingredient?.Plural ?? text.Name, text.Ingredient?.Aisle ?? Aisles.Other, text.Amount, text.Unit);

    internal static string NewId() => Guid.NewGuid().ToString("N")[..8];
}

/// <summary>One thing to buy, added up over the recipes and what was typed in.</summary>
/// <param name="Text">"1,5 kg"; empty when no amount is known.</param>
/// <param name="From">The recipes it is for.</param>
/// <param name="HasExtra">It was (also) typed in, so it can be taken off.</param>
/// <param name="ExtraText">How much of it was typed in, when a recipe needs it too.</param>
/// <param name="Bought">What is in the cart once it is ticked off, per kind.</param>
/// <param name="InCart">Ticked off, and enough of it.</param>
public sealed record ShoppingItem(
    string Key, string Name, string Text, string Aisle, IReadOnlyList<ItemSource> From, bool HasExtra, string ExtraText,
    IReadOnlyDictionary<string, double> Bought, bool InCart);

/// <param name="Text">How much of it is for this recipe; empty when it is all for this one.</param>
public sealed record ItemSource(ListMeal Meal, string Text);

// Nulls are written: a field that is missing altogether means this is no list.
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, RespectNullableAnnotations = true, RespectRequiredConstructorParameters = true)]
[JsonSerializable(typeof(ShoppingList))]
internal sealed partial class ShoppingJson : JsonSerializerContext;
