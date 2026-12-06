using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace DanceVisualiser.Server.Data;

/// <summary>Photos of diary moments and the profile, as files in the data folder (Data:Path/photos). The
/// browser makes them small before uploading (IBrowserFile.RequestImageFileAsync); here they are only
/// checked to be a JPEG, PNG or WebP of a sensible size, and named at random so a name is never guessed
/// nor reused: a photo can be cached forever. Beside a photo may lie its small version (`{name}-klein.{ext}`,
/// at most 640 pixels, made by the browser as well) for lists and thumbnails.</summary>
public sealed partial class PhotoStore(string folder)
{
    public const int MaxBytes = 4 * 1024 * 1024;
    public const int MaxSmallBytes = 1024 * 1024;

    private static readonly string[] Extensions = [".webp", ".jpg", ".png"];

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

    /// <summary>The file of a photo's small version, or null when it has none.</summary>
    public string? FindSmall(string name)
    {
        if (!IsName(name))
        {
            return null;
        }

        return Extensions.Select(e => SmallPath(name, e)).FirstOrDefault(File.Exists);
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
        (byte[]? bytes, string? extension, string? problem) = await ReadAsync(body, MaxBytes, ct);
        if (bytes is null)
        {
            return (null, problem);
        }

        Directory.CreateDirectory(folder);
        string name = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16)) + extension;
        await File.WriteAllBytesAsync(Path.Combine(folder, name), bytes, ct);
        return (name, null);
    }

    /// <summary>Stores the small version of a photo that exists, replacing any earlier one; returns the
    /// problem in Dutch, or null.</summary>
    public async Task<string?> SaveSmallAsync(string name, Stream body, CancellationToken ct)
    {
        (byte[]? bytes, string? extension, string? problem) = await ReadAsync(body, MaxSmallBytes, ct);
        if (bytes is null)
        {
            return problem;
        }

        DeleteSmall(name);
        await File.WriteAllBytesAsync(SmallPath(name, extension!), bytes, ct);
        return null;
    }

    /// <summary>Deletes a photo together with its small version.</summary>
    public void Delete(string name)
    {
        if (Find(name) is string path)
        {
            DeleteSmall(name);
            File.Delete(path);
        }
    }

    private void DeleteSmall(string name)
    {
        while (FindSmall(name) is string path)
        {
            File.Delete(path);
        }
    }

    private string SmallPath(string name, string extension) =>
        Path.Combine(folder, Path.GetFileNameWithoutExtension(name) + "-klein" + extension);

    private static async Task<(byte[]? Bytes, string? Extension, string? Problem)> ReadAsync(Stream body, int max, CancellationToken ct)
    {
        using MemoryStream buffer = new();
        byte[] chunk = new byte[81920];
        int read;
        while ((read = await body.ReadAsync(chunk, ct)) > 0)
        {
            if (buffer.Length + read > max)
            {
                return (null, null, $"De foto is te groot: hooguit {max / 1024 / 1024} MB.");
            }

            buffer.Write(chunk, 0, read);
        }

        byte[] bytes = buffer.ToArray();
        return Extension(bytes) is string extension
            ? (bytes, extension, null)
            : (null, null, "Dat is geen foto: kies een JPEG, PNG of WebP.");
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
