using Huisstijl;
using Huisstijl.Services;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Sites.Ui.Services;

WebAssemblyHostBuilder builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");
builder.Services.AddSitesUi();
builder.Services.AddScoped<SiteChoice>();

WebAssemblyHost host = builder.Build();
await host.Services.GetRequiredService<SiteChoice>().LoadAsync();
await host.RunAsync();
