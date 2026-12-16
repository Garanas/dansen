namespace Sites.Api;

/// <summary>The API routes every site has, mapped by Sites.Server. A site's own <c>ApiRoutes</c> passes
/// these on, so its code and tests name one class.</summary>
public static class SharedRoutes
{
    public const string Root = "/api";

    public static class Auth
    {
        public const string Base = Root + "/auth";
        public const string Session = Base + "/session";
        public const string Login = Base + "/login";
        public const string Logout = Base + "/logout";
    }

    public static class Photos
    {
        public const string Base = Root + "/photos";
        public const string ByName = Base + "/{name}";

        /// <summary>The small version (at most 640 pixels) for lists; the photo itself while it has none.</summary>
        public const string SmallByName = ByName + "/small";

        public static string For(string name) => $"{Base}/{Uri.EscapeDataString(name)}";

        public static string SmallFor(string name) => $"{For(name)}/small";
    }
}
