using Koken.Recipes.Api;

namespace Koken.Recipes.Tests;

[TestClass]
public sealed class RecipeSearchTests
{
    private static readonly List<RecipeSummaryDto> Recipes =
    [
        Recipe(1, "Boerenkoolstamppot", "diner", ["hoofdgerecht"], ("aardappel", "aardappelen"), ("boerenkool", "boerenkool")),
        Recipe(2, "Spaanse tortilla", "lunch", ["hoofdgerecht", "vegetarisch"], ("aardappel", "aardappelen"), ("ei", "eieren"), ("ui", "uien")),
        Recipe(3, "Tomatensoep", "lunch", ["voorgerecht", "vegetarisch"], ("tomaat", "tomaten"), ("crème fraîche", "crème fraîche")),
        Recipe(4, "Eiersalade", "lunch", ["bijgerecht"], ("mosterd", "mosterd")),
    ];

    private static RecipeSummaryDto Recipe(int id, string title, string category, string[] labels, params (string Name, string Plural)[] ingredients) =>
        new(id, title.ToLowerInvariant(), title, "", category, labels, 4, null, null, [.. ingredients.Select((x, i) => new IngredientNameDto(i, x.Name, x.Plural))]);

    private static int[] Ids(string query, string? category = null, params string[] labels) =>
        [.. RecipeSearch.Find(Recipes, query, category, labels).Select(h => h.Recipe.Id)];

    [TestMethod]
    [DataRow("", new[] { 1, 2, 3, 4 })]
    [DataRow("Wat kan ik maken met aardappelen?", new[] { 1, 2 })]
    [DataRow("aardappels", new[] { 1, 2 })]
    [DataRow("aardappel ei", new[] { 2 })]
    [DataRow("creme", new[] { 3 })]
    [DataRow("fraîche", new[] { 3 })]
    [DataRow("stamppot", new[] { 1 })]
    [DataRow("ei", new[] { 2, 4 })]
    [DataRow("vegetarisch", new[] { 2, 3 })]
    [DataRow("lunch met ui", new[] { 2 })]
    [DataRow("pastinaak", new int[0])]
    public void EveryWordHasToFit(string query, int[] ids) => CollectionAssert.AreEqual(ids, Ids(query));

    [TestMethod]
    public void CategoryAndLabelsNarrowItDown()
    {
        CollectionAssert.AreEqual(new[] { 2, 3, 4 }, Ids("", "lunch"));
        CollectionAssert.AreEqual(new[] { 2 }, Ids("", "lunch", "vegetarisch", "hoofdgerecht"));
        CollectionAssert.AreEqual(new[] { 1 }, Ids("aardappel", "diner"));
    }

    [TestMethod]
    public void AHitSaysWhichIngredientsItWasFoundBy()
    {
        CollectionAssert.AreEqual(new[] { "aardappelen", "eieren" }, RecipeSearch.Find(Recipes, "aardappel ei")[0].Through.ToArray());
        Assert.AreEqual(0, RecipeSearch.Find(Recipes, "tortilla")[0].Through.Count);
    }
}
