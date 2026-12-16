namespace Huisstijl.Services;

/// <summary>The code of an example as it is in Examples/, embedded by the build.</summary>
public static class ExampleSource
{
    public static string Of(Type example)
    {
        using Stream stream = typeof(ExampleSource).Assembly.GetManifestResourceStream($"{example.Name}.razor")
            ?? throw new ArgumentException($"{example.Name} is not in Examples/.");
        using StreamReader reader = new(stream);
        return reader.ReadToEnd().Replace("\r\n", "\n", StringComparison.Ordinal).Trim();
    }
}
