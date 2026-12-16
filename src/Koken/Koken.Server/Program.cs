using Koken.Recipes.Api;
using Koken.Server;
using Koken.Server.Api;
using Koken.Server.Data;
using Microsoft.EntityFrameworkCore;
using Sites.Server;

if (args is ["hash-password", ..])
{
    return AdminPassword.RunCommand();
}

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

// The data folder, the photos, the administrator's sign-in and the security headers: the same on every site.
string dataPath = builder.AddSite(KokenSite.Site);

// The recipes (SQLite), with a copy every day.
builder.Services.AddDbContext<KokenDb>(options => options.UseSqlite($"Data Source={Path.Combine(dataPath, "koken.db")}", sqlite => sqlite.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery)));
builder.Services.AddDatabaseBackup<KokenDb>(dataPath);

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.TypeInfoResolverChain.Insert(0, ApiJson.Default);
    // As ApiJson itself: a null where the type allows none is a 400, not a NullReferenceException.
    options.SerializerOptions.RespectNullableAnnotations = true;
});

WebApplication app = builder.Build();

using (IServiceScope scope = app.Services.CreateScope())
{
    KokenDb db = scope.ServiceProvider.GetRequiredService<KokenDb>();
    db.Database.Migrate();
    StartUnits.AddTo(db);
    if (app.Configuration.GetValue<bool>("Data:SampleRecipes"))
    {
        SampleRecipes.AddTo(db);
    }
}

app.UseOldAddress();
app.UseSite();

app.MapAuthEndpoints();
app.MapPhotoEndpoints();
app.MapRecipeEndpoints();
app.MapIngredientEndpoints();
app.MapToolEndpoints();
app.MapUnitEndpoints();
app.MapSearchFiles();
app.MapGet(ApiRoutes.Health, () => Results.Text("ok"));

// Unknown API paths are a 404; every other path is a page of the app, with what it is about in its head.
app.Map(ApiRoutes.Unknown, () => Results.NotFound());
app.MapPages((context, path, ct) => KokenPages.ForAsync(path, context.RequestServices.GetRequiredService<KokenDb>(), ct));

app.Run();
return 0;

/// <summary>Exposed for the integration tests (WebApplicationFactory).</summary>
public partial class Program;
