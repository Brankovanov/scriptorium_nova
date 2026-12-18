using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Implementations;
using ScriptoriumNova.Tests.Infrastructure;

namespace ScriptoriumNova.Tests.Services;

public sealed class EntryLinkResolverTests : IDisposable
{
    private readonly TestDbFactory factory = new();

    public void Dispose() => factory.Dispose();

    [Fact]
    public async Task ResolveAsync_ResolvesCaseInsensitiveNameWithinWorldToEntryId()
    {
        (int worldId, int entryId) = SeedWorldWithEntry("The Citadel");
        await using ApplicationDbContext context = factory.CreateContext();
        EntryLinkResolver resolver = CreateResolver(context, "owner");

        string? resolved = await resolver.ResolveAsync("Travel to [[the citadel]].", worldId);

        Assert.Equal($"Travel to [the citadel](/Entries/Details/{entryId}).", resolved);
        string rendered = new ContentRenderer().Render(resolved);
        Assert.Contains($"href=\"/Entries/Details/{entryId}\"", rendered);
    }

    [Fact]
    public async Task ResolveAsync_DoesNotResolveEntryFromAnotherWorld()
    {
        (int worldId, _) = SeedWorldWithEntry("Local place");
        int otherEntryId;
        using (ApplicationDbContext context = factory.CreateContext())
        {
            TestData.AddUser(context, "other-owner");
            World otherWorld = TestData.AddWorld(context, "other-owner", "Other world");
            otherEntryId = TestData.AddEntry(context, otherWorld.Id, "other-owner", "Secret place").Id;
        }

        await using ApplicationDbContext queryContext = factory.CreateContext();
        EntryLinkResolver resolver = CreateResolver(queryContext, "owner");

        string? resolved = await resolver.ResolveAsync("Visit [[Secret place]].", worldId);

        Assert.Equal("Visit [Missing page: Secret place](#missing-page).", resolved);
        Assert.DoesNotContain($"/Entries/Details/{otherEntryId}", resolved);
    }

    [Fact]
    public async Task ResolveAsync_UnknownNameRendersDistinctMissingPageLink()
    {
        (int worldId, _) = SeedWorldWithEntry("Known place");
        await using ApplicationDbContext context = factory.CreateContext();
        EntryLinkResolver resolver = CreateResolver(context, "owner");

        string? resolved = await resolver.ResolveAsync("Visit [[Lost place]].", worldId);

        Assert.Equal("Visit [Missing page: Lost place](#missing-page).", resolved);
    }

    [Fact]
    public async Task ResolveAsync_EscapesMarkdownSyntaxInLinkLabel()
    {
        (int worldId, int entryId) = SeedWorldWithEntry("A [strange] *place*");
        await using ApplicationDbContext context = factory.CreateContext();
        EntryLinkResolver resolver = CreateResolver(context, "owner");

        string? resolved = await resolver.ResolveAsync("Visit [[A [strange] *place*]].", worldId);

        Assert.Equal($"Visit [A \\[strange\\] \\*place\\*](/Entries/Details/{entryId}).", resolved);
    }

    [Fact]
    public async Task ResolveAsync_AmbiguousNameRendersAsMissingPage()
    {
        (int worldId, _) = SeedWorldWithEntry("Shared name");
        using (ApplicationDbContext context = factory.CreateContext())
        {
            int firstTypeId = context.Entries.Single(entry => entry.WorldId == worldId).EntryTypeId;
            int otherTypeId = context.EntryTypes
                .Where(type => type.WorldId == worldId && type.Id != firstTypeId)
                .Select(type => type.Id)
                .First();
            TestData.AddEntry(context, worldId, "owner", "Shared name", otherTypeId);
        }

        await using ApplicationDbContext queryContext = factory.CreateContext();
        EntryLinkResolver resolver = CreateResolver(queryContext, "owner");

        string? resolved = await resolver.ResolveAsync("Visit [[Shared name]].", worldId);

        Assert.Equal("Visit [Missing page: Shared name](#missing-page).", resolved);
    }

    [Fact]
    public async Task ResolveAsync_NonMemberCannotResolveWorldContent()
    {
        (int worldId, _) = SeedWorldWithEntry("Known place");
        await using ApplicationDbContext context = factory.CreateContext();
        EntryLinkResolver resolver = CreateResolver(context, "outsider");

        await Assert.ThrowsAsync<NotFoundException>(() => resolver.ResolveAsync("[[Known place]]", worldId));
    }

    [Fact]
    public async Task ResolveAsync_PreservesInputWithoutCrossLinks()
    {
        (int worldId, _) = SeedWorldWithEntry("Known place");
        await using ApplicationDbContext context = factory.CreateContext();
        EntryLinkResolver resolver = CreateResolver(context, "owner");

        string? resolved = await resolver.ResolveAsync("Plain text", worldId);

        Assert.Equal("Plain text", resolved);
    }

    private (int WorldId, int EntryId) SeedWorldWithEntry(string name)
    {
        using ApplicationDbContext context = factory.CreateContext();
        TestData.AddUser(context, "owner");
        World world = TestData.AddWorld(context, "owner");
        Entry entry = TestData.AddEntry(context, world.Id, "owner", name);
        TestData.AddUser(context, "outsider");
        return (world.Id, entry.Id);
    }

    private static EntryLinkResolver CreateResolver(ApplicationDbContext context, string userId) =>
        new(context, new WorldAccessService(context, TestData.CurrentUser(userId)));
}
