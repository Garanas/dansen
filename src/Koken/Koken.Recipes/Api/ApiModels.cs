using System.Text.Json;
using System.Text.Json.Serialization;
using Sites.Api;

namespace Koken.Recipes.Api;

// What the server sends the app and the app sends back. Shared, so both sides agree on every field.

/// <param name="Plural">"aardappelen"; the same as the name for what has none ("melk").</param>
/// <param name="Aisle">Where it is in the shop: one of <see cref="Aisles.All"/>.</param>
public sealed record IngredientDto(int Id, string Name, string Plural, string Aisle);

public sealed record IngredientInput(string Name, string Plural, string Aisle);

/// <param name="Kind">One of <see cref="UnitKinds.All"/>.</param>
/// <param name="Factor">How many grams or millilitres one of it is; null for a count.</param>
public sealed record UnitDto(int Id, string Name, string Plural, string Kind, double? Factor);

public sealed record UnitInput(string Name, string Plural, string Kind, double? Factor);

/// <summary>A recipe in the list: enough to show a card and to search in the browser.</summary>
public sealed record RecipeSummaryDto(
    int Id, string Slug, string Title, string Intro, string Category, IReadOnlyList<string> Labels,
    int Servings, int? Minutes, string? Photo, IReadOnlyList<IngredientNameDto> Ingredients);

/// <summary>An ingredient as the search needs it.</summary>
public sealed record IngredientNameDto(int Id, string Name, string Plural);

/// <summary>A whole recipe: GET /api/recipes/{slug}.</summary>
/// <param name="Slug">Its address; stays what it was when the title changes.</param>
/// <param name="Servings">How many people the amounts are for.</param>
public sealed record RecipeDto(
    int Id, string Slug, string Title, string Intro, string Category, IReadOnlyList<string> Labels,
    int Servings, int? Minutes, string? Photo, IReadOnlyList<RecipeLineDto> Lines, IReadOnlyList<RecipeStepDto> Steps);

/// <param name="Id">What a tick on a phone points at; an edited recipe keeps it.</param>
/// <param name="Unit">Null: pieces.</param>
/// <param name="Amount">Null: to taste.</param>
public sealed record RecipeLineDto(int Id, IngredientDto Ingredient, UnitDto? Unit, double? Amount, string Note);

public sealed record RecipeStepDto(int Id, string Text, string? Photo);

/// <summary>A recipe as the form sends it, lines and steps in their order.</summary>
public sealed record RecipeInput(
    string Title, string Intro, string Category, IReadOnlyList<string> Labels, int Servings, int? Minutes, string? Photo,
    IReadOnlyList<RecipeLineInput> Lines, IReadOnlyList<RecipeStepInput> Steps);

/// <param name="Id">The line this one was, or null for a new one.</param>
public sealed record RecipeLineInput(int? Id, int IngredientId, int? UnitId, double? Amount, string Note);

/// <param name="Id">The step this one was, or null for a new one.</param>
public sealed record RecipeStepInput(int? Id, string Text, string? Photo);

/// <summary>Source-generated JSON (safe to trim in WebAssembly), camelCase.</summary>
[JsonSourceGenerationOptions(
    JsonSerializerDefaults.Web,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    // A null where the type allows none ("title": null) is a 400 at the door, not a NullReferenceException later.
    RespectNullableAnnotations = true)]
[JsonSerializable(typeof(List<RecipeSummaryDto>))]
[JsonSerializable(typeof(RecipeDto))]
[JsonSerializable(typeof(RecipeInput))]
[JsonSerializable(typeof(List<IngredientDto>))]
[JsonSerializable(typeof(IngredientInput))]
[JsonSerializable(typeof(List<UnitDto>))]
[JsonSerializable(typeof(UnitInput))]
[JsonSerializable(typeof(PhotoDto))]
[JsonSerializable(typeof(LoginInput))]
[JsonSerializable(typeof(SessionDto))]
[JsonSerializable(typeof(ProblemDto))]
public sealed partial class ApiJson : JsonSerializerContext;
