using System.Text;
using System.Text.Json;
using DanceVisualiser.Choreography.Api;

namespace DanceVisualiser.Viewer.Services;

/// <summary>A point on a map (wwwroot/js/map.js): a place, with links to what happened there.</summary>
public sealed record MapPoint(double Lat, double Lng, string Name, string Sub, IReadOnlyList<(string Text, string Href)> Links)
{
    public static MapPoint From(LocationDto location, IReadOnlyList<(string Text, string Href)>? links = null) =>
        new(location.Latitude, location.Longitude, location.Name, location.City, links ?? []);

    /// <summary>The points as the JSON map.js reads, written by hand: no reflection, so it survives trimming.</summary>
    public static string Json(IEnumerable<MapPoint> points)
    {
        using MemoryStream buffer = new();
        using (Utf8JsonWriter json = new(buffer))
        {
            json.WriteStartArray();
            foreach (MapPoint p in points)
            {
                json.WriteStartObject();
                json.WriteNumber("lat", p.Lat);
                json.WriteNumber("lng", p.Lng);
                json.WriteString("name", p.Name);
                json.WriteString("sub", p.Sub);
                json.WriteStartArray("links");
                foreach ((string text, string href) in p.Links)
                {
                    json.WriteStartObject();
                    json.WriteString("text", text);
                    json.WriteString("href", href);
                    json.WriteEndObject();
                }

                json.WriteEndArray();
                json.WriteEndObject();
            }

            json.WriteEndArray();
        }

        return Encoding.UTF8.GetString(buffer.ToArray());
    }
}

/// <summary>An address found by map.js's search (Nominatim).</summary>
public sealed record FoundPlace(string Name, string City, string Label, double Lat, double Lng)
{
    public static IReadOnlyList<FoundPlace> Parse(string json)
    {
        using JsonDocument doc = JsonDocument.Parse(json);
        return doc.RootElement.EnumerateArray().Select(e => new FoundPlace(
            e.GetProperty("name").GetString() ?? "",
            e.GetProperty("city").GetString() ?? "",
            e.GetProperty("label").GetString() ?? "",
            e.GetProperty("lat").GetDouble(),
            e.GetProperty("lng").GetDouble())).ToList();
    }
}
