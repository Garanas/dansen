using Huisstijl.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using Sites.Ui.Services;

namespace Huisstijl.Tests;

/// <summary>Every element and page design in the catalogue draws, shows its code, and is in the catalogue once.</summary>
[TestClass]
public sealed class ExampleTests
{
    private static IEnumerable<Type> Examples => ElementGroup.All.SelectMany(g => g.Elements).Select(e => e.Example).Concat(Screen.All.Select(s => s.Example));

    public static IEnumerable<object[]> ExampleNames => Examples.Select(e => new object[] { e.Name });

    [TestMethod]
    [DynamicData(nameof(ExampleNames))]
    public async Task AnExampleDrawsAndShowsItsCode(string name)
    {
        Type example = Examples.Single(e => e.Name == name);
        ServiceCollection services = new();
        services.AddLogging();
        services.AddSitesUi();
        services.AddScoped<SiteChoice>();
        services.AddSingleton<IJSRuntime, NoBrowser>();
        services.AddSingleton<NavigationManager, HomePage>();
        await using ServiceProvider provider = services.BuildServiceProvider();
        await using HtmlRenderer renderer = new(provider, provider.GetRequiredService<ILoggerFactory>());

        string html = await renderer.Dispatcher.InvokeAsync(async () => (await renderer.RenderComponentAsync(example, ParameterView.Empty)).ToHtmlString());

        Assert.AreNotEqual("", html.Trim());
        Assert.AreNotEqual("", ExampleSource.Of(example));
    }

    [TestMethod]
    public void EveryExampleIsInTheCatalogueOnce() =>
        CollectionAssert.AreEquivalent(
            typeof(ElementGroup).Assembly.GetTypes()
                .Where(t => t.Namespace?.StartsWith("Huisstijl.Examples", StringComparison.Ordinal) == true && t.IsAssignableTo(typeof(IComponent)) && t.Name != "_Imports").ToArray(),
            Examples.ToArray());

    [TestMethod]
    public void AddressesAreUnique()
    {
        CollectionAssert.AllItemsAreUnique(Screen.All.Select(s => s.Id).ToArray());
        CollectionAssert.AllItemsAreUnique(ElementGroup.All.Select(g => g.Id).ToArray());
        foreach (ElementGroup group in ElementGroup.All)
        {
            CollectionAssert.AllItemsAreUnique(group.Elements.Select(e => e.Id).ToArray());
        }
    }

    private sealed class NoBrowser : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => ValueTask.FromResult<TValue>(default!);
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) => ValueTask.FromResult<TValue>(default!);
    }

    private sealed class HomePage : NavigationManager
    {
        public HomePage() => Initialize("http://localhost/", "http://localhost/");
    }
}
