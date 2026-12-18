using System.Collections.Concurrent;
using Microsoft.Playwright;
using Xunit.Abstractions;

namespace ScriptoriumNova.BrowserTests;

public sealed class WorldCollaborationTests : IClassFixture<BrowserApplication>
{
    private readonly BrowserApplication app;
    private readonly ITestOutputHelper output;

    public WorldCollaborationTests(BrowserApplication app, ITestOutputHelper output)
    {
        this.app = app;
        this.output = output;
    }

    [Fact]
    public async Task UsersCanCollaborateWithEnforcedWorldRoles()
    {
        using IPlaywright playwright = await Playwright.CreateAsync();
        await using IBrowser browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Headless = true });
        await using IBrowserContext ownerContext = await browser.NewContextAsync();
        await using IBrowserContext readerContext = await browser.NewContextAsync();
        await ownerContext.Tracing.StartAsync(new TracingStartOptions { Screenshots = true, Snapshots = true });
        await readerContext.Tracing.StartAsync(new TracingStartOptions { Screenshots = true, Snapshots = true });
        try
        {
            IPage owner = await ownerContext.NewPageAsync();
            IPage reader = await readerContext.NewPageAsync();
            ConcurrentQueue<string> readerFrames = new();
            reader.WebSocket += (_, socket) => socket.FrameReceived += (_, frame) =>
            {
                if (frame.Text is string text) readerFrames.Enqueue(text);
            };
            string suffix = Guid.NewGuid().ToString("N")[..10];
            string ownerEmail = $"owner-{suffix}@example.test";
            string readerEmail = $"reader-{suffix}@example.test";
            await Register(owner, ownerEmail, "World Owner");
            await Register(reader, readerEmail, "World Reader");

            await owner.GotoAsync($"{app.BaseUrl}/Profile");
            await owner.Locator("#DisplayName").FillAsync("Updated Owner");
            await owner.GetByRole(AriaRole.Button, new() { Name = "Save profile" }).ClickAsync();
            await Assertions.Expect(owner.Locator("nav").GetByRole(AriaRole.Link, new() { Name = "Updated Owner" })).ToBeVisibleAsync();
            Assert.DoesNotContain(ownerEmail, await owner.Locator("nav").InnerTextAsync());
            await owner.GetByRole(AriaRole.Button, new() { Name = "Logout" }).ClickAsync();
            await owner.GotoAsync($"{app.BaseUrl}/Identity/Account/Login");
            await owner.Locator("#Input_Email").FillAsync(ownerEmail);
            await owner.Locator("#Input_Password").FillAsync("Test-Password123");
            await owner.Locator("#login-submit").ClickAsync();
            await Assertions.Expect(owner.Locator("nav").GetByRole(AriaRole.Link, new() { Name = "Updated Owner" })).ToBeVisibleAsync();

            await owner.GotoAsync($"{app.BaseUrl}/worlds/create");
            await owner.GetByRole(AriaRole.Button, new() { Name = "Create", Exact = true }).ClickAsync();
            await Assertions.Expect(owner.Locator("[data-valmsg-for=Name]")).Not.ToBeEmptyAsync();
            await owner.Locator("#Name").FillAsync("Collaborative World");
            await owner.Locator("#Name").BlurAsync();
            await owner.GetByRole(AriaRole.Button, new() { Name = "Create", Exact = true }).ClickAsync();
            await Assertions.Expect(owner.GetByRole(AriaRole.Heading, new() { Name = "Collaborative World", Exact = true })).ToBeVisibleAsync();
            string worldUrl = owner.Url;
            string? worldId = new Uri(worldUrl).Segments.Last().TrimEnd('/');
            Assert.True(int.TryParse(worldId, out _));

            string entryUrl = string.Empty;
            for (int i = 1; i <= 7; i++)
            {
                await owner.GotoAsync($"{app.BaseUrl}/Entries/Create?worldId={worldId}");
                await owner.Locator("#Name").FillAsync($"Example Entry {i}");
                await owner.Locator("#EntryTypeId").SelectOptionAsync(new SelectOptionValue { Label = "Collaborative World: Faction" });
                await owner.Locator("#Summary").FillAsync("A sample entry for testing.");
                await owner.GetByRole(AriaRole.Button, new() { Name = "Create", Exact = true }).ClickAsync();
                await Assertions.Expect(owner.GetByRole(AriaRole.Heading, new() { Name = $"Example Entry {i}" })).ToBeVisibleAsync();
                if (i == 1) entryUrl = owner.Url;
            }
            await owner.GotoAsync(entryUrl);
            IPage staleWriter = await ownerContext.NewPageAsync();
            await staleWriter.GotoAsync(entryUrl);
            await staleWriter.GetByRole(AriaRole.Link, new() { Name = "Edit", Exact = true }).ClickAsync();
            await owner.GetByRole(AriaRole.Link, new() { Name = "Edit", Exact = true }).ClickAsync();
            await owner.Locator("#Summary").FillAsync("A revised summary for history.");
            await owner.Locator("#ChangeNote").FillAsync("Revision journey check.");
            await owner.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();
            await Assertions.Expect(owner.GetByText("A revised summary for history.")).ToBeVisibleAsync();
            await staleWriter.Locator("#Summary").FillAsync("Stale overwrite must not persist.");
            await staleWriter.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();
            await Assertions.Expect(staleWriter.GetByText("This entry changed after you opened it. Reload the page and reapply your changes.")).ToBeVisibleAsync();
            await staleWriter.CloseAsync();
            await owner.GotoAsync(entryUrl);
            await owner.GetByRole(AriaRole.Link, new() { Name = "Revision history" }).ClickAsync();
            await Assertions.Expect(owner.GetByText("Revision journey check.")).ToBeVisibleAsync();
            await owner.GetByRole(AriaRole.Link, new() { Name = "Compare with current" }).Last.ClickAsync();
            await Assertions.Expect(owner.GetByText("A sample entry for testing.")).ToBeVisibleAsync();
            await owner.GetByRole(AriaRole.Button, new() { Name = "Restore this revision" }).ClickAsync();
            await Assertions.Expect(owner.GetByText("A sample entry for testing.")).ToBeVisibleAsync();

            await owner.GotoAsync(entryUrl);
            await owner.Locator("#Title").FillAsync("Test note");
            await owner.Locator("#Text").FillAsync("A note for collaborators.");
            await owner.GetByRole(AriaRole.Button, new() { Name = "Add note" }).ClickAsync();
            await Assertions.Expect(owner.GetByText("A note for collaborators.")).ToBeVisibleAsync();

            await owner.GotoAsync($"{app.BaseUrl}/Entries?worldId={worldId}");
            await Assertions.Expect(owner.GetByText("Showing 1 to 6 of 7 entries")).ToBeVisibleAsync();
            await owner.GetByRole(AriaRole.Link, new() { Name = "Next page" }).ClickAsync();
            await Assertions.Expect(owner.GetByText("Showing 7 to 7 of 7 entries")).ToBeVisibleAsync();
            await owner.Locator("input[name=searchTerm]").FillAsync("Entry 1");
            await owner.GetByRole(AriaRole.Button, new() { Name = "Apply filters" }).ClickAsync();
            await Assertions.Expect(owner.GetByText("Showing 1 to 1 of 1 entries")).ToBeVisibleAsync();

            await owner.GotoAsync(worldUrl);
            await owner.GetByRole(AriaRole.Link, new() { Name = "Manage members" }).ClickAsync();
            string membersUrl = owner.Url;
            IResponse? outsiderResponse = await reader.GotoAsync(membersUrl);
            Assert.Equal(404, outsiderResponse?.Status);
            await owner.Locator("#Invitation_Email").FillAsync(readerEmail);
            await owner.Locator("#Invitation_Role").SelectOptionAsync("1");
            await owner.GetByRole(AriaRole.Button, new() { Name = "Send invitation" }).ClickAsync();
            await Assertions.Expect(owner.GetByText("Invitation created.")).ToBeVisibleAsync();
            await reader.GotoAsync($"{app.BaseUrl}/Invitations");
            await reader.GetByRole(AriaRole.Button, new() { Name = "Accept" }).ClickAsync();
            await Assertions.Expect(reader.GetByText("Invitation accepted.")).ToBeVisibleAsync();
            await reader.GotoAsync(entryUrl);
            await Assertions.Expect(reader.GetByText("A note for collaborators.")).ToBeVisibleAsync();
            Assert.Equal(0, await reader.GetByRole(AriaRole.Link, new() { Name = "Edit", Exact = true }).CountAsync());
            Assert.Equal(0, await reader.GetByRole(AriaRole.Button, new() { Name = "Add note" }).CountAsync());
            await owner.GotoAsync(entryUrl);
            await owner.EvaluateAsync("window.liveTestMarker = 'owner-still-here'");
            await owner.Locator("#NewComment_Text").FillAsync("Owner's unsent draft");
            await reader.Locator("#NewComment_Text").FillAsync("Reader comment <script>not executable</script>");
            await reader.GetByRole(AriaRole.Button, new() { Name = "Add comment" }).ClickAsync();
            await Assertions.Expect(reader.GetByText("Reader comment <script>not executable</script>")).ToBeVisibleAsync();
            Assert.Equal(0, await reader.Locator("#comments article script").CountAsync());
            await Assertions.Expect(owner.GetByText("Reader comment <script>not executable</script>")).ToBeVisibleAsync();
            Assert.Equal("owner-still-here", await owner.EvaluateAsync<string>("window.liveTestMarker"));
            await Assertions.Expect(owner.Locator("#NewComment_Text")).ToHaveValueAsync("Owner's unsent draft");
            await reader.EvaluateAsync("window.liveTestMarker = 'reader-still-here'");
            await reader.Locator("#NewComment_Text").FillAsync("Reader's unsent draft");
            IPage liveEditor = await ownerContext.NewPageAsync();
            await liveEditor.GotoAsync(entryUrl);
            await liveEditor.GetByRole(AriaRole.Link, new() { Name = "Edit", Exact = true }).ClickAsync();
            await liveEditor.Locator("#Summary").FillAsync("A live-edited summary.");
            await liveEditor.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();
            await Assertions.Expect(reader.GetByText("A live-edited summary.")).ToBeVisibleAsync();
            Assert.Equal("reader-still-here", await reader.EvaluateAsync<string>("window.liveTestMarker"));
            await Assertions.Expect(reader.Locator("#NewComment_Text")).ToHaveValueAsync("Reader's unsent draft");
            Assert.Contains(readerFrames, frame => frame.Contains("EntryChanged", StringComparison.Ordinal));
            await liveEditor.CloseAsync();
            await owner.GetByRole(AriaRole.Button, new() { Name = "Delete comment" }).ClickAsync();
            await Assertions.Expect(owner.GetByText("Reader comment <script>not executable</script>")).Not.ToBeVisibleAsync();
            IResponse? forbiddenResponse = await reader.GotoAsync(membersUrl);
            Assert.Equal(403, forbiddenResponse?.Status);
            Assert.Equal(403, (await reader.GotoAsync($"{app.BaseUrl}/Worlds/{worldId}/Activity"))?.Status);
            await owner.GotoAsync(worldUrl);
            await owner.GetByRole(AriaRole.Link, new() { Name = "Activity", Exact = true }).ClickAsync();
            await Assertions.Expect(owner.GetByText("invitation.created")).ToBeVisibleAsync();
            await Assertions.Expect(owner.GetByText("invitation.accepted")).ToBeVisibleAsync();
            string entryId = new Uri(entryUrl).Segments.Last().TrimEnd('/');
            IResponse? editResponse = await reader.GotoAsync($"{app.BaseUrl}/Entries/Edit/{entryId}");
            Assert.Equal(404, editResponse?.Status);

            await owner.GotoAsync(membersUrl);
            ILocator row = owner.GetByRole(AriaRole.Row).Filter(new() { HasText = readerEmail });
            await row.Locator("select[name=role]").SelectOptionAsync("2");
            await row.GetByRole(AriaRole.Button, new() { Name = "Save role" }).ClickAsync();
            await Assertions.Expect(owner.GetByText("Member role updated.")).ToBeVisibleAsync();
            await reader.GotoAsync(entryUrl);
            await reader.GetByRole(AriaRole.Link, new() { Name = "Edit", Exact = true }).ClickAsync();
            await reader.Locator("#Summary").FillAsync("Edited by the author.");
            await reader.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();
            await Assertions.Expect(reader.GetByText("Edited by the author.")).ToBeVisibleAsync();
            await owner.GotoAsync(membersUrl);
            await owner.GetByRole(AriaRole.Row).Filter(new() { HasText = readerEmail }).GetByRole(AriaRole.Link, new() { Name = "Remove" }).ClickAsync();
            await owner.GetByRole(AriaRole.Button, new() { Name = "Remove member" }).ClickAsync();
            await Assertions.Expect(owner.GetByText("Member removed.")).ToBeVisibleAsync();
            await Assertions.Expect(reader.Locator("[data-live-update-status]")).ToContainTextAsync("no longer available");
            int updatesBeforeRemoval = readerFrames.Count(frame => frame.Contains("EntryChanged", StringComparison.Ordinal));
            IPage afterRemoval = await ownerContext.NewPageAsync();
            await afterRemoval.GotoAsync(entryUrl);
            await afterRemoval.Locator("#NewComment_Text").FillAsync("Only remaining members can see this update.");
            await afterRemoval.GetByRole(AriaRole.Button, new() { Name = "Add comment" }).ClickAsync();
            await Assertions.Expect(afterRemoval.GetByText("Only remaining members can see this update.")).ToBeVisibleAsync();
            await Task.Delay(TimeSpan.FromSeconds(4));
            Assert.Equal(0, await reader.GetByText("Only remaining members can see this update.").CountAsync());
            Assert.Equal(updatesBeforeRemoval, readerFrames.Count(frame => frame.Contains("EntryChanged", StringComparison.Ordinal)));
            await afterRemoval.CloseAsync();
            IResponse? response = await reader.GotoAsync(worldUrl);
            Assert.Equal(404, response?.Status);

            await owner.Locator("#Invitation_Email").FillAsync(readerEmail);
            await owner.Locator("#Invitation_Role").SelectOptionAsync("1");
            await owner.GetByRole(AriaRole.Button, new() { Name = "Send invitation" }).ClickAsync();
            await reader.GotoAsync($"{app.BaseUrl}/Invitations");
            await reader.GetByRole(AriaRole.Button, new() { Name = "Accept" }).ClickAsync();
            await owner.GotoAsync(membersUrl);
            await owner.GetByRole(AriaRole.Row).Filter(new() { HasText = readerEmail }).GetByRole(AriaRole.Link, new() { Name = "Transfer ownership" }).ClickAsync();
            await Assertions.Expect(owner.GetByRole(AriaRole.Heading, new() { Name = "Transfer ownership" })).ToBeVisibleAsync();
            await owner.GetByRole(AriaRole.Button, new() { Name = "Confirm ownership transfer" }).ClickAsync();
            await Assertions.Expect(owner.GetByText("Ownership transferred. You remain an author.")).ToBeVisibleAsync();
            Assert.Equal(403, (await owner.GotoAsync(membersUrl))?.Status);
            await reader.GotoAsync(membersUrl);
            await Assertions.Expect(reader.GetByRole(AriaRole.Heading, new() { Name = "Members of Collaborative World" })).ToBeVisibleAsync();
            await Assertions.Expect(reader.GetByRole(AriaRole.Row).Filter(new() { HasText = ownerEmail })).ToContainTextAsync("Author");
            await Assertions.Expect(reader.GetByRole(AriaRole.Row).Filter(new() { HasText = readerEmail })).ToContainTextAsync("Owner");
            Assert.Equal(403, (await owner.GotoAsync($"{app.BaseUrl}/Worlds/{worldId}/Activity"))?.Status);
            await reader.GotoAsync($"{app.BaseUrl}/Worlds/{worldId}/Activity");
            await Assertions.Expect(reader.GetByText("ownership.transferred")).ToBeVisibleAsync();

            await reader.GotoAsync(entryUrl);
            await reader.GetByRole(AriaRole.Link, new() { Name = "Delete", Exact = true }).ClickAsync();
            await reader.GetByRole(AriaRole.Button, new() { Name = "Delete", Exact = true }).ClickAsync();
            Assert.Equal(404, (await owner.GotoAsync(entryUrl))?.Status);
            await owner.GotoAsync(worldUrl);
            await owner.GetByRole(AriaRole.Link, new() { Name = "Entry trash" }).ClickAsync();
            await Assertions.Expect(owner.GetByText("Example Entry 1")).ToBeVisibleAsync();
            await owner.GetByRole(AriaRole.Row).Filter(new() { HasText = "Example Entry 1" }).GetByRole(AriaRole.Button, new() { Name = "Restore" }).ClickAsync();
            await Assertions.Expect(owner.GetByRole(AriaRole.Heading, new() { Name = "Example Entry 1" })).ToBeVisibleAsync();
            await Assertions.Expect(owner.GetByText("A note for collaborators.")).ToBeVisibleAsync();
        }
        catch
        {
            output.WriteLine("Recent test-server logs:\n{0}", app.LogText());
            string results = Path.Combine(app.Root, "TestResults", "browser");
            Directory.CreateDirectory(results);
            await ownerContext.Tracing.StopAsync(new() { Path = Path.Combine(results, "owner-trace.zip") });
            await readerContext.Tracing.StopAsync(new() { Path = Path.Combine(results, "reader-trace.zip") });
            throw;
        }
    }

    [Fact]
    public async Task LiveChangesAndRemovalWorkAcrossApplicationInstances()
    {
        string otherUrl = await app.StartAdditionalAsync();
        using IPlaywright playwright = await Playwright.CreateAsync();
        await using IBrowser browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Headless = true });
        await using IBrowserContext ownerContext = await browser.NewContextAsync();
        await using IBrowserContext readerContext = await browser.NewContextAsync();
        IPage owner = await ownerContext.NewPageAsync();
        IPage reader = await readerContext.NewPageAsync();
        string suffix = Guid.NewGuid().ToString("N")[..10];
        string readerEmail = $"remote-reader-{suffix}@example.test";
        await Register(owner, $"remote-owner-{suffix}@example.test", "Remote Owner");
        await Register(reader, readerEmail, "Remote Reader", otherUrl);
        await owner.GotoAsync($"{app.BaseUrl}/Worlds/Create");
        await owner.Locator("#Name").FillAsync($"Remote World {suffix}");
        await owner.GetByRole(AriaRole.Button, new() { Name = "Create", Exact = true }).ClickAsync();
        string worldUrl = owner.Url;
        string worldId = new Uri(worldUrl).Segments.Last().TrimEnd('/');
        await owner.GotoAsync($"{app.BaseUrl}/Entries/Create?worldId={worldId}");
        await owner.Locator("#Name").FillAsync("Remote entry");
        await owner.Locator("#EntryTypeId").SelectOptionAsync(new SelectOptionValue { Label = $"Remote World {suffix}: Faction" });
        await owner.Locator("#Summary").FillAsync("An entry shared between instances.");
        await owner.GetByRole(AriaRole.Button, new() { Name = "Create", Exact = true }).ClickAsync();
        string entryPath = new Uri(owner.Url).PathAndQuery;
        await owner.GotoAsync(worldUrl);
        await owner.GetByRole(AriaRole.Link, new() { Name = "Manage members" }).ClickAsync();
        string membersUrl = owner.Url;
        await owner.Locator("#Invitation_Email").FillAsync(readerEmail);
        await owner.Locator("#Invitation_Role").SelectOptionAsync("1");
        await owner.GetByRole(AriaRole.Button, new() { Name = "Send invitation" }).ClickAsync();
        await reader.GotoAsync($"{otherUrl}/Invitations");
        await reader.GetByRole(AriaRole.Button, new() { Name = "Accept" }).ClickAsync();
        await owner.GotoAsync($"{app.BaseUrl}{entryPath}");
        await reader.GotoAsync($"{otherUrl}{entryPath}");
        await reader.EvaluateAsync("window.liveTestMarker = 'remote-reader'");
        await owner.Locator("#NewComment_Text").FillAsync("A cross-instance comment.");
        await owner.GetByRole(AriaRole.Button, new() { Name = "Add comment" }).ClickAsync();
        await Assertions.Expect(reader.GetByText("A cross-instance comment.")).ToBeVisibleAsync();
        Assert.Equal("remote-reader", await reader.EvaluateAsync<string>("window.liveTestMarker"));
        IPage logoutTab = await readerContext.NewPageAsync();
        await logoutTab.GotoAsync(app.BaseUrl);
        await Assertions.Expect(logoutTab.Locator("nav").GetByRole(AriaRole.Link, new() { Name = "Remote Reader" })).ToBeVisibleAsync();
        await logoutTab.GetByRole(AriaRole.Button, new() { Name = "Logout" }).ClickAsync();
        await Assertions.Expect(reader.Locator("[data-live-update-status]")).ToContainTextAsync("no longer available");
        await logoutTab.GotoAsync($"{otherUrl}/Identity/Account/Login");
        await logoutTab.Locator("#Input_Email").FillAsync(readerEmail);
        await logoutTab.Locator("#Input_Password").FillAsync("Test-Password123");
        await logoutTab.Locator("#login-submit").ClickAsync();
        await Assertions.Expect(logoutTab.Locator("nav").GetByRole(AriaRole.Link, new() { Name = "Remote Reader" })).ToBeVisibleAsync();
        await reader.GotoAsync($"{otherUrl}{entryPath}");
        await Assertions.Expect(reader.GetByText("A cross-instance comment.")).ToBeVisibleAsync();
        await owner.GotoAsync(membersUrl);
        await owner.GetByRole(AriaRole.Row).Filter(new() { HasText = readerEmail }).GetByRole(AriaRole.Link, new() { Name = "Remove" }).ClickAsync();
        await owner.GetByRole(AriaRole.Button, new() { Name = "Remove member" }).ClickAsync();
        await Assertions.Expect(reader.Locator("[data-live-update-status]")).ToContainTextAsync("no longer available");
        await owner.GotoAsync($"{app.BaseUrl}{entryPath}");
        await owner.Locator("#NewComment_Text").FillAsync("Private after removal.");
        await owner.GetByRole(AriaRole.Button, new() { Name = "Add comment" }).ClickAsync();
        await Task.Delay(TimeSpan.FromSeconds(4));
        Assert.Equal(0, await reader.GetByText("Private after removal.").CountAsync());
    }

    private async Task Register(IPage page, string email, string displayName, string? baseUrl = null)
    {
        await page.GotoAsync($"{baseUrl ?? app.BaseUrl}/Identity/Account/Register");
        await page.Locator("#Input_DisplayName").FillAsync(displayName);
        await page.Locator("#Input_Email").FillAsync(email);
        await page.Locator("#Input_Password").FillAsync("Test-Password123");
        await page.Locator("#Input_ConfirmPassword").FillAsync("Test-Password123");
        await page.GetByRole(AriaRole.Button, new() { Name = "Register", Exact = true }).ClickAsync();
        await Assertions.Expect(page.Locator("nav").GetByRole(AriaRole.Link, new() { Name = displayName })).ToBeVisibleAsync();
    }
}
