using Sites.Api;

namespace Sites.Server;

public static class Problems
{
    /// <summary>400 with one Dutch message, for one input field.</summary>
    public static IResult Refuse(string message, string field) =>
        Results.BadRequest(new ProblemDto(message, new Dictionary<string, string> { [field] = message }));
}
