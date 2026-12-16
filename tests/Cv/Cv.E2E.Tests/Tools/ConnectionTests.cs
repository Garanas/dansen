using System.Net;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Cv.E2E.Tests.Tools;

[TestClass]
public sealed class ConnectionTests
{
    [TestMethod]
    public async Task Shows_the_address_the_server_saw_and_what_the_browser_tells()
    {
        IPage page = await Site.OpenAsync("gereedschap/mijn-ip");

        // The tests visit from this computer itself.
        string address = (await page.Locator("#address").InnerTextAsync()).Trim();
        Assert.IsTrue(IPAddress.TryParse(address, out IPAddress? parsed) && IPAddress.IsLoopback(parsed), address);
        await Expect(page.GetByText("Dit adres hoort bij je eigen computer")).ToBeVisibleAsync();

        // What the browser sent, as the server got it, in the form and in the story.
        string agent = await page.EvaluateAsync<string>("navigator.userAgent");
        await Expect(page.Locator("#server-facts")).ToContainTextAsync(agent);
        await Expect(page.Locator(".facts-list.headers")).ToContainTextAsync("User-Agent");

        // What only the page can ask the browser.
        await Expect(page.Locator("#browser-facts")).ToContainTextAsync("Tijdzone");
        await Expect(page.Locator("#browser-facts")).ToContainTextAsync("Scherm");
        await Expect(page.Locator("#fingerprint-count")).ToContainTextAsync("Deze pagina vroeg net");
    }

    [TestMethod]
    public async Task Is_never_kept_by_a_cache()
    {
        IPage page = await Site.OpenAsync();
        IResponse response = (await page.GotoAsync(Site.BaseUrl + "/gereedschap/mijn-ip"))!;
        Assert.AreEqual("no-store", await response.HeaderValueAsync("cache-control"));
    }
}
