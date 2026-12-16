using System.Text.Json.Serialization;
using Koken.Recipes;

namespace Koken.Viewer.Services;

/// <summary>A recipe in the form as text, to see whether anything was changed.</summary>
[JsonSerializable(typeof(RecipeDraft))]
internal sealed partial class DraftJson : JsonSerializerContext;
