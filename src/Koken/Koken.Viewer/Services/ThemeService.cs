namespace Koken.Viewer.Services;

/// <summary>Light, dark or following the system ("auto"), per device. js/mode.js applies the saved choice before
/// the first paint.</summary>
public sealed class ThemeService(Browser browser)
{
    private const string Key = "koken.weergave.v1";

    public string Mode { get; private set; } = "auto";

    public async Task InitializeAsync()
    {
        Mode = await browser.GetAsync(Key) is ("light" or "dark") and string saved ? saved : "auto";
        await browser.ApplyModeAsync(Mode);
    }

    public async Task CycleAsync()
    {
        Mode = Mode switch { "auto" => "light", "light" => "dark", _ => "auto" };
        await browser.SetAsync(Key, Mode);
        await browser.ApplyModeAsync(Mode);
    }
}
