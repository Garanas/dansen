using Koken.Recipes.Api;

namespace Koken.Recipes;

/// <summary>One ingredient added up over recipes. Amounts of one kind convert into each other (500 g + 1 kg =
/// 1,5 kg); what does not convert stays side by side (250 g + 2 el), since grams and millilitres would need the
/// density of every ingredient.</summary>
public sealed class Total
{
    /// <summary>The key of pieces in <see cref="Needed"/>.</summary>
    public const string Pieces = "stuks";

    private readonly Dictionary<string, Part> parts = [];
    private readonly List<string> order = [];

    private sealed class Part
    {
        /// <summary>In the unit of the first amount; what is shown while every amount had that unit.</summary>
        public double Raw;

        /// <summary>In grams or millilitres.</summary>
        public double Converted;

        public UnitDto? Unit;
        public bool SameUnit = true;
    }

    /// <summary>Adds an amount; null ("to taste") adds nothing.</summary>
    public void Add(double? amount, UnitDto? unit)
    {
        if (amount is not double value)
        {
            return;
        }

        string key = unit is null ? Pieces : unit.Factor is null ? unit.Name : unit.Kind;
        if (!parts.TryGetValue(key, out Part? part))
        {
            parts[key] = part = new Part { Unit = unit };
            order.Add(key);
        }

        part.SameUnit &= part.Unit?.Name == unit?.Name;
        part.Raw += value;
        part.Converted += value * (unit?.Factor ?? 1);
    }

    /// <summary>"1,5 kg", "250 g + 2 el"; empty when there is nothing but "to taste".</summary>
    public string Text(bool shop = false) => string.Join(" + ", order.Select(key =>
    {
        Part part = parts[key];
        return part.SameUnit ? Amounts.Text(part.Raw, part.Unit, shop) : Amounts.MetricText(part.Converted, key);
    }));

    /// <summary>The ingredient's name beside <see cref="Text"/>.</summary>
    public string Name(string name, string plural, bool shop = false) =>
        order is [Pieces] ? Amounts.Name(name, plural, parts[Pieces].Raw, null, shop) : plural;

    /// <summary>How much of each kind (grams, millilitres, pieces), to compare with what is already in the cart.</summary>
    public IReadOnlyDictionary<string, double> Needed => order.ToDictionary(key => key, key => Math.Round(parts[key].Converted, 2));
}
