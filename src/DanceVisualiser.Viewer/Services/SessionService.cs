using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Serialization.Metadata;
using DanceVisualiser.Choreography.Api;

namespace DanceVisualiser.Viewer.Services;

/// <summary>The administrator's session (a cookie the server sets) and the edits only the administrator may make.</summary>
public sealed class SessionService(HttpClient http, LessonsService lessons)
{
    public SessionDto Session { get; private set; } = new(false, false);

    public event Action? Changed;

    public async Task RefreshAsync()
    {
        try
        {
            Session = await http.GetFromJsonAsync("api/auth/session", ApiJson.Default.SessionDto) ?? Session;
        }
        catch (HttpRequestException)
        {
        }

        Changed?.Invoke();
    }

    /// <summary>Signs in; returns the problem in Dutch, or null.</summary>
    public async Task<string?> LoginAsync(string password)
    {
        HttpResponseMessage response = await http.PostAsJsonAsync("api/auth/login", new LoginInput(password), ApiJson.Default.LoginInput);
        if (response.StatusCode == HttpStatusCode.TooManyRequests)
        {
            return "Te vaak geprobeerd. Wacht een minuut.";
        }

        if (!response.IsSuccessStatusCode)
        {
            return (await ReadProblem(response))?.Message ?? "Inloggen lukte niet.";
        }

        Session = await response.Content.ReadFromJsonAsync(ApiJson.Default.SessionDto) ?? Session;
        Changed?.Invoke();
        return null;
    }

    public async Task LogoutAsync()
    {
        await http.PostAsync("api/auth/logout", null);
        Session = Session with { IsAdmin = false };
        Changed?.Invoke();
    }

    public Task<Result<CourseDto>> SaveCourseAsync(int? id, CourseInput input) =>
        Send(id is null ? HttpMethod.Post : HttpMethod.Put, id is null ? "api/courses" : $"api/courses/{id}", input, ApiJson.Default.CourseInput, ApiJson.Default.CourseDto);

    public Task<Result<LessonDto>> SaveLessonAsync(int? id, LessonInput input) =>
        Send(id is null ? HttpMethod.Post : HttpMethod.Put, id is null ? "api/lessons" : $"api/lessons/{id}", input, ApiJson.Default.LessonInput, ApiJson.Default.LessonDto);

    public Task<Result<TipDto>> SaveTipAsync(int? id, TipInput input) =>
        Send(id is null ? HttpMethod.Post : HttpMethod.Put, id is null ? "api/tips" : $"api/tips/{id}", input, ApiJson.Default.TipInput, ApiJson.Default.TipDto);

    public async Task<string?> DeleteAsync(string path)
    {
        HttpResponseMessage response = await http.DeleteAsync(path);
        lessons.Invalidate();
        return response.IsSuccessStatusCode ? null : await Failure(response);
    }

    private async Task<Result<TOut>> Send<TIn, TOut>(HttpMethod method, string path, TIn input, JsonTypeInfo<TIn> inType, JsonTypeInfo<TOut> outType)
    {
        using HttpRequestMessage request = new(method, path) { Content = JsonContent.Create(input, inType) };
        HttpResponseMessage response = await http.SendAsync(request);
        lessons.Invalidate();
        if (!response.IsSuccessStatusCode)
        {
            return new Result<TOut>(default, await Failure(response));
        }

        return new Result<TOut>(await response.Content.ReadFromJsonAsync(outType), null);
    }

    private async Task<string> Failure(HttpResponseMessage response)
    {
        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            Session = Session with { IsAdmin = false };
            Changed?.Invoke();
            return "Je bent niet (meer) ingelogd.";
        }

        return (await ReadProblem(response))?.Message ?? $"Opslaan lukte niet ({(int)response.StatusCode}).";
    }

    private static async Task<ProblemDto?> ReadProblem(HttpResponseMessage response)
    {
        try
        {
            return await response.Content.ReadFromJsonAsync(ApiJson.Default.ProblemDto);
        }
        catch (Exception exception) when (exception is System.Text.Json.JsonException or NotSupportedException)
        {
            return null;
        }
    }
}

public sealed record Result<T>(T? Value, string? Error)
{
    public bool Ok => Error is null;
}
