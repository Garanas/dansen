using System.Text.Json;
using System.Text.Json.Serialization;

namespace DanceVisualiser.Viewer.Services;

/// <summary>How the player looks and plays, per device: saved in localStorage under dansen.instellingen.v1.</summary>
public sealed class PlayerSettings
{
    /// <summary>Playback speed as a share of the dance's tempo: 0.25, 0.5, 0.75 or 1.</summary>
    public double Speed { get; set; } = 0.5;

    /// <summary>both, lead or follow: whom the camera watches; the other is drawn faint.</summary>
    public string View { get; set; } = "both";

    /// <summary>follow, rotate or fixed.</summary>
    public string Camera { get; set; } = "follow";

    /// <summary>Human variation, 0 to 1.</summary>
    public double Variation { get; set; } = 0.35;

    /// <summary>Ghost steps: how many counts ahead the coming landings are drawn (0, 1, 2 or 4).</summary>
    public int Ahead { get; set; } = 1;

    public bool Trail { get; set; } = true;

    public bool Balance { get; set; } = true;

    /// <summary>Stop after every count.</summary>
    public bool CountByCount { get; set; }

    public bool Metronome { get; set; }

    /// <summary>auto, light or dark.</summary>
    public string Mode { get; set; } = "auto";

    public PlayerSettings Clone() => (PlayerSettings)MemberwiseClone();
}

[JsonSerializable(typeof(PlayerSettings))]
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
internal sealed partial class SettingsJson : JsonSerializerContext;

public sealed class Settings(BrowserStorage storage)
{
    public const string Key = "dansen.instellingen.v1";

    public PlayerSettings Current { get; private set; } = new();

    public event Action? Changed;

    public async Task LoadAsync()
    {
        string? json = await storage.GetAsync(Key);
        if (string.IsNullOrEmpty(json))
        {
            return;
        }

        try
        {
            PlayerSettings? loaded = JsonSerializer.Deserialize(json, SettingsJson.Default.PlayerSettings);
            if (loaded is not null)
            {
                Current = Sanitize(loaded);
            }
        }
        catch (JsonException)
        {
        }
    }

    public async Task UpdateAsync(Action<PlayerSettings> change)
    {
        PlayerSettings next = Current.Clone();
        change(next);
        Current = Sanitize(next);
        await storage.SetAsync(Key, JsonSerializer.Serialize(Current, SettingsJson.Default.PlayerSettings));
        Changed?.Invoke();
    }

    private static PlayerSettings Sanitize(PlayerSettings s)
    {
        s.Speed = s.Speed is 0.25 or 0.5 or 0.75 or 1 ? s.Speed : 0.5;
        s.View = s.View is "both" or "lead" or "follow" ? s.View : "both";
        s.Camera = s.Camera is "follow" or "rotate" or "fixed" ? s.Camera : "follow";
        s.Variation = Math.Clamp(s.Variation, 0, 1);
        s.Ahead = s.Ahead is 0 or 1 or 2 or 4 ? s.Ahead : 1;
        s.Mode = s.Mode is "auto" or "light" or "dark" ? s.Mode : "auto";
        return s;
    }
}
