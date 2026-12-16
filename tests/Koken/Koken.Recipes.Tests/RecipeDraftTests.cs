using Koken.Recipes.Api;

namespace Koken.Recipes.Tests;

/// <summary>What is typed in the recipe form, and what it becomes.</summary>
[TestClass]
public sealed class RecipeDraftTests
{
    private static readonly UnitDto Gram = new(1, "g", "g", UnitKinds.Weight, 1);
    private static readonly IngredientDto Potato = new(1, "aardappel", "aardappelen", "Groente & fruit");
    private static readonly IngredientDto Cream = new(2, "crème fraîche", "crème fraîche", "Zuivel & eieren");
    private static readonly IngredientDto Nutmeg = new(3, "nootmuskaat", "nootmuskaat", Aisles.Herbs, Herb: true);
    private static readonly List<IngredientDto> Known = [Potato, Cream, Nutmeg];
    private static readonly List<ToolDto> Tools = [new(1, "garde"), new(2, "pureestamper")];

    private static RecipeDraft Draft(params DraftLine[] lines) => new() { Title = "Puree", Lines = [.. lines] };

    [TestMethod]
    [DataRow("2", 2.0)]
    [DataRow(" 1,5 ", 1.5)]
    [DataRow("1.5", 1.5)]
    [DataRow("½", 0.5)]
    [DataRow("1½", 1.5)]
    [DataRow("1/2", 0.5)]
    [DataRow("0,3333", 0.3333)]
    [DataRow("2 g", null)]
    [DataRow("een beetje", null)]
    [DataRow("", null)]
    public void AnAmountOnItsOwn(string text, double? amount) => Assert.AreEqual(amount, ItemText.ReadAmount(text));

    [TestMethod]
    [DataRow("2", "2")]
    [DataRow("1200", "1200")]
    [DataRow("½", "0,5")]
    [DataRow("1/8", "0,125")]
    [DataRow("1/3", "1/3")]
    [DataRow("4/3", "4/3")]
    [DataRow("5/6", "5/6")]
    [DataRow("333,3333", "333,3333")]
    [DataRow("0,123456789", "0,123456789")]
    public void AnAmountComesBackAsTheSameAmount(string typed, string written)
    {
        double amount = ItemText.ReadAmount(typed)!.Value;
        Assert.AreEqual(written, ItemText.WriteAmount(amount));
        Assert.AreEqual(amount, ItemText.ReadAmount(written));
    }

    [TestMethod]
    public void SavingAnUnchangedRecipeChangesNothing()
    {
        RecipeDto recipe = new(7, "puree", "Puree", "Romig.", "diner", ["bijgerecht"], 3, 25, "a.jpg",
            [new(11, Potato, Gram, 333.3333, "geschild"), new(13, Nutmeg, null, null, "vers"), new(12, Cream, null, null, "")], [new(21, "Stamp.", "b.jpg", Optional: true), new(22, "Lekker met jus.", null, Tip: true)], [Tools[1]], "Van oma.\n\nElke zondag.");
        RecipeDraft draft = RecipeDraft.From(recipe);
        Assert.AreEqual("nootmuskaat", draft.Herbs.Single().Name);
        RecipeInput input = draft.Read(Known, Tools).Input!;
        Assert.AreEqual("Puree|Romig.|diner|3|25|a.jpg", string.Join('|', input.Title, input.Intro, input.Category, input.Servings, input.Minutes, input.Photo));
        CollectionAssert.AreEqual(new RecipeLineInput[] { new(11, 1, 1, 333.3333, "geschild"), new(12, 2, null, null, ""), new(13, 3, null, null, "vers") }, input.Lines.ToArray());
        CollectionAssert.AreEqual(new RecipeStepInput[] { new(21, "Stamp.", "b.jpg", false, true), new(22, "Lekker met jus.", null, true, false) }, input.Steps.ToArray());
        CollectionAssert.AreEqual(new[] { 2 }, input.ToolIds!.ToArray());
        Assert.AreEqual("Van oma.\n\nElke zondag.", input.Story);
    }

    [TestMethod]
    public void NewHerbsAndToolsAreMadeOnce()
    {
        RecipeDraft draft = Draft(new DraftLine { Name = "Pastinaak" });
        draft.Herbs = [DraftLine.NewHerb(), DraftLine.NewHerb(), DraftLine.NewHerb()];
        (draft.Herbs[0].Name, draft.Herbs[1].Name) = ("Tijm", "nootmuskaat");
        draft.Tools = [new() { Name = "Garde" }, new() { Name = " Zeef " }, new() { Name = "zeef" }, new()];
        CollectionAssert.AreEqual(new IngredientInput[] { new("Pastinaak", "", Aisles.Other, false), new("Tijm", "", Aisles.Herbs, true) }, draft.NewIngredients(Known).ToArray());
        Assert.AreEqual(new ToolInput("Zeef"), draft.NewTools(Tools).Single());
        CollectionAssert.AreEqual(new[] { 1, 3 }, draft.Read([.. Known, new(4, "pastinaak", "pastinaak", Aisles.Other), new(5, "tijm", "tijm", Aisles.Herbs, true)], [.. Tools, new(3, "Zeef")]).Input!.ToolIds!.ToArray());

        draft.Herbs[2].Amount = "2";
        Assert.AreEqual("Bij '2' staat geen kruid.", draft.Read(null).Problem);
    }

