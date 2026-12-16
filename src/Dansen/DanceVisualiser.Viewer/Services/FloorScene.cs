using System.Text.Json;
using System.Text.Json.Serialization;
using DanceVisualiser.Choreography.Model;

namespace DanceVisualiser.Viewer.Services;

/// <summary>What the editor's floor (wwwroot/js/editfloor.js) shows besides the timeline: the count, the
/// selected dancer and foot, and which handles that foot has. Points are floor metres.</summary>
/// <param name="Role">"lead" or "follow".</param>
/// <param name="Foot">"L" or "R".</param>
/// <param name="Editable">The selected dancer's counts are written out, so the handles work.</param>
/// <param name="Held">This count holds the balance point at a point.</param>
/// <param name="Hip">The hip accent on this count, as an offset on the floor.</param>
/// <param name="Fit">Changes when another figure is loaded: the floor frames it anew.</param>
public sealed record FloorScene(
    int Count,
    string Role,
    string Foot,
    bool Editable,
    bool Held,
    double[]? Hip,
    int Fit,
    Dictionary<string, FloorFoot> Feet);

/// <param name="Turn">The foot can be turned here (a step, a tap, a pivot, or nothing yet: then a pivot).</param>
/// <param name="Via">The point a curved step passes, on the floor.</param>
public sealed record FloorFoot(bool Turn, double[]? Via);

[JsonSerializable(typeof(FloorScene))]
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
internal sealed partial class FloorJson : JsonSerializerContext;

/// <summary>Between the floor and a dancer's own start frame, for a figure that starts at the origin (the
/// editor's preview): the leader's frame is the floor, the follower stands at the separation, turned around.</summary>
public static class DancerFrame
{
    public static Vec2 ToFloor(Role role, Vec2 local, double separation) =>
        role == Role.Lead ? local : new Vec2(-local.X, separation - local.Y);

    /// <summary>The same mapping: turning around twice is no turn.</summary>
    public static Vec2 ToLocal(Role role, Vec2 floor, double separation) => ToFloor(role, floor, separation);

    public static Vec2 OffsetToFloor(Role role, Vec2 offset) => role == Role.Lead ? offset : -offset;

    public static Vec2 OffsetToLocal(Role role, Vec2 offset) => OffsetToFloor(role, offset);

    public static double HeadingToFloor(Role role, double angle) => role == Role.Lead ? angle : angle + 180;

    public static double HeadingToLocal(Role role, double heading) => role == Role.Lead ? heading : heading - 180;
}
