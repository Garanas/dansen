using System.Globalization;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace DanceVisualiser.Choreography.Yaml;

/// <summary>A content file that cannot be read: the message names the file, the line and what is wrong.</summary>
public sealed class ContentException(string message) : Exception(message);

/// <summary>Reading helpers over YamlDotNet's representation model. Every error carries the file and the line,
/// and unknown keys are refused, so a typo in a figure is caught when the server starts and in the tests.</summary>
internal sealed class YamlReader(string source)
{
    public string Source { get; } = source;

    public YamlMappingNode LoadRoot(string text)
    {
        YamlStream stream = [];
        try
        {
            stream.Load(new StringReader(text));
        }
        catch (YamlException exception)
        {
            throw new ContentException($"{Source}:{exception.Start.Line}: {exception.InnerException?.Message ?? exception.Message}");
        }

        if (stream.Documents.Count == 0 || stream.Documents[0].RootNode is not YamlMappingNode root)
        {
            throw new ContentException($"{Source}: expected a mapping at the top of the file.");
        }

        return root;
    }

    public ContentException Error(YamlNode node, string message) => new($"{Source}:{node.Start.Line}: {message}");

    public void OnlyKeys(YamlMappingNode map, params string[] keys)
    {
        foreach (YamlNode key in map.Children.Keys)
        {
            string name = ((YamlScalarNode)key).Value ?? "";
            if (!keys.Contains(name))
            {
                throw Error(key, $"unknown key '{name}' (expected one of: {string.Join(", ", keys)}).");
            }
        }
    }

    public YamlNode? Optional(YamlMappingNode map, string key) =>
        map.Children.TryGetValue(new YamlScalarNode(key), out YamlNode? node) ? node : null;

    public YamlNode Required(YamlMappingNode map, string key) =>
        Optional(map, key) ?? throw Error(map, $"missing '{key}'.");

    public string String(YamlNode node)
    {
        if (node is not YamlScalarNode { Value: { } value })
        {
            throw Error(node, "expected text.");
        }

        return value.Trim();
    }

    public string RequiredString(YamlMappingNode map, string key)
    {
        string value = String(Required(map, key));
        return value.Length > 0 ? value : throw Error(map, $"'{key}' is empty.");
    }

    public string? OptionalString(YamlMappingNode map, string key) =>
        Optional(map, key) is { } node ? String(node) : null;

    public double Number(YamlNode node)
    {
        if (node is YamlScalarNode { Value: { } value }
            && double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double number)
            && double.IsFinite(number))
        {
            return number;
        }

        throw Error(node, "expected a number.");
    }

    public int Integer(YamlNode node)
    {
        if (node is YamlScalarNode { Value: { } value }
            && int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int number))
        {
            return number;
        }

        throw Error(node, "expected a whole number.");
    }

    public bool Boolean(YamlNode node) => node is YamlScalarNode { Value: "true" or "false" } scalar
        ? scalar.Value == "true"
        : throw Error(node, "expected true or false.");

    public Model.Vec2 Point(YamlNode node)
    {
        if (node is YamlSequenceNode { Children.Count: 2 } sequence)
        {
            return new Model.Vec2(Number(sequence.Children[0]), Number(sequence.Children[1]));
        }

        throw Error(node, "expected a point [x, y] in metres.");
    }

    public YamlMappingNode Mapping(YamlNode node) =>
        node as YamlMappingNode ?? throw Error(node, "expected a mapping (key: value).");

    public YamlSequenceNode Sequence(YamlNode node) =>
        node as YamlSequenceNode ?? throw Error(node, "expected a list.");
}
