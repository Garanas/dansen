using System.Net;
using System.Net.Http.Json;
using DanceVisualiser.Choreography.Api;
using DanceVisualiser.Server;
using DanceVisualiser.Server.Api;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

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
            // The app's own index.html, which the server fills in per page; in a publish it sits in wwwroot.
            builder.UseWebRoot(ViewerWebRoot());
            // The tests never go on the internet: YouTube and Spotify are played by FakeMusicServices.
            builder.ConfigureTestServices(services => services.AddHttpClient<MusicLookup>().ConfigurePrimaryHttpMessageHandler(() => new FakeMusicServices()));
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

    /// <summary>src/Dansen/DanceVisualiser.Viewer/wwwroot, found by walking up from the test's folder.</summary>
    private static string ViewerWebRoot()
    {
        for (DirectoryInfo? dir = new(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            string candidate = Path.Combine(dir.FullName, "src", "Dansen", "DanceVisualiser.Viewer", "wwwroot");
            if (Directory.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new DirectoryNotFoundException("src/Dansen/DanceVisualiser.Viewer/wwwroot");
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
            new TipInput(TipKinds.Tip, "Stap klein.", null, "salsa-la", "basisstap", 1, TipRoles.Both, "houding", Lessons: [lesson.Id]), ApiJson.Default.TipInput), ApiJson.Default.TipDto);

        List<CourseDto>? courses = await Client().GetFromJsonAsync(ApiRoutes.Courses.Base, ApiJson.Default.ListCourseDto);
        Assert.AreEqual("Stap klein.", courses!.Single().Lessons.Single().Tips.Single().Text);

        HttpResponseMessage unknownFigure = await client.PutAsJsonAsync(ApiRoutes.Lessons.For(lesson.Id),
            new LessonInput(course.Id, 1, null, "Basis", "", ["bestaat-niet"]), ApiJson.Default.LessonInput);
        Assert.AreEqual(HttpStatusCode.BadRequest, unknownFigure.StatusCode);

        // Deleting the course takes the lesson, not the tip: that stands on its own.
        Assert.AreEqual(HttpStatusCode.NoContent, (await client.DeleteAsync(ApiRoutes.Courses.For(course.Id))).StatusCode);
        Assert.AreEqual(0, (await Client().GetFromJsonAsync(ApiRoutes.Courses.Base, ApiJson.Default.ListCourseDto))!.Count);
        TipDto left = (await Client().GetFromJsonAsync(ApiRoutes.Tips.Base, ApiJson.Default.ListTipDto))!.Single();
        Assert.AreEqual(tip.Id, left.Id);
        Assert.AreEqual(0, left.Lessons!.Count);
        Assert.AreEqual(HttpStatusCode.NoContent, (await client.DeleteAsync(ApiRoutes.Tips.For(tip.Id))).StatusCode);
    }

    [TestMethod]
    public async Task TipsComeFromPeopleAndLessonsAndMomentsLinkToThem()
    {
        PersonInput maria = new("Maria", "docent");
        Assert.AreEqual(HttpStatusCode.Unauthorized, (await Client().PostAsJsonAsync(ApiRoutes.People.Base, maria, ApiJson.Default.PersonInput)).StatusCode);

        HttpClient client = await SignedIn(Client());
        PersonDto person = await Read(await client.PostAsJsonAsync(ApiRoutes.People.Base, maria, ApiJson.Default.PersonInput), ApiJson.Default.PersonDto);
        CourseDto salsa = await Read(await client.PostAsJsonAsync(ApiRoutes.Courses.Base,
            new CourseInput("Salsa 1", "salsa-la", "", ""), ApiJson.Default.CourseInput), ApiJson.Default.CourseDto);
        CourseDto bachata = await Read(await client.PostAsJsonAsync(ApiRoutes.Courses.Base,
            new CourseInput("Bachata 1", "bachata", "", ""), ApiJson.Default.CourseInput), ApiJson.Default.CourseDto);
        TipDto tip = await Read(await client.PostAsJsonAsync(ApiRoutes.Tips.Base,
            new TipInput(TipKinds.Tip, "Stap klein.", person.Id, "salsa-la", "basisstap", null, TipRoles.Both, ""), ApiJson.Default.TipInput), ApiJson.Default.TipDto);
        TipDto quote = await Read(await client.PostAsJsonAsync(ApiRoutes.Tips.Base,
            new TipInput(TipKinds.Quote, "Dans de muziek, niet de pasjes.", person.Id, null, null, null, TipRoles.Both, ""), ApiJson.Default.TipInput), ApiJson.Default.TipDto);
        Assert.AreEqual(new PersonDto(person.Id, "Maria", "docent"), quote.Person);

        // A lesson and a moment each link to a list of tips.
        LessonDto lesson = await Read(await client.PostAsJsonAsync(ApiRoutes.Lessons.Base,
            new LessonInput(salsa.Id, 1, null, "Basis", "", [], [tip.Id, quote.Id]), ApiJson.Default.LessonInput), ApiJson.Default.LessonDto);
        CollectionAssert.AreEqual(new[] { tip.Id, quote.Id }, lesson.Tips.Select(t => t.Id).ToArray());
        MomentInput party = new(new DateOnly(2026, 12, 5), MomentKinds.Party, "", "Feest", "", null, [], null, Tips: [quote.Id]);
        MomentDto moment = await Read(await client.PostAsJsonAsync(ApiRoutes.Moments.Base, party, ApiJson.Default.MomentInput), ApiJson.Default.MomentDto);
        Assert.AreEqual("Maria", moment.Tips!.Single().Person!.Name);

        // Leaving the tips out of a lesson keeps them; an empty list unlinks them.
        LessonDto kept = await Read(await client.PutAsJsonAsync(ApiRoutes.Lessons.For(lesson.Id),
            new LessonInput(salsa.Id, 1, null, "Basis!", "", []), ApiJson.Default.LessonInput), ApiJson.Default.LessonDto);
        Assert.AreEqual(2, kept.Tips.Count);

        // A tip of one dance does not go with a lesson of another.
        HttpResponseMessage otherDance = await client.PostAsJsonAsync(ApiRoutes.Lessons.Base,
            new LessonInput(bachata.Id, 1, null, "Basis", "", [], [tip.Id]), ApiJson.Default.LessonInput);
        Assert.AreEqual("De tip 'Stap klein.' hoort bij een andere dans.", (await otherDance.Content.ReadFromJsonAsync(ApiJson.Default.ProblemDto))?.Message);
        HttpResponseMessage figureWithoutDance = await client.PostAsJsonAsync(ApiRoutes.Tips.Base,
            new TipInput(TipKinds.Tip, "Klein.", null, null, "basisstap", null, TipRoles.Both, ""), ApiJson.Default.TipInput);
        Assert.AreEqual("Kies eerst de dans van het pasje.", (await figureWithoutDance.Content.ReadFromJsonAsync(ApiJson.Default.ProblemDto))?.Message);

        // Everyone reads the tips with where they are linked; only the administrator reads the people.
        List<TipDto> tips = (await Client().GetFromJsonAsync(ApiRoutes.Tips.Base, ApiJson.Default.ListTipDto))!;
        TipDto listed = tips.Single(t => t.Id == quote.Id);
        CollectionAssert.AreEqual(new[] { lesson.Id }, listed.Lessons!.ToArray());
        CollectionAssert.AreEqual(new[] { moment.Id }, listed.Moments!.ToArray());
        Assert.AreEqual(HttpStatusCode.Unauthorized, (await Client().GetAsync(ApiRoutes.People.Base)).StatusCode);
        Assert.AreEqual(1, (await client.GetFromJsonAsync(ApiRoutes.People.Base, ApiJson.Default.ListPersonDto))!.Count);

        // Deleting the person keeps the tips, without a name.
        Assert.AreEqual(HttpStatusCode.NoContent, (await client.DeleteAsync(ApiRoutes.People.For(person.Id))).StatusCode);
        tips = (await Client().GetFromJsonAsync(ApiRoutes.Tips.Base, ApiJson.Default.ListTipDto))!;
        Assert.AreEqual(2, tips.Count);
        Assert.IsTrue(tips.All(t => t.Person is null));

        // A tip edited without its links keeps them; deleting it removes it from the lesson.
        await Read(await client.PutAsJsonAsync(ApiRoutes.Tips.For(quote.Id),
            new TipInput(TipKinds.Quote, "Dans de muziek.", null, null, null, null, TipRoles.Both, ""), ApiJson.Default.TipInput), ApiJson.Default.TipDto);
        Assert.AreEqual(1, (await Client().GetFromJsonAsync(ApiRoutes.Tips.Base, ApiJson.Default.ListTipDto))!.Single(t => t.Id == quote.Id).Moments!.Count);
        Assert.AreEqual(HttpStatusCode.NoContent, (await client.DeleteAsync(ApiRoutes.Tips.For(tip.Id))).StatusCode);
        LessonDto after = (await Client().GetFromJsonAsync(ApiRoutes.Courses.Base, ApiJson.Default.ListCourseDto))!
            .Single(c => c.Id == salsa.Id).Lessons.Single();
        Assert.AreEqual("Dans de muziek.", after.Tips.Single().Text);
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

        // Without a small version the small address gives the photo itself, for a day.
        HttpResponseMessage noSmall = await Client().GetAsync(ApiRoutes.Photos.SmallFor(photo.Name));
        CollectionAssert.AreEqual(png, await noSmall.Content.ReadAsByteArrayAsync());
        Assert.AreEqual(TimeSpan.FromDays(1), noSmall.Headers.CacheControl?.MaxAge);

        byte[] webp = [(byte)'R', (byte)'I', (byte)'F', (byte)'F', 0, 0, 0, 0, (byte)'W', (byte)'E', (byte)'B', (byte)'P', 9];
        Assert.AreEqual(HttpStatusCode.Unauthorized, (await Client().PostAsync(ApiRoutes.Photos.SmallFor(photo.Name), Image(webp, "image/webp"))).StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, (await client.PostAsync(ApiRoutes.Photos.SmallFor("0123456789abcdef0123456789abcdef.jpg"), Image(webp, "image/webp"))).StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, (await client.PostAsync(ApiRoutes.Photos.SmallFor(photo.Name), Image(new byte[2 * 1024 * 1024], "image/jpeg"))).StatusCode);
        Assert.AreEqual(HttpStatusCode.Created, (await client.PostAsync(ApiRoutes.Photos.SmallFor(photo.Name), Image(png, "image/png"))).StatusCode);
        Assert.AreEqual(HttpStatusCode.Created, (await client.PostAsync(ApiRoutes.Photos.SmallFor(photo.Name), Image(webp, "image/webp"))).StatusCode);
        HttpResponseMessage small = await Client().GetAsync(ApiRoutes.Photos.SmallFor(photo.Name));
        Assert.AreEqual("image/webp", small.Content.Headers.ContentType?.MediaType);
        CollectionAssert.AreEqual(webp, await small.Content.ReadAsByteArrayAsync());
        Assert.IsTrue(small.Headers.CacheControl?.NoCache is false && small.Headers.CacheControl.MaxAge > TimeSpan.FromDays(300));

        MomentInput withPhoto = new(new DateOnly(2026, 12, 5), MomentKinds.Party, "", "Feest", "", null, [], photo.Name);
        MomentDto moment = await Read(await client.PostAsJsonAsync(ApiRoutes.Moments.Base, withPhoto, ApiJson.Default.MomentInput), ApiJson.Default.MomentDto);
        Assert.AreEqual(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(ApiRoutes.Moments.Base, withPhoto with { Photo = "0123456789abcdef0123456789abcdef.jpg" }, ApiJson.Default.MomentInput)).StatusCode);

        Assert.AreEqual(HttpStatusCode.NoContent, (await client.DeleteAsync(ApiRoutes.Moments.For(moment.Id))).StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, (await Client().GetAsync(ApiRoutes.Photos.For(photo.Name))).StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, (await Client().GetAsync(ApiRoutes.Photos.SmallFor(photo.Name))).StatusCode);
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
            new TipInput(TipKinds.Tip, "Stap klein.", null, null, null, null, TipRoles.Both, "", Featured: true, Lessons: [lesson.Id]), ApiJson.Default.TipInput), ApiJson.Default.TipDto);
        Assert.IsTrue(tip.Featured);

        TipDto plain = await Read(await client.PutAsJsonAsync(ApiRoutes.Tips.For(tip.Id),
            new TipInput(TipKinds.Tip, "Stap klein.", null, null, null, null, TipRoles.Both, ""), ApiJson.Default.TipInput), ApiJson.Default.TipDto);
        Assert.IsFalse(plain.Featured);
        CollectionAssert.AreEqual(new[] { lesson.Id }, plain.Lessons!.ToArray());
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
    public async Task MusicIsCollectedAndMomentsAndCoursesLinkToIt()
    {
        MusicInput video = new("https://youtu.be/jNQXAC9IVRw?si=volgen", "Salsa om op te tellen", "", "salsa-la", [" Feest", "feest", "tellen "], "");
        Assert.AreEqual(HttpStatusCode.Unauthorized, (await Client().PostAsJsonAsync(ApiRoutes.Music.Base, video, ApiJson.Default.MusicInput)).StatusCode);
        Assert.AreEqual(HttpStatusCode.Unauthorized, (await Client().PostAsJsonAsync(ApiRoutes.Music.Lookup, new MusicLookupInput(video.Url), ApiJson.Default.MusicLookupInput)).StatusCode);

        HttpClient client = await SignedIn(Client());
        MusicLookupDto found = await Read(await client.PostAsJsonAsync(ApiRoutes.Music.Lookup, new MusicLookupInput(video.Url), ApiJson.Default.MusicLookupInput), ApiJson.Default.MusicLookupDto);
        Assert.AreEqual(new MusicLookupDto("https://www.youtube.com/watch?v=jNQXAC9IVRw", MusicProviders.YouTube, MusicKinds.Track, "Een salsa", "Een band", FakeMusicServices.Picture), found);

        // Saved with the clean link, tidy labels and the picture copied into the photos.
        MusicDto saved = await Read(await client.PostAsJsonAsync(ApiRoutes.Music.Base, video, ApiJson.Default.MusicInput), ApiJson.Default.MusicDto);
        Assert.AreEqual(found.Url, saved.Url);
        CollectionAssert.AreEqual(new[] { "feest", "tellen" }, saved.Tags.ToArray());
        Assert.IsNotNull(saved.Thumbnail);
        Assert.AreEqual(HttpStatusCode.OK, (await Client().GetAsync(ApiRoutes.Photos.For(saved.Thumbnail))).StatusCode);

        HttpResponseMessage again = await client.PostAsJsonAsync(ApiRoutes.Music.Base, video with { Url = "https://www.youtube.com/watch?v=jNQXAC9IVRw&t=30" }, ApiJson.Default.MusicInput);
        Assert.AreEqual("Deze link staat er al in, als 'Salsa om op te tellen'.", (await again.Content.ReadFromJsonAsync(ApiJson.Default.ProblemDto))?.Message);
        HttpResponseMessage elsewhere = await client.PostAsJsonAsync(ApiRoutes.Music.Base, video with { Url = "https://example.com/salsa.mp3" }, ApiJson.Default.MusicInput);
        Assert.AreEqual("Plak een link naar een nummer, album of playlist op YouTube, Spotify of Tidal.", (await elsewhere.Content.ReadFromJsonAsync(ApiJson.Default.ProblemDto))?.Message);
        Assert.AreEqual(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(ApiRoutes.Music.Base, video with { Url = "https://tidal.com/browse/track/1", Dance = "tango" }, ApiJson.Default.MusicInput)).StatusCode);

        // Tidal tells nothing: no picture, the title as typed.
        MusicDto tidal = await Read(await client.PostAsJsonAsync(ApiRoutes.Music.Base,
            new MusicInput("https://tidal.com/browse/track/77646169", "Een bachata", "", "bachata", [], "Rustig."), ApiJson.Default.MusicInput), ApiJson.Default.MusicDto);
        Assert.IsNull(tidal.Thumbnail);

        MomentDto moment = await Read(await client.PostAsJsonAsync(ApiRoutes.Moments.Base,
            new MomentInput(new DateOnly(2026, 12, 5), MomentKinds.Party, "", "Feest", "", null, [], null, null, [tidal.Id, saved.Id, saved.Id]), ApiJson.Default.MomentInput), ApiJson.Default.MomentDto);
        CollectionAssert.AreEqual(new[] { saved.Id, tidal.Id }, moment.Music!.ToArray());
        CourseDto course = await Read(await client.PostAsJsonAsync(ApiRoutes.Courses.Base,
            new CourseInput("Salsa 1", "salsa-la", "", "", null, [saved.Id]), ApiJson.Default.CourseInput), ApiJson.Default.CourseDto);
        CollectionAssert.AreEqual(new[] { saved.Id }, course.Music!.ToArray());
        Assert.AreEqual(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync(ApiRoutes.Courses.For(course.Id),
            new CourseInput("Salsa 1", "salsa-la", "", "", null, [999]), ApiJson.Default.CourseInput)).StatusCode);

        // A change replaces the list.
        MomentDto changed = await Read(await client.PutAsJsonAsync(ApiRoutes.Moments.For(moment.Id),
            new MomentInput(new DateOnly(2026, 12, 5), MomentKinds.Party, "", "Feest", "", null, [], null, null, [tidal.Id]), ApiJson.Default.MomentInput), ApiJson.Default.MomentDto);
        CollectionAssert.AreEqual(new[] { tidal.Id }, changed.Music!.ToArray());

        List<MusicDto>? all = await Client().GetFromJsonAsync(ApiRoutes.Music.Base, ApiJson.Default.ListMusicDto);
        CollectionAssert.AreEqual(new[] { "Een bachata", "Salsa om op te tellen" }, all!.Select(m => m.Title).ToArray());

        // Deleting music takes it out of courses and moments, and its picture with it.
        Assert.AreEqual(HttpStatusCode.NoContent, (await client.DeleteAsync(ApiRoutes.Music.For(saved.Id))).StatusCode);
        Assert.AreEqual(0, (await Client().GetFromJsonAsync(ApiRoutes.Courses.Base, ApiJson.Default.ListCourseDto))!.Single().Music!.Count);
        Assert.AreEqual(HttpStatusCode.NotFound, (await Client().GetAsync(ApiRoutes.Photos.For(saved.Thumbnail))).StatusCode);
        Assert.AreEqual(HttpStatusCode.NoContent, (await client.DeleteAsync(ApiRoutes.Music.For(tidal.Id))).StatusCode);
        Assert.AreEqual(0, (await Client().GetFromJsonAsync(ApiRoutes.Moments.Base, ApiJson.Default.ListMomentDto))!.Single().Music!.Count);
    }

    [TestMethod]
    public void OnlyTheServicesPicturesAreFetched()
    {
        Assert.IsTrue(MusicLookup.IsPictureHost("https://i.ytimg.com/vi/jNQXAC9IVRw/hqdefault.jpg"));
        Assert.IsTrue(MusicLookup.IsPictureHost("https://i.scdn.co/image/ab67706f0000000270edf4553b33634018cd3e45"));
        Assert.IsFalse(MusicLookup.IsPictureHost("http://i.ytimg.com/vi/x/hqdefault.jpg"));
        Assert.IsFalse(MusicLookup.IsPictureHost("https://localhost/i.ytimg.com"));
        Assert.IsFalse(MusicLookup.IsPictureHost("https://evil.example/.scdn.co"));
    }

    /// <summary>YouTube's oEmbed and image host, as far as the tests need them; everything else is a 404.</summary>
    private sealed class FakeMusicServices : HttpMessageHandler
    {
        public const string Picture = "https://i.ytimg.com/vi/jNQXAC9IVRw/hqdefault.jpg";

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            string url = request.RequestUri!.ToString();
            HttpResponseMessage response = new(HttpStatusCode.NotFound);
            if (url.StartsWith("https://www.youtube.com/oembed?", StringComparison.Ordinal))
            {
                response = new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent($$"""{"title":"Een salsa","author_name":"Een band","thumbnail_url":"{{Picture}}"}""", System.Text.Encoding.UTF8, "application/json"),
                };
            }
            else if (url == Picture)
            {
                response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent([0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3]) };
            }

            return Task.FromResult(response);
        }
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
    public async Task TheFeedListsMomentsAndDatedLessonsNewestFirst()
    {
        HttpClient admin = await SignedIn(Client());
        CourseDto course = await Read(await admin.PostAsJsonAsync(ApiRoutes.Courses.Base,
            new CourseInput("Salsa 1", "salsa-la", "", ""), ApiJson.Default.CourseInput), ApiJson.Default.CourseDto);
        LessonDto lesson = await Read(await admin.PostAsJsonAsync(ApiRoutes.Lessons.Base,
            new LessonInput(course.Id, 2, new DateOnly(2026, 11, 12), "Rechtsdraai", "Draai op 5 & 6.", ["rechtsdraai"]), ApiJson.Default.LessonInput), ApiJson.Default.LessonDto);
        await Read(await admin.PostAsJsonAsync(ApiRoutes.Lessons.Base,
            new LessonInput(course.Id, 3, null, "Zonder datum", "", []), ApiJson.Default.LessonInput), ApiJson.Default.LessonDto);
        MomentDto moment = await Read(await admin.PostAsJsonAsync(ApiRoutes.Moments.Base,
            new MomentInput(new DateOnly(2026, 12, 5), MomentKinds.Party, "Café", "Mijn eerste feest", "Eerst keek ik.\n\nToen danste ik.", null, [], null),
            ApiJson.Default.MomentInput), ApiJson.Default.MomentDto);

        HttpResponseMessage response = await Client().GetAsync(ApiRoutes.Feed);
        Assert.AreEqual("application/rss+xml", response.Content.Headers.ContentType?.MediaType);
        System.Xml.Linq.XDocument feed = System.Xml.Linq.XDocument.Parse(await response.Content.ReadAsStringAsync());
        List<System.Xml.Linq.XElement> items = [.. feed.Descendants("item")];

        // The lesson without a date is not in the diary, so not in the feed either.
        CollectionAssert.AreEqual(new[] { "Mijn eerste feest", "Les 2: Rechtsdraai · Salsa 1" }, items.Select(i => (string)i.Element("title")!).ToArray());
        Assert.AreEqual($"https://localhost/dagboek/{moment.Slug}", (string)items[0].Element("link")!);
        Assert.AreEqual("Sat, 05 Dec 2026 12:00:00 GMT", (string)items[0].Element("pubDate")!);
        Assert.AreEqual("Feest, Café", (string)items[0].Element("category")!);
        Assert.AreEqual("<p>Eerst keek ik.</p><p>Toen danste ik.</p>", (string)items[0].Element("description")!);
        Assert.AreEqual($"https://localhost/salsa/lessen/{lesson.Id}", (string)items[1].Element("link")!);
        StringAssert.Contains((string)items[1].Element("description")!, "Pasjes: Rechtsdraai");
    }

    [TestMethod]
    public async Task EveryPageHasItsOwnTitleDescriptionAndPreview()
    {
        HttpClient admin = await SignedIn(Client());
        MomentDto moment = await Read(await admin.PostAsJsonAsync(ApiRoutes.Moments.Base,
            new MomentInput(new DateOnly(2026, 12, 5), MomentKinds.Party, "", "Mijn eerste feest & meer", "Eerst keek ik.\n\nToen danste ik.", null, [], null),
            ApiJson.Default.MomentInput), ApiJson.Default.MomentDto);

        HttpClient visitor = Client();
        HttpResponseMessage figure = await visitor.GetAsync("/salsa/pasjes/rechtsdraai");
        Assert.AreEqual(HttpStatusCode.OK, figure.StatusCode);
        string html = await figure.Content.ReadAsStringAsync();
        StringAssert.Contains(html, "<title>Rechtsdraai &#183; Salsa LA &#183; Dansen</title>");
        StringAssert.Contains(html, "<link rel=\"canonical\" href=\"https://localhost/salsa/pasjes/rechtsdraai\" />");
        StringAssert.Contains(html, "<meta name=\"description\" content=\"Een volle draai rechtsom");
        Assert.AreEqual(1, html.Split("<meta name=\"description\"").Length - 1, "one description, not two");

        string story = await visitor.GetStringAsync($"/dagboek/{moment.Slug}");
        StringAssert.Contains(story, "<meta property=\"og:title\" content=\"Mijn eerste feest &amp; meer &#183; Dansen\" />");
        StringAssert.Contains(story, "<meta property=\"og:description\" content=\"Eerst keek ik.\" />");
        StringAssert.Contains(story, "<meta property=\"og:type\" content=\"article\" />");

        // What the pages are in schema.org terms: a diary post, a figure as a how-to with its steps.
        string data = story[(story.IndexOf("<script type=\"application/ld+json\">") + 35)..];
        using (System.Text.Json.JsonDocument post = System.Text.Json.JsonDocument.Parse(data[..data.IndexOf("</script>")]))
        {
            Assert.AreEqual("BlogPosting", post.RootElement.GetProperty("@type").GetString());
            Assert.AreEqual("Mijn eerste feest & meer", post.RootElement.GetProperty("headline").GetString());
            Assert.AreEqual("2026-12-05", post.RootElement.GetProperty("datePublished").GetString());
            Assert.AreEqual($"https://localhost/dagboek/{moment.Slug}", post.RootElement.GetProperty("url").GetString());
        }

        StringAssert.Contains(html, "\"@type\":\"HowTo\"");
        StringAssert.Contains(html, "\"@type\":\"HowToStep\"");

        // Pages that do not exist are a 404 with the app in them; Beheer is not for search engines.
        HttpResponseMessage missing = await visitor.GetAsync("/salsa/pasjes/bestaat-niet");
        Assert.AreEqual(HttpStatusCode.NotFound, missing.StatusCode);
        StringAssert.Contains(await missing.Content.ReadAsStringAsync(), "<meta name=\"robots\" content=\"noindex\" />");
        Assert.AreEqual(HttpStatusCode.NotFound, (await visitor.GetAsync($"/dagboek/bestaat-niet")).StatusCode);
        StringAssert.Contains(await visitor.GetStringAsync("/beheer/lessen"), "<meta name=\"robots\" content=\"noindex\" />");
    }

    [TestMethod]
    public async Task TheSitemapListsEveryPageAndRobotsPointsAtIt()
    {
        HttpClient admin = await SignedIn(Client());
        CourseDto course = await Read(await admin.PostAsJsonAsync(ApiRoutes.Courses.Base,
            new CourseInput("Salsa 1", "salsa-la", "", ""), ApiJson.Default.CourseInput), ApiJson.Default.CourseDto);
        LessonDto lesson = await Read(await admin.PostAsJsonAsync(ApiRoutes.Lessons.Base,
            new LessonInput(course.Id, 1, new DateOnly(2026, 11, 5), "Basis", "", []), ApiJson.Default.LessonInput), ApiJson.Default.LessonDto);
        MomentDto moment = await Read(await admin.PostAsJsonAsync(ApiRoutes.Moments.Base,
            new MomentInput(new DateOnly(2026, 12, 5), MomentKinds.Party, "", "Feest", "", null, [], null), ApiJson.Default.MomentInput), ApiJson.Default.MomentDto);

        System.Xml.Linq.XDocument sitemap = System.Xml.Linq.XDocument.Parse(await Client().GetStringAsync(ApiRoutes.Sitemap));
        System.Xml.Linq.XNamespace ns = "http://www.sitemaps.org/schemas/sitemap/0.9";
        List<string> urls = [.. sitemap.Descendants(ns + "loc").Select(l => l.Value)];
        CollectionAssert.Contains(urls, "https://localhost/");
        CollectionAssert.Contains(urls, "https://localhost/salsa/pasjes/rechtsdraai");
        CollectionAssert.Contains(urls, $"https://localhost/salsa/lessen/{lesson.Id}");
        CollectionAssert.Contains(urls, $"https://localhost/dagboek/{moment.Slug}");
        Assert.IsFalse(urls.Any(u => u.Contains("beheer") || u.Contains("editor")));

        string robots = await Client().GetStringAsync(ApiRoutes.Robots);
        StringAssert.Contains(robots, "Disallow: /beheer");
        StringAssert.Contains(robots, "Sitemap: https://localhost/sitemap.xml");
    }

    [TestMethod]
    public async Task ConceptsAreOnlyForTheAdministrator()
    {
        HttpClient admin = await SignedIn(Client());
        CourseDto course = await Read(await admin.PostAsJsonAsync(ApiRoutes.Courses.Base,
            new CourseInput("Salsa 1", "salsa-la", "", ""), ApiJson.Default.CourseInput), ApiJson.Default.CourseDto);
        LessonDto shown = await Read(await admin.PostAsJsonAsync(ApiRoutes.Lessons.Base,
            new LessonInput(course.Id, 1, new DateOnly(2026, 11, 5), "Basis", "", []), ApiJson.Default.LessonInput), ApiJson.Default.LessonDto);
        LessonDto concept = await Read(await admin.PostAsJsonAsync(ApiRoutes.Lessons.Base,
            new LessonInput(course.Id, 2, new DateOnly(2026, 11, 12), "Half af", "", [], Draft: true), ApiJson.Default.LessonInput), ApiJson.Default.LessonDto);
        MomentDto moment = await Read(await admin.PostAsJsonAsync(ApiRoutes.Moments.Base,
            new MomentInput(new DateOnly(2026, 12, 5), MomentKinds.Party, "", "Nog geheim", "", null, [], null, Draft: true), ApiJson.Default.MomentInput), ApiJson.Default.MomentDto);
        await Read(await admin.PostAsJsonAsync(ApiRoutes.Tips.Base,
            new TipInput(TipKinds.Tip, "Stap klein.", null, "salsa-la", null, null, TipRoles.Both, "", Lessons: [shown.Id, concept.Id], Moments: [moment.Id]),
            ApiJson.Default.TipInput), ApiJson.Default.TipDto);
        Assert.IsTrue(concept.Draft);

        // A visitor: not in the lessons, the diary, a tip's links, the feed or the sitemap; its own address is a 404.
        HttpClient visitor = Client();
        Assert.AreEqual(shown.Id, (await visitor.GetFromJsonAsync(ApiRoutes.Courses.Base, ApiJson.Default.ListCourseDto))!.Single().Lessons.Single().Id);
        Assert.AreEqual(0, (await visitor.GetFromJsonAsync(ApiRoutes.Moments.Base, ApiJson.Default.ListMomentDto))!.Count);
        TipDto seen = (await visitor.GetFromJsonAsync(ApiRoutes.Tips.Base, ApiJson.Default.ListTipDto))!.Single();
        CollectionAssert.AreEqual(new[] { shown.Id }, seen.Lessons!.ToArray());
        Assert.AreEqual(0, seen.Moments!.Count);
        string feed = await visitor.GetStringAsync(ApiRoutes.Feed);
        Assert.IsFalse(feed.Contains("Half af") || feed.Contains("Nog geheim"));
        string sitemap = await visitor.GetStringAsync(ApiRoutes.Sitemap);
        Assert.IsFalse(sitemap.Contains($"/lessen/{concept.Id}<") || sitemap.Contains(moment.Slug));
        Assert.AreEqual(HttpStatusCode.NotFound, (await visitor.GetAsync($"/salsa/lessen/{concept.Id}")).StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, (await visitor.GetAsync($"/dagboek/{moment.Slug}")).StatusCode);

        // The administrator sees them everywhere on the site, marked, and never listed for search engines.
        Assert.AreEqual(2, (await admin.GetFromJsonAsync(ApiRoutes.Courses.Base, ApiJson.Default.ListCourseDto))!.Single().Lessons.Count);
        Assert.IsTrue((await admin.GetFromJsonAsync(ApiRoutes.Moments.Base, ApiJson.Default.ListMomentDto))!.Single().Draft);
        CollectionAssert.AreEqual(new[] { shown.Id, concept.Id }, (await admin.GetFromJsonAsync(ApiRoutes.Tips.Base, ApiJson.Default.ListTipDto))!.Single().Lessons!.ToArray());
        HttpResponseMessage own = await admin.GetAsync($"/dagboek/{moment.Slug}");
        Assert.AreEqual(HttpStatusCode.OK, own.StatusCode);
        StringAssert.Contains(await own.Content.ReadAsStringAsync(), "<meta name=\"robots\" content=\"noindex\" />");

        // Out of concept: there for everyone.
        await Read(await admin.PutAsJsonAsync(ApiRoutes.Lessons.For(concept.Id),
            new LessonInput(course.Id, 2, new DateOnly(2026, 11, 12), "Half af", "", []), ApiJson.Default.LessonInput), ApiJson.Default.LessonDto);
        Assert.AreEqual(2, (await visitor.GetFromJsonAsync(ApiRoutes.Courses.Base, ApiJson.Default.ListCourseDto))!.Single().Lessons.Count);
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
