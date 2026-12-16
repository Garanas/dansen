using System.Buffers.Text;
using System.Globalization;
using System.IO.Compression;
using System.Text.Json;
using Koken.Recipes.Api;

namespace Koken.Recipes;

/// <summary>A shopping list as a short text for in a link or a QR code: arrays instead of names, every ingredient and
/// unit once, deflated, base64url. It travels behind the # of the address, which a browser never sends to the
/// server. Whoever opens such a link may have got it from anyone, so <see cref="Read"/> takes nothing for granted.</summary>
public static class ListCode
{
    private const int Version = 1;
    private const int MaxCode = 30_000;
    private const int MaxJson = 400_000;
    private const int MaxMeals = 50;
    private const int MaxExtras = 200;

    /// <summary>Longer than this a phone's camera no longer reads the QR code.</summary>
    public const int MaxQr = 1900;

    public static string Write(ShoppingList list)
    {
        List<ListLine> ingredients = [];
        List<UnitDto> units = [];
        using MemoryStream body = new();
        using (Utf8JsonWriter json = new(body))
        {
            json.WriteStartArray();
            foreach (ListMeal meal in list.Meals)
            {
                json.WriteStartArray();
                json.WriteStringValue(meal.Id);
                json.WriteNumberValue(meal.RecipeId);
                json.WriteStringValue(meal.Slug);
                json.WriteStringValue(meal.Title);
                json.WriteNumberValue(meal.Servings);
                json.WriteNumberValue(meal.WrittenFor);
                json.WriteStringValue(meal.Day is DateOnly day ? Date(day) : "");
                json.WriteStartArray();
                foreach (ListLine line in meal.Lines)
                {
                    WriteLine(json, line);
                }

                json.WriteEndArray();
                json.WriteEndArray();
            }

            json.WriteEndArray();
        }

        using MemoryStream extras = new();
        using (Utf8JsonWriter json = new(extras))
        {
            json.WriteStartArray();
            foreach (ListLine extra in list.Extras)
            {
                WriteLine(json, extra);
            }

            json.WriteEndArray();
        }

        using MemoryStream whole = new();
        using (Utf8JsonWriter json = new(whole))
        {
            json.WriteStartArray();
            json.WriteNumberValue(Version);
            json.WriteStringValue(Date(list.ValidUntil));
            json.WriteStartArray();
            foreach (ListLine i in ingredients)
            {
                json.WriteStartArray();
                json.WriteNumberValue(i.IngredientId ?? 0);
                json.WriteStringValue(i.Name);
                json.WriteStringValue(i.Plural == i.Name ? "" : i.Plural);
                json.WriteNumberValue(Aisles.IndexOf(i.Aisle));
                json.WriteEndArray();
            }

            json.WriteEndArray();
            json.WriteStartArray();
            foreach (UnitDto u in units)
            {
                json.WriteStartArray();
                json.WriteStringValue(u.Name);
                json.WriteStringValue(u.Plural == u.Name ? "" : u.Plural);
                json.WriteNumberValue(u.Kind == UnitKinds.Weight ? 0 : u.Kind == UnitKinds.Volume ? 1 : 2);
                json.WriteNumberValue(u.Factor ?? 0);
                json.WriteEndArray();
            }

            json.WriteEndArray();
            json.WriteRawValue(body.ToArray());
            json.WriteRawValue(extras.ToArray());
            json.WriteStartObject();
            foreach ((string key, IReadOnlyDictionary<string, double> amounts) in list.Got)
            {
                json.WriteStartObject(key);
                foreach ((string kind, double amount) in amounts)
                {
                    json.WriteNumber(kind, amount);
                }

                json.WriteEndObject();
            }

            json.WriteEndObject();
            json.WriteEndArray();
        }

        using MemoryStream packed = new();
        using (DeflateStream deflate = new(packed, CompressionLevel.SmallestSize, leaveOpen: true))
        {
            deflate.Write(whole.ToArray());
        }

        return Base64Url.EncodeToString(packed.ToArray());

        // [ingredient, amount, unit, id]: the first two by their place in the lists, 0 for no amount or unit.
        void WriteLine(Utf8JsonWriter json, ListLine line)
        {
            int ingredient = ingredients.FindIndex(i => i.Key == line.Key);
            if (ingredient < 0)
            {
                ingredient = ingredients.Count;
                ingredients.Add(line);
            }

            int unit = line.Unit is null ? -1 : units.FindIndex(u => u.Name == line.Unit.Name);
            if (line.Unit is not null && unit < 0)
            {
                unit = units.Count;
                units.Add(line.Unit);
            }

            json.WriteStartArray();
            json.WriteNumberValue(ingredient);
            json.WriteNumberValue(line.Amount is double amount ? Math.Round(amount, 4) : 0);
            json.WriteNumberValue(unit + 1);
            if (line.Id.Length > 0)
            {
                json.WriteStringValue(line.Id);
            }

            json.WriteEndArray();
        }
    }

