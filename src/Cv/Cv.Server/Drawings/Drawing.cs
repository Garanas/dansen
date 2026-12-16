using System.Collections.Concurrent;
using System.Reflection;
using Microsoft.AspNetCore.Components;

namespace Cv.Server.Drawings;

/// <summary>The SVG files in this folder, written into the page itself: their colours are the variables of
/// site.css, so they follow light and dark, and nothing has to load.</summary>
public static class Drawing
{
    private static readonly ConcurrentDictionary<string, MarkupString> Read = new();

    /// <param name="name">The file without .svg.</param>
    public static MarkupString Of(string name) => Read.GetOrAdd(name, static key =>
    {
        using Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(key)
            ?? throw new ArgumentException($"There is no drawing {key}.svg.", nameof(name));
        using StreamReader reader = new(stream);
        return new MarkupString(reader.ReadToEnd());
    });
}
