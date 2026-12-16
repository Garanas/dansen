using Microsoft.JSInterop;

namespace DanceVisualiser.Viewer.Services;

/// <summary>localStorage, through wwwroot/js/app.js. Failures (private mode, a full store) are ignored:
/// settings then last until the page is closed.</summary>
public sealed class BrowserStorage(IJSRuntime js)
{
    public async Task<string?> GetAsync(string key)
    {
        try
        {
            return await js.InvokeAsync<string?>("dansen.getItem", key);
        }
        catch (JSException)
        {
            return null;
        }
    }

    public async Task SetAsync(string key, string value)
    {
        try
        {
            await js.InvokeVoidAsync("dansen.setItem", key, value);
        }
        catch (JSException)
        {
        }
    }

    public async Task RemoveAsync(string key)
    {
        try
        {
            await js.InvokeVoidAsync("dansen.removeItem", key);
        }
        catch (JSException)
        {
        }
    }
}
