using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Cv.E2E.Tests.Tools;

[TestClass]
public sealed class PictureTests
{
    // Half see-through, and without a width and height: 1024 by 512 pixels it becomes.
    private const string Svg = "<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 200 100'><rect width='100' height='100' fill='#00f'/></svg>";

    // 32 by 16 pixels, red on the left and blue on the right, with an EXIF block: turn it a quarter to the right, a
    // camera, a time and a place.
    private static readonly byte[] TurnedPhoto = Convert.FromBase64String(
        "/9j/4AAQSkZJRgABAQAAAQABAAD/4QDeRXhpZgAATU0AKgAAAAgABAEQAAIAAAALAAAAPgESAAMAAAABAAYAAIdpAAQAAAABAAAASoglAAQAAAABAAAAcAAAAABUZXN0Y2FtZXJhAAAAAZADAAIAAA" +
        "AUAAAAXAAAAAAyMDI0OjA1OjAzIDEyOjAwOjAwAAAEAAEAAgAAAAJOAAAAAAIABQAAAAMAAACmAAMAAgAAAAJFAAAAAAQABQAAAAMAAAC+AAAAAAAAADQAAAABAAAACQAAAAEAAAAAAAAAAQAAAAUA" +
        "AAABAAAAFwAAAAEAAAAAAAAAAf/bAEMABgQFBgUEBgYFBgcHBggKEAoKCQkKFA4PDBAXFBgYFxQWFhodJR8aGyMcFhYgLCAjJicpKikZHy0wLSgwJSgpKP/bAEMBBwcHCggKEwoKEygaFhooKCgoKC" +
        "goKCgoKCgoKCgoKCgoKCgoKCgoKCgoKCgoKCgoKCgoKCgoKCgoKCgoKCgoKP/AABEIABAAIAMBIgACEQEDEQH/xAAWAAEBAQAAAAAAAAAAAAAAAAAABgf/xAAUEAEAAAAAAAAAAAAAAAAAAAAA/8QA" +
        "FQEBAQAAAAAAAAAAAAAAAAAACAb/xAAUEQEAAAAAAAAAAAAAAAAAAAAA/9oADAMBAAIRAxEAPwDOgEcSKAAMIVn/2Q==");

    [TestMethod]
    public async Task Converts_to_every_format_and_never_larger_than_asked()
    {
        IPage page = await OpenAsync();
        await ChooseAsync(page, Images.File("logo.svg", Svg));
        await Expect(page.Locator("#new-pixels")).ToHaveTextAsync("WebP, 1.024 × 512 pixels");

        await page.GetByLabel("Grootste breedte").FillAsync("300");
        await page.GetByLabel("Grootste hoogte").FillAsync("9000");
        foreach ((string label, string extension) in new[] { ("PNG", "png"), ("JPG", "jpg"), ("WebP", "webp") })
        {
            await page.GetByLabel("Omzetten naar").SelectOptionAsync(new SelectOptionValue { Label = label });
            await Expect(page.Locator("#new-pixels")).ToHaveTextAsync($"{label}, 300 × 150 pixels");
            (string name, byte[] saved) = await SaveAsync(page, $"Bewaar als {label}");
            Assert.AreEqual($"logo.{extension}", name);
            Assert.AreEqual((extension, 300, 150), Images.Measure(saved));
        }

        await page.GetByLabel("Grootste breedte").FillAsync("99999");
        await Expect(page.Locator("#new-pixels")).ToHaveTextAsync("WebP, 1.024 × 512 pixels");
    }

    [TestMethod]
    public async Task A_jpg_gets_the_chosen_colour_where_it_was_transparent()
    {
        IPage page = await OpenAsync();
        await ChooseAsync(page, Images.File("logo.svg", Svg));
        await page.GetByLabel("Omzetten naar").SelectOptionAsync("image/jpeg");
        await page.GetByLabel("Kleur achter doorzichtige delen").FillAsync("#ffff00");
        (_, byte[] saved) = await SaveAsync(page, "Bewaar als JPG");

        int[] colour = await Images.PixelAsync(page, saved, 1000, 256);
        Assert.IsTrue(colour[0] > 245 && colour[1] > 245 && colour[2] < 10, string.Join(", ", colour));
        colour = await Images.PixelAsync(page, saved, 20, 256);
        Assert.IsTrue(colour[2] > 245 && colour[0] < 10, string.Join(", ", colour));
    }

    [TestMethod]
    public async Task Turns_a_photo_upright_and_tells_what_stays_behind()
    {
        IPage page = await OpenAsync();
        await ChooseAsync(page, Images.File("foto.jpg", TurnedPhoto));
        await Expect(page.Locator("#old-pixels")).ToHaveTextAsync("16 × 32 pixels");
        await Expect(page.Locator("#notes")).ToContainTextAsync("de plek waar de foto is gemaakt, het tijdstip en het toestel (Testcamera)");

        await page.GetByLabel("Omzetten naar").SelectOptionAsync("image/png");
        (_, byte[] saved) = await SaveAsync(page, "Bewaar als PNG");
        Assert.AreEqual(("png", 16, 32), Images.Measure(saved));
        Assert.IsTrue((await Images.PixelAsync(page, saved, 8, 4))[0] > 200, "Rood hoort nu boven te zitten.");
        Assert.DoesNotContain("Testcamera", Encoding.Latin1.GetString(saved));
    }

