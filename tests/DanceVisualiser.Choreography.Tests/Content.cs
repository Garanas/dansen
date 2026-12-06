using DanceVisualiser.Choreography.Model;
using DanceVisualiser.Choreography.Yaml;

namespace DanceVisualiser.Choreography.Tests;

/// <summary>The repository's content/ folder, found by walking up from the test output.</summary>
internal static class Content
{
    private static readonly Lazy<string> directory = new(() =>
    {
        for (DirectoryInfo? dir = new(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            string candidate = Path.Combine(dir.FullName, "content");
            if (File.Exists(Path.Combine(candidate, "dances.yaml")))
            {
                return candidate;
            }
        }

        throw new DirectoryNotFoundException("content/ not found above " + AppContext.BaseDirectory);
    });

    private static readonly Lazy<Catalog> catalog = new(() => ContentLoader.Load(Directory));

    public static string Directory => directory.Value;

    public static Catalog Catalog => catalog.Value;
}
