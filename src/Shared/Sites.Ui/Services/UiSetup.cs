using Microsoft.Extensions.DependencyInjection;

namespace Sites.Ui.Services;

public static class UiSetup
{
    /// <summary>What the shared components need. The site's index.html loads mode.js in its head and ui.js
    /// before Blazor (see src/Huisstijl/wwwroot/index.html).</summary>
    public static IServiceCollection AddSitesUi(this IServiceCollection services) => services.AddScoped<ModeService>();
}
