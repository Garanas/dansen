using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Cv.E2E.Tests.Tools;

[TestClass]
public sealed class CompareTests
{
    private static async Task<IPage> OpenAsync(string before, string after)
    {
        IPage page = await Site.OpenAsync("gereedschap/vergelijken");
        await page.Locator("#before").FillAsync(before);
        await page.Locator("#after").FillAsync(after);
        return page;
    }

    private static Task ChooseAsync(IPage page, string side, string name, string text) =>
        page.Locator($"#{side}-file").SetInputFilesAsync(new FilePayload { Name = name, MimeType = "text/plain", Buffer = Encoding.UTF8.GetBytes(text) });

    [TestMethod]
    public async Task The_example_is_the_patch_of_the_story()
    {
        IPage page = await Site.OpenAsync("gereedschap/vergelijken");
        await Expect(page.Locator("#summary")).ToHaveTextAsync("2 regels erbij, 1 weg, 3 gelijk.");
        await Expect(page.Locator("#diff del")).ToHaveTextAsync("12");
        await Expect(page.Locator("#diff ins")).ToHaveTextAsync("42");
        Assert.AreEqual((await page.Locator("#patch").TextContentAsync())!.TrimEnd(), await page.Locator(".specimen").TextContentAsync());
    }

    [TestMethod]
    public async Task Marks_lines_and_words_with_a_sign_and_not_only_a_colour()
    {
        IPage page = await OpenAsync("een\ntwee 👩‍🚀 drie\nvier\n", "nul\neen\ntwee 👨‍🚀 drie\nvier\n");
        await Expect(page.Locator("#summary")).ToHaveTextAsync("2 regels erbij, 1 weg, 2 gelijk.");
        await Expect(page.Locator("#diff .added .sign")).ToHaveTextAsync(["+", "+"]);
        await Expect(page.Locator("#diff .removed .sign")).ToHaveTextAsync(["−"]);
        await Expect(page.Locator("#diff .removed")).ToContainTextAsync("Weg: ");
        // The whole emoji, not the half that differs.
        await Expect(page.Locator("#diff del")).ToHaveTextAsync("👩‍🚀");

        await page.GetByRole(AriaRole.Button, new() { Name = "Wissel om" }).ClickAsync();
        await Expect(page.Locator("#summary")).ToHaveTextAsync("1 regel erbij, 2 weg, 2 gelijk.");
        await Expect(page.Locator("#diff ins")).ToHaveTextAsync("👩‍🚀");

        await page.Locator("#before").FillAsync("<img src=x onerror=alert(1)>");
        // Right after the swap there are two removed lines: wait for the one with this text, not for "the" removed line.
        await Expect(page.Locator("#diff .removed", new() { HasText = "<img src=x onerror=alert(1)>" })).ToHaveCountAsync(1);
        await Expect(page.Locator("#diff img")).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task Ignores_what_you_ask_and_folds_what_is_equal()
    {
        string many = string.Join('\n', Enumerable.Range(1, 30).Select(n => $"regel {n}"));
        IPage page = await OpenAsync($"{many}\nEind  goed\n", $"{many}\neind goed\n");
        await Expect(page.Locator("#summary")).ToHaveTextAsync("1 regel erbij, 1 weg, 30 gelijk.");
        await Expect(page.Locator("#diff-rows tr")).ToHaveCountAsync(5);
        await page.GetByRole(AriaRole.Button, new() { Name = "27 gelijke regels tonen" }).ClickAsync();
        await Expect(page.Locator("#diff-rows tr")).ToHaveCountAsync(31);

        await page.GetByLabel("Witruimte negeren").CheckAsync();
        await page.GetByLabel("Hoofdletters negeren").CheckAsync();
        await Expect(page.Locator("#summary")).ToHaveTextAsync("De teksten zijn gelijk, op wat je negeert na.");
        await Expect(page.Locator("#diff")).ToBeHiddenAsync();
        await page.GetByLabel("Alleen wijzigingen tonen").UncheckAsync();
        await Expect(page.Locator("#diff-rows tr")).ToHaveCountAsync(31);

        await page.Locator("#before").FillAsync("");
        await page.Locator("#after").FillAsync("");
        await Expect(page.Locator("#summary")).ToHaveTextAsync("Vul twee teksten in, of open twee bestanden.");
    }

    [TestMethod]
    public async Task Points_at_differences_nobody_can_see()
    {
        IPage page = await OpenAsync("a b\nc\n", "a\u00a0b\nc  \n");
        await Expect(page.Locator("#unseen")).ToContainTextAsync("2 regels zien er hetzelfde uit, maar zijn het niet. Het verschil zit in: harde spaties en spaties aan het eind.");
        await Expect(page.Locator("#diff ins")).ToHaveTextAsync(["°", "··"]);

        await page.Locator("#before").FillAsync("a\nb\n");
        await page.Locator("#after").FillAsync("a\nb");
        await Expect(page.Locator("#unseen")).ToContainTextAsync("Alleen de eerste tekst eindigt met een nieuwe regel.");
    }

    [TestMethod]
    public async Task Keeps_the_line_ends_of_a_file_and_saves_a_patch_that_fits()
    {
        IPage page = await Site.OpenAsync("gereedschap/vergelijken");
        await ChooseAsync(page, "before", "mijn lijst.txt", "een\r\ntwee\r\ndrie\r\n");
        await ChooseAsync(page, "after", "nieuw.txt", "een\r\n2\r\ndrie");
        await Expect(page.Locator("#before-about")).ToHaveTextAsync("mijn lijst.txt · 3 regels · regeleinden van Windows (CRLF)");
        await Expect(page.Locator("#summary")).ToHaveTextAsync("2 regels erbij, 2 weg, 1 gelijk.");

        await page.GetByText("Als patch").ClickAsync();
        IDownload download = await page.RunAndWaitForDownloadAsync(() => page.GetByRole(AriaRole.Button, new() { Name = "Bewaar als .patch" }).ClickAsync());
        Assert.AreEqual("mijn lijst.patch", download.SuggestedFilename);
        // Checked with `git apply` and `patch`: this is what they take.
        Assert.AreEqual(
            "diff --git a/mijn lijst.txt b/mijn lijst.txt\n--- a/mijn lijst.txt\t\n+++ b/mijn lijst.txt\t\n@@ -1,3 +1,3 @@\n een\r\n-twee\r\n-drie\r\n+2\r\n+drie\n\\ No newline at end of file\n",
            await File.ReadAllTextAsync(await download.PathAsync()));

        await page.Locator("#before-file").SetInputFilesAsync(new FilePayload { Name = "foto.png", MimeType = "image/png", Buffer = [0x89, 0x50, 0, 0, 1] });
        await Expect(page.Locator("#compare-error")).ToContainTextAsync("foto.png is geen tekstbestand");
        await Expect(page.Locator("#diff")).ToBeHiddenAsync();
    }

    [TestMethod]
    public async Task Two_long_and_very_different_texts_do_not_hang_the_page()
    {
        IPage page = await Site.OpenAsync("gereedschap/vergelijken");
        static string Shuffled(int seed) => string.Join('\n', new Random(seed).GetItems(Enumerable.Range(0, 500).ToArray(), 40_000));
        await ChooseAsync(page, "before", "a.txt", Shuffled(1));
        await ChooseAsync(page, "after", "b.txt", Shuffled(2));
        // Still answers while the worker is busy.
        await page.Locator("#thread-answer").ClickAsync(new() { Timeout = 3000 });
        await Expect(page.Locator("#summary")).ToHaveTextAsync(new Regex("regels erbij"), new() { Timeout = 30_000 });
        await Expect(page.Locator("#diff-more")).ToContainTextAsync("Dit zijn de eerste 2.000 rijen.");
    }

    [TestMethod]
    public async Task The_story_lets_you_find_the_longest_row_and_walk_the_map()
    {
        IPage page = await Site.OpenAsync("gereedschap/vergelijken");
        ILocator stops = page.Locator("#stops-old button");
        await stops.Nth(0).ClickAsync();
        await Expect(page.Locator("#thread-says")).ToContainTextAsync("Er bestaat een langere");
        await stops.Nth(1).ClickAsync();
        await stops.Nth(2).ClickAsync();
        await stops.Nth(3).ClickAsync();
        await Expect(page.Locator("#thread-says")).ToContainTextAsync("onderaan komt na A, B en C geen A meer");
        await page.GetByRole(AriaRole.Button, new() { Name = "Laat de computer zoeken" }).ClickAsync();
        await Expect(page.Locator("#thread-says")).ToContainTextAsync("4 op rij, en langer kan niet.");
        await Expect(page.Locator("#stops-new .kept")).ToHaveCountAsync(4);

        await page.Locator("[data-walk=both]").ClickAsync(new() { Force = true });
        await Expect(page.Locator("#walk-says")).ToContainTextAsync("Schuin kan alleen");
        await page.Locator("[data-walk=right]").ClickAsync();
        await Expect(page.Locator("#walk-says")).ToContainTextAsync("1 stap betaald");
        await page.GetByRole(AriaRole.Button, new() { Name = "Laat de kortste weg zien" }).ClickAsync();
        await Expect(page.Locator("#walk-says")).ToHaveTextAsync("Je bent er met 5 stappen. Korter kan niet.");

        await page.GetByRole(AriaRole.Button, new() { Name = "Andere haltes" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Laat de kortste weg zien" }).ClickAsync();
        await Expect(page.Locator("#walk-says")).ToContainTextAsync("Korter kan niet.");
    }
}
