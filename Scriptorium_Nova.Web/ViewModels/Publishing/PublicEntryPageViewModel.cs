namespace Scriptorium_Nova.Web.ViewModels.Publishing;

public class PublicEntryPageViewModel
{
    public string Slug { get; set; } = null!;

    public string WorldName { get; set; } = null!;

    public string? ShareToken { get; set; }

    public PublicEntryDto Entry { get; set; } = null!;
}