    /// <summary>Without a network the app reads what a phone kept, also from before there were herbs, tools and stories.</summary>
    [TestMethod]
    public void AnOlderCopyOfARecipeIsStillRead()
    {
        RecipeDto recipe = System.Text.Json.JsonSerializer.Deserialize("""
            {"id":1,"slug":"soep","title":"Soep","intro":"","category":"diner","labels":[],"servings":4,
             "lines":[{"id":1,"ingredient":{"id":1,"name":"ui","plural":"uien","aisle":"Groente & fruit"},"amount":1,"note":""}],"steps":[{"id":1,"text":"Kook."}]}
            """, ApiJson.Default.RecipeDto)!;
        Assert.AreEqual(0, recipe.Tools.Count);
        Assert.AreEqual("", recipe.Story);
        Assert.AreEqual(new RecipeStepDto(1, "Kook.", null, false, false), recipe.Steps.Single());
        Assert.IsFalse(recipe.Lines.Single().Ingredient.Herb);
    }

    [TestMethod]
    public void EmptyLinesAndStepsAreSkipped()
    {
        RecipeDraft draft = RecipeDraft.New();
        draft.Title = "Puree";
        draft.Lines[1].Name = "Aardappelen";
        RecipeInput input = draft.Read(Known).Input!;
        Assert.AreEqual(1, input.Lines.Single().IngredientId);
        Assert.AreEqual(0, input.Steps.Count);
    }

    [TestMethod]
    public void AnUnknownIngredientIsMadeOnce()
    {
        RecipeDraft draft = Draft(new() { Name = "creme fraiche" }, new() { Name = "Pastinaak", Aisle = "Groente & fruit" }, new() { Name = " pastinaak " }, new());
        Assert.AreEqual(new IngredientInput("Pastinaak", "", "Groente & fruit", false), draft.NewIngredients(Known).Single());
        // What was typed is checked before anything is made.
        Assert.IsNull(draft.Read(null).Problem);
    }

    [TestMethod]
    public void AProblemSaysWhereItIs()
    {
        Assert.AreEqual("Geef het recept een naam.", new RecipeDraft().Read(Known).Problem);
        StringAssert.Contains(Draft(new DraftLine { Name = "aardappel", Amount = "veel" }).Read(null).Problem, "aardappel");
        Assert.AreEqual("Bij '500' staat geen ingrediënt.", Draft(new DraftLine { Amount = "500" }).Read(null).Problem);
        Assert.AreEqual("Bij 'geschild' staat geen ingrediënt.", Draft(new DraftLine { Note = "geschild" }).Read(null).Problem);
        foreach (string servings in new[] { "", "0", "51", "vier" })
        {
            RecipeDraft draft = Draft();
            draft.Servings = servings;
            Assert.IsNotNull(draft.Read(Known).Problem, servings);
        }

        RecipeDraft photoOnly = Draft();
        photoOnly.Steps = [new() { Text = "Kook." }, new() { Photo = "b.jpg" }];
        StringAssert.StartsWith(photoOnly.Read(Known).Problem, "Stap 2");
    }
}

/// <summary>The ticks in localStorage: a day after the last one they are gone.</summary>
[TestClass]
public sealed class TicksTests
{
    private static readonly DateTimeOffset Evening = new(2026, 12, 16, 22, 30, 0, TimeSpan.Zero);

    [TestMethod]
    public void TheyOutliveMidnightButNotADay()
    {
        string json = Ticks.Write(null, 3, 6, [31, 32], Evening);
        RecipeTicks ticks = Ticks.Read(json, 3, Evening.AddHours(23))!;
        Assert.AreEqual(6, ticks.Servings);
        CollectionAssert.AreEqual(new[] { 31, 32 }, ticks.Lines.ToArray());
        Assert.IsNull(Ticks.Read(json, 3, Evening.AddHours(24)));
        Assert.IsNull(Ticks.Read(json, 4, Evening));
    }

    [TestMethod]
    public void EachChangeStartsTheDayAgainAndTidiesUp()
    {
        string json = Ticks.Write(null, 3, 4, [31], Evening);
        json = Ticks.Write(json, 4, 4, [41], Evening.AddHours(20));
        Assert.IsNotNull(Ticks.Read(json, 3, Evening.AddHours(21)));
        json = Ticks.Write(json, 4, 4, [41, 42], Evening.AddHours(30));
        Assert.IsNull(Ticks.Read(json, 3, Evening), "Het verlopen recept staat er nog.");
        Assert.IsNotNull(Ticks.Read(json, 4, Evening.AddHours(50)));
        Assert.AreEqual("{}", Ticks.Write(json, 4, 4, null, Evening.AddHours(30)));
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("geen json")]
    [DataRow("null")]
    [DataRow("[]")]
    [DataRow("""{"3":null}""")]
    [DataRow("""{"3":{"servings":4,"until":"2030-01-01T00:00:00Z"}}""")]
    [DataRow("""{"3":{"servings":0,"lines":[1],"until":"2030-01-01T00:00:00Z"}}""")]
    public void WhatCannotBeReadIsNoTicks(string? json) => Assert.IsNull(Ticks.Read(json, 3, Evening));
}
