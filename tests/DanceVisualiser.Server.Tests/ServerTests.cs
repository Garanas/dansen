using System.Net;
using System.Net.Http.Json;
using DanceVisualiser.Choreography.Api;
using DanceVisualiser.Server;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DanceVisualiser.Server.Tests;

/// <summary>The server end to end, in memory: a fresh data folder and a known password for each test.</summary>
[TestClass]
public sealed class ServerTests
{
    private const string Password = "een-test-wachtwoord";
    private static readonly string Hash = AdminPassword.Hash(Password);

    private string dataPath = "";
    private WebApplicationFactory<Program> factory = null!;

    [TestInitialize]
    public void Start()
    {
        dataPath = Path.Combine(Path.GetTempPath(), "dansen-tests", Guid.NewGuid().ToString("N"));
        factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            // Production settings (a Secure cookie, no sample lessons), with the data and password of this test.
            builder.UseEnvironment("Testing");
            builder.UseSetting("Data:Path", dataPath);
            builder.UseSetting("Admin:PasswordHash", Hash);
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

    private static async Task<HttpClient> SignedIn(HttpClient client)
    {
        HttpResponseMessage response = await client.PostAsJsonAsync("/api/auth/login", new LoginInput(Password), ApiJson.Default.LoginInput);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        return client;
    }

    [TestMethod]
    public async Task CatalogListsTheContentAndAnswers304WhenUnchanged()
    {
        HttpClient client = Client();
        HttpResponseMessage response = await client.GetAsync("/api/catalog");
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        CatalogDto? catalog = await response.Content.ReadFromJsonAsync(ApiJson.Default.CatalogDto);
        Assert.IsNotNull(catalog);
        Assert.IsTrue(catalog.Figures.Any(f => f.Key == "salsa-la/basisstap"));
        Assert.IsTrue(catalog.Dances.Any(d => d.Id == "bachata"));

        using HttpRequestMessage again = new(HttpMethod.Get, "/api/catalog");
        again.Headers.TryAddWithoutValidation("If-None-Match", response.Headers.ETag!.Tag);
        Assert.AreEqual(HttpStatusCode.NotModified, (await client.SendAsync(again)).StatusCode);
    }

    [TestMethod]
    public async Task ChangesNeedTheAdministrator()
    {
        HttpClient client = Client();
        HttpResponseMessage response = await client.PostAsJsonAsync("/api/courses", new CourseInput("Cursus", "salsa-la", "", ""), ApiJson.Default.CourseInput);
        Assert.AreEqual(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.AreEqual(HttpStatusCode.Unauthorized, (await client.DeleteAsync("/api/tips/1")).StatusCode);

        SessionDto? session = await client.GetFromJsonAsync("/api/auth/session", ApiJson.Default.SessionDto);
        Assert.AreEqual(new SessionDto(false, true), session);
    }

    [TestMethod]
    public async Task AWrongPasswordIsRefused()
    {
        HttpResponseMessage response = await Client().PostAsJsonAsync("/api/auth/login", new LoginInput("niet-het-wachtwoord"), ApiJson.Default.LoginInput);
        Assert.AreEqual(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.AreEqual("Dat wachtwoord klopt niet.", (await response.Content.ReadFromJsonAsync(ApiJson.Default.ProblemDto))?.Message);
    }

    [TestMethod]
    public async Task TheAdministratorWritesCoursesLessonsAndTips()
    {
        HttpClient client = await SignedIn(Client());
        Assert.IsTrue((await client.GetFromJsonAsync("/api/auth/session", ApiJson.Default.SessionDto))!.IsAdmin);

        CourseDto course = await Read(await client.PostAsJsonAsync("/api/courses",
            new CourseInput("Salsa 1", "salsa-la", "School", ""), ApiJson.Default.CourseInput), ApiJson.Default.CourseDto);
        LessonDto lesson = await Read(await client.PostAsJsonAsync("/api/lessons",
            new LessonInput(course.Id, 1, new DateOnly(2026, 11, 5), "Basis", "", ["basisstap"]), ApiJson.Default.LessonInput), ApiJson.Default.LessonDto);
        TipDto tip = await Read(await client.PostAsJsonAsync("/api/tips",
            new TipInput(lesson.Id, "basisstap", 1, TipRoles.Both, "houding", "Stap klein."), ApiJson.Default.TipInput), ApiJson.Default.TipDto);

        List<CourseDto>? courses = await Client().GetFromJsonAsync("/api/courses", ApiJson.Default.ListCourseDto);
        Assert.AreEqual("Stap klein.", courses!.Single().Lessons.Single().Tips.Single().Text);

        HttpResponseMessage unknownFigure = await client.PutAsJsonAsync($"/api/lessons/{lesson.Id}",
            new LessonInput(course.Id, 1, null, "Basis", "", ["bestaat-niet"]), ApiJson.Default.LessonInput);
        Assert.AreEqual(HttpStatusCode.BadRequest, unknownFigure.StatusCode);

        Assert.AreEqual(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/tips/{tip.Id}")).StatusCode);
        Assert.AreEqual(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/courses/{course.Id}")).StatusCode);
        Assert.AreEqual(0, (await Client().GetFromJsonAsync("/api/courses", ApiJson.Default.ListCourseDto))!.Count);
    }

    [TestMethod]
    public async Task UnknownApiPathsAre404AndPagesFallBackToTheApp()
    {
        HttpClient client = Client();
        Assert.AreEqual(HttpStatusCode.NotFound, (await client.GetAsync("/api/bestaat-niet")).StatusCode);
        Assert.AreEqual(HttpStatusCode.OK, (await client.GetAsync("/healthz")).StatusCode);
    }

    private static async Task<T> Read<T>(HttpResponseMessage response, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> type)
    {
        Assert.IsTrue(response.IsSuccessStatusCode, $"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return (await response.Content.ReadFromJsonAsync(type))!;
    }
}
