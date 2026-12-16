namespace Sites.Api;

/// <summary>An uploaded photo: its name, served at api/photos/{name}.</summary>
public sealed record PhotoDto(string Name);

public sealed record LoginInput(string Password);

public sealed record SessionDto(bool IsAdmin, bool LoginAvailable);

/// <summary>A refused edit: the field and what is wrong, in Dutch.</summary>
public sealed record ProblemDto(string Message, IReadOnlyDictionary<string, string>? Fields = null);
