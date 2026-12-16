using Microsoft.JSInterop;

namespace Sites.Ui.Services;

/// <summary>Light, dark or following the system ("auto"). wwwroot/js/mode.js keeps the choice and applies it before
/// the first paint; this asks for it and changes it.</summary>
public sealed class ModeService(IJSRuntime js)
{
    public string Mode { get; private set; } = "auto";

    public event Action? Changed;

    public async Task LoadAsync()
    {
        Mode = await js.InvokeAsync<string>("sitesMode.get");
        Changed?.Invoke();
    }

    public async Task SetAsync(string mode)
    {
        Mode = mode;
        await js.InvokeVoidAsync("sitesMode.set", mode);
        Changed?.Invoke();
    }

    public Task CycleAsync() => SetAsync(Mode switch { "auto" => "light", "light" => "dark", _ => "auto" });
}
