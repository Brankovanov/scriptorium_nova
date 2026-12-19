using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Data.Models;

namespace Scriptorium_Nova.Web.Services.Interfaces;

public interface ICustomAttributeValueValidator
{
    Task<ServiceResult> ValidateAsync(
        int worldId,
        AttributeDataType dataType,
        bool required,
        string? value,
        IReadOnlyCollection<string> choices);
}
