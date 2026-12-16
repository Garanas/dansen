using Sites.Api;

namespace Koken.Recipes.Api;

/// <summary>Every API route, built from one root. The constants are route patterns for the server
/// (<c>{id:int}</c>, <c>{slug}</c>); the methods give the address of one item.</summary>
public static class ApiRoutes
{
    public const string Root = SharedRoutes.Root;

    /// <summary>Any path under the root: unknown API paths are a 404, not a page of the app.</summary>
    public const string Unknown = Root + "/{**rest}";

    public const string Health = "/healthz";

    /// <summary>For search engines: every page worth listing, and what they may not crawl.</summary>
    public const string Sitemap = "/sitemap.xml";
    public const string Robots = "/robots.txt";

    /// <summary>The sign-in, the same on every site (Sites.Server).</summary>
    public static class Auth
    {
        public const string Session = SharedRoutes.Auth.Session;
        public const string Login = SharedRoutes.Auth.Login;
        public const string Logout = SharedRoutes.Auth.Logout;
    }

    /// <summary>The photos, the same on every site (Sites.Server).</summary>
    public static class Photos
    {
        public const string Base = SharedRoutes.Photos.Base;

        public static string For(string name) => SharedRoutes.Photos.For(name);

        public static string SmallFor(string name) => SharedRoutes.Photos.SmallFor(name);
    }

    /// <summary>Read by slug, as in the address of the page; changed by id.</summary>
    public static class Recipes
    {
        public const string Base = Root + "/recipes";
        public const string ById = Base + "/{id:int}";
        public const string BySlug = Base + "/{slug}";

        public static string For(int id) => $"{Base}/{id}";

        public static string For(string slug) => $"{Base}/{Uri.EscapeDataString(slug)}";
    }

    public static class Ingredients
    {
        public const string Base = Root + "/ingredients";
        public const string ById = Base + "/{id:int}";

        public static string For(int id) => $"{Base}/{id}";
    }

    public static class Tools
    {
        public const string Base = Root + "/tools";
        public const string ById = Base + "/{id:int}";

        public static string For(int id) => $"{Base}/{id}";
    }

    public static class Units
    {
        public const string Base = Root + "/units";
        public const string ById = Base + "/{id:int}";

        public static string For(int id) => $"{Base}/{id}";
    }
}
