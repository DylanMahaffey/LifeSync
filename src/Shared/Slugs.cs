using System.Globalization;
using System.Text;

namespace LifeSync;

/// <summary>Turns a title into the last part of a web address: "Mom's Crème Brûlée!" is "moms-creme-brulee".</summary>
public static class Slugs
{
    private const int Longest = 80;

    /// <summary>Leaves room for the number that is added when someone uses a title again.</summary>
    public const int LongestWithNumber = Longest + 10;

    /// <param name="title">What the person called it.</param>
    /// <param name="whenEmpty">What to use for a title without any letters or digits.</param>
    public static string From(string title, string whenEmpty)
    {
        var result = Shorten(Simplify(title)).Trim('-');
        return result.Length == 0 ? whenEmpty : result;
    }

    /// <summary>The words in small letters, without accents on Latin letters, and with a dash between them.</summary>
    public static string Simplify(string text)
    {
        var slug = new StringBuilder();
        var followsLatin = false;
        foreach (var rune in text.Normalize(NormalizationForm.FormD).ToLowerInvariant().EnumerateRunes())
        {
            // Accents are separate characters here. Latin letters can lose them, but in other alphabets they are part of
            // the letter: without them, "が" would become "か".
            var isMark = Rune.GetUnicodeCategory(rune)
                is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark;
            if (rune.Value is '\'' or '’' || (isMark && followsLatin))
            {
                continue;
            }

            followsLatin = rune.Value is >= 'a' and <= 'z';
            var follows = slug.Length > 0 && slug[^1] != '-';
            if (Rune.IsLetterOrDigit(rune) || (isMark && follows))
            {
                slug.Append(rune);
            }
            else if (follows)
            {
                slug.Append('-');
            }
        }

        return slug.ToString().Normalize();
    }

    /// <summary>Makes an address that someone typed comparable with a saved one.</summary>
    public static string Normalize(string slug) => slug.Normalize().ToLowerInvariant();

    private static string Shorten(string slug)
    {
        if (slug.Length <= Longest)
        {
            return slug;
        }

        var lastWordEnd = slug.LastIndexOf('-', Longest);
        return lastWordEnd > 0 ? slug[..lastWordEnd]
            : slug[..(char.IsHighSurrogate(slug[Longest - 1]) ? Longest - 1 : Longest)];
    }
}
