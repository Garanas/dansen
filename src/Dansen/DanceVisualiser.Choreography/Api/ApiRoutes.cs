using Sites.Api;

namespace DanceVisualiser.Choreography.Api;

/// <summary>Every API route, built from one root. The constants are route patterns for the server
/// (<c>{id:int}</c>, <c>{name}</c>); the methods give the address of one item.</summary>
public static class ApiRoutes
{
    public const string Root = SharedRoutes.Root;

    /// <summary>Any path under the root: unknown API paths are a 404, not a page of the app.</summary>
    public const string Unknown = Root + "/{**rest}";

    public const string Health = "/healthz";

    /// <summary>The diary as an RSS feed: moments and dated lessons, newest first. Outside the root, at the
    /// address feed readers look for.</summary>
    public const string Feed = "/feed.xml";

    /// <summary>For search engines: every page worth listing, and what they may not crawl.</summary>
    public const string Sitemap = "/sitemap.xml";
    public const string Robots = "/robots.txt";

    public static class Catalog
    {
        public const string Base = Root + "/catalog";
    }

    /// <summary>The sign-in, the same on every site (Sites.Server).</summary>
    public static class Auth
    {
        public const string Session = SharedRoutes.Auth.Session;
        public const string Login = SharedRoutes.Auth.Login;
        public const string Logout = SharedRoutes.Auth.Logout;
    }

    public static class Courses
    {
        public const string Base = Root + "/courses";
        public const string ById = Base + "/{id:int}";

        public static string For(int id) => $"{Base}/{id}";
    }

    public static class Lessons
    {
        public const string Base = Root + "/lessons";
        public const string ById = Base + "/{id:int}";

        public static string For(int id) => $"{Base}/{id}";
    }

    public static class Tips
    {
        public const string Base = Root + "/tips";
        public const string ById = Base + "/{id:int}";

        public static string For(int id) => $"{Base}/{id}";
    }

    /// <summary>The people tips come from: only the administrator reads them as a list.</summary>
    public static class People
    {
        public const string Base = Root + "/people";
        public const string ById = Base + "/{id:int}";

        public static string For(int id) => $"{Base}/{id}";
    }

    public static class Moments
    {
        public const string Base = Root + "/moments";
        public const string ById = Base + "/{id:int}";

        public static string For(int id) => $"{Base}/{id}";
    }

    public static class Locations
    {
        public const string Base = Root + "/locations";
        public const string ById = Base + "/{id:int}";

        public static string For(int id) => $"{Base}/{id}";
    }

    public static class Music
    {
        public const string Base = Root + "/music";
        public const string ById = Base + "/{id:int}";

        /// <summary>Title, artist and picture of a pasted link, from the service (admin only).</summary>
        public const string Lookup = Base + "/lookup";

        public static string For(int id) => $"{Base}/{id}";
    }

    public static class Profile
    {
        public const string Base = Root + "/profile";
    }

    /// <summary>The photos, the same on every site (Sites.Server).</summary>
    public static class Photos
    {
        public const string Base = SharedRoutes.Photos.Base;
        public const string ByName = SharedRoutes.Photos.ByName;
        public const string SmallByName = SharedRoutes.Photos.SmallByName;

        public static string For(string name) => SharedRoutes.Photos.For(name);

        public static string SmallFor(string name) => SharedRoutes.Photos.SmallFor(name);
    }
}
