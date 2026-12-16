using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Koken.E2E.Tests;

/// <summary>Koken as it goes live: published, trimmed, with the service worker that keeps it on the phone (while
/// developing that one does nothing) and the content security policy enforced. Publishing takes about a minute.</summary>
[TestClass]
public sealed class OfflineTests
{
    private static readonly string Folder = Path.Combine(Path.GetTempPath(), "koken-e2e", "pub-" + Guid.NewGuid().ToString("N"));
    private static string baseUrl = "";
    private static Process? server;

    [ClassInitialize]
    public static async Task Publish(TestContext _)
    {
        string root = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(root, "DanceVisualiser.slnx")))
        {
            root = Path.GetDirectoryName(root)!;
        }

        Directory.CreateDirectory(Folder);
        using (Process publish = Run(root, "publish", "src/Koken/Koken.Server", "-c", "Release", "-o", Path.Combine(Folder, "app"), "-nodeReuse:false"))
        {
            Task<string> output = publish.StandardOutput.ReadToEndAsync();
            await publish.WaitForExitAsync();
            Assert.AreEqual(0, publish.ExitCode, await output);
        }

        using (TcpListener free = new(IPAddress.Loopback, 0))
        {
            free.Start();
            baseUrl = $"http://localhost:{((IPEndPoint)free.LocalEndpoint).Port}";
        }

        await StartAsync();
    }

    private static async Task StartAsync(params string[] settings)
    {
        server = Run(Path.Combine(Folder, "app"), ["Koken.Server.dll", "--environment", "Testing", "--urls", baseUrl,
            "--Data:Path", Path.Combine(Folder, "data"), "--Data:SampleRecipes", "true", .. settings]);
        server.BeginOutputReadLine();
        using HttpClient http = new();
        for (int i = 0; ; i++)
        {
            try
            {
                await http.GetStringAsync(baseUrl + "/healthz");
                return;
            }
            catch (HttpRequestException) when (i < 60)
            {
                await Task.Delay(500);
            }
        }
    }

    private static Process Run(string folder, params string[] arguments)
    {
        ProcessStartInfo start = new("dotnet", arguments) { WorkingDirectory = folder, RedirectStandardOutput = true, UseShellExecute = false };
        // Of the test run itself: a build of its own must not take over where it builds or which SDK parts it loads.
        foreach (string name in start.Environment.Keys.Where(k => k.StartsWith("MSBuild", StringComparison.OrdinalIgnoreCase)).ToList())
        {
            start.Environment.Remove(name);
        }

        return Process.Start(start)!;
    }

    private static void StopServer()
    {
        if (server is not null)
        {
            server.Kill();
            server.WaitForExit();
            server.Dispose();
            server = null;
        }
    }

    [ClassCleanup]
    public static void Stop()
    {
        StopServer();
        try
        {
            Directory.Delete(Folder, recursive: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }

    /// <summary>Waits until the whole app is on the device.</summary>
    private static Task KeptAsync(IPage page) => page.EvaluateAsync("navigator.serviceWorker.ready.then(() => undefined)");

    [TestMethod]
    public async Task TheListWorksInAShopWithoutReception()
    {
        IPage page = await Site.OpenAsync("", baseUrl);
        List<string> errors = [];
        page.PageError += (_, error) => errors.Add(error);
        await KeptAsync(page);
        await ShoppingTests.AddRecipeAsync(page, "boerenkoolstamppot", baseUrl);
        // What the worker fetches for later.
        await page.WaitForFunctionAsync("async () => (await (await caches.open('koken-gegevens-v1')).keys()).length >= 4");

        await page.Context.SetOfflineAsync(true);
        await page.GotoAsync(baseUrl + "/lijst");
        ILocator potatoes = ShoppingTests.Thing(page, "1,2 kg aardappelen");
        await potatoes.CheckAsync();
        // Understood as the milk of the recipe: the ingredients and units are there too.
        await ShoppingTests.TypeAsync(page, "2 l melk");
        await Expect(ShoppingTests.Thing(page, "2,15 l melk")).ToBeVisibleAsync();
        await page.ReloadAsync();
        await Expect(potatoes).ToBeCheckedAsync();

        await page.Locator(".item").Filter(new() { HasText = "boerenkool" }).First.GetByRole(AriaRole.Link).ClickAsync();
        await Expect(page.GetByText("Zo maak je het")).ToBeVisibleAsync();
        await page.GotoAsync(baseUrl + "/");
        await Expect(page.Locator(".recipe-card").First).ToBeVisibleAsync();
        // Not seen before, so not there: said in words, not by the browser's dinosaur.
        await page.GotoAsync(baseUrl + "/recepten/hummus");
        await Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Geen verbinding");
        Assert.AreEqual(0, errors.Count, string.Join('\n', errors));
    }

    [TestMethod]
    public async Task ANewVersionIsThereOnTheNextVisit()
    {
        IPage page = await Site.OpenAsync("lijst", baseUrl);
        await KeptAsync(page);
        await ShoppingTests.TypeAsync(page, "brood");
        await Release("twee");

        // This visit still runs the version on the phone, and fetches the new one.
        await page.ReloadAsync();
        await Expect(ShoppingTests.Thing(page, "brood")).ToBeVisibleAsync();
        await page.WaitForFunctionAsync("async () => !!(await navigator.serviceWorker.getRegistration()).waiting");
        Assert.AreEqual("Kokkerellen", await ShortNameAsync(page));

        await page.ReloadAsync();
        await page.WaitForFunctionAsync("async () => (await (await fetch('manifest.webmanifest')).json()).short_name === 'twee'");
        await Expect(ShoppingTests.Thing(page, "brood")).ToBeVisibleAsync();
        Assert.AreEqual(1, await page.EvaluateAsync<int>("caches.keys().then(keys => keys.filter(k => k.startsWith('koken-app-')).length)"));
    }

    [TestMethod]
    public async Task APhoneThatKeptTheOldAddressGoesToTheNewOne()
    {
        string old = baseUrl.Replace("localhost", "oud.localhost");
        IPage page = await Site.OpenAsync("lijst", old);
        await KeptAsync(page);
        StopServer();
        await StartAsync("--Moved:From", "oud.localhost", "--Moved:To", baseUrl);

        // The page still comes from the phone; then its worker is replaced, and what follows the # comes along.
        await page.GotoAsync(old + "/lijst?van=oud#deel");
        await page.WaitForURLAsync(baseUrl + "/lijst?van=oud#deel");
        await Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Boodschappen");
        // From now on it is an ordinary redirect.
        await page.GotoAsync(old + "/recepten/hummus");
        await Expect(page).ToHaveURLAsync(baseUrl + "/recepten/hummus");
        await Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Hummus");
    }

    private static Task<string> ShortNameAsync(IPage page) => page.EvaluateAsync<string>("fetch('manifest.webmanifest').then(r => r.json()).then(m => m.short_name)");

    /// <summary>What a new image does: a file with other content, and a list of files that says so.</summary>
    private static async Task Release(string name)
    {
        string root = Path.Combine(Folder, "app", "wwwroot"), file = Path.Combine(root, "manifest.webmanifest"), list = Path.Combine(root, "service-worker-assets.js");
        string before = Hash(await File.ReadAllBytesAsync(file));
        await File.WriteAllTextAsync(file, (await File.ReadAllTextAsync(file)).Replace("\"short_name\": \"Kokkerellen\"", $"\"short_name\": \"{name}\""));
        string assets = await File.ReadAllTextAsync(list);
        StringAssert.Contains(assets.Replace("\\/", "/").Replace("\\u002B", "+"), before);
        assets = assets.Replace("\\/", "/").Replace("\\u002B", "+").Replace(before, Hash(await File.ReadAllBytesAsync(file)));
        await File.WriteAllTextAsync(list, new Regex("\"version\": \"[^\"]+\"").Replace(assets, $"\"version\": \"{name}\"", 1));

        static string Hash(byte[] content) => "sha256-" + Convert.ToBase64String(SHA256.HashData(content));
    }
}
