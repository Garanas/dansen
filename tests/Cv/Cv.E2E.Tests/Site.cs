using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace Cv.E2E.Tests;

/// <summary>The whole site once for all end-to-end tests: the server on a free port, as in production (so the
/// Content-Security-Policy really blocks), and a headless Chromium.</summary>
[TestClass]
public static class Site
{
    private static WebApplicationFactory<Program>? factory;
    private static IPlaywright? playwright;

    public static string BaseUrl { get; private set; } = "";

    public static IBrowser Browser { get; private set; } = null!;

    [AssemblyInitialize]
    public static async Task StartAsync(TestContext _)
    {
        // Downloads Chromium the first time (into the user's Playwright folder); a quick check after that.
        int installed = Microsoft.Playwright.Program.Main(["install", "chromium"]);
        Assert.AreEqual(0, installed, "Playwright kon Chromium niet installeren.");

        factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            // Outside Development the server finds wwwroot only when asked; a published site has it beside it.
            builder.UseStaticWebAssets();
            // The posts of the tests, and GitHub without the internet.
            FakeGitHub.Use(builder, new FakeGitHub());
        });
        // Not UseKestrel(0): that takes port 5000, and the sites' tests run at the same time.
        factory.UseKestrel(options => options.Listen(System.Net.IPAddress.Loopback, 0));
        factory.StartServer();
        BaseUrl = factory.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses
            .First(a => a.StartsWith("http://", StringComparison.Ordinal)).Replace("127.0.0.1", "localhost", StringComparison.Ordinal);

        playwright = await Microsoft.Playwright.Playwright.CreateAsync();
        // Expect waits this long for what should appear. Five seconds, the default, is short for a busy build server.
        Assertions.SetDefaultExpectTimeout(15_000);
        Browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Headless = true });
    }

    /// <summary>After every test: pages left open keep running, and slow down all the tests after it.</summary>
    [GlobalTestCleanup]
    public static async Task CloseAsync(TestContext _)
    {
        foreach (IBrowserContext context in Browser.Contexts.ToArray())
        {
            await context.CloseAsync();
        }
    }

    [AssemblyCleanup]
    public static async Task StopAsync()
    {
        if (Browser is not null)
        {
            await Browser.DisposeAsync();
        }

        playwright?.Dispose();
        factory?.Dispose();
    }

    /// <summary>A new browser of its own, the size of a phone, Dutch. Whatever goes wrong on the page (an error, a
    /// file that is missing or that the policy blocks) ends up in <paramref name="problems"/>.</summary>
    public static async Task<IPage> OpenAsync(string path = "", List<string>? problems = null, BrowserNewContextOptions? options = null)
    {
        options ??= new BrowserNewContextOptions();
        options.BaseURL = BaseUrl;
        options.Locale ??= "nl-NL";
        options.TimezoneId ??= "Europe/Amsterdam";
        options.ViewportSize ??= new ViewportSize { Width = 390, Height = 844 };
        IBrowserContext context = await Browser.NewContextAsync(options);
        IPage page = await context.NewPageAsync();
        page.PageError += (_, error) => problems?.Add(error);
        page.Console += (_, message) =>
        {
            if (message.Type is "error" or "warning")
            {
                problems?.Add(message.Text);
            }
        };
        await page.GotoAsync(BaseUrl + "/" + path.TrimStart('/'));
        return page;
    }

    /// <summary>A page never scrolls sideways on a phone; a wide table scrolls in its own frame.</summary>
    public static async Task FitsAsync(IPage page)
    {
        int wider = await page.EvaluateAsync<int>("document.documentElement.scrollWidth - innerWidth");
        Assert.IsTrue(wider <= 0, $"{page.Url} is {wider} pixels breder dan een telefoon.");
    }
}
