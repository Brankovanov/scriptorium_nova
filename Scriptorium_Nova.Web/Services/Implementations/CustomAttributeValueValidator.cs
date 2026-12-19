using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Interfaces;

namespace Scriptorium_Nova.Web.Services.Implementations;

public sealed class CustomAttributeValueValidator : ICustomAttributeValueValidator
{
    private readonly ApplicationDbContext context;
    private readonly IWorldAccessService worldAccess;

    public CustomAttributeValueValidator(ApplicationDbContext context, IWorldAccessService worldAccess)
    {
        this.context = context;
        this.worldAccess = worldAccess;
    }

    public async Task<ServiceResult> ValidateAsync(
        int worldId,
        AttributeDataType dataType,
        bool required,
        string? value,
        IReadOnlyCollection<string> choices)
    {
        await worldAccess.RequireRoleAsync(worldId, WorldRole.Reader);
        ArgumentNullException.ThrowIfNull(choices);

        if (!Enum.IsDefined(dataType))
        {
            return ServiceResult.Failure("The attribute type is invalid.");
        }

        if (value != null && value.Length > EntityValidation.CustomAttribute.ValueMaxLength)
        {
            return ServiceResult.Failure($"The value cannot exceed {EntityValidation.CustomAttribute.ValueMaxLength} characters.");
        }

        if (string.IsNullOrWhiteSpace(value))
        {
            return required ? ServiceResult.Failure("A value is required.") : ServiceResult.Success();
        }

        switch (dataType)
        {
            case AttributeDataType.Text:
                return ServiceResult.Success();
            case AttributeDataType.Number:
                return decimal.TryParse(value, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                    CultureInfo.InvariantCulture, out _)
                    ? ServiceResult.Success()
                    : ServiceResult.Failure("Enter a valid number using a decimal point.");
            case AttributeDataType.Date:
                return DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out _)
                    ? ServiceResult.Success()
                    : ServiceResult.Failure("Enter a valid date in YYYY-MM-DD format.");
            case AttributeDataType.Choice:
                return choices.Contains(value, StringComparer.Ordinal)
                    ? ServiceResult.Success()
                    : ServiceResult.Failure("Select an available choice.");
            case AttributeDataType.EntryReference:
                if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int entryId) || entryId <= 0)
                {
                    return ServiceResult.Failure("Select a valid entry in this world.");
                }

                bool exists = await context.Entries.AsNoTracking()
                    .AnyAsync(entry => entry.Id == entryId && entry.WorldId == worldId);
                return exists ? ServiceResult.Success() : ServiceResult.Failure("Select a valid entry in this world.");
            default:
                return ServiceResult.Failure("The attribute type is invalid.");
        }
    }
}
