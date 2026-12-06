using Microsoft.JSInterop;

namespace DanceVisualiser.Viewer.Services;

/// <summary>Light, dark or following the system. index.html applies the saved choice before the first paint;
/// this keeps the toggle in step and applies changes (dansen.applyMode in wwwroot/js/app.js).</summary>
public sealed class ThemeService(Settings settings, IJSRuntime js)
{
    public string Mode => settings.Current.Mode;

    public event Action? Changed;

    public async Task InitializeAsync() => await js.InvokeVoidAsync("dansen.applyMode", Mode);

    public async Task CycleAsync()
    {
        string next = Mode switch { "auto" => "light", "light" => "dark", _ => "auto" };
        await settings.UpdateAsync(s => s.Mode = next);
        await js.InvokeVoidAsync("dansen.applyMode", next);
        Changed?.Invoke();
    }
}
