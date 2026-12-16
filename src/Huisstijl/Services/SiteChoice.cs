using Microsoft.JSInterop;

namespace Huisstijl.Services;

/// <summary>Whose accent everything is shown in (wwwroot/js/huisstijl.js keeps it).</summary>
public sealed class SiteChoice(IJSRuntime js) : IDisposable
{
    private DotNetObjectReference<SiteChoice>? self;

    public SiteInfo Current { get; private set; } = SiteInfo.All[0];

    public event Action? Changed;

    public async Task LoadAsync()
    {
        self = DotNetObjectReference.Create(this);
        await js.InvokeVoidAsync("huisstijl.onSite", self);
        SiteChanged(await js.InvokeAsync<string>("huisstijl.site"));
    }

    public async Task SetAsync(string id)
    {
        await js.InvokeVoidAsync("huisstijl.setSite", id);
        SiteChanged(id);
    }

    [JSInvokable]
    public void SiteChanged(string id)
    {
        Current = SiteInfo.All.FirstOrDefault(s => s.Id == id) ?? SiteInfo.All[0];
        Changed?.Invoke();
    }

    public void Dispose() => self?.Dispose();
}
