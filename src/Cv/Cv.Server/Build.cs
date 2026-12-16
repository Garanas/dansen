using System.Reflection;

namespace Cv.Server;

/// <summary>Which version this is.</summary>
public static class Build
{
    /// <summary>The commit the image was built from; null on your own computer.</summary>
    public static string? Commit { get; } = Assembly.GetExecutingAssembly().GetCustomAttributes<AssemblyMetadataAttribute>()
        .FirstOrDefault(attribute => attribute.Key == "Commit")?.Value is { Length: >= 7 } commit ? commit : null;
}
