using Koken.Recipes.Api;

namespace Koken.Recipes.Tests;

/// <summary>Amounts as they are shown, scaled, added up and read back. The first cases are those of the design.</summary>
[TestClass]
public sealed class ArithmeticTests
{
    private static readonly List<UnitDto> Units =
    [
        new(1, "g", "g", UnitKinds.Weight, 1), new(2, "kg", "kg", UnitKinds.Weight, 1000),
        new(3, "ml", "ml", UnitKinds.Volume, 1), new(4, "l", "l", UnitKinds.Volume, 1000),
        new(5, "el", "el", UnitKinds.Volume, 15), new(6, "tl", "tl", UnitKinds.Volume, 5),
        new(7, "teen", "tenen", UnitKinds.Count, null), new(8, "blik", "blikken", UnitKinds.Count, null),
    ];

    private static readonly List<IngredientDto> Ingredients =
    [
        new(1, "melk", "melk", "Zuivel & eieren"), new(2, "ui", "uien", "Groente & fruit"), new(3, "bloem", "bloem", "Houdbaar"),
        new(4, "crème fraîche", "crème fraîche", "Zuivel & eieren"), new(5, "citroen", "citroenen", "Groente & fruit"),
    ];

    private static UnitDto? Unit(string? name) => name is null ? null : Units.Single(u => u.Name == name);

    [TestMethod]
    [DataRow(1.2, "kg", "1,2 kg")]
    [DataRow(1200, "g", "1,2 kg")]
    [DataRow(0.6, "kg", "600 g")]
    [DataRow(333.3, "g", "335 g")]
    [DataRow(998, "g", "1 kg")]
    [DataRow(12.4, "g", "12 g")]
    [DataRow(0.5, "g", "0,5 g")]
    [DataRow(1.5, "l", "1,5 l")]
    [DataRow(1.5, null, "1½")]
    [DataRow(0.25, null, "¼")]
    [DataRow(0.05, null, "¼")]
    [DataRow(3, null, "3")]
    [DataRow(12, null, "12")]
    [DataRow(1, "teen", "1 teen")]
    [DataRow(1.1, "teen", "1 teen")]
    [DataRow(2.5, "teen", "2½ tenen")]
    [DataRow(1.75, "el", "1¾ el")]
    public void AmountsReadAsACookWritesThem(double amount, string? unit, string text) =>
        Assert.AreEqual(text, Amounts.Text(amount, Unit(unit)));

    [TestMethod]
    [DataRow(0.5, null, "1")]
    [DataRow(2.25, null, "3")]
    [DataRow(1.5, "blik", "2 blikken")]
    [DataRow(1.5, "el", "1½ el")]
    [DataRow(600, "g", "600 g")]
    public void TheShopSellsWholePieces(double amount, string? unit, string text) =>
        Assert.AreEqual(text, Amounts.Text(amount, Unit(unit), shop: true));

    [TestMethod]
    public void NoAmountIsToTaste() => Assert.AreEqual("", Amounts.Text(null, null));

    [TestMethod]
    public void ScalingFollowsTheNumberOfPeople()
    {
        Assert.AreEqual("1,8 kg", Amounts.Text(Amounts.Scale(1200, 6, 4), Unit("g")));
        Assert.AreEqual("1½", Amounts.Text(Amounts.Scale(1, 6, 4), null));
        Assert.IsNull(Amounts.Scale(null, 6, 4));
    }

    [TestMethod]
    public void OnePieceIsSingular()
    {
        Assert.AreEqual("ui", Amounts.Name("ui", "uien", 1, null));
        Assert.AreEqual("ui", Amounts.Name("ui", "uien", 0.5, null));
        Assert.AreEqual("uien", Amounts.Name("ui", "uien", 1.5, null));
        Assert.AreEqual("uien", Amounts.Name("ui", "uien", 100, Unit("g")));
        Assert.AreEqual("uien", Amounts.Name("ui", "uien", null, null));
    }

    [TestMethod]
    [DataRow("1,5 kg", 1.2, "kg", 300, "g")]
    [DataRow("1 kg", 500, "g", 500, "g")]
    [DataRow("250 g + 2 el", 250, "g", 2, "el")]
    [DataRow("3 el", 1, "el", 2, "el")]
    [DataRow("20 ml", 1, "el", 1, "tl")]
    [DataRow("2 + 3 tenen", 2, null, 3, "teen")]
    [DataRow("2", 0.75, null, 0.75, null)]
    public void WhatConvertsIsAddedUp(string text, double a, string? unitA, double b, string? unitB)
    {
        Total total = new();
        total.Add(a, Unit(unitA));
        total.Add(null, null);
        total.Add(b, Unit(unitB));
        Assert.AreEqual(text, total.Text(shop: true));
    }

    [TestMethod]
    public void WhatIsNeededCanBeComparedWithTheCart()
    {
        Total total = new();
        Assert.AreEqual("", total.Text());
        Assert.AreEqual(0, total.Needed.Count);
        total.Add(1.2, Unit("kg"));
        total.Add(300, Unit("g"));
        total.Add(2, null);
        Assert.AreEqual(1500, total.Needed[UnitKinds.Weight]);
        Assert.AreEqual(2, total.Needed[Total.Pieces]);
        Assert.AreEqual("uien", total.Name("ui", "uien"));
    }

    [TestMethod]
    [DataRow("2 l melk", "melk", 2.0, "l", true)]
    [DataRow("500g bloem", "bloem", 500.0, "g", true)]
    [DataRow("1,5 kg Bloem", "bloem", 1.5, "kg", true)]
    [DataRow("3 uien", "ui", 3.0, null, true)]
    [DataRow("1½ ui", "ui", 1.5, null, true)]
    [DataRow("1 ½ ui", "ui", 1.5, null, true)]
    [DataRow("½ citroen", "citroen", 0.5, null, true)]
    [DataRow("1/2 citroen", "citroen", 0.5, null, true)]
    [DataRow("2 blikken creme fraiche", "crème fraîche", 2.0, "blik", true)]
    [DataRow("  wc-papier ", "wc-papier", null, null, false)]
    [DataRow("4 batterijen", "batterijen", 4.0, null, false)]
    [DataRow("7up", "7up", null, null, false)]
    [DataRow("0 uien", "0 uien", null, null, false)]
    [DataRow("1/0 ui", "1/0 ui", null, null, false)]
    [DataRow("12", "12", null, null, false)]
    [DataRow("2 l", "l", 2.0, null, false)]
    [DataRow("", "", null, null, false)]
    public void TypedItemsAreUnderstood(string text, string name, double? amount, string? unit, bool known)
    {
        ItemText item = ItemText.Read(text, Ingredients, Units);
        Assert.AreEqual((name, amount, unit, known), (item.Name, item.Amount, item.Unit?.Name, item.Ingredient is not null));
    }
}
