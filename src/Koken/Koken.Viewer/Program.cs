using Koken.Viewer;
using Koken.Viewer.Services;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

WebAssemblyHostBuilder builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

builder.Services.AddScoped(_ => new HttpClient { BaseAddress = new Uri(builder.HostEnvironment.BaseAddress) });
builder.Services.AddScoped<Browser>();
builder.Services.AddScoped<ThemeService>();
builder.Services.AddScoped<RecipeService>();
builder.Services.AddScoped<ListService>();
builder.Services.AddScoped<SessionService>();

WebAssemblyHost host = builder.Build();
await host.Services.GetRequiredService<ThemeService>().InitializeAsync();
await host.RunAsync();
