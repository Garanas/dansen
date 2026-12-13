using DanceVisualiser.Server;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace DanceVisualiser.E2E.Tests;

/// <summary>The whole site once for all end-to-end tests: the server on a free port (Kestrel, Development,
/// with the example lessons in a fresh data folder) and a headless Chromium.</summary>
[TestClass]
public static class Site
{
    public const string Password = "een-e2e-wachtwoord";

    private static WebApplicationFactory<Program>? factory;
    private static IPlaywright? playwright;
    private static string dataPath = "";

    public static string BaseUrl { get; private set; } = "";

    public static IBrowser Browser { get; private set; } = null!;

    [AssemblyInitialize]
    public static async Task StartAsync(TestContext _)
    {
        // Downloads Chromium the first time (into the user's Playwright folder); a quick check after that.
        int installed = Microsoft.Playwright.Program.Main(["install", "chromium"]);
        Assert.AreEqual(0, installed, "Playwright kon Chromium niet installeren.");

        dataPath = Path.Combine(Path.GetTempPath(), "dansen-e2e", Guid.NewGuid().ToString("N"));
        factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("Data:Path", dataPath);
            builder.UseSetting("Data:SampleLessons", "true");
            builder.UseSetting("Admin:PasswordHash", AdminPassword.Hash(Password));
        });
        factory.UseKestrel(0);
        factory.StartServer();
        BaseUrl = factory.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses
            .First(a => a.StartsWith("http://", StringComparison.Ordinal)).Replace("127.0.0.1", "localhost", StringComparison.Ordinal);

        playwright = await Microsoft.Playwright.Playwright.CreateAsync();
        Browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
        {
            Headless = true,
            // A date field orders its parts by the browser's own language (dd-mm-jjjj in Dutch), not by the page's
            // locale: --lang sets it on Windows, LANGUAGE on Linux. The date tests find the day part either way.
            Args = ["--lang=nl-NL"],
            Env = new Dictionary<string, string> { ["LANGUAGE"] = "nl_NL", ["LANG"] = "nl_NL.UTF-8" },
        });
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
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try
        {
            Directory.Delete(dataPath, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    /// <summary>A new browser tab of its own (no shared cookies), 1440×900, Dutch.</summary>
    public static async Task<IPage> OpenAsync(string path = "")
    {
        IBrowserContext context = await Browser.NewContextAsync(new BrowserNewContextOptions
        {
            BaseURL = BaseUrl,
            Locale = "nl-NL",
            ViewportSize = new ViewportSize { Width = 1440, Height = 900 },
        });
        IPage page = await context.NewPageAsync();
        await page.GotoAsync(BaseUrl + "/" + path.TrimStart('/'));
        return page;
    }

    /// <summary>The input, select or text area of a form field by its label (label.field, span + control). A select's
    /// accessible name also holds its chosen option, so GetByLabel cannot find it exactly.</summary>
    public static ILocator Field(IPage page, string label) =>
        page.Locator($"label.field:has(> span:text-is(\"{label}\")) :is(input, select, textarea)");

    /// <summary>Opens /beheer (or a part of it) signed in as the administrator.</summary>
    public static async Task<IPage> AdminAsync(string part = "")
    {
        IPage page = await OpenAsync("beheer");
        await page.GetByLabel("Wachtwoord").FillAsync(Password);
        await page.GetByRole(AriaRole.Button, new() { Name = "Inloggen" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Uitloggen" }).WaitForAsync();
        if (part.Length > 0)
        {
            await page.GotoAsync($"{BaseUrl}/beheer?deel={part}");
            await page.GetByRole(AriaRole.Button, new() { Name = "Uitloggen" }).WaitForAsync();
        }

        return page;
    }
}
