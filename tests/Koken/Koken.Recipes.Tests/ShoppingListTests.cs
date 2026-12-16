using System.Buffers.Text;
using System.IO.Compression;
using System.Text;
using Koken.Recipes.Api;

namespace Koken.Recipes.Tests;

[TestClass]
public sealed class ShoppingListTests
{
    private static readonly DateOnly Today = new(2026, 12, 16);

    private static readonly UnitDto Gram = new(1, "g", "g", UnitKinds.Weight, 1), Kilo = new(2, "kg", "kg", UnitKinds.Weight, 1000),
        Litre = new(3, "l", "l", UnitKinds.Volume, 1000), Millilitre = new(4, "ml", "ml", UnitKinds.Volume, 1), Clove = new(5, "teen", "tenen", UnitKinds.Count, null);

    private static readonly IngredientDto Potato = new(1, "aardappel", "aardappelen", "Groente & fruit"), Onion = new(2, "ui", "uien", "Groente & fruit"),
        Milk = new(3, "melk", "melk", "Zuivel & eieren"), Salt = new(4, "zout", "zout", "Kruiden & sauzen");

    private static RecipeDto Recipe(int id, string title, params RecipeLineDto[] lines) =>
        new(id, title.ToLowerInvariant(), title, "", "diner", [], 4, null, null, lines, []);

    private static readonly RecipeDto Mash = Recipe(1, "Stamppot",
        new(11, Potato, Kilo, 1.2, ""), new(12, Onion, null, 1.5, ""), new(13, Milk, Millilitre, 150, ""), new(14, Salt, null, null, ""));

    private static readonly RecipeDto Tortilla = Recipe(2, "Tortilla", new(21, Potato, Gram, 300, ""), new(22, Onion, null, 0.5, ""));

    private static ListMeal Meal(RecipeDto recipe, int servings = 4, DateOnly? day = null) => ListMeal.From(recipe, servings, day, recipe.Lines);

    private static ListLine Typed(string text) => ListLine.From(ItemText.Read(text, [Potato, Onion, Milk, Salt], [Gram, Kilo, Litre, Millilitre, Clove]));

    private static ShoppingItem Item(ShoppingList list, string key) => list.Items().Single(i => i.Key == key);

    [TestMethod]
    public void EverythingAddsUpAndSaysWhereItIsFrom()
    {
        ShoppingList list = ShoppingList.New(Today).Add(Meal(Mash)).Add(Meal(Tortilla)).Add(Typed("2 l melk")).Add(Typed("batterijen"));
        CollectionAssert.AreEqual(new[] { "aardappelen", "uien", "melk", "zout", "batterijen" }, list.Items().Select(i => i.Name).ToArray());

        ShoppingItem potatoes = Item(list, "i1");
        Assert.AreEqual("1,5 kg", potatoes.Text);
        Assert.AreEqual("Stamppot 1,2 kg|Tortilla 300 g", string.Join('|', potatoes.From.Select(f => $"{f.Meal.Title} {f.Text}")));

        ShoppingItem milk = Item(list, "i3");
        Assert.AreEqual("2,15 l|2 l|True", $"{milk.Text}|{milk.ExtraText}|{milk.HasExtra}");
        Assert.AreEqual("", Item(list, "i4").Text);
        Assert.AreEqual("", Item(list, "i4").From.Single().Text);
        Assert.AreEqual(Aisles.Other, Item(list, "xbatterijen").Aisle);
    }

    [TestMethod]
    public void WhatIsInTheCartOpensAgainWhenMoreIsNeeded()
    {
        ShoppingList list = ShoppingList.New(Today).Add(Meal(Mash));
        foreach (ShoppingItem item in list.Items())
        {
            list = list.Tick(item, true);
        }

        Assert.IsTrue(list.Items().All(i => i.InCart));
        // 1½ onions were two onions in the cart: another half needs nothing more. The potatoes do.
        list = list.Add(Meal(Tortilla));
        Assert.IsTrue(Item(list, "i2").InCart);
        Assert.IsFalse(Item(list, "i1").InCart);

        list = list.RemoveMeal(list.Meals[1].Id);
        Assert.IsTrue(Item(list, "i1").InCart);
        Assert.IsFalse(Item(list.SetServings(list.Meals[0].Id, 8), "i1").InCart);
        Assert.IsFalse(Item(list.Tick(Item(list, "i1"), false), "i1").InCart);
        Assert.IsTrue(list.ClearTicks().Items().All(i => !i.InCart));
        Assert.AreEqual(0, list.RemoveMeal(list.Meals[0].Id).Got.Count);
    }

    [TestMethod]
    public void TakingOffWhatWasTypedLeavesTheRecipe()
    {
        ShoppingList list = ShoppingList.New(Today).Add(Meal(Mash)).Add(Typed("2 l melk")).Add(Typed("Batterijen")).Add(Typed("4 batterijen"));
        Assert.AreEqual("4", Item(list, "xbatterijen").Text);
        list = list.RemoveExtras("i3").RemoveExtras("xbatterijen");
        Assert.AreEqual("150 ml", Item(list, "i3").Text);
        Assert.AreEqual(0, list.Extras.Count);
    }

