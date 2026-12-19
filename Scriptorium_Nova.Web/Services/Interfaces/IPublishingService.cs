using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.ViewModels.Publishing;

namespace Scriptorium_Nova.Web.Services.Interfaces;

public interface IPublishingService
{
    Task<IReadOnlyList<PublicWorldSummaryDto>> GetGalleryAsync();

    Task<PublicWorldDetailsDto?> GetWorldAsync(string slug, string? shareToken);

    Task<PagedResult<PublicEntrySummaryDto>?> GetEntriesAsync(
        string slug, string? shareToken, PublicEntryQuery query);

    Task<PublicEntryDto?> GetEntryAsync(string slug, string? shareToken, int entryId);

    Task<IReadOnlyList<PublicTagDto>?> GetTagsAsync(string slug, string? shareToken);

    Task<IReadOnlyList<PublicRelationshipDto>?> GetRelationshipsAsync(string slug, string? shareToken);

    Task<PublicEntryMediaFileDto?> GetMediaAsync(string slug, string? shareToken, int entryId, int mediaId, bool thumbnail);

    Task<bool> IsOriginAllowedAsync(string slug, string? shareToken, string origin);
}
