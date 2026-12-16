using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Cv.E2E.Tests.Tools;

[TestClass]
public sealed class HashTests
{
    [TestMethod]
    public async Task Calculates_every_method_also_for_special_signs_and_for_nothing()
    {
        IPage page = await Site.OpenAsync("gereedschap/hash");
        ILocator hash = page.Locator("#hash");
        await Expect(hash).ToHaveTextAsync("9f86d081884c7d659a2feaa0c55ad015a3bf4f1b2b0b822cd15d6c15b0f00a08");

        byte[] text = Encoding.UTF8.GetBytes("Eén € <b>\n🚂");
        await page.Locator("#text").FillAsync("Eén € <b>\n🚂");
        foreach ((string method, byte[] expected) in new[]
        {
            ("SHA-1", SHA1.HashData(text)), ("SHA-256", SHA256.HashData(text)), ("SHA-384", SHA384.HashData(text)), ("SHA-512", SHA512.HashData(text)),
        })
        {
            await page.GetByLabel("Methode").SelectOptionAsync(method);
            await Expect(hash).ToHaveTextAsync(Convert.ToHexStringLower(expected));
        }

        await page.Locator("#text").FillAsync("");
        await Expect(hash).ToHaveTextAsync(Convert.ToHexStringLower(SHA512.HashData([])));
    }

    [TestMethod]
    public async Task Hashes_a_file_until_it_is_taken_away()
    {
        IPage page = await Site.OpenAsync("gereedschap/hash");
        byte[] content = [0, 255, 13, 10, 128];
        await page.GetByLabel("Of een bestand").SetInputFilesAsync(new FilePayload { Name = "foto.bin", MimeType = "application/octet-stream", Buffer = content });
        await Expect(page.Locator("#hash")).ToHaveTextAsync(Convert.ToHexStringLower(SHA256.HashData(content)));
        await Expect(page.Locator("#source")).ToHaveTextAsync("Van het bestand foto.bin, 5 bytes.");

        await page.GetByRole(AriaRole.Button, new() { Name = "Bestand weghalen" }).ClickAsync();
        await Expect(page.Locator("#hash")).ToHaveTextAsync(new Regex("^9f86d081"));
        await Expect(page.Locator("#source")).ToHaveTextAsync("Van de tekst, 4 bytes.");
    }

    [TestMethod]
    public async Task Compares_and_says_what_is_wrong()
    {
        IPage page = await Site.OpenAsync("gereedschap/hash");
        ILocator expected = page.GetByLabel("Vergelijk met");
        ILocator verdict = page.Locator("#verdict");
        const string Right = "9f86d081884c7d659a2feaa0c55ad015a3bf4f1b2b0b822cd15d6c15b0f00a08";

        foreach (string same in (string[])[Right, $"  SHA256:{Right.ToUpperInvariant()} ", $"{Right}  bestand.iso"])
        {
            await expected.FillAsync(same);
            await Expect(verdict).ToContainTextAsync("✓ Komt overeen.");
        }

        await expected.FillAsync("a94a8fe5ccb19ba61c4c0873d391e987982fbbd3");
        await Expect(verdict).ToContainTextAsync("dat past bij SHA-1. Kies die methode.");
        await page.GetByLabel("Methode").SelectOptionAsync("SHA-1");
        await Expect(verdict).ToContainTextAsync("✓ Komt overeen.");
        await expected.FillAsync("geen hash");
        await Expect(verdict).ToContainTextAsync("alleen uit cijfers en de letters a tot en met f");
        await expected.FillAsync("");
        await Expect(verdict).ToBeEmptyAsync();
    }

    [TestMethod]
    public async Task One_letter_changes_about_half_of_the_bits()
    {
        IPage page = await Site.OpenAsync("gereedschap/hash");
        await page.GetByRole(AriaRole.Button, new() { Name = "Verander één teken" }).ClickAsync();
        Assert.AreNotEqual(await page.GetByLabel("De ene tekst").InputValueAsync(), await page.GetByLabel("De andere tekst").InputValueAsync());
        await Expect(page.Locator("#flipped")).ToContainTextAsync("van de 256 bits zijn anders");
        int flipped = await page.Locator("#bits .flipped").CountAsync();
        Assert.IsTrue(flipped is > 70 and < 186, $"{flipped} bits");

        await page.GetByLabel("De andere tekst").FillAsync(await page.GetByLabel("De ene tekst").InputValueAsync());
        await Expect(page.Locator("#flipped")).ToContainTextAsync("Geen enkele bit is anders.");
        await Expect(page.Locator("#bits .flipped")).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task The_blender_always_gives_64_signs()
    {
        IPage page = await Site.OpenAsync("gereedschap/hash");
        await page.GetByRole(AriaRole.Button, new() { Name = "Mijn tekst van hierboven" }).ClickAsync();
        await Expect(page.Locator("#blend-out")).ToHaveTextAsync(new Regex("^9f86d081.{56}$"));
        await page.GetByRole(AriaRole.Button, new() { Name = "Dit hele verhaal" }).ClickAsync();
        await Expect(page.Locator("#blend-out")).ToHaveTextAsync(new Regex("^(?!9f86d081)[0-9a-f]{64}$"));
    }

    /// <summary>The numbers are those git gives: <c>git commit-tree</c> with the same text.</summary>
    [TestMethod]
    public async Task Another_message_changes_the_next_commit_too()
    {
        IPage page = await Site.OpenAsync("gereedschap/hash");
        ILocator message = page.GetByLabel("Bericht van deze commit");
        await message.FillAsync("Koffie is bruin");
        await Expect(page.Locator("#commit-text")).ToContainTextAsync("Twee nieuwe nummers");
        await Expect(page.Locator("#next-commit")).Not.ToHaveTextAsync("64153e812ca083af4cdb18531268c89c557b7b89");

        await message.FillAsync("Koffie is zwart");
        await Expect(page.Locator("#this-commit")).ToHaveTextAsync("2c6b8ed4d3e45149470faa504ea830b57bf5c8c7");
        await Expect(page.Locator("#next-commit")).ToHaveTextAsync("64153e812ca083af4cdb18531268c89c557b7b89");
    }
}
