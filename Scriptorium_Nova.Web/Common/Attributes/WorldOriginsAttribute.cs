using System.ComponentModel.DataAnnotations;
using Scriptorium_Nova.Web.Common;

namespace Scriptorium_Nova.Web.Common.Attributes;

[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter)]
public sealed class WorldOriginsAttribute : ValidationAttribute
{
    public WorldOriginsAttribute()
    {
        ErrorMessage = "Enter one HTTP or HTTPS origin per line, such as https://example.com, without a path.";
    }

    public override bool IsValid(object? value)
    {
        if (value is not string origins || string.IsNullOrWhiteSpace(origins))
        {
            return true;
        }

        IReadOnlyList<string> parsed = WorldOrigin.Parse(origins);
        return parsed.Count == origins.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).Length
            && parsed.All(WorldOrigin.IsValid)
            && parsed.Distinct(StringComparer.OrdinalIgnoreCase).Count() == parsed.Count;
    }
}
