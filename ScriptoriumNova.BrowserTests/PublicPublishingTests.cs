using System.Text.Json;
using Microsoft.Playwright;

namespace ScriptoriumNova.BrowserTests;

public sealed class PublicPublishingTests : IClassFixture<BrowserApplication>
{
    private readonly BrowserApplication app;

    public PublicPublishingTests(BrowserApplication app) => this.app = app;

    [Fact]
    public async Task OwnerPublishesWorldForAnonymousReadersWithoutExposingUnpublishedEntries()
    {
        using IPlaywright playwright = await Playwright.CreateAsync();
        await using IBrowser browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Headless = true });
        await using IBrowserContext ownerContext = await browser.NewContextAsync();
        await using IBrowserContext anonymousContext = await browser.NewContextAsync();
        IPage owner = await ownerContext.NewPageAsync();
        IPage anonymous = await anonymousContext.NewPageAsync();
        List<string> consoleErrors = [];
        anonymous.Console += (_, message) => { if (message.Type == "error") consoleErrors.Add(message.Text); };

        await owner.GotoAsync($"{app.BaseUrl}/Identity/Account/Register");
        await owner.Locator("#Input_DisplayName").FillAsync("Publishing Owner");
        await owner.Locator("#Input_Email").FillAsync($"publisher-{Guid.NewGuid():N}@example.test");
        await owner.Locator("#Input_Password").FillAsync("Test-Password123");
        await owner.Locator("#Input_ConfirmPassword").FillAsync("Test-Password123");
        await owner.GetByRole(AriaRole.Button, new() { Name = "Register", Exact = true }).ClickAsync();
        await Assertions.Expect(owner.Locator("nav").GetByRole(AriaRole.Link, new() { Name = "Publishing Owner" })).ToBeVisibleAsync();
        Assert.Equal("/public/worlds", await owner.Locator("nav").GetByRole(AriaRole.Link, new() { Name = "Public worlds" }).GetAttributeAsync("href"));

        await owner.GotoAsync($"{app.BaseUrl}/worlds/create");
        await owner.Locator("#Name").FillAsync("Publishing Test World");
        await owner.GetByRole(AriaRole.Button, new() { Name = "Create", Exact = true }).ClickAsync();
        await Assertions.Expect(owner.GetByRole(AriaRole.Heading, new() { Name = "Publishing Test World", Exact = true })).ToBeVisibleAsync();
        string worldId = new Uri(owner.Url).Segments.Last().TrimEnd('/');
        Assert.True(int.TryParse(worldId, out _));
        string slug = "publishing-test-world";
        string publicUrl = $"{app.BaseUrl}/public/worlds/{slug}";
        string apiUrl = $"{app.BaseUrl}/api/v1/public/worlds/{slug}";
        string readerOrigin = $"http://localhost:{new Uri(app.BaseUrl).Port}";
        Assert.Equal(404, (await anonymous.GotoAsync(publicUrl))?.Status);

        string publishedId = await CreateEntry(owner, worldId, "Visible Citadel", true, "public-tag", "A public summary.");
        string hiddenId = await CreateEntry(owner, worldId, "Hidden Archive", false, "secret-tag", "A confidential summary.");
        await owner.GotoAsync($"{app.BaseUrl}/worlds/{worldId}/edit");
        await owner.Locator("#Visibility").SelectOptionAsync("2");
        await owner.Locator("#AllowedOriginsInput").FillAsync(readerOrigin);
        await owner.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();
        await Assertions.Expect(owner.GetByRole(AriaRole.Heading, new() { Name = "Publishing Test World", Exact = true })).ToBeVisibleAsync();

        IResponse? gallery = await anonymous.GotoAsync($"{app.BaseUrl}/public");
        Assert.NotNull(gallery);
        Assert.True(gallery.Status == 200, $"Gallery returned {gallery.Status}: {await anonymous.Locator("body").InnerTextAsync()}\n{app.LogText()}");
        Assert.Equal("no-store", gallery.Headers["cache-control"]);
        ILocator worldLink = anonymous.GetByRole(AriaRole.Link, new() { Name = "Publishing Test World" });
        await Assertions.Expect(worldLink).ToBeVisibleAsync();
        Assert.Equal($"/public/worlds/{slug}", await worldLink.GetAttributeAsync("href"));
        Assert.Equal(200, (await anonymous.GotoAsync(publicUrl))?.Status);
        await Assertions.Expect(anonymous.GetByRole(AriaRole.Link, new() { Name = "Visible Citadel" })).ToBeVisibleAsync();
        Assert.DoesNotContain("Hidden Archive", await anonymous.Locator("body").InnerTextAsync());
        Assert.DoesNotContain("secret-tag", await anonymous.Locator("body").InnerTextAsync());
        Assert.Equal(404, (await anonymous.GotoAsync($"{publicUrl}/entries/{hiddenId}"))?.Status);
        Assert.Equal(200, (await anonymous.GotoAsync($"{publicUrl}/entries/{publishedId}"))?.Status);
        await Assertions.Expect(anonymous.GetByRole(AriaRole.Heading, new() { Name = "Visible Citadel" })).ToBeVisibleAsync();

        IAPIResponse entries = await anonymousContext.APIRequest.GetAsync($"{apiUrl}/entries?searchTerm=Archive");
        Assert.Equal(200, entries.Status);
        Assert.DoesNotContain("Hidden Archive", await entries.TextAsync());
        Assert.Equal(404, (await anonymousContext.APIRequest.GetAsync($"{apiUrl}/entries/{hiddenId}")).Status);
        Assert.DoesNotContain("secret-tag", await (await anonymousContext.APIRequest.GetAsync($"{apiUrl}/tags")).TextAsync());

        IAPIResponse allowed = await anonymousContext.APIRequest.GetAsync(apiUrl, new APIRequestContextOptions { Headers = new Dictionary<string, string> { ["Origin"] = readerOrigin } });
        Assert.Equal(readerOrigin, allowed.Headers.GetValueOrDefault("access-control-allow-origin"));
        IAPIResponse preflight = await anonymousContext.APIRequest.FetchAsync($"{apiUrl}/entries", new APIRequestContextOptions { Method = "OPTIONS", Headers = new Dictionary<string, string> { ["Origin"] = readerOrigin, ["Access-Control-Request-Method"] = "GET" } });
        Assert.Equal(204, preflight.Status);
        Assert.Equal(readerOrigin, preflight.Headers.GetValueOrDefault("access-control-allow-origin"));
        await anonymous.GotoAsync(readerOrigin);
        string json;
        try
        {
            json = await anonymous.EvaluateAsync<string>("async url => { const response = await fetch(url); if (!response.ok) throw new Error('HTTP ' + response.status); return await response.text(); }", $"{apiUrl}/entries");
        }
        catch (PlaywrightException error)
        {
            throw new InvalidOperationException(string.Join("\n", consoleErrors), error);
        }
        using JsonDocument document = JsonDocument.Parse(json);
        Assert.Contains("Visible Citadel", json);
        Assert.DoesNotContain("Hidden Archive", json);
        Assert.Equal(1, document.RootElement.GetProperty("items").GetArrayLength());
        IAPIResponse disallowed = await anonymousContext.APIRequest.GetAsync(apiUrl, new APIRequestContextOptions { Headers = new Dictionary<string, string> { ["Origin"] = "http://attacker.example" } });
        Assert.False(disallowed.Headers.ContainsKey("access-control-allow-origin"));

        await owner.GotoAsync($"{app.BaseUrl}/Entries/Edit/{publishedId}");
        await owner.Locator("#IsPublished").UncheckAsync();
        await owner.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();
        Assert.Equal(404, (await anonymous.GotoAsync($"{publicUrl}/entries/{publishedId}"))?.Status);
        await owner.GotoAsync($"{app.BaseUrl}/Entries/Edit/{publishedId}");
        await owner.Locator("#IsPublished").CheckAsync();
        await owner.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();
        Assert.Equal(200, (await anonymous.GotoAsync($"{publicUrl}/entries/{publishedId}"))?.Status);

        await owner.GotoAsync($"{app.BaseUrl}/Entries/Delete/{publishedId}");
        await owner.GetByRole(AriaRole.Button, new() { Name = "Delete", Exact = true }).ClickAsync();
        Assert.Equal(404, (await anonymous.GotoAsync($"{publicUrl}/entries/{publishedId}"))?.Status);
        Assert.Equal(404, (await anonymousContext.APIRequest.GetAsync($"{apiUrl}/entries/{publishedId}")).Status);
        Assert.DoesNotContain("Visible Citadel", await (await anonymousContext.APIRequest.GetAsync($"{apiUrl}/entries")).TextAsync());
        Assert.DoesNotContain("public-tag", await (await anonymousContext.APIRequest.GetAsync($"{apiUrl}/tags")).TextAsync());
        await owner.GotoAsync($"{app.BaseUrl}/Worlds/{worldId}/Trash");
        await owner.GetByRole(AriaRole.Row).Filter(new() { HasText = "Visible Citadel" }).GetByRole(AriaRole.Button, new() { Name = "Restore" }).ClickAsync();
        Assert.Equal(404, (await anonymous.GotoAsync($"{publicUrl}/entries/{publishedId}"))?.Status);
        await owner.GotoAsync($"{app.BaseUrl}/Entries/Edit/{publishedId}");
        await owner.Locator("#IsPublished").CheckAsync();
        await owner.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();
        Assert.Equal(200, (await anonymous.GotoAsync($"{publicUrl}/entries/{publishedId}"))?.Status);

        await owner.GotoAsync($"{app.BaseUrl}/worlds/{worldId}/edit");
        await owner.Locator("#Visibility").SelectOptionAsync("1");
        await owner.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();
        await owner.GotoAsync($"{app.BaseUrl}/worlds/{worldId}/edit");
        string shareUrl = (await owner.GetByRole(AriaRole.Link, new() { Name = "Open this private link" }).GetAttributeAsync("href"))!;
        Assert.Equal(404, (await anonymous.GotoAsync(publicUrl))?.Status);
        Assert.Equal(404, (await anonymousContext.APIRequest.GetAsync(apiUrl)).Status);
        Assert.Equal(404, (await anonymous.GotoAsync($"{publicUrl}?token=wrong"))?.Status);
        IResponse? shareResponse = await anonymous.GotoAsync(new Uri(new Uri(app.BaseUrl), shareUrl).ToString());
        Assert.Equal(200, shareResponse?.Status);
        Assert.Equal("no-store", shareResponse?.Headers["cache-control"]);
        Assert.Equal("noindex, nofollow", shareResponse?.Headers["x-robots-tag"]);
        await Assertions.Expect(anonymous.GetByRole(AriaRole.Link, new() { Name = "Visible Citadel" })).ToBeVisibleAsync();
        await anonymous.GotoAsync($"{app.BaseUrl}/public");
        Assert.Equal(0, await anonymous.GetByRole(AriaRole.Link, new() { Name = "Publishing Test World" }).CountAsync());

        await owner.GotoAsync($"{app.BaseUrl}/worlds/{worldId}/delete");
        await owner.GetByRole(AriaRole.Button, new() { Name = "Delete", Exact = true }).ClickAsync();
        Assert.Equal(404, (await anonymous.GotoAsync(new Uri(new Uri(app.BaseUrl), shareUrl).ToString()))?.Status);
        Assert.Equal(404, (await owner.GotoAsync($"{app.BaseUrl}/Entries/Details/{publishedId}"))?.Status);
        await owner.GotoAsync($"{app.BaseUrl}/worlds");
        await owner.GetByRole(AriaRole.Link, new() { Name = "World trash" }).ClickAsync();
        await owner.GetByRole(AriaRole.Row).Filter(new() { HasText = "Publishing Test World" }).GetByRole(AriaRole.Button, new() { Name = "Restore" }).ClickAsync();
        await Assertions.Expect(owner.GetByRole(AriaRole.Heading, new() { Name = "Publishing Test World", Exact = true })).ToBeVisibleAsync();
        Assert.Equal(404, (await anonymous.GotoAsync(new Uri(new Uri(app.BaseUrl), shareUrl).ToString()))?.Status);
        await owner.GotoAsync($"{app.BaseUrl}/Entries/Details/{publishedId}");
        await Assertions.Expect(owner.GetByRole(AriaRole.Heading, new() { Name = "Visible Citadel" })).ToBeVisibleAsync();
    }

    private async Task<string> CreateEntry(IPage owner, string worldId, string name, bool published, string tag, string summary)
    {
        await owner.GotoAsync($"{app.BaseUrl}/Entries/Create?worldId={worldId}");
        await owner.Locator("#Name").FillAsync(name);
        await owner.Locator("#EntryTypeId").SelectOptionAsync(new SelectOptionValue { Label = "Publishing Test World: Faction" });
        await owner.Locator("#Summary").FillAsync(summary);
        await owner.Locator("#TagInput").FillAsync(tag);
        if (published) await owner.Locator("#IsPublished").CheckAsync();
        await owner.GetByRole(AriaRole.Button, new() { Name = "Create", Exact = true }).ClickAsync();
        await Assertions.Expect(owner.GetByRole(AriaRole.Heading, new() { Name = name })).ToBeVisibleAsync();
        return new Uri(owner.Url).Segments.Last().TrimEnd('/');
    }
}
