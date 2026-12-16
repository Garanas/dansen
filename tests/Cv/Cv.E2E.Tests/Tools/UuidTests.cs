using System.Text.RegularExpressions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Cv.E2E.Tests.Tools;

[TestClass]
public sealed class UuidTests
{
    [TestMethod]
    public async Task Makes_as_many_as_asked_in_the_shape_asked()
    {
        IPage page = await Site.OpenAsync("gereedschap/uuid");
        Assert.HasCount(5, await LinesAsync(page));

        await page.GetByLabel("Hoeveel").FillAsync("3");
        await page.GetByLabel("Hoofdletters").CheckAsync();
        await page.GetByLabel("Met { }").CheckAsync();

        string[] made = await LinesAsync(page);
        Assert.HasCount(3, made);
        Assert.AreEqual(3, made.Distinct().Count());
        Assert.IsTrue(made.All(id => Regex.IsMatch(id, "^\\{[0-9A-F]{8}-[0-9A-F]{4}-4[0-9A-F]{3}-[89AB][0-9A-F]{3}-[0-9A-F]{12}\\}$")), made[0]);
    }

    [TestMethod]
    public async Task Version_7_carries_the_time()
    {
        IPage page = await Site.OpenAsync("gereedschap/uuid");
        await page.Locator("#version").SelectOptionAsync("7");

        Guid made = Guid.Parse((await LinesAsync(page))[0]);
        Assert.AreEqual(7, made.Version);
        long time = Convert.ToInt64(made.ToString("N")[..12], 16);
        Assert.IsTrue(Math.Abs(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - time) < 60_000);
    }

    [TestMethod]
    public async Task The_story_takes_the_first_one_apart_and_fills_the_shelves()
    {
        IPage page = await Site.OpenAsync("gereedschap/uuid");
        string first = (await LinesAsync(page))[0];
        await Expect(page.Locator(".specimen")).ToHaveTextAsync(first);

        await page.GetByRole(AriaRole.Button, new() { Name = "Variant" }).ClickAsync();
        await Expect(page.Locator("[data-explains=variant]")).ToBeVisibleAsync();
        await Expect(page.Locator("[data-explains=start]")).ToBeHiddenAsync();

        await page.GetByRole(AriaRole.Button, new() { Name = "Zet er een boek bij" }).ClickAsync();
        await Expect(page.Locator("#moved-7")).ToHaveTextAsync("Achteraan gezet, niets verschoven.");
    }

    private static async Task<string[]> LinesAsync(IPage page) => (await page.Locator("#result").InnerTextAsync()).Split('\n');
}
