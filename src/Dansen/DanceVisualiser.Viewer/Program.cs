using DanceVisualiser.Viewer;
using DanceVisualiser.Viewer.Services;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

WebAssemblyHostBuilder builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

builder.Services.AddScoped(_ => new HttpClient { BaseAddress = new Uri(builder.HostEnvironment.BaseAddress) });
builder.Services.AddScoped<BrowserStorage>();
builder.Services.AddScoped<Settings>();
builder.Services.AddScoped<ThemeService>();
builder.Services.AddScoped<CatalogService>();
builder.Services.AddScoped<LessonsService>();
builder.Services.AddScoped<DiaryService>();
builder.Services.AddScoped<SessionService>();
builder.Services.AddScoped<DraftStore>();
builder.Services.AddScoped<AnalyticsService>();

WebAssemblyHost host = builder.Build();
await host.Services.GetRequiredService<Settings>().LoadAsync();
await host.Services.GetRequiredService<ThemeService>().InitializeAsync();
await host.Services.GetRequiredService<AnalyticsService>().InitializeAsync();
await host.RunAsync();