    [TestMethod]
    public async Task Makes_a_zip_of_several_and_says_which_one_failed()
    {
        IPage page = await OpenAsync();
        await ChooseAsync(page,
            Images.File("logo.svg", Svg),
            Images.File("Logo.bmp", Images.Bmp(40, 20)),
            Images.File("stuk.png", "dit is geen plaatje"),
            Images.File("vakantie.heic", "\0\0\0\u0018ftypheic\0\0\0\0"));

        ILocator rows = page.Locator("#file-list button");
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Bewaar 2 als zip" })).ToBeEnabledAsync();
        await Expect(rows.Nth(2)).ToContainTextAsync("kan je browser niet als afbeelding lezen");
        await Expect(rows.Nth(3)).ToContainTextAsync("Dit is een HEIC-foto");
        await rows.Nth(1).ClickAsync();
        await Expect(page.Locator("#new-pixels")).ToHaveTextAsync("WebP, 40 × 20 pixels");
        await Site.FitsAsync(page);

        (string name, byte[] saved) = await SaveAsync(page, "Bewaar 2 als zip");
        Assert.AreEqual("afbeeldingen.zip", name);
        Dictionary<string, byte[]> files = Images.Unzip(saved);
        CollectionAssert.AreEqual(new[] { "logo.webp", "Logo-2.webp" }, files.Keys.ToArray());
        Assert.AreEqual(("webp", 40, 20), Images.Measure(files["Logo-2.webp"]));
    }

    [TestMethod]
    public async Task Says_what_is_wrong_and_when_the_browser_made_something_else()
    {
        IPage page = await OpenAsync();
        await page.GetByLabel("Grootste breedte").FillAsync("0");
        await Expect(page.Locator("#problem")).ToHaveTextAsync("Vul bij de grootste breedte een heel getal vanaf 1 in, of laat het vak leeg.");
        await Expect(page.Locator("#save")).ToBeDisabledAsync();
        await page.GetByLabel("Grootste breedte").FillAsync("");
        await Expect(page.Locator("#problem")).ToBeEmptyAsync();

        // As Safari does: asked for a WebP, it makes a PNG and says nothing.
        await page.EvaluateAsync("() => { const make = HTMLCanvasElement.prototype.toDataURL; HTMLCanvasElement.prototype.toDataURL = function () { return make.call(this, 'image/png'); }; }");
        await page.GetByLabel("Kwaliteit:").First.FillAsync("60");
        await Expect(page.Locator("#notes")).ToContainTextAsync("Deze browser kan geen WebP maken en gaf een PNG terug.");
        (string name, byte[] saved) = await SaveAsync(page, "Bewaar als PNG");
        Assert.AreEqual("voorbeeld.png", name);
        Assert.AreEqual("png", Images.Measure(saved).Kind);
    }

    [TestMethod]
    public async Task Takes_a_file_that_is_dropped_on_the_form()
    {
        IPage page = await OpenAsync();
        IJSHandle dropped = await page.EvaluateHandleAsync(
            "svg => { const files = new DataTransfer(); files.items.add(new File([svg], 'los.svg', { type: 'image/svg+xml' })); return files; }", Svg);
        await page.DispatchEventAsync("#tool", "drop", new { dataTransfer = dropped });
        await Expect(page.Locator("#old-pixels")).ToHaveTextAsync("1.024 × 512 pixels");
    }

    [TestMethod]
    public async Task The_story_drops_details_and_packs_again()
    {
        IPage page = await OpenAsync();
        ILocator zeros = page.Locator("#block-numbers .nothing");
        int before = await zeros.CountAsync();
        await page.Locator("#block-quality").FillAsync("1");
        Assert.IsTrue(await zeros.CountAsync() > before);
        await page.Locator("#block-quality").FillAsync("100");
        await page.GetByRole(AriaRole.Button, new() { Name = "Het drukste blokje" }).ClickAsync();
        Assert.IsTrue(await zeros.CountAsync() < before);

        ILocator jpg = page.Locator("#contest-photo [data-bar=jpg] b");
        string old = await jpg.InnerTextAsync();
        await page.Locator("#contest-quality").FillAsync("20");
        await Expect(jpg).Not.ToHaveTextAsync(old);

        await page.GetByLabel("Breedte van de foto").FillAsync("2000");
        await Expect(page.Locator("#photo-text")).ToHaveTextAsync("Dat zijn 3 miljoen pixels in plaats van 12 miljoen. Van elke 4 pixels blijft er 1 over.");
    }