    [TestMethod]
    public void ItLastsAWeekOrUntilTheLastMeal()
    {
        ShoppingList list = ShoppingList.New(Today);
        Assert.IsFalse(list.IsExpired(Today.AddDays(7)));
        Assert.IsTrue(list.IsExpired(Today.AddDays(8)));
        list = list.Add(Meal(Mash, day: Today.AddDays(9)));
        Assert.AreEqual(Today.AddDays(9), list.ValidUntil);
        Assert.AreEqual(Today.AddDays(9), list.SetDay(list.Meals[0].Id, Today).ValidUntil);
    }

    [TestMethod]
    public void ItComesBackFromStorageAsItWas()
    {
        ShoppingList list = ShoppingList.New(Today).Add(Meal(Mash, 6, Today.AddDays(1))).Add(Typed("2 tenen knoflook"));
        list = list.Tick(Item(list, "i1"), true);
        ShoppingList read = ShoppingList.FromJson(list.ToJson())!;
        Assert.AreEqual(list.ToJson(), read.ToJson());
        Assert.IsTrue(Item(read, "i1").InCart);
        foreach (string? broken in new[] { null, "", "null", "geen json", "[]", "{}", """{"validUntil":"2026-12-20","meals":null,"extras":[],"got":{}}""" })
        {
            Assert.IsNull(ShoppingList.FromJson(broken), broken);
        }
    }

    [TestMethod]
    public void ACodeBringsTheWholeListAcross()
    {
        ShoppingList list = ShoppingList.New(Today).Add(Meal(Mash, 6, Today.AddDays(1))).Add(Meal(Tortilla)).Add(Typed("2 l melk")).Add(Typed("wc-papier"));
        list = list.Tick(Item(list, "i1"), true);
        string code = ListCode.Write(list);
        ShoppingList read = ListCode.Read(code)!;
        Assert.AreEqual(list.ValidUntil, read.ValidUntil);
        Assert.AreEqual(Today.AddDays(1), read.Meals[0].Day);
        Assert.AreEqual(Describe(list), Describe(read));
        // Scanned twice, or scanned back by the sender: nothing doubles.
        Assert.AreEqual(Describe(list), Describe(list.Merge(read).Merge(read)));
        Assert.IsTrue(code.Length < 600, $"{code.Length} tekens");

        static string Describe(ShoppingList l) => string.Join('|', l.Items().Select(i =>
            $"{i.Text} {i.Name} {i.Aisle} {i.InCart} {i.HasExtra} {string.Join(',', i.From.Select(f => f.Meal.Slug + f.Text))}"));
    }

    [TestMethod]
    public void MergingKeepsWhatEitherHasInTheCart()
    {
        ShoppingList mine = ShoppingList.New(Today).Add(Typed("brood")), yours = ShoppingList.New(Today.AddDays(2)).Add(Typed("kaas")).Add(Typed("brood"));
        mine = mine.Tick(Item(mine, "xbrood"), true);
        yours = yours.Tick(Item(yours, "xkaas"), true);
        ShoppingList both = mine.Merge(yours);
        Assert.IsTrue(both.Items().All(i => i.InCart));
        Assert.AreEqual(yours.ValidUntil, both.ValidUntil);
    }

    [TestMethod]
    public void ABrokenOrHostileCodeIsNoList()
    {
        string good = ListCode.Write(ShoppingList.New(Today).Add(Meal(Mash)));
        string[] codes =
        [
            "", "x", "!!!", good[..^8], new string('A', 40_000),
            Pack("[]"), Pack("{}"), Pack("""[2,"2026-12-20",[],[],[],[],{}]"""), Pack("""[1,"morgen",[],[],[],[],{}]"""),
            Pack("""[1,"2026-12-20",[],[],[],[[0,1,0,"a"]],{}]"""),
            Pack("""[1,"2026-12-20",[[1,"ui","",0]],[],[],[[0,-1,0,"a"]],{}]"""),
            Pack("""[1,"2026-12-20",[[1,"ui","",0]],[],[],[[0,1,7,"a"]],{}]"""),
            Pack("""[1,"2026-12-20",[],[],[["a",1,"a","A",0,4,"",[]]],[],{}]"""),
            Pack("""[1,"2026-12-20",[],[],[["a",1,"a","A",4,0,"",[]]],[],{}]"""),
            Pack("""[1,"2026-12-20",[[1,null,"",0]],[],[],[],{}]"""),
            Pack("[1," + new string(' ', 5_000_000) + "]"),
        ];
        foreach (string code in codes)
        {
            Assert.IsNull(ListCode.Read(code), code[..Math.Min(60, code.Length)]);
        }

        Assert.IsNotNull(ListCode.Read(Pack("""[1,"2026-12-20",[[1,"ui","",99]],[],[],[[0,1,0,"a"]],{"i1":{"stuks":1},"iets":{}}]""")));
    }

    private static string Pack(string json)
    {
        using MemoryStream packed = new();
        using (DeflateStream deflate = new(packed, CompressionLevel.SmallestSize))
        {
            deflate.Write(Encoding.UTF8.GetBytes(json));
        }

        return Base64Url.EncodeToString(packed.ToArray());
    }
}
