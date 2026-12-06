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
        HttpResponseMessage response = await client.PostAsJsonAsync(ApiRoutes.Auth.Login, new LoginInput(Password), ApiJson.Default.LoginInput);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        return client;
    }

    [TestMethod]
    public async Task CatalogListsTheContentAndAnswers304WhenUnchanged()
    {
        HttpClient client = Client();
        HttpResponseMessage response = await client.GetAsync(ApiRoutes.Catalog.Base);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        CatalogDto? catalog = await response.Content.ReadFromJsonAsync(ApiJson.Default.CatalogDto);
        Assert.IsNotNull(catalog);
        Assert.IsTrue(catalog.Figures.Any(f => f.Key == "salsa-la/basisstap"));
        Assert.IsTrue(catalog.Dances.Any(d => d.Id == "bachata"));

        using HttpRequestMessage again = new(HttpMethod.Get, ApiRoutes.Catalog.Base);
        again.Headers.TryAddWithoutValidation("If-None-Match", response.Headers.ETag!.Tag);
        Assert.AreEqual(HttpStatusCode.NotModified, (await client.SendAsync(again)).StatusCode);
    }

    [TestMethod]
    public async Task ChangesNeedTheAdministrator()
    {
        HttpClient client = Client();
        HttpResponseMessage response = await client.PostAsJsonAsync(ApiRoutes.Courses.Base, new CourseInput("Cursus", "salsa-la", "", ""), ApiJson.Default.CourseInput);
        Assert.AreEqual(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.AreEqual(HttpStatusCode.Unauthorized, (await client.DeleteAsync(ApiRoutes.Tips.For(1))).StatusCode);

        SessionDto? session = await client.GetFromJsonAsync(ApiRoutes.Auth.Session, ApiJson.Default.SessionDto);
        Assert.AreEqual(new SessionDto(false, true), session);
    }

    [TestMethod]
    public async Task AWrongPasswordIsRefused()
    {
        HttpResponseMessage response = await Client().PostAsJsonAsync(ApiRoutes.Auth.Login, new LoginInput("niet-het-wachtwoord"), ApiJson.Default.LoginInput);
        Assert.AreEqual(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.AreEqual("Dat wachtwoord klopt niet.", (await response.Content.ReadFromJsonAsync(ApiJson.Default.ProblemDto))?.Message);
    }

    [TestMethod]
    public async Task TheAdministratorWritesCoursesLessonsAndTips()
    {
        HttpClient client = await SignedIn(Client());
        Assert.IsTrue((await client.GetFromJsonAsync(ApiRoutes.Auth.Session, ApiJson.Default.SessionDto))!.IsAdmin);

        CourseDto course = await Read(await client.PostAsJsonAsync(ApiRoutes.Courses.Base,
            new CourseInput("Salsa 1", "salsa-la", "School", ""), ApiJson.Default.CourseInput), ApiJson.Default.CourseDto);
        LessonDto lesson = await Read(await client.PostAsJsonAsync(ApiRoutes.Lessons.Base,
            new LessonInput(course.Id, 1, new DateOnly(2026, 11, 5), "Basis", "", ["basisstap"]), ApiJson.Default.LessonInput), ApiJson.Default.LessonDto);
        TipDto tip = await Read(await client.PostAsJsonAsync(ApiRoutes.Tips.Base,
            new TipInput(lesson.Id, "basisstap", 1, TipRoles.Both, "houding", "Stap klein."), ApiJson.Default.TipInput), ApiJson.Default.TipDto);

        List<CourseDto>? courses = await Client().GetFromJsonAsync(ApiRoutes.Courses.Base, ApiJson.Default.ListCourseDto);
        Assert.AreEqual("Stap klein.", courses!.Single().Lessons.Single().Tips.Single().Text);

        HttpResponseMessage unknownFigure = await client.PutAsJsonAsync(ApiRoutes.Lessons.For(lesson.Id),
            new LessonInput(course.Id, 1, null, "Basis", "", ["bestaat-niet"]), ApiJson.Default.LessonInput);
        Assert.AreEqual(HttpStatusCode.BadRequest, unknownFigure.StatusCode);

        Assert.AreEqual(HttpStatusCode.NoContent, (await client.DeleteAsync(ApiRoutes.Tips.For(tip.Id))).StatusCode);
        Assert.AreEqual(HttpStatusCode.NoContent, (await client.DeleteAsync(ApiRoutes.Courses.For(course.Id))).StatusCode);
        Assert.AreEqual(0, (await Client().GetFromJsonAsync(ApiRoutes.Courses.Base, ApiJson.Default.ListCourseDto))!.Count);
    }

    [TestMethod]
    public async Task TheDiaryIsPublicToReadAndOnlyTheAdministratorWritesIt()
    {
        MomentInput party = new(new DateOnly(2026, 12, 5), MomentKinds.Party, "Utrecht", "Mijn eerste salsafeest!", "Eerste alinea.\r\n\r\nTweede.", "salsa-la", ["cross-body-lead"], null);
        Assert.AreEqual(HttpStatusCode.Unauthorized, (await Client().PostAsJsonAsync(ApiRoutes.Moments.Base, party, ApiJson.Default.MomentInput)).StatusCode);

        HttpClient client = await SignedIn(Client());
        MomentDto first = await Read(await client.PostAsJsonAsync(ApiRoutes.Moments.Base, party, ApiJson.Default.MomentInput), ApiJson.Default.MomentDto);
        MomentDto second = await Read(await client.PostAsJsonAsync(ApiRoutes.Moments.Base, party with { Kind = MomentKinds.Practice }, ApiJson.Default.MomentInput), ApiJson.Default.MomentDto);
        Assert.AreEqual("2026-12-05-mijn-eerste-salsafeest", first.Slug);
        Assert.AreEqual("2026-12-05-mijn-eerste-salsafeest-2", second.Slug);
        Assert.AreEqual("Eerste alinea.\n\nTweede.", first.Text);

        // The address stays when the title changes, so links keep working.
        MomentDto renamed = await Read(await client.PutAsJsonAsync(ApiRoutes.Moments.For(first.Id), party with { Title = "Anders" }, ApiJson.Default.MomentInput), ApiJson.Default.MomentDto);
        Assert.AreEqual(first.Slug, renamed.Slug);

        List<MomentDto>? moments = await Client().GetFromJsonAsync(ApiRoutes.Moments.Base, ApiJson.Default.ListMomentDto);
        Assert.AreEqual(2, moments!.Count);

        HttpResponseMessage unknownFigure = await client.PostAsJsonAsync(ApiRoutes.Moments.Base, party with { Figures = ["bestaat-niet"] }, ApiJson.Default.MomentInput);
        Assert.AreEqual(HttpStatusCode.BadRequest, unknownFigure.StatusCode);
        HttpResponseMessage figuresWithoutDance = await client.PostAsJsonAsync(ApiRoutes.Moments.Base, party with { Dance = null }, ApiJson.Default.MomentInput);
        Assert.AreEqual("Kies eerst de dans van de pasjes.", (await figuresWithoutDance.Content.ReadFromJsonAsync(ApiJson.Default.ProblemDto))?.Message);
        HttpResponseMessage unknownKind = await client.PostAsJsonAsync(ApiRoutes.Moments.Base, party with { Kind = "les" }, ApiJson.Default.MomentInput);
        Assert.AreEqual(HttpStatusCode.BadRequest, unknownKind.StatusCode);

        Assert.AreEqual(HttpStatusCode.NoContent, (await client.DeleteAsync(ApiRoutes.Moments.For(second.Id))).StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, (await client.DeleteAsync(ApiRoutes.Moments.For(second.Id))).StatusCode);
    }

    [TestMethod]
    public async Task PhotosAreCheckedStoredAndForgottenWithTheirMoment()
    {
        HttpClient client = await SignedIn(Client());
        byte[] png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];
        Assert.AreEqual(HttpStatusCode.Unauthorized, (await Client().PostAsync(ApiRoutes.Photos.Base, Image(png, "image/png"))).StatusCode);

        HttpResponseMessage notAnImage = await client.PostAsync(ApiRoutes.Photos.Base, Image([1, 2, 3, 4], "image/jpeg"));
        Assert.AreEqual("Dat is geen foto: kies een JPEG, PNG of WebP.", (await notAnImage.Content.ReadFromJsonAsync(ApiJson.Default.ProblemDto))?.Message);
        Assert.AreEqual(HttpStatusCode.BadRequest, (await client.PostAsync(ApiRoutes.Photos.Base, Image(new byte[5 * 1024 * 1024], "image/jpeg"))).StatusCode);

        PhotoDto photo = await Read(await client.PostAsync(ApiRoutes.Photos.Base, Image(png, "image/png")), ApiJson.Default.PhotoDto);
        StringAssert.EndsWith(photo.Name, ".png");
        HttpResponseMessage served = await Client().GetAsync(ApiRoutes.Photos.For(photo.Name));
        Assert.AreEqual("image/png", served.Content.Headers.ContentType?.MediaType);
        CollectionAssert.AreEqual(png, await served.Content.ReadAsByteArrayAsync());
        Assert.AreEqual(HttpStatusCode.NotFound, (await Client().GetAsync("/api/photos/..%2Fdansen.db")).StatusCode);

        MomentInput withPhoto = new(new DateOnly(2026, 12, 5), MomentKinds.Party, "", "Feest", "", null, [], photo.Name);
        MomentDto moment = await Read(await client.PostAsJsonAsync(ApiRoutes.Moments.Base, withPhoto, ApiJson.Default.MomentInput), ApiJson.Default.MomentDto);
        Assert.AreEqual(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(ApiRoutes.Moments.Base, withPhoto with { Photo = "0123456789abcdef0123456789abcdef.jpg" }, ApiJson.Default.MomentInput)).StatusCode);

        Assert.AreEqual(HttpStatusCode.NoContent, (await client.DeleteAsync(ApiRoutes.Moments.For(moment.Id))).StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, (await Client().GetAsync(ApiRoutes.Photos.For(photo.Name))).StatusCode);
    }

    [TestMethod]
    public async Task TheProfileStartsEmptyAndTheAdministratorFillsItIn()
    {
        Assert.IsTrue((await Client().GetFromJsonAsync(ApiRoutes.Profile.Base, ApiJson.Default.ProfileDto))!.IsEmpty);

        ProfileDto profile = new("Jip", "Ik leer dansen", "Sinds november.", ["Salsa LA", " ", "Meestal leider"], null);
        Assert.AreEqual(HttpStatusCode.Unauthorized, (await Client().PutAsJsonAsync(ApiRoutes.Profile.Base, profile, ApiJson.Default.ProfileDto)).StatusCode);

        HttpClient client = await SignedIn(Client());
        await Read(await client.PutAsJsonAsync(ApiRoutes.Profile.Base, profile, ApiJson.Default.ProfileDto), ApiJson.Default.ProfileDto);
        await Read(await client.PutAsJsonAsync(ApiRoutes.Profile.Base, profile with { Name = "Jip W." }, ApiJson.Default.ProfileDto), ApiJson.Default.ProfileDto);

        ProfileDto? read = await Client().GetFromJsonAsync(ApiRoutes.Profile.Base, ApiJson.Default.ProfileDto);
        Assert.AreEqual("Jip W.", read!.Name);
        CollectionAssert.AreEqual(new[] { "Salsa LA", "Meestal leider" }, read.Facts.ToArray());

        HttpResponseMessage tooMany = await client.PutAsJsonAsync(ApiRoutes.Profile.Base, profile with { Facts = ["1", "2", "3", "4", "5", "6"] }, ApiJson.Default.ProfileDto);
        Assert.AreEqual(HttpStatusCode.BadRequest, tooMany.StatusCode);
    }

    [TestMethod]
    public async Task ATipCanBeFeaturedOnTheHomePage()
    {
        HttpClient client = await SignedIn(Client());
        CourseDto course = await Read(await client.PostAsJsonAsync(ApiRoutes.Courses.Base,
            new CourseInput("Salsa 1", "salsa-la", "", ""), ApiJson.Default.CourseInput), ApiJson.Default.CourseDto);
        LessonDto lesson = await Read(await client.PostAsJsonAsync(ApiRoutes.Lessons.Base,
            new LessonInput(course.Id, 1, null, "Basis", "", []), ApiJson.Default.LessonInput), ApiJson.Default.LessonDto);
        TipDto tip = await Read(await client.PostAsJsonAsync(ApiRoutes.Tips.Base,
            new TipInput(lesson.Id, null, null, TipRoles.Both, "", "Stap klein.", Featured: true), ApiJson.Default.TipInput), ApiJson.Default.TipDto);
        Assert.IsTrue(tip.Featured);

        TipDto plain = await Read(await client.PutAsJsonAsync(ApiRoutes.Tips.For(tip.Id),
            new TipInput(lesson.Id, null, null, TipRoles.Both, "", "Stap klein."), ApiJson.Default.TipInput), ApiJson.Default.TipDto);
        Assert.IsFalse(plain.Featured);
    }

    [TestMethod]
    public async Task PlacesAreOnTheMapAndMomentsAndCoursesPointAtThem()
    {
        LocationInput school = new("Dansschool", "Utrecht", 52.0894, 5.11);
        Assert.AreEqual(HttpStatusCode.Unauthorized, (await Client().PostAsJsonAsync(ApiRoutes.Locations.Base, school, ApiJson.Default.LocationInput)).StatusCode);

        HttpClient client = await SignedIn(Client());
        LocationDto place = await Read(await client.PostAsJsonAsync(ApiRoutes.Locations.Base, school, ApiJson.Default.LocationInput), ApiJson.Default.LocationDto);
        HttpResponseMessage offTheMap = await client.PostAsJsonAsync(ApiRoutes.Locations.Base, school with { Latitude = 91 }, ApiJson.Default.LocationInput);
        Assert.AreEqual("Zet de plek op de kaart: klik erop of zoek een adres.", (await offTheMap.Content.ReadFromJsonAsync(ApiJson.Default.ProblemDto))?.Message);

        CourseDto course = await Read(await client.PostAsJsonAsync(ApiRoutes.Courses.Base,
            new CourseInput("Salsa 1", "salsa-la", "Dansschool", "", place.Id), ApiJson.Default.CourseInput), ApiJson.Default.CourseDto);
        MomentDto moment = await Read(await client.PostAsJsonAsync(ApiRoutes.Moments.Base,
            new MomentInput(new DateOnly(2026, 12, 5), MomentKinds.Party, "", "Feest", "", null, [], null, place.Id), ApiJson.Default.MomentInput), ApiJson.Default.MomentDto);
        Assert.AreEqual(place.Id, course.LocationId);
        Assert.AreEqual(place.Id, moment.LocationId);
        Assert.AreEqual(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(ApiRoutes.Moments.Base,
            new MomentInput(new DateOnly(2026, 12, 5), MomentKinds.Party, "", "Feest", "", null, [], null, 999), ApiJson.Default.MomentInput)).StatusCode);

        List<LocationDto>? places = await Client().GetFromJsonAsync(ApiRoutes.Locations.Base, ApiJson.Default.ListLocationDto);
        Assert.AreEqual("Dansschool", places!.Single().Name);

        // Deleting a place keeps what was there, without the link.
        Assert.AreEqual(HttpStatusCode.NoContent, (await client.DeleteAsync(ApiRoutes.Locations.For(place.Id))).StatusCode);
        Assert.IsNull((await Client().GetFromJsonAsync(ApiRoutes.Moments.Base, ApiJson.Default.ListMomentDto))!.Single().LocationId);
        Assert.IsNull((await Client().GetFromJsonAsync(ApiRoutes.Courses.Base, ApiJson.Default.ListCourseDto))!.Single().LocationId);
    }

    [TestMethod]
    public void SlugsAreLowerCaseWordsWithoutAccents() =>
        Assert.AreEqual("een-cafe-s-avonds-en-n-draai", DanceVisualiser.Server.Api.DiaryEndpoints.Slugify("  Eén café 's avonds, en ñ draai! "));

    private static ByteArrayContent Image(byte[] bytes, string type)
    {
        ByteArrayContent content = new(bytes);
        content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(type);
        return content;
    }

    [TestMethod]
    public async Task UnknownApiPathsAre404AndPagesFallBackToTheApp()
    {
        HttpClient client = Client();
        Assert.AreEqual(HttpStatusCode.NotFound, (await client.GetAsync("/api/bestaat-niet")).StatusCode);
        Assert.AreEqual(HttpStatusCode.OK, (await client.GetAsync(ApiRoutes.Health)).StatusCode);
    }

    private static async Task<T> Read<T>(HttpResponseMessage response, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> type)
    {
        Assert.IsTrue(response.IsSuccessStatusCode, $"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return (await response.Content.ReadFromJsonAsync(type))!;
    }
}
