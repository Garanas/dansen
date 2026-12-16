using Microsoft.JSInterop;

namespace Koken.Viewer.Services;

/// <summary>What the app needs of the browser, through wwwroot/js/app.js. Storage that fails (a private window, a
/// full store) is ignored: what would be kept then lasts until the page is closed.</summary>
public sealed class Browser(IJSRuntime js)
{
    public ValueTask<string?> GetAsync(string key) => js.InvokeAsync<string?>("koken.getItem", key);

    public ValueTask SetAsync(string key, string value) => js.InvokeVoidAsync("koken.setItem", key, value);

    public ValueTask ApplyModeAsync(string mode) => js.InvokeVoidAsync("koken.applyMode", mode);

    public ValueTask<bool> OnlineAsync() => js.InvokeAsync<bool>("koken.online");

    public ValueTask<bool> CanShareAsync() => js.InvokeAsync<bool>("koken.canShare");

    /// <summary>Answers "shared", "cancelled", "copied" or "failed".</summary>
    public ValueTask<string> ShareAsync(string title, string text, string url) => js.InvokeAsync<string>("koken.share", title, text, url);

    public ValueTask<bool> ConfirmAsync(string question) => js.InvokeAsync<bool>("confirm", question);

    public ValueTask FocusAsync(string id) => js.InvokeVoidAsync("koken.focus", id);
}
