using DanceVisualiser.Choreography.Api;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DanceVisualiser.Server.Tests;

/// <summary>The browser's defences the server sends along, outside Development.</summary>
[TestClass]
public sealed class SecurityTests
{
    private string dataPath = "";
    private WebApplicationFactory<Program> factory = null!;

    [TestInitialize]
    public void Start()
    {
        dataPath = Path.Combine(Path.GetTempPath(), "dansen-tests", Guid.NewGuid().ToString("N"));
        factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("Data:Path", dataPath);
        });
    }

    [TestCleanup]
    public void Stop()
    {
        factory.Dispose();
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

        Assert.AreEqual(SecurityHeaders.ContentSecurityPolicy, Header(response, "Content-Security-Policy"));
        Assert.IsNull(Header(response, "Content-Security-Policy-Report-Only"));
        Assert.AreEqual("DENY", Header(response, "X-Frame-Options"));
        Assert.AreEqual("nosniff", Header(response, "X-Content-Type-Options"));
        Assert.AreEqual("strict-origin-when-cross-origin", Header(response, "Referrer-Policy"));
        Assert.AreEqual(SecurityHeaders.PermissionsPolicy, Header(response, "Permissions-Policy"));
    }

    [TestMethod]
    public void ThePolicyRefusesInlineScriptsAndFrames()
    {
        string script = SecurityHeaders.ContentSecurityPolicy.Split(';').Select(d => d.Trim()).Single(d => d.StartsWith("script-src "));
        Assert.IsFalse(script.Contains("'unsafe-inline'"), script);
        Assert.IsFalse(script.Contains("'unsafe-eval'"), script);
        StringAssert.Contains(SecurityHeaders.ContentSecurityPolicy, "frame-ancestors 'none'");
        StringAssert.Contains(SecurityHeaders.ContentSecurityPolicy, "object-src 'none'");
    }

    private static string? Header(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues(name, out IEnumerable<string>? values) || response.Content.Headers.TryGetValues(name, out values)
            ? string.Join(", ", values)
            : null;
}
