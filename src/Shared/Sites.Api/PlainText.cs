using System.Globalization;
using System.Text;

namespace Sites.Api;

/// <summary>Text to compare or to put in an address: lower case and without accents. Written out rather than
/// through Unicode normalization, which an invariant-globalization app or container may lack.</summary>
public static class PlainText
{
    /// <summary>"Crème Fraîche" → "creme fraiche"; trimmed.</summary>
    public static string Fold(string text)
    {
        StringBuilder plain = new(text.Length);
        foreach (char c in text.Trim().ToLowerInvariant())
        {
            // An accent typed as a character of its own (as macOS writes file names) just goes.
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                plain.Append(Fold(c));
            }
        }

        return plain.ToString();
    }

    private static char Fold(char c) => c switch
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
}
