using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Serialization.Metadata;
using Koken.Recipes;
using Koken.Recipes.Api;
using Koken.Server.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Sites.Api;
using Sites.Server;

namespace Koken.Server.Tests;

/// <summary>The server end to end, in memory: a fresh data folder and a known password for each test.</summary>
[TestClass]
public sealed class ServerTests
{
    private const string Password = "een-test-wachtwoord";
    private static readonly string Hash = AdminPassword.Hash(Password);

    private string dataPath = "";
    private readonly List<WebApplicationFactory<Program>> servers = [];

    [TestInitialize]
    public void Start() => dataPath = Path.Combine(Path.GetTempPath(), "koken-tests", Guid.NewGuid().ToString("N"));

    [TestCleanup]
    public void Stop()
    {
        servers.ForEach(s => s.Dispose());
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try
        {
            Directory.Delete(dataPath, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    /// <summary>A server with production settings (a Secure cookie, no example recipes) on this test's data folder.</summary>
    private WebApplicationFactory<Program> Server(string? hash = null, bool samples = false)
    {
        WebApplicationFactory<Program> server = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("Data:Path", dataPath);
            builder.UseSetting("Data:SampleRecipes", samples.ToString());
            builder.UseSetting("Admin:PasswordHash", hash ?? Hash);
        });
        servers.Add(server);
        return server;
    }

    private static HttpClient Client(WebApplicationFactory<Program> server) =>
        server.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

    private async Task<HttpClient> Admin(bool samples = false)
    {
        HttpClient client = Client(Server(samples: samples));
        HttpResponseMessage response = await client.PostAsJsonAsync(ApiRoutes.Auth.Login, new LoginInput(Password), ApiJson.Default.LoginInput);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        return client;
    }

    private static async Task<T> Read<T>(HttpResponseMessage response, JsonTypeInfo<T> type)
    {
        Assert.IsTrue(response.IsSuccessStatusCode, $"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return (await response.Content.ReadFromJsonAsync(type))!;
    }

    private static async Task<string> Refused(HttpResponseMessage response, HttpStatusCode status = HttpStatusCode.BadRequest)
    {
        Assert.AreEqual(status, response.StatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync(ApiJson.Default.ProblemDto))!.Message;
    }

    private static async Task<IngredientDto> Ingredient(HttpClient client, string name, string plural = "") =>
        await Read(await client.PostAsJsonAsync(ApiRoutes.Ingredients.Base, new IngredientInput(name, plural, Aisles.All[0]), ApiJson.Default.IngredientInput), ApiJson.Default.IngredientDto);

    private static async Task<ToolDto> Tool(HttpClient client, string name) =>
        await Read(await client.PostAsJsonAsync(ApiRoutes.Tools.Base, new ToolInput(name), ApiJson.Default.ToolInput), ApiJson.Default.ToolDto);

    private static async Task<UnitDto> Unit(HttpClient client, string name) =>
        (await client.GetFromJsonAsync(ApiRoutes.Units.Base, ApiJson.Default.ListUnitDto))!.Single(u => u.Name == name);

    private static Task<HttpResponseMessage> Post(HttpClient client, RecipeInput input) => client.PostAsJsonAsync(ApiRoutes.Recipes.Base, input, ApiJson.Default.RecipeInput);

    private static Task<HttpResponseMessage> Put(HttpClient client, int id, RecipeInput input) => client.PutAsJsonAsync(ApiRoutes.Recipes.For(id), input, ApiJson.Default.RecipeInput);

    private static RecipeInput Input(string title, params RecipeLineInput[] lines) =>
        new(title, "", "diner", [], 4, null, null, lines, [new(null, "Kook alles gaar.", null)]);

    private static async Task<string> Photo(HttpClient client)
    {
        ByteArrayContent content = new([0xFF, 0xD8, 0xFF, 0xE0, .. Guid.NewGuid().ToByteArray()]);
        content.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        return (await Read(await client.PostAsync(ApiRoutes.Photos.Base, content), ApiJson.Default.PhotoDto)).Name;
    }

    [TestMethod]
    public async Task ANewSiteHasUnitsButNoRecipes()
    {
        HttpClient client = Client(Server());
        Assert.AreEqual(0, (await client.GetFromJsonAsync(ApiRoutes.Recipes.Base, ApiJson.Default.ListRecipeSummaryDto))!.Count);
        Assert.AreEqual(0, (await client.GetFromJsonAsync(ApiRoutes.Ingredients.Base, ApiJson.Default.ListIngredientDto))!.Count);
        Assert.AreEqual(1000, (await Unit(client, "kg")).Factor);
        Assert.AreEqual("ok", await client.GetStringAsync(ApiRoutes.Health));
        Assert.AreEqual(HttpStatusCode.NotFound, (await client.GetAsync("/api/onbekend")).StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, (await client.GetAsync(ApiRoutes.Recipes.For("bestaat-niet"))).StatusCode);
    }

    [TestMethod]
    public async Task OnlyTheAdministratorChangesAnything()
    {
        HttpClient visitor = Client(Server());
        HttpResponseMessage[] tries =
        [
            await Post(visitor, Input("Soep")), await Put(visitor, 1, Input("Soep")), await visitor.DeleteAsync(ApiRoutes.Recipes.For(1)),
            await visitor.PostAsJsonAsync(ApiRoutes.Ingredients.Base, new IngredientInput("ui", "uien", Aisles.All[0]), ApiJson.Default.IngredientInput),
            await visitor.PutAsJsonAsync(ApiRoutes.Ingredients.For(1), new IngredientInput("ui", "uien", Aisles.All[0]), ApiJson.Default.IngredientInput),
            await visitor.DeleteAsync(ApiRoutes.Ingredients.For(1)),
            await visitor.PostAsJsonAsync(ApiRoutes.Units.Base, new UnitInput("bosje", "bosjes", UnitKinds.Count, null), ApiJson.Default.UnitInput),
            await visitor.PutAsJsonAsync(ApiRoutes.Units.For(1), new UnitInput("bosje", "bosjes", UnitKinds.Count, null), ApiJson.Default.UnitInput),
            await visitor.DeleteAsync(ApiRoutes.Units.For(1)),
            await visitor.PostAsJsonAsync(ApiRoutes.Tools.Base, new ToolInput("garde"), ApiJson.Default.ToolInput),
            await visitor.PutAsJsonAsync(ApiRoutes.Tools.For(1), new ToolInput("garde"), ApiJson.Default.ToolInput),
            await visitor.DeleteAsync(ApiRoutes.Tools.For(1)),
            await visitor.PostAsync(ApiRoutes.Photos.Base, new ByteArrayContent([1])),
        ];
        foreach (HttpResponseMessage response in tries)
        {
            Assert.AreEqual(HttpStatusCode.Unauthorized, response.StatusCode, response.RequestMessage!.ToString());
        }
    }

    [TestMethod]
    public async Task ARecipeIsReadAsItWasWritten()
    {
        HttpClient client = await Admin();
        IngredientDto potato = await Ingredient(client, "aardappel", "aardappelen");
        IngredientDto salt = await Ingredient(client, "zout");
        UnitDto gram = await Unit(client, "g");
        string photo = await Photo(client), stepPhoto = await Photo(client);

        HttpResponseMessage response = await Post(client, new RecipeInput(" Puree à la crème ", "Romig.", "diner", ["Bijgerecht", " vegetarisch ", "bijgerecht"], 4, 30, photo,
            [new(null, potato.Id, gram.Id, 800, " geschild "), new(null, salt.Id, gram.Id, null, "")],
            [new(null, "Kook de aardappelen.", stepPhoto), new(null, "Stamp ze fijn.", null)]));
        RecipeDto made = await Read(response, ApiJson.Default.RecipeDto);
        Assert.AreEqual(HttpStatusCode.Created, response.StatusCode);
        Assert.AreEqual("/api/recipes/puree-a-la-creme", response.Headers.Location!.ToString());

        HttpClient visitor = Client(servers[0]);
        RecipeDto read = (await visitor.GetFromJsonAsync(ApiRoutes.Recipes.For("puree-a-la-creme"), ApiJson.Default.RecipeDto))!;
        Assert.AreEqual(("Puree à la crème", "Romig.", "diner", 4, 30, photo), (read.Title, read.Intro, read.Category, read.Servings, read.Minutes, read.Photo));
        CollectionAssert.AreEqual(new[] { "bijgerecht", "vegetarisch" }, read.Labels.ToArray());
        Assert.AreEqual(new RecipeLineDto(made.Lines[0].Id, potato, gram, 800, "geschild"), read.Lines[0]);
        Assert.AreEqual(new RecipeLineDto(made.Lines[1].Id, salt, null, null, ""), read.Lines[1], "to taste has no unit");
        CollectionAssert.AreEqual(new[] { "Kook de aardappelen.", "Stamp ze fijn." }, read.Steps.Select(s => s.Text).ToArray());
        Assert.AreEqual(stepPhoto, read.Steps[0].Photo);

        RecipeSummaryDto summary = (await visitor.GetFromJsonAsync(ApiRoutes.Recipes.Base, ApiJson.Default.ListRecipeSummaryDto))!.Single();
        CollectionAssert.AreEqual(new[] { "aardappelen", "zout" }, summary.Ingredients.Select(i => i.Plural).ToArray());

        // The same title once more: an address of its own.
        Assert.AreEqual("puree-a-la-creme-2", (await Read(await Post(client, Input("Puree à la crème")), ApiJson.Default.RecipeDto)).Slug);
    }

    /// <summary>The ticks on people's phones point at the ids of the lines.</summary>
    [TestMethod]
    public async Task AnEditedRecipeKeepsItsAddressAndTheIdsOfItsLines()
    {
        HttpClient client = await Admin();
        IngredientDto a = await Ingredient(client, "aardappel"), b = await Ingredient(client, "boter"), c = await Ingredient(client, "citroen");
        RecipeDto before = await Read(await Post(client, Input("Soep", new(null, a.Id, null, 1, ""), new(null, b.Id, null, 2, "")) with
        {
            Steps = [new(null, "Een", null), new(null, "Twee", null)],
        }), ApiJson.Default.RecipeDto);
        RecipeDto other = await Read(await Post(client, Input("Anders", new RecipeLineInput(null, a.Id, null, 9, ""))), ApiJson.Default.RecipeDto);

        // The second line goes first and changes its ingredient, a new one comes between, the first is gone; and
        // one claims the id of another recipe's line.
        RecipeDto after = await Read(await Put(client, before.Id, Input("Andere soep",
            new(before.Lines[1].Id, c.Id, null, 3, ""), new(null, a.Id, null, 4, ""), new(other.Lines[0].Id, b.Id, null, 5, "")) with
        {
            Steps = [new(before.Steps[1].Id, "Twee", null), new(before.Steps[0].Id, "Een", null)],
        }), ApiJson.Default.RecipeDto);

        Assert.AreEqual(("soep", "Andere soep"), (after.Slug, after.Title));
        CollectionAssert.AreEqual(new[] { "citroen", "aardappel", "boter" }, after.Lines.Select(l => l.Ingredient.Name).ToArray());
        Assert.AreEqual(before.Lines[1].Id, after.Lines[0].Id);
        CollectionAssert.AreEqual(new[] { before.Steps[1].Id, before.Steps[0].Id }, after.Steps.Select(s => s.Id).ToArray());
        int[] taken = [before.Lines[0].Id, before.Lines[1].Id, other.Lines[0].Id];
        Assert.IsFalse(after.Lines.Skip(1).Any(l => taken.Contains(l.Id)), "new lines get new ids, not a deleted one's");
        Assert.AreEqual(9, (await client.GetFromJsonAsync(ApiRoutes.Recipes.For("anders"), ApiJson.Default.RecipeDto))!.Lines.Single().Amount);
    }

    [TestMethod]
    public async Task PhotosGoWhenNoRecipeShowsThem()
    {
        HttpClient client = await Admin();
        string shared = await Photo(client), own = await Photo(client), step = await Photo(client);
        RecipeDto one = await Read(await Post(client, Input("Een") with { Photo = own, Steps = [new(null, "Stap", step)] }), ApiJson.Default.RecipeDto);
        RecipeDto two = await Read(await Post(client, Input("Twee") with { Photo = shared }), ApiJson.Default.RecipeDto);

        await Read(await Put(client, one.Id, Input("Een") with { Photo = shared, Steps = [new(one.Steps[0].Id, "Stap", step)] }), ApiJson.Default.RecipeDto);
        Assert.AreEqual((HttpStatusCode.NotFound, HttpStatusCode.OK, HttpStatusCode.OK), (await Status(own), await Status(shared), await Status(step)));

        Assert.AreEqual(HttpStatusCode.NoContent, (await client.DeleteAsync(ApiRoutes.Recipes.For(one.Id))).StatusCode);
        Assert.AreEqual((HttpStatusCode.OK, HttpStatusCode.NotFound), (await Status(shared), await Status(step)), "the other recipe still shows the shared one");
        Assert.AreEqual(HttpStatusCode.NoContent, (await client.DeleteAsync(ApiRoutes.Recipes.For(two.Id))).StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, await Status(shared));
        Assert.AreEqual(HttpStatusCode.NotFound, (await client.DeleteAsync(ApiRoutes.Recipes.For(two.Id))).StatusCode);

        using IServiceScope scope = servers[0].Services.CreateScope();
        KokenDb db = scope.ServiceProvider.GetRequiredService<KokenDb>();
        Assert.AreEqual((0, 0), (await db.RecipeIngredients.CountAsync(), await db.RecipeSteps.CountAsync()));

        async Task<HttpStatusCode> Status(string name) => (await client.GetAsync(ApiRoutes.Photos.For(name))).StatusCode;
    }

    [TestMethod]
    public async Task AWrongRecipeIsRefusedInDutchAndChangesNothing()
    {
        HttpClient client = await Admin();
        IngredientDto onion = await Ingredient(client, "ui", "uien");
        RecipeInput good = Input("Soep", new RecipeLineInput(null, onion.Id, null, 1, ""));
        (RecipeInput Input, string Message)[] wrong =
        [
            (good with { Title = " " }, "Geef het recept een naam van hooguit 120 tekens."),
            (good with { Story = new string('a', 10_001) }, "Het verhaal is hooguit 10000 tekens."),
            (good with { Category = "brunch" }, "Kies een categorie: ontbijt, lunch, diner, snack, overig."),
            (good with { Servings = 0 }, "Een recept is voor 1 tot 50 personen."),
            (good with { Minutes = 0 }, "De tijd is 1 tot 2880 minuten, of leeg."),
            (good with { Labels = [.. Enumerable.Range(0, 9).Select(i => $"label {i}")] }, "Hooguit 8 labels van elk 30 tekens."),
            (good with { Lines = [new(null, onion.Id, null, -1, "")] }, "Een hoeveelheid is meer dan nul, of leeg voor naar smaak."),
            (good with { Lines = [new(null, 999, null, 1, "")] }, "Een van de ingrediënten bestaat niet (meer)."),
            (good with { Lines = [new(null, onion.Id, 999, 1, "")] }, "Een van de eenheden bestaat niet (meer)."),
            (good with { ToolIds = [999] }, "Een van de keukenspullen bestaat niet (meer)."),
            (good with { Steps = [new(null, "", null)] }, "Een stap heeft een tekst van hooguit 2000 tekens."),
            (good with { Photo = "../koken.db" }, "Een foto bestaat niet (meer): upload hem opnieuw."),
        ];
        foreach ((RecipeInput input, string message) in wrong)
        {
            Assert.AreEqual(message, await Refused(await Post(client, input)));
        }

        Assert.AreEqual(HttpStatusCode.BadRequest, (await client.PostAsync(ApiRoutes.Recipes.Base, new StringContent("{\"title\":null}", Encoding.UTF8, "application/json"))).StatusCode);
        Assert.AreEqual(0, (await client.GetFromJsonAsync(ApiRoutes.Recipes.Base, ApiJson.Default.ListRecipeSummaryDto))!.Count);
        Assert.AreEqual(HttpStatusCode.NotFound, (await Put(client, 999, good)).StatusCode);
    }

    [TestMethod]
    public async Task AnIngredientOrUnitInUseStays()
    {
        HttpClient client = await Admin();
        IngredientDto garlic = await Ingredient(client, "knoflook");
        UnitDto clove = await Unit(client, "teen");
        RecipeDto soup = await Read(await Post(client, Input("Soep", new RecipeLineInput(null, garlic.Id, clove.Id, 2, ""))), ApiJson.Default.RecipeDto);

        Assert.AreEqual("'knoflook' wordt nog gebruikt: Soep.", await Refused(await client.DeleteAsync(ApiRoutes.Ingredients.For(garlic.Id)), HttpStatusCode.Conflict));
        Assert.AreEqual("'teen' wordt nog gebruikt: Soep.", await Refused(await client.DeleteAsync(ApiRoutes.Units.For(clove.Id)), HttpStatusCode.Conflict));

        await client.DeleteAsync(ApiRoutes.Recipes.For(soup.Id));
        Assert.AreEqual(HttpStatusCode.NoContent, (await client.DeleteAsync(ApiRoutes.Ingredients.For(garlic.Id))).StatusCode);
        Assert.AreEqual(HttpStatusCode.NoContent, (await client.DeleteAsync(ApiRoutes.Units.For(clove.Id))).StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, (await client.DeleteAsync(ApiRoutes.Units.For(clove.Id))).StatusCode);
    }

    [TestMethod]
    public async Task IngredientsAndUnitsAreThereOnce()
    {
        HttpClient client = await Admin();
        IngredientDto onion = await Ingredient(client, "ui", "uien");
        Assert.AreEqual("melk", (await Ingredient(client, "melk")).Plural, "no plural given: the name");

        Assert.AreEqual("Dit ingrediënt is er al, als 'ui'.", await Refused(await client.PostAsJsonAsync(ApiRoutes.Ingredients.Base, new IngredientInput("Uien", "", Aisles.All[0]), ApiJson.Default.IngredientInput)));
        Assert.AreEqual("Kies een van de schappen.", await Refused(await client.PostAsJsonAsync(ApiRoutes.Ingredients.Base, new IngredientInput("prei", "", "Kelder"), ApiJson.Default.IngredientInput)));
        IngredientDto moved = await Read(await client.PutAsJsonAsync(ApiRoutes.Ingredients.For(onion.Id), new IngredientInput("ui", "uien", "Diepvries"), ApiJson.Default.IngredientInput), ApiJson.Default.IngredientDto);
        Assert.AreEqual(onion with { Aisle = "Diepvries" }, moved);

        UnitDto bunch = await Read(await client.PostAsJsonAsync(ApiRoutes.Units.Base, new UnitInput("bosje", "bosjes", UnitKinds.Count, 12), ApiJson.Default.UnitInput), ApiJson.Default.UnitDto);
        Assert.IsNull(bunch.Factor, "a count does not convert");
        Assert.AreEqual("Deze eenheid is er al, als 'bosje'.", await Refused(await client.PostAsJsonAsync(ApiRoutes.Units.Base, new UnitInput("Bosjes", "", UnitKinds.Count, null), ApiJson.Default.UnitInput)));
        Assert.AreEqual("Hoeveel gram is dit?", await Refused(await client.PostAsJsonAsync(ApiRoutes.Units.Base, new UnitInput("pond", "", UnitKinds.Weight, null), ApiJson.Default.UnitInput)));
        Assert.AreEqual("Geef de eenheid een naam van één woord, hooguit 60 tekens.", await Refused(await client.PostAsJsonAsync(ApiRoutes.Units.Base, new UnitInput("flinke scheut", "", UnitKinds.Count, null), ApiJson.Default.UnitInput)));
    }

    [TestMethod]
    public async Task AHerbIsAnIngredientInAListOfItsOwn()
    {
        HttpClient client = await Admin();
        IngredientInput input = new("kaneel", "", Aisles.Herbs, true);
        IngredientDto cinnamon = await Read(await client.PostAsJsonAsync(ApiRoutes.Ingredients.Base, input, ApiJson.Default.IngredientInput), ApiJson.Default.IngredientDto);
        Assert.IsTrue(cinnamon.Herb);
        UnitDto spoon = await Unit(client, "tl");
        RecipeDto recipe = await Read(await Post(client, Input("Pap", new RecipeLineInput(null, cinnamon.Id, spoon.Id, 1, ""))), ApiJson.Default.RecipeDto);
        Assert.AreEqual((cinnamon, spoon), (recipe.Lines.Single().Ingredient, recipe.Lines.Single().Unit));
        Assert.AreEqual("Dit is er al, als kruid 'kaneel'.", await Refused(await client.PostAsJsonAsync(ApiRoutes.Ingredients.Base, input with { Herb = false }, ApiJson.Default.IngredientInput)));

        // An app from before the herbs does not name the field: it stays a herb.
        Assert.IsTrue((await Change(input with { Herb = null })).Herb);
        Assert.IsFalse((await Change(input with { Herb = false })).Herb);

        async Task<IngredientDto> Change(IngredientInput change) =>
            await Read(await client.PutAsJsonAsync(ApiRoutes.Ingredients.For(cinnamon.Id), change, ApiJson.Default.IngredientInput), ApiJson.Default.IngredientDto);
    }

    [TestMethod]
    public async Task ARecipeNamesItsToolsInOrder()
    {
        HttpClient client = await Admin();
        ToolDto pan = await Tool(client, "grote pan"), whisk = await Tool(client, " garde "), blender = await Tool(client, "staafmixer");
        Assert.AreEqual("garde", whisk.Name);
        Assert.AreEqual("Dit keukenspul is er al, als 'garde'.", await Refused(await client.PostAsJsonAsync(ApiRoutes.Tools.Base, new ToolInput("Garde"), ApiJson.Default.ToolInput)));
        CollectionAssert.AreEqual(new[] { whisk, pan, blender }, (await client.GetFromJsonAsync(ApiRoutes.Tools.Base, ApiJson.Default.ListToolDto))!);

        RecipeDto soup = await Read(await Post(client, Input("Soep") with { ToolIds = [pan.Id, whisk.Id, pan.Id] }), ApiJson.Default.RecipeDto);
        CollectionAssert.AreEqual(new[] { pan, whisk }, soup.Tools.ToArray());
        soup = await Read(await Put(client, soup.Id, Input("Soep") with { ToolIds = [blender.Id, pan.Id] }), ApiJson.Default.RecipeDto);
        CollectionAssert.AreEqual(new[] { blender, pan }, soup.Tools.ToArray());
        // An app from before the tools does not name them: they stay.
        soup = await Read(await Put(client, soup.Id, Input("Soep")), ApiJson.Default.RecipeDto);
        CollectionAssert.AreEqual(new[] { blender, pan }, soup.Tools.ToArray());

        Assert.AreEqual("'grote pan' wordt nog gebruikt: Soep.", await Refused(await client.DeleteAsync(ApiRoutes.Tools.For(pan.Id)), HttpStatusCode.Conflict));
        Assert.AreEqual(HttpStatusCode.NoContent, (await client.DeleteAsync(ApiRoutes.Recipes.For(soup.Id))).StatusCode);
        Assert.AreEqual(HttpStatusCode.NoContent, (await client.DeleteAsync(ApiRoutes.Tools.For(pan.Id))).StatusCode);
    }

    [TestMethod]
    public async Task ARecipeTellsItsStory()
    {
        HttpClient client = await Admin();
        RecipeDto soup = await Read(await Post(client, Input("Soep") with { Story = " Van oma.\r\n\r\nElke zondag. " }), ApiJson.Default.RecipeDto);
        Assert.AreEqual("Van oma.\n\nElke zondag.", soup.Story);
        // An app from before the stories does not send one: it stays. An empty one takes it away.
        soup = await Read(await Put(client, soup.Id, Input("Soep")), ApiJson.Default.RecipeDto);
        Assert.AreEqual("Van oma.\n\nElke zondag.", soup.Story);
        soup = await Read(await Put(client, soup.Id, Input("Soep") with { Story = "" }), ApiJson.Default.RecipeDto);
        Assert.AreEqual("", soup.Story);
    }

    [TestMethod]
    public async Task AStepIsATipOrOptional()
    {
        HttpClient client = await Admin();
        RecipeDto soup = await Read(await Post(client, Input("Soep") with { Steps = [new(null, "Rooster pitjes.", null, false, true), new(null, "Maak dubbel.", null, true, false)] }), ApiJson.Default.RecipeDto);
        CollectionAssert.AreEqual(new[] { (false, true), (true, false) }, Marks());
        // An app from before the marks does not send them: they stay with their step, also in another order.
        soup = await Read(await Put(client, soup.Id, Input("Soep") with { Steps = [new(soup.Steps[1].Id, "Maak dubbel.", null), new(soup.Steps[0].Id, "Rooster pitjes.", null)] }), ApiJson.Default.RecipeDto);
        CollectionAssert.AreEqual(new[] { (true, false), (false, true) }, Marks());
        soup = await Read(await Put(client, soup.Id, Input("Soep") with { Steps = [new(soup.Steps[0].Id, "Maak dubbel.", null, false, false)] }), ApiJson.Default.RecipeDto);
        CollectionAssert.AreEqual(new[] { (false, false) }, Marks());

        (bool, bool)[] Marks() => [.. soup.Steps.Select(s => (s.Tip, s.Optional))];
    }

    [TestMethod]
    public async Task TheExampleRecipesAreWholeAndComeOnce()
    {
        HttpClient client = Client(Server(samples: true));
        List<RecipeSummaryDto> recipes = (await client.GetFromJsonAsync(ApiRoutes.Recipes.Base, ApiJson.Default.ListRecipeSummaryDto))!;
        Assert.AreEqual(8, recipes.Count);
        Assert.IsTrue(recipes.All(r => Categories.All.Contains(r.Category) && r.Ingredients.Count >= 5 && r.Slug == Slug.From(r.Title)));
        CollectionAssert.AreEqual(new[] { "Boerenkoolstamppot", "Spaanse tortilla" }, RecipeSearch.Find(recipes, "wat kan ik maken met aardappelen?").Select(h => h.Recipe.Title).ToArray());

        RecipeDto stew = (await client.GetFromJsonAsync(ApiRoutes.Recipes.For("boerenkoolstamppot"), ApiJson.Default.RecipeDto))!;
        Assert.AreEqual("1,2 kg", Amounts.Text(stew.Lines[0].Amount, stew.Lines[0].Unit));
        Assert.AreEqual("kruimig, geschild", stew.Lines[0].Note);
        Assert.AreEqual(5, stew.Steps.Count);
        Assert.IsTrue(stew.Steps[2].Optional && stew.Steps[4].Tip);

        Client(Server(samples: true));
        using IServiceScope scope = servers[^1].Services.CreateScope();
        Assert.AreEqual(8, scope.ServiceProvider.GetRequiredService<KokenDb>().Recipes.Count());
    }

    [TestMethod]
    public async Task TheSessionAndTheHeadersAreKokensOwn()
    {
        HttpClient client = Client(Server());
        HttpResponseMessage login = await client.PostAsJsonAsync(ApiRoutes.Auth.Login, new LoginInput(Password), ApiJson.Default.LoginInput);
        StringAssert.StartsWith(login.Headers.GetValues("Set-Cookie").Single(), "__Host-koken.beheer=");
        string policy = login.Headers.GetValues("Content-Security-Policy").Single();
        Assert.IsFalse(policy.Contains("http"), policy);
        StringAssert.Contains(policy, "frame-src 'none'");
        Assert.ThrowsExactly<InvalidOperationException>(() => Server(AdminPassword.Hash(KokenSite.Site.DevelopmentPassword)).CreateClient());
    }

    [TestMethod]
    public void TheMigrationsMatchTheModel()
    {
        using IServiceScope scope = Server().Services.CreateScope();
        Assert.IsFalse(scope.ServiceProvider.GetRequiredService<KokenDb>().Database.HasPendingModelChanges());
    }
}