    /// <summary>The page, once its own example is converted.</summary>
    private static async Task<IPage> OpenAsync()
    {
        IPage page = await Site.OpenAsync("gereedschap/afbeelding");
        await Expect(page.Locator("#save")).ToBeEnabledAsync();
        return page;
    }

    private static Task ChooseAsync(IPage page, params FilePayload[] files) => page.GetByLabel("Een of meer afbeeldingen").SetInputFilesAsync(files);

    private static Task<(string Name, byte[] Bytes)> SaveAsync(IPage page, string button) =>
        Images.SaveAsync(page, page.GetByRole(AriaRole.Button, new() { Name = button, Exact = true }));
}

/// <summary>Pictures to give to a tool, and a look at what it gives back.</summary>
internal static class Images
{
    public static FilePayload File(string name, string text) => File(name, Encoding.Latin1.GetBytes(text));

    public static FilePayload File(string name, byte[] bytes) =>
        new() { Name = name, MimeType = name.EndsWith(".svg", StringComparison.Ordinal) ? "image/svg+xml" : "", Buffer = bytes };

    /// <summary>The simplest picture of pixels: a head of 54 bytes, and then white.</summary>
    public static byte[] Bmp(int width, int height)
    {
        int row = (width * 3 + 3) / 4 * 4;
        byte[] bytes = new byte[54 + row * height];
        Array.Fill(bytes, (byte)255, 54, row * height);
        "BM"u8.CopyTo(bytes);
        foreach ((int at, int number) in new[] { (2, bytes.Length), (10, 54), (14, 40), (18, width), (22, height), (26, 1 | (24 << 16)) })
        {
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(at), number);
        }

        return bytes;
    }

    /// <summary>What a file is by its first bytes, whatever its name, and how large the picture is.</summary>
    public static (string Kind, int Width, int Height) Measure(ReadOnlySpan<byte> file)
    {
        if (file.StartsWith((ReadOnlySpan<byte>)[0x89, (byte)'P', (byte)'N', (byte)'G', 13, 10, 26, 10]))
        {
            return ("png", BinaryPrimitives.ReadInt32BigEndian(file[16..]), BinaryPrimitives.ReadInt32BigEndian(file[20..]));
        }

        if (file.StartsWith("RIFF"u8) && file[8..].StartsWith("WEBPVP8X"u8))
        {
            return ("webp", 1 + file[24] + (file[25] << 8), 1 + file[27] + (file[28] << 8));
        }

        if (file.StartsWith("RIFF"u8) && file[8..].StartsWith("WEBPVP8 "u8))
        {
            return ("webp", BinaryPrimitives.ReadUInt16LittleEndian(file[26..]) & 0x3fff, BinaryPrimitives.ReadUInt16LittleEndian(file[28..]) & 0x3fff);
        }

        if (file.StartsWith((ReadOnlySpan<byte>)[0xff, 0xd8, 0xff]))
        {
            for (int at = 2; at < file.Length; at += 2 + BinaryPrimitives.ReadUInt16BigEndian(file[(at + 2)..]))
            {
                if (file[at + 1] is 0xc0 or 0xc2)
                {
                    return ("jpg", BinaryPrimitives.ReadUInt16BigEndian(file[(at + 7)..]), BinaryPrimitives.ReadUInt16BigEndian(file[(at + 5)..]));
                }
            }
        }

        throw new AssertFailedException("Dit is geen PNG, JPG of WebP.");
    }

    /// <summary>Red, green, blue and how solid, of one pixel.</summary>
    public static Task<int[]> PixelAsync(IPage page, byte[] picture, int x, int y) => page.EvaluateAsync<int[]>(
        """
        async ([data, x, y]) => {
          const image = new Image();
          image.src = `data:image/${data.startsWith("iVBO") ? "png" : "jpeg"};base64,${data}`;
          await image.decode();
          const canvas = Object.assign(document.createElement("canvas"), { width: 1, height: 1 });
          const paint = canvas.getContext("2d");
          paint.drawImage(image, -x, -y);
          return [...paint.getImageData(0, 0, 1, 1).data];
        }
        """,
        new object[] { Convert.ToBase64String(picture), x, y });

    public static async Task<(string Name, byte[] Bytes)> SaveAsync(IPage page, ILocator button)
    {
        IDownload saved = await page.RunAndWaitForDownloadAsync(() => button.ClickAsync());
        return (saved.SuggestedFilename, await System.IO.File.ReadAllBytesAsync(await saved.PathAsync()));
    }

    public static Dictionary<string, byte[]> Unzip(byte[] zip)
    {
        using ZipArchive archive = new(new MemoryStream(zip));
        return archive.Entries.ToDictionary(entry => entry.FullName, entry =>
        {
            using MemoryStream copy = new();
            using Stream content = entry.Open();
            content.CopyTo(copy);
            return copy.ToArray();
        });
    }
}
