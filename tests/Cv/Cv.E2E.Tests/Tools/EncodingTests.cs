using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Cv.E2E.Tests.Tools;

[TestClass]
public sealed class EncodingTests
{
    [TestMethod]
    [DataRow("base64", "Zoë & <3 🚂?>", "Wm/DqyAmIDwzIPCfmoI/Pg==")]
    [DataRow("url", "taart & café", "taart%20%26%20caf%C3%A9")]
    [DataRow("html", " <b>\"R&D\"</b>\n", " &lt;b&gt;&quot;R&amp;D&quot;&lt;/b&gt;\n")]
    public async Task Goes_both_ways(string kind, string plain, string encoded)
    {
        IPage page = await Site.OpenAsync("gereedschap/coderen");
        await page.Locator("#kind").SelectOptionAsync(kind);
        await page.Locator("#plain").FillAsync(plain);
        await Expect(page.Locator("#encoded")).ToHaveValueAsync(encoded);

        await page.Locator("#plain").FillAsync("");
        await page.Locator("#encoded").FillAsync(encoded);
        await Expect(page.Locator("#plain")).ToHaveValueAsync(plain);
        await Expect(page.Locator("#problem")).ToBeEmptyAsync();
    }

    [TestMethod]
    public async Task Base64_can_be_made_safe_for_an_url()
    {
        IPage page = await Site.OpenAsync("gereedschap/coderen");
        ILocator safe = page.GetByLabel("URL-veilig");
        await page.Locator("#plain").FillAsync("Zoë & <3 🚂?>");
        await safe.CheckAsync();
        await Expect(page.Locator("#encoded")).ToHaveValueAsync("Wm_DqyAmIDwzIPCfmoI_Pg");

        // Either alphabet is read, and the box rewrites what was pasted.
        await page.Locator("#encoded").FillAsync("Wm/DqyAmIDwzIPCfmoI/Pg==");
        await Expect(page.Locator("#plain")).ToHaveValueAsync("Zoë & <3 🚂?>");
        await safe.UncheckAsync();
        await page.Locator("#encoded").FillAsync("Wm_DqyAmIDwzIPCfmoI_Pg");
        await safe.CheckAsync();
        await safe.UncheckAsync();
        await Expect(page.Locator("#encoded")).ToHaveValueAsync("Wm/DqyAmIDwzIPCfmoI/Pg==");

        await page.Locator("#kind").SelectOptionAsync("html");
        await Expect(safe).ToBeHiddenAsync();
    }

    [TestMethod]
    [DataRow("base64", "SGFs!G8", "Op plek 5 staat “!”.")]
    [DataRow("base64", "SG=sbG8", "Op plek 3 staat een =.")]
    [DataRow("base64", "SGFsb", "Er ontbreekt een stuk")]
    [DataRow("base64", "/9j/4AAQ", "er zit geen tekst in")]
    [DataRow("url", "100% zeker", "Op plek 4 staat een %")]
    [DataRow("url", "caf%E9", "Vanaf plek 4 staat %E9.")]
    public async Task Says_what_is_wrong_and_where(string kind, string encoded, string message)
    {
        List<string> problems = [];
        IPage page = await Site.OpenAsync("gereedschap/coderen", problems);
        await page.Locator("#kind").SelectOptionAsync(kind);
        await page.Locator("#encoded").FillAsync(encoded);
        await Expect(page.Locator("#problem")).ToContainTextAsync(message);
        await Expect(page.Locator("#plain")).ToHaveValueAsync("");
        Assert.IsEmpty(problems, string.Join("\n", problems));
    }

    [TestMethod]
    public async Task What_was_typed_last_stays_when_the_kind_changes()
    {
        IPage page = await Site.OpenAsync("gereedschap/coderen");
        await page.Locator("#kind").SelectOptionAsync("url");
        await page.Locator("#encoded").FillAsync("SGFs\nbG8=");
        await page.Locator("#kind").SelectOptionAsync("base64");
        await Expect(page.Locator("#plain")).ToHaveValueAsync("Hallo");
        await Expect(page.Locator("#encoded")).ToHaveValueAsync("SGFs\nbG8=");
        await Expect(page.Locator("#own-size")).ToContainTextAsync("5 bytes en wordt in Base64 8 tekens");
    }

    [TestMethod]
    public async Task The_story_cuts_bytes_into_letters()
    {
        IPage page = await Site.OpenAsync("gereedschap/coderen");
        await Expect(page.Locator("#packs .repack-six b")).ToHaveTextAsync(["S", "m", "l", "w"]);

        await page.GetByRole(AriaRole.Button, new() { Name = "één" }).ClickAsync();
        await Expect(page.Locator("#packs-text")).ToContainTextAsync("3 tekens zijn hier 5 bytes, en dat worden 8 letters: w6nDqW4=.");
        await Expect(page.Locator("#packs .repack")).ToHaveCountAsync(2);

        await page.GetByLabel("Typ drie tekens").FillAsync("");
        await Expect(page.Locator("#packs-text")).ToHaveTextAsync("Typ iets om het in stukjes te zien.");
    }

    [TestMethod]
    public async Task The_story_shows_the_padding_and_opens_the_box()
    {
        IPage page = await Site.OpenAsync("gereedschap/coderen");
        ILocator padding = page.Locator("#tiles-out .filler");
        await Expect(padding).ToHaveCountAsync(2);
        await page.GetByLabel("Aantal bytes om in te pakken").FillAsync("6");
        await Expect(padding).ToHaveCountAsync(0);
        await Expect(page.Locator("#tiles-text")).ToHaveTextAsync("6 bytes worden 8 tekens, precies vol, zonder opvulling.");

        await Expect(page.Locator("#box-text")).Not.ToContainTextAsync("jip:geheim");
        await page.GetByRole(AriaRole.Button, new() { Name = "Maak open zonder sleutel" }).ClickAsync();
        await Expect(page.Locator("#box-text")).ToContainTextAsync("jip:geheim");
    }
}
