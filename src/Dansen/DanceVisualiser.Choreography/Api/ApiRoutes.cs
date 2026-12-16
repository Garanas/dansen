namespace DanceVisualiser.Choreography.Api;

/// <summary>Every API route, built from one root. The constants are route patterns for the server
/// (<c>{id:int}</c>, <c>{name}</c>); the methods give the address of one item.</summary>
public static class ApiRoutes
{
    public const string Root = "/api";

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

    public static class Auth
    {
        public const string Base = Root + "/auth";
        public const string Session = Base + "/session";
        public const string Login = Base + "/login";
        public const string Logout = Base + "/logout";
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
