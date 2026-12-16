using System.ComponentModel.DataAnnotations;
using Scriptorium_Nova.Web.Common;

namespace Scriptorium_Nova.Web.Common.Attributes;

[AttributeUsage(AttributeTargets.Property)]
public sealed class TagListAttribute : ValidationAttribute
{
    public TagListAttribute()
    {
        ErrorMessage = "Tags must contain no more than 10 distinct names, each 30 characters or fewer.";
    }

    public override bool IsValid(object? value)
    {
        if (value is not string input || string.IsNullOrWhiteSpace(input))
        {
            return true;
        }

        string[] tags = input.Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(part => part.Trim().Normalize().ToLowerInvariant())
            .Where(tag => tag.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        return tags.Length <= EntityValidation.Tag.MaxTagsPerEntry &&
            tags.All(tag => tag.Length <= EntityValidation.Tag.NameMaxLength);
    }
}
