using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Koken.Recipes.Api;
using Sites.Api;

namespace Koken.Viewer.Services;

/// <summary>The administrator's session (a cookie the server sets) and the changes only they may make. Every
/// change answers with a problem in Dutch when it did not work, a lost connection included: a form never loses
/// what was typed to an exception.</summary>
public sealed class SessionService(HttpClient http, RecipeService recipes)
{
    private const string NoConnection = "Geen verbinding met de site. Probeer het zo nog eens; wat je typte staat er nog.";

    public SessionDto Session { get; private set; } = new(false, false);

    public event Action? Changed;

    /// <summary>Asks the server whether this is the administrator. Throws <see cref="HttpRequestException"/> without a connection.</summary>
    public async Task RefreshAsync()
    {
        Session = await http.GetFromJsonAsync(ApiRoutes.Auth.Session, ApiJson.Default.SessionDto) ?? Session;
        Changed?.Invoke();
    }

    /// <summary>Signs in; returns the problem in Dutch, or null.</summary>
    public async Task<string?> LoginAsync(string password)
    {
        try
        {
            using HttpResponseMessage response = await http.PostAsJsonAsync(ApiRoutes.Auth.Login, new LoginInput(password), ApiJson.Default.LoginInput);
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                return "Te vaak geprobeerd. Wacht een minuut.";
            }

            if (!response.IsSuccessStatusCode)
            {
                return (await ReadProblem(response))?.Message ?? "Inloggen lukte niet.";
            }

            Session = await response.Content.ReadFromJsonAsync(ApiJson.Default.SessionDto) ?? Session;
        }
        catch (HttpRequestException)
        {
            return "Geen verbinding met de site. Probeer het zo nog eens.";
        }

        Changed?.Invoke();
        return null;
    }

    public async Task LogoutAsync()
    {
        try
        {
            using HttpResponseMessage response = await http.PostAsync(ApiRoutes.Auth.Logout, null);
            response.EnsureSuccessStatusCode();
        }
        catch (HttpRequestException)
        {
            // Still signed in: the page keeps showing that.
            return;
        }

        Session = Session with { IsAdmin = false };
        Changed?.Invoke();
    }

    public Task<Result<RecipeDto>> SaveRecipeAsync(int? id, RecipeInput input) =>
        Save(id is int known ? ApiRoutes.Recipes.For(known) : null, ApiRoutes.Recipes.Base, input, ApiJson.Default.RecipeInput, ApiJson.Default.RecipeDto);

    public Task<Result<IngredientDto>> SaveIngredientAsync(int? id, IngredientInput input) =>
        Save(id is int known ? ApiRoutes.Ingredients.For(known) : null, ApiRoutes.Ingredients.Base, input, ApiJson.Default.IngredientInput, ApiJson.Default.IngredientDto);

    public Task<Result<UnitDto>> SaveUnitAsync(int? id, UnitInput input) =>
        Save(id is int known ? ApiRoutes.Units.For(known) : null, ApiRoutes.Units.Base, input, ApiJson.Default.UnitInput, ApiJson.Default.UnitDto);

    public Task<Result<ToolDto>> SaveToolAsync(int? id, ToolInput input) =>
        Save(id is int known ? ApiRoutes.Tools.For(known) : null, ApiRoutes.Tools.Base, input, ApiJson.Default.ToolInput, ApiJson.Default.ToolDto);

    /// <summary>Deletes what is at <paramref name="path"/>; returns the problem in Dutch, or null.</summary>
    public async Task<string?> DeleteAsync(string path) => (await Send(HttpMethod.Delete, path, null)).Error;

    /// <summary>Uploads a photo the browser has already made small (a JPEG).</summary>
    public Task<Result<PhotoDto>> UploadPhotoAsync(byte[] jpeg) =>
        Send(HttpMethod.Post, ApiRoutes.Photos.Base, Image(jpeg, "image/jpeg"), ApiJson.Default.PhotoDto);

    /// <summary>Uploads the small version (at most 640 pixels) of a photo already uploaded.</summary>
    public async Task UploadSmallPhotoAsync(string name, byte[] image, string contentType) =>
        await Send(HttpMethod.Post, ApiRoutes.Photos.SmallFor(name), Image(image, contentType));

    private static ByteArrayContent Image(byte[] image, string contentType)
    {
        ByteArrayContent content = new(image);
        content.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        return content;
    }

    /// <summary>PUT to the address of what is there, or POST a new one to the list.</summary>
    private Task<Result<TOut>> Save<TIn, TOut>(string? existing, string list, TIn input, JsonTypeInfo<TIn> inType, JsonTypeInfo<TOut> outType) =>
        Send(existing is null ? HttpMethod.Post : HttpMethod.Put, existing ?? list, JsonContent.Create(input, inType), outType);

    private async Task<Result<TOut>> Send<TOut>(HttpMethod method, string path, HttpContent content, JsonTypeInfo<TOut> outType)
    {
        (string? body, string? error) = await Send(method, path, content);
        return error is null ? new Result<TOut>(JsonSerializer.Deserialize(body!, outType), null) : new Result<TOut>(default, error);
    }

    private async Task<(string? Body, string? Error)> Send(HttpMethod method, string path, HttpContent? content)
    {
        try
        {
            using HttpRequestMessage request = new(method, path) { Content = content };
            using HttpResponseMessage response = await http.SendAsync(request);
            recipes.Invalidate();
            if (response.IsSuccessStatusCode)
            {
                return (await response.Content.ReadAsStringAsync(), null);
            }

            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                Session = Session with { IsAdmin = false };
                Changed?.Invoke();
                return (null, "Je bent niet meer ingelogd. Log opnieuw in; wat je typte staat er nog.");
            }

            return (null, (await ReadProblem(response))?.Message
                ?? (response.StatusCode == HttpStatusCode.NotFound ? "Dit bestaat niet meer. Misschien is het in een ander venster verwijderd."
                    : $"Dat lukte niet ({(int)response.StatusCode})."));
        }
        catch (HttpRequestException)
        {
            return (null, NoConnection);
        }
    }

    private static async Task<ProblemDto?> ReadProblem(HttpResponseMessage response)
    {
        try
        {
            return await response.Content.ReadFromJsonAsync(ApiJson.Default.ProblemDto);
        }
        catch (Exception exception) when (exception is JsonException or NotSupportedException)
        {
            return null;
        }
    }
}

public sealed record Result<T>(T? Value, string? Error);
