using System.Text;
using Sites.Api;

namespace Sites.Server;

/// <summary>The readable part of an address, made from a title.</summary>
public static class Slug
{
    /// <summary>Lower case letters and digits joined by hyphens, accents dropped (é → e); at most 60 characters.</summary>
    public static string From(string title)
    {
        StringBuilder slug = new();
        foreach (char c in PlainText.Fold(title))
        {
            if (c is >= 'a' and <= 'z' or >= '0' and <= '9')
            {
                slug.Append(c);
            }
            else if (slug.Length > 0 && slug[^1] != '-')
            {
                slug.Append('-');
            }
        }

        string result = slug.ToString().Trim('-');
        return result.Length <= 60 ? result : result[..60].TrimEnd('-');
    }
}
