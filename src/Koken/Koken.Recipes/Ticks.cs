using System.Text.Json;
using System.Text.Json.Serialization;

namespace Koken.Recipes;

/// <summary>What a cook has laid out for one recipe.</summary>
/// <param name="Servings">For how many people they are cooking.</param>
/// <param name="Lines">The ids of the lines ticked off.</param>
/// <param name="Until">A day after the last change, so the ticks are not gone at midnight with the pan on the stove.</param>
public sealed record RecipeTicks(int Servings, IReadOnlyList<int> Lines, DateTimeOffset Until);

/// <summary>The ticks of every recipe, as kept in the browser's localStorage under <see cref="Key"/>. They never
/// reach the server.</summary>
public static class Ticks
{
    public const string Key = "koken.afgevinkt.v1";

    public static readonly TimeSpan Kept = TimeSpan.FromHours(24);

    /// <summary>The ticks of one recipe, or null when there are none that still count.</summary>
    public static RecipeTicks? Read(string? json, int recipe, DateTimeOffset now) => Parse(json, now).GetValueOrDefault(recipe);

    /// <summary>The stored text with the ticks of one recipe replaced; what has expired is dropped. Null ticks
    /// remove the recipe.</summary>
    public static string Write(string? json, int recipe, int servings, IReadOnlyList<int>? lines, DateTimeOffset now)
    {
        Dictionary<int, RecipeTicks> all = Parse(json, now);
        all.Remove(recipe);
        if (lines is not null)
        {
            all[recipe] = new RecipeTicks(servings, lines, now + Kept);
        }

        return JsonSerializer.Serialize(all, TicksJson.Default.DictionaryInt32RecipeTicks);
    }

    private static Dictionary<int, RecipeTicks> Parse(string? json, DateTimeOffset now)
    {
        if (string.IsNullOrEmpty(json))
        {
            return [];
        }

        try
        {
            return (JsonSerializer.Deserialize(json, TicksJson.Default.DictionaryInt32RecipeTicks) ?? [])
                .Where(t => t.Value is { Lines: not null } ticks && ticks.Until > now && ticks.Servings is >= 1 and <= Limits.Servings)
                .ToDictionary();
        }
        catch (JsonException)
        {
            return [];
        }
    }
}

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(Dictionary<int, RecipeTicks>))]
internal sealed partial class TicksJson : JsonSerializerContext;
