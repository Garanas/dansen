using System.Text.RegularExpressions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Cv.E2E.Tests.Tools;

[TestClass]
public sealed class LoremIpsumTests
{
    [TestMethod]
    public async Task Makes_paragraphs_sentences_and_words()
    {
        IPage page = await Site.OpenAsync("gereedschap/lorem-ipsum");
        string text = await ResultAsync(page);
        Assert.StartsWith("Lorem ipsum dolor sit amet", text);
        Assert.HasCount(3, text.Split("\n\n"));

        await page.GetByLabel("Hoeveel").FillAsync("4");
        await page.Locator("#unit").SelectOptionAsync("sentences");
        Assert.HasCount(4, Regex.Matches(await ResultAsync(page), "[A-Z][a-z, ]+\\."));

        await page.Locator("#unit").SelectOptionAsync("words");
        Assert.AreEqual("lorem ipsum dolor sit", await ResultAsync(page));
        await Expect(page.Locator("#summary")).ToHaveTextAsync("4 woorden, 21 tekens");
    }

    [TestMethod]
    public async Task Html_puts_tags_around_the_same_text()
    {
        IPage page = await Site.OpenAsync("gereedschap/lorem-ipsum");
        string[] plain = (await ResultAsync(page)).Split("\n\n");
        await page.GetByLabel("Als HTML").CheckAsync();
        Assert.AreEqual(string.Join("\n", plain.Select(text => $"<p>{text}</p>")), await ResultAsync(page));
    }

    [TestMethod]
    public async Task Says_so_when_the_number_is_impossible()
    {
        IPage page = await Site.OpenAsync("gereedschap/lorem-ipsum");
        ILocator problem = page.Locator("#problem");
        await page.GetByLabel("Hoeveel").FillAsync("101");
        await Expect(problem).ToHaveTextAsync("Vul een heel getal in van 1 tot en met 100. Je krijgt nu 100 alinea’s.");
        await page.GetByLabel("Hoeveel").FillAsync("");
        await Expect(problem).ToContainTextAsync("Je krijgt nu 1 alinea.");
        await page.GetByLabel("Hoeveel").FillAsync("2");
        await Expect(problem).ToBeEmptyAsync();
    }

    [TestMethod]
    public async Task The_story_swaps_the_text_and_shows_the_flaw()
    {
        IPage page = await Site.OpenAsync("gereedschap/lorem-ipsum");
        await Expect(page.Locator("[data-page=dummy]")).ToBeHiddenAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Opvultekst", Exact = true }).ClickAsync();
        await Expect(page.Locator("[data-page=dummy]")).ToBeVisibleAsync();
        await Expect(page.Locator("[data-page=real]")).ToBeHiddenAsync();

        await Expect(page.Locator("#flaw")).ToBeHiddenAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Laat het foutje zien" }).ClickAsync();
        await Expect(page.Locator("#flaw")).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task The_story_draws_every_word_as_a_bar()
    {
        IPage page = await Site.OpenAsync("gereedschap/lorem-ipsum");
        ILocator bars = page.Locator("#rhythm i");
        ILocator facts = page.Locator("#rhythm-facts");
        await Expect(facts).ToHaveTextAsync("Gemiddeld 5,1 letters per woord. Het langste is “omgevingsvergunning”, met 19.");

        await page.GetByRole(AriaRole.Button, new() { Name = "Jouw opvultekst" }).ClickAsync();
        Assert.StartsWith(await page.GetByLabel("De tekst achter de balkjes").InputValueAsync(), await ResultAsync(page));

        await page.GetByLabel("De tekst achter de balkjes").FillAsync("Een <b>eend</b>");
        await Expect(bars).ToHaveCountAsync(4);
        await page.GetByLabel("De tekst achter de balkjes").FillAsync("…");
        await Expect(bars).ToHaveCountAsync(0);
        await Expect(facts).ToHaveTextAsync("Typ een paar woorden om hun ritme te zien.");
    }

    private static async Task<string> ResultAsync(IPage page) => (await page.Locator("#result").TextContentAsync())!;
}
