using System.Text;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Services.Interfaces;

namespace Scriptorium_Nova.Web.Services.Implementations;

public class EntryLinkResolver : IEntryLinkResolver
{
    private static readonly Regex CrossLinkPattern = new(
        @"\[\[(?<name>[^\r\n]*?)\]\]",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private readonly ApplicationDbContext context;
    private readonly IWorldAccessService worldAccess;

    public EntryLinkResolver(ApplicationDbContext context, IWorldAccessService worldAccess)
    {
        this.context = context;
        this.worldAccess = worldAccess;
    }

    public async Task<string?> ResolveAsync(string? markdown, int worldId)
    {
        await worldAccess.RequireRoleAsync(worldId, WorldRole.Reader);

        if (string.IsNullOrWhiteSpace(markdown))
        {
            return markdown;
        }

        MatchCollection matches = CrossLinkPattern.Matches(markdown);
        string[] normalizedNames = matches
            .Select(match => match.Groups["name"].Value.Trim())
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Select(UniqueNameNormalizer.Normalize)
            .Distinct()
            .ToArray();

        if (normalizedNames.Length == 0)
        {
            return markdown;
        }

        var matchingEntries = await context.Entries
            .AsNoTracking()
            .Where(entry => entry.WorldId == worldId && normalizedNames.Contains(entry.NameNormalized))
            .Select(entry => new { entry.Id, entry.NameNormalized })
            .ToListAsync();

        Dictionary<string, int?> entryIdsByName = matchingEntries
            .GroupBy(entry => entry.NameNormalized)
            .ToDictionary(
                group => group.Key,
                group => group.Count() == 1 ? (int?)group.Single().Id : null);

        return CrossLinkPattern.Replace(markdown, match =>
        {
            string name = match.Groups["name"].Value.Trim();
            if (string.IsNullOrWhiteSpace(name))
            {
                return match.Value;
            }

            string escapedName = EscapeMarkdownLabel(name);
            string normalizedName = UniqueNameNormalizer.Normalize(name);
            if (entryIdsByName.TryGetValue(normalizedName, out int? entryId) && entryId.HasValue)
            {
                return $"[{escapedName}](/Entries/Details/{entryId.Value})";
            }

            return $"[Missing page: {escapedName}](#missing-page)";
        });
    }

    private static string EscapeMarkdownLabel(string label)
    {
        StringBuilder escaped = new(label.Length);
        foreach (char character in label)
        {
            if (IsMarkdownPunctuation(character))
            {
                escaped.Append('\\');
            }

            escaped.Append(character);
        }

        return escaped.ToString();
    }

    private static bool IsMarkdownPunctuation(char character) =>
        character is >= '!' and <= '/' or >= ':' and <= '@' or >= '[' and <= '`' or >= '{' and <= '~';
}