    /// <summary>The list in a code, or null when it is not one.</summary>
    public static ShoppingList? Read(string code)
    {
        if (code.Length is 0 or > MaxCode)
        {
            return null;
        }

        try
        {
            using JsonDocument document = JsonDocument.Parse(Unpack(code));
            JsonElement[] all = [.. document.RootElement.EnumerateArray()];
            if (all.Length != 7 || all[0].GetInt32() != Version || all[4].GetArrayLength() > MaxMeals || all[5].GetArrayLength() > MaxExtras)
            {
                return null;
            }

            ListLine[] ingredients = [.. all[2].EnumerateArray().Select(i => Ingredient(
                i[0].GetInt32(), Text(i[1], Limits.Name, needed: true), Text(i[2], Limits.Name), i[3].GetInt32()))];
            UnitDto[] units = [.. all[3].EnumerateArray().Select(u => Unit(
                Text(u[0], Limits.Name, needed: true), Text(u[1], Limits.Name), u[2].GetInt32(), u[3].GetDouble()))];
            ListMeal[] meals = [.. all[4].EnumerateArray().Select(m => new ListMeal(
                Text(m[0], 40, needed: true), m[1].GetInt32(), Text(m[2], Limits.Slug, needed: true), Text(m[3], Limits.Title, needed: true),
                People(m[4]), People(m[5]), Text(m[6], 10) is { Length: > 0 } day ? Date(day) : null,
                [.. m[7].EnumerateArray().Take(Limits.Lines).Select(l => Line(l, ""))]))];
            ListLine[] extras = [.. all[5].EnumerateArray().Select(e => Line(e, Text(e[3], 40, needed: true)))];
            Dictionary<string, IReadOnlyDictionary<string, double>> got = all[6].EnumerateObject().ToDictionary(
                g => g.Name, g => (IReadOnlyDictionary<string, double>)g.Value.EnumerateObject().ToDictionary(k => k.Name, k => Amount(k.Value) ?? 0));
            return new ShoppingList(Date(all[1].GetString()!), meals, extras, got).Tidy();

            ListLine Line(JsonElement line, string id) =>
                ingredients[line[0].GetInt32()] with { Id = id, Amount = Amount(line[1]), Unit = line[2].GetInt32() is > 0 and int unit ? units[unit - 1] : null };
        }
        catch (Exception e) when (e is JsonException or FormatException or InvalidDataException or InvalidOperationException or ArgumentException or IndexOutOfRangeException or OverflowException)
        {
            return null;
        }
    }

    private static ReadOnlyMemory<byte> Unpack(string code)
    {
        using DeflateStream deflate = new(new MemoryStream(Base64Url.DecodeFromChars(code)), CompressionMode.Decompress);
        // A few bytes can unpack into gigabytes: stop in time.
        byte[] json = new byte[MaxJson + 1];
        int length = deflate.ReadAtLeast(json, json.Length, throwOnEndOfStream: false);
        return length <= MaxJson ? json.AsMemory(0, length) : throw new InvalidDataException();
    }

    private static ListLine Ingredient(int id, string name, string plural, int aisle) =>
        new("", id > 0 ? id : null, name, plural.Length > 0 ? plural : name, aisle >= 0 && aisle < Aisles.All.Count ? Aisles.All[aisle] : Aisles.Other, null, null);

    private static UnitDto Unit(string name, string plural, int kind, double factor) => new(
        0, name, plural.Length > 0 ? plural : name, kind switch { 0 => UnitKinds.Weight, 1 => UnitKinds.Volume, _ => UnitKinds.Count },
        kind is 0 or 1 ? (factor is > 0 and <= Limits.Amount ? factor : throw new FormatException()) : null);

    private static string Text(JsonElement value, int most, bool needed = false)
    {
        string text = value.GetString() ?? "";
        return text.Length <= most && !(needed && string.IsNullOrWhiteSpace(text)) ? text : throw new FormatException();
    }

    private static int People(JsonElement value) => value.GetInt32() is >= 1 and <= Limits.Servings and int people ? people : throw new FormatException();

    private static double? Amount(JsonElement value) => value.GetDouble() switch
    {
        0 => null,
        > 0 and <= Limits.Amount * 1000 and double amount => amount,
        _ => throw new FormatException(),
    };

    private static string Date(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static DateOnly Date(string date) => DateOnly.ParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture);
}
