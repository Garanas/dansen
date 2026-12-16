using System.Net;
using System.Net.Http.Json;
using DanceVisualiser.Choreography.Api;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Sites.Api;
using Sites.Server;

namespace DanceVisualiser.Server.Tests;

/// <summary>The browser's defences the server sends along, and the sign-in's, outside Development.</summary>
[TestClass]
public sealed class SecurityTests
{
    private const string Password = "een-test-wachtwoord";

    private string dataPath = "";
    private WebApplicationFactory<Program> factory = null!;
    private readonly List<WebApplicationFactory<Program>> others = [];

    [TestInitialize]
    public void Start()
    {
        dataPath = Path.Combine(Path.GetTempPath(), "dansen-tests", Guid.NewGuid().ToString("N"));
        factory = Server(AdminPassword.Hash(Password));
    }

    /// <summary>A server on this test's data folder (database and cookie keys) with the given password.</summary>
    private WebApplicationFactory<Program> Server(string hash)
    {
        WebApplicationFactory<Program> server = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("Data:Path", dataPath);
            builder.UseSetting("Admin:PasswordHash", hash);
        });
        others.Add(server);
        return server;
    }

    [TestCleanup]
    public void Stop()
    {
        others.ForEach(f => f.Dispose());
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try
        {
            Directory.Delete(dataPath, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    private HttpClient Client() => factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

    [TestMethod]
    [DataRow(ApiRoutes.Health)]
    [DataRow(ApiRoutes.Catalog.Base)]
    [DataRow("/api/onbekend")]
    public async Task EveryResponseCarriesTheSecurityHeaders(string path)
    {
        HttpResponseMessage response = await Client().GetAsync(path);

        Assert.AreEqual(DansenSite.Site.ContentSecurityPolicy, Header(response, "Content-Security-Policy"));
        Assert.IsNull(Header(response, "Content-Security-Policy-Report-Only"));
        Assert.AreEqual("DENY", Header(response, "X-Frame-Options"));
        Assert.AreEqual("nosniff", Header(response, "X-Content-Type-Options"));
        Assert.AreEqual("strict-origin-when-cross-origin", Header(response, "Referrer-Policy"));
        Assert.AreEqual(SecurityHeaders.PermissionsPolicy, Header(response, "Permissions-Policy"));
    }

    [TestMethod]
    public void ThePolicyRefusesInlineScriptsAndFrames()
    {
        string script = DansenSite.Site.ContentSecurityPolicy.Split(';').Select(d => d.Trim()).Single(d => d.StartsWith("script-src "));
        Assert.IsFalse(script.Contains("'unsafe-inline'"), script);
        Assert.IsFalse(script.Contains("'unsafe-eval'"), script);
        StringAssert.Contains(DansenSite.Site.ContentSecurityPolicy, "frame-ancestors 'none'");
        StringAssert.Contains(DansenSite.Site.ContentSecurityPolicy, "object-src 'none'");
    }

    [TestMethod]
    public async Task TheSignInCookieIsHostOnlySecureAndStrict()
    {
        HttpResponseMessage response = await Client().PostAsJsonAsync(ApiRoutes.Auth.Login, new LoginInput(Password), ApiJson.Default.LoginInput);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);

        string cookie = response.Headers.GetValues("Set-Cookie").Single();
        StringAssert.StartsWith(cookie, "__Host-dansen.beheer=");
        StringAssert.Contains(cookie, "path=/");
        StringAssert.Contains(cookie, "secure");
        StringAssert.Contains(cookie, "samesite=strict");
        StringAssert.Contains(cookie, "httponly");
        Assert.IsFalse(cookie.Contains("domain=", StringComparison.OrdinalIgnoreCase), cookie);
    }

    [TestMethod]
    public async Task ANewPasswordSignsOutOldSessions()
    {
        HttpClient before = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = false });
        HttpResponseMessage login = await before.PostAsJsonAsync(ApiRoutes.Auth.Login, new LoginInput(Password), ApiJson.Default.LoginInput);
        string cookie = login.Headers.GetValues("Set-Cookie").Single().Split(';')[0];

        Assert.IsTrue((await Session(before, cookie)).IsAdmin, "the cookie works with the password it was made with");

        // The same data folder (and so the same cookie keys), another password: the old cookie no longer counts.
        HttpClient after = Server(AdminPassword.Hash("een-ander-wachtwoord")).CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = false });
        Assert.IsFalse((await Session(after, cookie)).IsAdmin);

        using HttpRequestMessage change = new(HttpMethod.Delete, ApiRoutes.Tips.For(1));
        change.Headers.Add("Cookie", cookie);
        Assert.AreEqual(HttpStatusCode.Unauthorized, (await after.SendAsync(change)).StatusCode);
    }

    [TestMethod]
    public async Task ANullWhereNoneIsAllowedIsABadRequest()
    {
        HttpClient client = Client();
        Assert.AreEqual(HttpStatusCode.OK, (await client.PostAsJsonAsync(ApiRoutes.Auth.Login, new LoginInput(Password), ApiJson.Default.LoginInput)).StatusCode);

        using StringContent body = new("""{"name":"Cursus","dance":"salsa-la","school":null,"description":""}""", System.Text.Encoding.UTF8, "application/json");
        HttpResponseMessage response = await client.PostAsync(ApiRoutes.Courses.Base, body);
        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static async Task<SessionDto> Session(HttpClient client, string cookie)
    {
        using HttpRequestMessage request = new(HttpMethod.Get, ApiRoutes.Auth.Session);
        request.Headers.Add("Cookie", cookie);
        HttpResponseMessage response = await client.SendAsync(request);
        return (await response.Content.ReadFromJsonAsync(ApiJson.Default.SessionDto))!;
    }

    [TestMethod]
    [DataRow("203.0.113.7", "203.0.113.7")]
    [DataRow("::ffff:203.0.113.7", "203.0.113.7")]
    [DataRow("2001:db8:1:2:aaaa:bbbb:cccc:dddd", "2001:db8:1:2::/64")]
    [DataRow("2001:db8:1:2::1", "2001:db8:1:2::/64")]
    public void TheRateLimitCountsIPv6PerNetwork(string address, string key) =>
        Assert.AreEqual(key, ClientAddress.PartitionKey(IPAddress.Parse(address)));

    /// <summary>The names the administrator's browser and the data folder already hold: another one signs them
    /// out, or leaves the older database copies behind.</summary>
    [TestMethod]
    public async Task TheSessionCookieKeepsItsName()
    {
        Assert.AreEqual("dansen", DansenSite.Site.Name);
        HttpResponseMessage login = await Client().PostAsJsonAsync(ApiRoutes.Auth.Login, new LoginInput(Password), ApiJson.Default.LoginInput);
        StringAssert.StartsWith(Header(login, "Set-Cookie"), "__Host-dansen.beheer=");
    }

    [TestMethod]
    public void TheDevelopmentPasswordIsRefusedOutsideDevelopment()
    {
        WebApplicationFactory<Program> server = Server(AdminPassword.Hash(DansenSite.Site.DevelopmentPassword));
        InvalidOperationException problem = Assert.ThrowsException<InvalidOperationException>(() => server.CreateClient());
        StringAssert.Contains(problem.Message, "development password");
    }

    [TestMethod]
    public void TheDevelopmentSettingsAreNotPublished()
    {
        string project = File.ReadAllText(Path.Combine(RepositoryRoot(), "src", "Dansen", "DanceVisualiser.Server", "DanceVisualiser.Server.csproj"));
        StringAssert.Contains(project, "<Content Update=\"appsettings.Development.json\" CopyToPublishDirectory=\"Never\" />");
    }

    private static string RepositoryRoot()
    {
        for (DirectoryInfo? dir = new(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "src", "Dansen", "content", "dances.yaml")))
            {
                return dir.FullName;
            }
        }

        throw new DirectoryNotFoundException("The repository root (src/Dansen/content/dances.yaml) was not found.");
    }

    private static string? Header(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues(name, out IEnumerable<string>? values) || response.Content.Headers.TryGetValues(name, out values)
            ? string.Join(", ", values)
            : null;
}
