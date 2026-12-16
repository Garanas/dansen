using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using Sites.Server;

namespace Koken.E2E.Tests;

/// <summary>The whole site once for all end-to-end tests: the server on a free port (Kestrel, Development, with
/// the example recipes in a fresh data folder) and a headless Chromium.</summary>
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

        dataPath = Path.Combine(Path.GetTempPath(), "koken-e2e", Guid.NewGuid().ToString("N"));
        factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("Data:Path", dataPath);
            builder.UseSetting("Data:SampleRecipes", "true");
            builder.UseSetting("Admin:PasswordHash", AdminPassword.Hash(Password));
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
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try
        {
            Directory.Delete(dataPath, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    /// <summary>A new browser of its own (no shared cookies or storage), the size of a phone, Dutch.</summary>
    public static async Task<IPage> OpenAsync(string path = "", string? baseUrl = null)
    {
        baseUrl ??= BaseUrl;
        IBrowserContext context = await Browser.NewContextAsync(new BrowserNewContextOptions
        {
            BaseURL = baseUrl,
            Locale = "nl-NL",
            ViewportSize = new ViewportSize { Width = 390, Height = 844 },
        });
        IPage page = await context.NewPageAsync();
        await page.GotoAsync(baseUrl + "/" + path.TrimStart('/'));
        return page;
    }

    /// <summary>Opens a page of Beheer signed in as the administrator.</summary>
    public static async Task<IPage> AdminAsync(string path = "beheer")
    {
        IPage page = await OpenAsync(path);
        await SignInAsync(page);
        return page;
    }

    /// <summary>A page never scrolls sideways on a phone; a wide table scrolls in its own frame.</summary>
    public static async Task FitsAsync(IPage page)
    {
        int wider = await page.EvaluateAsync<int>("document.documentElement.scrollWidth - innerWidth");
        Assert.IsTrue(wider <= 0, $"{page.Url} is {wider} pixels breder dan een telefoon.");
    }

    public static async Task SignInAsync(IPage page)
    {
        await page.GetByLabel("Wachtwoord").FillAsync(Password);
        await page.GetByRole(AriaRole.Button, new() { Name = "Inloggen" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Uitloggen" }).WaitForAsync();
    }
}
