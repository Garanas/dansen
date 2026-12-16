namespace Sites.Server;

/// <summary>What sets one site apart for the shared server code.</summary>
/// <param name="Name">Lower case, e.g. "dansen". Names the sign-in cookie, the cookie keys and the database
/// copies: changing it signs the administrator out and hides the older copies from the clean-up.</param>
/// <param name="Title">The name as people know it, e.g. "Dansen": in link previews.</param>
/// <param name="DevelopmentPassword">The password documented for Development; refused anywhere else.</param>
/// <param name="ContentSecurityPolicy">From <see cref="SecurityHeaders.Policy"/>.</param>
public sealed record Site(string Name, string Title, string DevelopmentPassword, string ContentSecurityPolicy);
