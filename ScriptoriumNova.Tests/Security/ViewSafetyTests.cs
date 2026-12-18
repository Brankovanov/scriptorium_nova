namespace ScriptoriumNova.Tests.Security;

public class ViewSafetyTests
{
	private static string FindWebProjectDirectory()
	{
		DirectoryInfo? directory = new(AppContext.BaseDirectory);

		while (directory != null && !File.Exists(Path.Combine(directory.FullName, "Scriptorium_Nova.slnx")))
		{
			directory = directory.Parent;
		}

		if (directory == null)
		{
			throw new InvalidOperationException("Solution root was not found.");
		}

		return Path.Combine(directory.FullName, "Scriptorium_Nova.Web");
	}

	private static IEnumerable<string> ViewFiles()
	{
		string separator = Path.DirectorySeparatorChar.ToString();

		return Directory
			.EnumerateFiles(FindWebProjectDirectory(), "*.cshtml", SearchOption.AllDirectories)
			.Where(path => !path.Contains($"{separator}bin{separator}")
						   && !path.Contains($"{separator}obj{separator}")
						   && !path.Contains($"{separator}wwwroot{separator}"));
	}

	[Fact]
	public void Views_OnlyRenderSanitizedContentThroughHtmlRaw()
	{
		List<string> views = ViewFiles().ToList();
		string detailsViewPath = Path.Combine(FindWebProjectDirectory(), "Views", "Entries", "_EntryDetailsFragment.cshtml");
		string publicEntryViewPath = Path.Combine(FindWebProjectDirectory(), "Areas", "Public", "Views", "PublicWorlds", "Entry.cshtml");
		List<string> rawViews = views
			.Where(path => File.ReadAllText(path).Contains("Html.Raw", StringComparison.Ordinal))
			.ToList();
		List<string> htmlStringViews = views
			.Where(path => File.ReadAllText(path).Contains("HtmlString", StringComparison.Ordinal))
			.ToList();

		Assert.NotEmpty(views);
		Assert.Empty(htmlStringViews);
		Assert.Equal(2, rawViews.Count);
		Assert.Contains(detailsViewPath, rawViews);
		Assert.Contains(publicEntryViewPath, rawViews);

		string detailsView = File.ReadAllText(detailsViewPath);
		Assert.Equal(1, detailsView.Split("Html.Raw", StringSplitOptions.None).Length - 1);
		Assert.Contains("@Html.Raw(Model.RenderedDetails)", detailsView, StringComparison.Ordinal);
		string publicEntryView = File.ReadAllText(publicEntryViewPath);
		Assert.Equal(1, publicEntryView.Split("Html.Raw", StringSplitOptions.None).Length - 1);
		Assert.Contains("@Html.Raw(Model.Entry.RenderedDetails)", publicEntryView, StringComparison.Ordinal);
	}

	[Theory]
	[InlineData("Views", "Home", "NotFound.cshtml")]
	[InlineData("Views", "Home", "Forbidden.cshtml")]
	[InlineData("Views", "Home", "BadRequest.cshtml")]
	[InlineData("Views", "Shared", "Error.cshtml")]
	public void StatusPageViews_Exist(string folder, string subfolder, string file)
	{
		string path = Path.Combine(FindWebProjectDirectory(), folder, subfolder, file);

		Assert.True(File.Exists(path), $"Missing status page view: {path}");
	}

	[Theory]
	[InlineData("Views/Home/Index.cshtml", "HomeIndexViewModel")]
	[InlineData("Views/Entries/Index.cshtml", "EntryIndexViewModel")]
	[InlineData("Views/Entries/Create.cshtml", "EntryFormViewModel")]
	[InlineData("Views/Entries/Edit.cshtml", "EntryFormViewModel")]
	[InlineData("Views/Entries/Details.cshtml", "EntryDetailsViewModel")]
	[InlineData("Views/Worlds/Details.cshtml", "WorldDetailsViewModel")]
	[InlineData("Views/Shared/Components/ActiveWorldNavigation/Default.cshtml", "ActiveWorldSelectionViewModel")]
	[InlineData("Views/EntryTypes/Index.cshtml", "IEnumerable<EntryTypeListItemViewModel>")]
	[InlineData("Views/WorldTags/Index.cshtml", "WorldTagIndexViewModel")]
	[InlineData("Views/Worlds/Index.cshtml", "IEnumerable<WorldListItemViewModel>")]
	public void View_DeclaresTheModelItsControllerPasses(string relativePath, string expectedModel)
	{
		string path = Path.Combine(
			FindWebProjectDirectory(),
			relativePath.Replace('/', Path.DirectorySeparatorChar));

		string modelLine = File.ReadLines(path).First(line => line.Contains("@model", StringComparison.Ordinal));

		Assert.EndsWith(expectedModel, modelLine.Trim());
	}
}