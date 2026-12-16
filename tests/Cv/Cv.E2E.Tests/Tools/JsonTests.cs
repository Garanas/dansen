using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Cv.E2E.Tests.Tools;

[TestClass]
public sealed class JsonTests
{
    [TestMethod]
    public async Task Formats_compacts_and_sorts_without_touching_the_values()
    {
        IPage page = await OpenAsync("""{"b":1.50,"a":[],"c":{"z":"\u00e9","Y":12345678901234567890}}""");
        await Expect(page.Locator("#result")).ToHaveTextAsync("{\n  \"b\": 1.50,\n  \"a\": [],\n  \"c\": {\n    \"z\": \"\\u00e9\",\n    \"Y\": 12345678901234567890\n  }\n}", new() { UseInnerText = true });
        await Expect(page.Locator("#warnings")).ToContainTextAsync("JavaScript maakt van 12345678901234567890 het getal 12345678901234567000.");

        await page.GetByLabel("Inspringen").SelectOptionAsync("compact");
        await page.GetByLabel("Namen op alfabet").CheckAsync();
        await Expect(page.Locator("#result")).ToHaveTextAsync("""{"a":[],"b":1.50,"c":{"Y":12345678901234567890,"z":"\u00e9"}}""");
    }

    [TestMethod]
    [DataRow("{\n  \"a\": 1,\n}", "Fout op regel 2, teken 9. Na deze komma komt niets meer.")]
    [DataRow("{\n  \"a\": 1\n  \"b\": 2\n}", "Fout op regel 2, teken 9. Hier ontbreekt een komma.")]
    [DataRow("{'a': 1}", "Fout op regel 1, teken 2. JSON kent alleen dubbele aanhalingstekens.")]
    [DataRow("[\n  True\n]", "Fout op regel 2, teken 3. True bestaat niet in JSON. Misschien bedoel je true")]
    [DataRow("{\"a\": [1, 2]", "Fout op regel 1, teken 13. Hier houdt het op, maar de { van regel 1 is nog open.")]
    [DataRow("{\"a\":\u00a01}", "Fout op regel 1, teken 6. Hier staat een onzichtbaar teken")]
    public async Task Says_what_is_wrong_and_where(string json, string message)
    {
        IPage page = await OpenAsync(json);
        await Expect(page.Locator("#error")).ToContainTextAsync(message);
        await Expect(page.Locator("#result")).ToBeHiddenAsync();
    }

    [TestMethod]
    public async Task Takes_you_to_the_mistake_and_survives_empty_and_very_deep_input()
    {
        List<string> problems = [];
        IPage page = await OpenAsync("[1,\n2,,]", problems);
        await page.GetByRole(AriaRole.Button, new() { Name = "Ga naar de fout" }).ClickAsync();
        Assert.AreEqual(6, await page.EvaluateAsync<int>("document.activeElement.selectionStart"));

        await page.Locator("#source").FillAsync(new string('[', 20_000));
        await Expect(page.Locator("#error")).ToContainTextAsync("lagen diep");
        await page.Locator("#source").FillAsync("");
        await Expect(page.Locator("#error")).ToBeHiddenAsync();
        await Expect(page.Locator("#valid")).ToBeHiddenAsync();
        Assert.IsEmpty(problems, string.Join("\n", problems));
    }

    [TestMethod]
    public async Task The_story_shows_the_way_to_a_value_in_your_own_json()
    {
        IPage page = await OpenAsync("""{"mijn huis":{"kamers":["<b>hal</b>","keuken"]}}""");
        await page.Locator("#boxes").GetByRole(AriaRole.Button, new() { Name = "keuken" }).ClickAsync();
        await Expect(page.Locator("#path")).ToHaveTextAsync("data[\"mijn huis\"].kamers[1]");
        await Expect(page.Locator("#path-words")).ToHaveTextAsync("Open “mijn huis”, open “kamers” en pak nummer 1. Daar ligt \"keuken\".");
    }

    [TestMethod]
    public async Task The_game_explains_all_five_mistakes()
    {
        IPage page = await Site.OpenAsync("gereedschap/json");
        ILocator round = page.Locator(".mistake:visible");
        await round.GetByRole(AriaRole.Button).Nth(3).ClickAsync();
        await Expect(round.Locator(".mistake-hint")).ToContainTextAsync("Bijna.");

        string[] names = ["Een komma te veel.", "Enkele aanhalingstekens.", "Een aanhalingsteken vergeten.", "Commentaar.", "Een komma vergeten."];
        int[] lines = [2, 2, 1, 3, 2];
        for (int i = 0; i < names.Length; i++)
        {
            await Expect(round.Locator(".mistake-answer")).ToBeHiddenAsync();
            await round.GetByRole(AriaRole.Button).Nth(lines[i]).ClickAsync();
            await Expect(round.Locator(".mistake-answer")).ToContainTextAsync(names[i]);
            await Expect(round.Locator(".mistake-hint")).ToContainTextAsync($"regel {lines[i] + 1},");
            await page.Locator("#next-mistake").ClickAsync();
        }

        await Expect(round.GetByRole(AriaRole.Heading)).ToHaveTextAsync("Doos 1 van 5");
    }

    [TestMethod]
    public async Task The_slider_weighs_the_list()
    {
        IPage page = await Site.OpenAsync("gereedschap/json");
        await page.Locator("#load").FillAsync("500");
        await Expect(page.Locator("#size-pretty")).ToHaveTextAsync("36.027 bytes");
        await Expect(page.Locator("#size-compact")).ToHaveTextAsync("24.026 bytes");
    }

    private static async Task<IPage> OpenAsync(string json, List<string>? problems = null)
    {
        IPage page = await Site.OpenAsync("gereedschap/json", problems);
        await page.Locator("#source").FillAsync(json);
        return page;
    }
}
