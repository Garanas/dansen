using Cv.Server.Tools;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Cv.E2E.Tests;

[TestClass]
public sealed class PageTests
{
    public static IEnumerable<object[]> Pages => ToolCatalog.All.Select(tool => new object[] { $"gereedschap/{tool.Slug}" }).Prepend(["gereedschap"]).Prepend([""])
        .Append(["blog"]).Append(["blog/brood-bakken"]);

    [TestMethod]
    [DynamicData(nameof(Pages))]
    public async Task Opens_without_problems_and_fits_a_phone_and_a_desktop(string path)
    {
        List<string> problems = [];
        IPage page = await Site.OpenAsync(path, problems);
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await Site.FitsAsync(page);
        await page.SetViewportSizeAsync(1280, 900);
        await Site.FitsAsync(page);

        string[] doubles = await page.EvaluateAsync<string[]>(
            "(ids => ids.filter((id, i) => ids.indexOf(id) !== i))([...document.querySelectorAll('[id]')].map(e => e.id))");
        Assert.IsEmpty(doubles, $"Dubbele id's: {string.Join(", ", doubles)}");
        Assert.IsEmpty(problems, string.Join("\n", problems));
    }

    [TestMethod]
    public async Task With_reduced_motion_nothing_moves_and_the_train_is_in_view()
    {
        IPage page = await Site.OpenAsync("", options: new() { ReducedMotion = ReducedMotion.Reduce });
        Assert.AreEqual(0, await page.EvaluateAsync<int>("document.getAnimations().length"));
        LocatorBoundingBoxResult train = (await page.Locator(".town .train").BoundingBoxAsync())!;
        Assert.IsTrue(train.X is >= 0 and < 60, $"De trein staat op {train.X}.");
    }

    [TestMethod]
    public async Task On_a_phone_the_title_stands_beside_the_photo()
    {
        IPage page = await Site.OpenAsync();
        foreach (int width in new[] { 320, 390, 600 })
        {
            await page.SetViewportSizeAsync(width, 800);
            LocatorBoundingBoxResult photo = (await page.Locator(".portrait").BoundingBoxAsync())!;
            LocatorBoundingBoxResult title = (await page.Locator("h1").BoundingBoxAsync())!;
            Assert.IsTrue(title.X >= photo.X + photo.Width && title.Y < photo.Y + photo.Height, $"De titel staat niet naast de foto bij {width}px.");
            Assert.IsTrue(await page.EvaluateAsync<bool>("(h => h.scrollWidth <= h.clientWidth)(document.querySelector('h1'))"), $"De titel past niet bij {width}px.");
        }
    }

    [TestMethod]
    public async Task The_train_in_the_footer_rides_from_right_to_left()
    {
        IPage page = await Site.OpenAsync();
        float[] places = await page.EvaluateAsync<float[]>("""
            () => {
              const train = document.querySelector(".skyline .train-back");
              const [ride] = train.getAnimations();
              ride.pause();
              return [0, 9000, 18200].map(time => { ride.currentTime = time; return train.getBoundingClientRect().left; });
            }
            """);
        Assert.IsTrue(places[0] > places[1] && places[1] > places[2], string.Join(", ", places));
    }

    [TestMethod]
    public async Task A_post_reads_in_the_house_style_and_copies_its_code()
    {
        IPage page = await Site.OpenAsync("blog/brood-bakken", options: new() { Permissions = ["clipboard-read", "clipboard-write"] });

        // The text in one column, in the house style's size, also beside the table of contents (desktop); the code
        // scrolls in its own frame rather than the page (phone).
        Assert.AreEqual("17px", await page.EvaluateAsync<string>("getComputedStyle(document.querySelector('.story > p')).fontSize"));
        await page.SetViewportSizeAsync(1280, 900);
        float[] lefts = await page.EvaluateAsync<float[]>("['.story > p', '.story > h2', '.story > .code-block'].map(s => document.querySelector(s).getBoundingClientRect().left)");
        Assert.IsTrue(lefts.Distinct().Count() == 1 && lefts[0] > 400 && lefts[0] < 560, string.Join(", ", lefts));
        await Expect(page.Locator(".toc-side")).ToBeVisibleAsync();
        await Expect(page.Locator(".main-nav a[aria-current]")).ToHaveTextAsync("Blog");

        ILocator copy = page.Locator("[data-copy=code-1]");
        await copy.ClickAsync();
        await Expect(copy).ToHaveTextAsync("Gekopieerd");
        Assert.AreEqual("public int Gram { get; init; } = 500; // <meel>", await page.EvaluateAsync<string>("navigator.clipboard.readText()"));
    }

    [TestMethod]
    public async Task Light_and_dark_is_remembered()
    {
        IPage page = await Site.OpenAsync();
        await Expect(page.Locator("html")).ToHaveAttributeAsync("data-mode", "light");
        await page.GetByRole(AriaRole.Button, new() { Name = "Wissel licht en donker" }).ClickAsync();
        await page.GotoAsync(Site.BaseUrl + "/gereedschap");
        await Expect(page.Locator("html")).ToHaveAttributeAsync("data-mode", "dark");
    }

    [TestMethod]
    public async Task Finds_a_tool_by_another_word()
    {
        IPage page = await Site.OpenAsync("gereedschap");
        await page.GetByLabel("Zoek gereedschap").FillAsync("guid");
        await Expect(page.Locator("[data-tool]:visible")).ToHaveCountAsync(1);
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "UUID maken" })).ToBeVisibleAsync();
        await page.GetByLabel("Zoek gereedschap").FillAsync("fiets");
        await Expect(page.GetByText("Geen gereedschap gevonden.")).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task The_cv_prints_on_two_pages_at_most()
    {
        IPage page = await Site.OpenAsync();
        byte[] pdf = await page.PdfAsync(new() { PreferCSSPageSize = true });
        StringAssert.Matches(System.Text.Encoding.Latin1.GetString(pdf), new("/Count [12]\\b"));
    }
}
