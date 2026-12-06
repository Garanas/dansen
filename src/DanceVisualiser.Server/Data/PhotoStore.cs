using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace DanceVisualiser.Server.Data;

/// <summary>Photos of diary moments and the profile, as files in the data folder (Data:Path/photos). The
/// browser makes them small before uploading (IBrowserFile.RequestImageFileAsync); here they are only
/// checked to be a JPEG, PNG or WebP of a sensible size, and named at random so a name is never guessed
/// nor reused: a photo can be cached forever.</summary>
public sealed partial class PhotoStore(string folder)
{
    public const int MaxBytes = 4 * 1024 * 1024;

    public string Folder => folder;

    public static bool IsName(string? name) => name is not null && NamePattern().IsMatch(name);

    /// <summary>The file of a photo, or null when there is none by that name.</summary>
    public string? Find(string name)
    {
        if (!IsName(name))
        {
            return null;
        }

        string path = Path.Combine(folder, name);
        return File.Exists(path) ? path : null;
    }

    public static string ContentType(string name) => Path.GetExtension(name) switch
    {
        ".png" => "image/png",
        ".webp" => "image/webp",
        _ => "image/jpeg",
    };

    /// <summary>Stores an upload; returns its name, or the problem in Dutch.</summary>
    public async Task<(string? Name, string? Problem)> SaveAsync(Stream body, CancellationToken ct)
    {
        using MemoryStream buffer = new();
        byte[] chunk = new byte[81920];
        int read;
        while ((read = await body.ReadAsync(chunk, ct)) > 0)
        {
            if (buffer.Length + read > MaxBytes)
            {
                return (null, $"De foto is te groot: hooguit {MaxBytes / 1024 / 1024} MB.");
            }

            buffer.Write(chunk, 0, read);
        }

        byte[] bytes = buffer.ToArray();
        if (Extension(bytes) is not string extension)
        {
            return (null, "Dat is geen foto: kies een JPEG, PNG of WebP.");
        }

        Directory.CreateDirectory(folder);
        string name = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16)) + extension;
        await File.WriteAllBytesAsync(Path.Combine(folder, name), bytes, ct);
        return (name, null);
    }

    public void Delete(string name)
    {
        if (Find(name) is string path)
        {
            File.Delete(path);
        }
    }

    /// <summary>The kind of image by its first bytes; the uploaded name and content type are not trusted.</summary>
    private static string? Extension(ReadOnlySpan<byte> bytes) => bytes switch
    {
        [0xFF, 0xD8, 0xFF, ..] => ".jpg",
        [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, ..] => ".png",
        [(byte)'R', (byte)'I', (byte)'F', (byte)'F', _, _, _, _, (byte)'W', (byte)'E', (byte)'B', (byte)'P', ..] => ".webp",
        _ => null,
    };

    [GeneratedRegex("^[0-9a-f]{32}\\.(jpg|png|webp)$")]
    private static partial Regex NamePattern();
}
