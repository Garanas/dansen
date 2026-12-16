using System.Text;

namespace Sites.Server;

/// <summary>The readable part of an address, made from a title.</summary>
public static class Slug
{
    /// <summary>Lower case letters and digits joined by hyphens; Dutch accents dropped (é → e), without
    /// Unicode normalization, which an invariant-globalization container may lack.</summary>
    public static string From(string title)
    {
        StringBuilder slug = new();
        foreach (char c in title.Trim().ToLowerInvariant())
        {
            char plain = c switch
            {
                'à' or 'á' or 'â' or 'ä' or 'ã' or 'å' => 'a',
                'è' or 'é' or 'ê' or 'ë' => 'e',
                'ì' or 'í' or 'î' or 'ï' => 'i',
                'ò' or 'ó' or 'ô' or 'ö' or 'õ' => 'o',
                'ù' or 'ú' or 'û' or 'ü' => 'u',
                'ç' => 'c',
                'ñ' => 'n',
                'ÿ' => 'y',
                _ => c,
            };
            if (plain is >= 'a' and <= 'z' or >= '0' and <= '9')
            {
                slug.Append(plain);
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
