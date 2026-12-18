using System.Globalization;
using System.Text;

namespace Scriptorium_Nova.Web.Common;

public static class WorldSlug
{
    public static string CreateUnique(string name, ISet<string> existingSlugs)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(existingSlugs);

        string baseSlug = Normalize(name);
        string slug = baseSlug;
        int suffix = 2;

        while (!existingSlugs.Add(slug))
        {
            string suffixText = $"-{suffix.ToString(CultureInfo.InvariantCulture)}";
            int baseLength = EntityValidation.World.SlugMaxLength - suffixText.Length;
            slug = $"{baseSlug[..Math.Min(baseSlug.Length, baseLength)].TrimEnd('-')}{suffixText}";
            suffix++;
        }

        return slug;
    }

    private static string Normalize(string value)
    {
        StringBuilder slug = new();
        bool separatorPending = false;

        foreach (char character in value.Normalize(NormalizationForm.FormD))
        {
            UnicodeCategory category = CharUnicodeInfo.GetUnicodeCategory(character);
            if (category is UnicodeCategory.NonSpacingMark
                or UnicodeCategory.SpacingCombiningMark
                or UnicodeCategory.EnclosingMark)
            {
                continue;
            }

            if (char.IsAsciiLetterOrDigit(character))
            {
                if (separatorPending && slug.Length > 0)
                {
                    slug.Append('-');
                }

                slug.Append(char.ToLowerInvariant(character));
                separatorPending = false;
            }
            else if (slug.Length > 0)
            {
                separatorPending = true;
            }
        }

        string normalized = slug.Length == 0 ? "world" : slug.ToString();
        return normalized.Length <= EntityValidation.World.SlugMaxLength
            ? normalized
            : normalized[..EntityValidation.World.SlugMaxLength].TrimEnd('-');
    }
}
