using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Serialization.Metadata;
using DanceVisualiser.Choreography.Api;
using Sites.Api;

namespace DanceVisualiser.Viewer.Services;

/// <summary>The administrator's session (a cookie the server sets) and the edits only the administrator may make.</summary>
public sealed class SessionService(HttpClient http, LessonsService lessons, DiaryService diary)
{
    public SessionDto Session { get; private set; } = new(false, false);

    public event Action? Changed;

    public async Task RefreshAsync()
    {
        bool wasAdmin = Session.IsAdmin;
        try
        {
            Session = await http.GetFromJsonAsync(ApiRoutes.Auth.Session, ApiJson.Default.SessionDto) ?? Session;
        }
        catch (HttpRequestException)
        {
        }

        if (Session.IsAdmin != wasAdmin)
        {
            Forget();
        }

        Changed?.Invoke();
    }

    /// <summary>Signs in; returns the problem in Dutch, or null.</summary>
    public async Task<string?> LoginAsync(string password)
    {
        HttpResponseMessage response = await http.PostAsJsonAsync(ApiRoutes.Auth.Login, new LoginInput(password), ApiJson.Default.LoginInput);
        if (response.StatusCode == HttpStatusCode.TooManyRequests)
        {
            return "Te vaak geprobeerd. Wacht een minuut.";
        }

        if (!response.IsSuccessStatusCode)
        {
            return (await ReadProblem(response))?.Message ?? "Inloggen lukte niet.";
        }

        Session = await response.Content.ReadFromJsonAsync(ApiJson.Default.SessionDto) ?? Session;
        Forget();
        Changed?.Invoke();
        return null;
    }

    public async Task LogoutAsync()
    {
        await http.PostAsync(ApiRoutes.Auth.Logout, null);
        Session = Session with { IsAdmin = false };
        Forget();
        Changed?.Invoke();
    }

    // The administrator also gets the concepts (lessons and moments marked Draft): what was loaded before
    // signing in or out is the other person's view.
    private void Forget()
    {
        lessons.Invalidate();
        diary.Invalidate();
    }

    public Task<Result<CourseDto>> SaveCourseAsync(int? id, CourseInput input) =>
        Send(id is null ? HttpMethod.Post : HttpMethod.Put, id is null ? ApiRoutes.Courses.Base : ApiRoutes.Courses.For(id.Value), input, ApiJson.Default.CourseInput, ApiJson.Default.CourseDto);

    public Task<Result<LessonDto>> SaveLessonAsync(int? id, LessonInput input) =>
        Send(id is null ? HttpMethod.Post : HttpMethod.Put, id is null ? ApiRoutes.Lessons.Base : ApiRoutes.Lessons.For(id.Value), input, ApiJson.Default.LessonInput, ApiJson.Default.LessonDto);

    public Task<Result<TipDto>> SaveTipAsync(int? id, TipInput input) =>
        Send(id is null ? HttpMethod.Post : HttpMethod.Put, id is null ? ApiRoutes.Tips.Base : ApiRoutes.Tips.For(id.Value), input, ApiJson.Default.TipInput, ApiJson.Default.TipDto);

    public Task<Result<PersonDto>> SavePersonAsync(int? id, PersonInput input) =>
        Send(id is null ? HttpMethod.Post : HttpMethod.Put, id is null ? ApiRoutes.People.Base : ApiRoutes.People.For(id.Value), input, ApiJson.Default.PersonInput, ApiJson.Default.PersonDto);

    /// <summary>The people tips come from: only for the administrator, so not cached with the public data.</summary>
    public async Task<IReadOnlyList<PersonDto>> PeopleAsync()
    {
        try
        {
            return await http.GetFromJsonAsync(ApiRoutes.People.Base, ApiJson.Default.ListPersonDto) ?? [];
        }
        catch (HttpRequestException)
        {
            return [];
        }
    }

    public Task<Result<MomentDto>> SaveMomentAsync(int? id, MomentInput input) =>
        Send(id is null ? HttpMethod.Post : HttpMethod.Put, id is null ? ApiRoutes.Moments.Base : ApiRoutes.Moments.For(id.Value), input, ApiJson.Default.MomentInput, ApiJson.Default.MomentDto);

    public Task<Result<LocationDto>> SaveLocationAsync(int? id, LocationInput input) =>
        Send(id is null ? HttpMethod.Post : HttpMethod.Put, id is null ? ApiRoutes.Locations.Base : ApiRoutes.Locations.For(id.Value), input, ApiJson.Default.LocationInput, ApiJson.Default.LocationDto);

    public Task<Result<MusicDto>> SaveMusicAsync(int? id, MusicInput input) =>
        Send(id is null ? HttpMethod.Post : HttpMethod.Put, id is null ? ApiRoutes.Music.Base : ApiRoutes.Music.For(id.Value), input, ApiJson.Default.MusicInput, ApiJson.Default.MusicDto);

    /// <summary>What YouTube or Spotify tells about a pasted link (title, artist, picture).</summary>
    public Task<Result<MusicLookupDto>> LookupMusicAsync(string url) =>
        Send(HttpMethod.Post, ApiRoutes.Music.Lookup, new MusicLookupInput(url), ApiJson.Default.MusicLookupInput, ApiJson.Default.MusicLookupDto);

    public Task<Result<ProfileDto>> SaveProfileAsync(ProfileDto input) =>
        Send(HttpMethod.Put, ApiRoutes.Profile.Base, input, ApiJson.Default.ProfileDto, ApiJson.Default.ProfileDto);

    /// <summary>Uploads a photo the browser has already made small (a JPEG); returns its name.</summary>
    public async Task<Result<PhotoDto>> UploadPhotoAsync(Stream jpeg)
    {
        using StreamContent content = new(jpeg);
        content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/jpeg");
        HttpResponseMessage response = await http.PostAsync(ApiRoutes.Photos.Base, content);
        if (!response.IsSuccessStatusCode)
        {
            return new Result<PhotoDto>(null, await Failure(response));
        }

        return new Result<PhotoDto>(await response.Content.ReadFromJsonAsync(ApiJson.Default.PhotoDto), null);
    }

    /// <summary>Uploads the small version (at most 640 pixels) of a photo already uploaded; returns the
    /// problem in Dutch, or null.</summary>
    public async Task<string?> UploadSmallPhotoAsync(string name, byte[] image, string contentType)
    {
        using ByteArrayContent content = new(image);
        content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(contentType);
        HttpResponseMessage response = await http.PostAsync(ApiRoutes.Photos.SmallFor(name), content);
        return response.IsSuccessStatusCode ? null : await Failure(response);
    }

    public async Task<string?> DeleteAsync(string path)
    {
        HttpResponseMessage response = await http.DeleteAsync(path);
        lessons.Invalidate();
        diary.Invalidate();
        return response.IsSuccessStatusCode ? null : await Failure(response);
    }

    private async Task<Result<TOut>> Send<TIn, TOut>(HttpMethod method, string path, TIn input, JsonTypeInfo<TIn> inType, JsonTypeInfo<TOut> outType)
    {
        using HttpRequestMessage request = new(method, path) { Content = JsonContent.Create(input, inType) };
        HttpResponseMessage response = await http.SendAsync(request);
        lessons.Invalidate();
        diary.Invalidate();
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
