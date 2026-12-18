using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Attributes;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Implementations;
using Scriptorium_Nova.Web.ViewModels.Worlds;
using ScriptoriumNova.Tests.Infrastructure;

namespace ScriptoriumNova.Tests.Services;

public sealed class PublishingSettingsTests : IDisposable
{
    private readonly TestDbFactory factory = new();

    public void Dispose() => factory.Dispose();

    [Theory]
    [InlineData("The Ashen Marches", "the-ashen-marches")]
    [InlineData("Épée & Oath", "epee-oath")]
    [InlineData("世界", "world")]
    public void WorldSlug_NormalizesToSafeReadablePath(string name, string expected)
    {
        Assert.Equal(expected, WorldSlug.CreateUnique(name, new HashSet<string>(StringComparer.OrdinalIgnoreCase)));
    }

    [Fact]
    public void WorldSlug_AddsCaseInsensitiveSuffixAndRespectsMaximumLength()
    {
        string name = new('a', EntityValidation.World.SlugMaxLength + 20);
        HashSet<string> existing = new(StringComparer.OrdinalIgnoreCase) { name[..EntityValidation.World.SlugMaxLength] };

        string slug = WorldSlug.CreateUnique(name, existing);

        Assert.Equal(EntityValidation.World.SlugMaxLength, slug.Length);
        Assert.EndsWith("-2", slug);
        Assert.Contains(slug, existing);
    }

    [Theory]
    [InlineData("https://example.com", true)]
    [InlineData("http://localhost:5173", true)]
    [InlineData("https://example.com/path", false)]
    [InlineData("https://user@example.com", false)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("*", false)]
    public void WorldOriginsAttribute_OnlyAcceptsExactHttpOrigins(string origin, bool expected)
    {
        Assert.Equal(expected, new WorldOriginsAttribute().IsValid(origin));
    }

    [Fact]
    public async Task EditAsync_OwnerCreatesAndRevokesUnlistedShareToken()
    {
        int worldId;
        await using (ApplicationDbContext setup = factory.CreateContext())
        {
            TestData.AddUser(setup, "owner");
            worldId = TestData.AddWorld(setup, "owner").Id;
        }

        await using (ApplicationDbContext context = factory.CreateContext())
        {
            WorldService service = CreateWorldService(context, "owner");
            await service.EditAsync(worldId, new WorldFormViewModel
            {
                Name = "Renamed world",
                Visibility = WorldVisibility.Unlisted,
                AllowedOriginsInput = "https://reader.example"
            });
        }

        string token;
        await using (ApplicationDbContext context = factory.CreateContext())
        {
            WorldFormViewModel settings = await CreateWorldService(context, "owner").GetForEditAsync(worldId);
            token = Assert.IsType<string>(settings.ShareToken);
            Assert.Equal(43, token.Length);
            Assert.Equal("https://reader.example", settings.AllowedOriginsInput);
            Assert.Equal("test-world", settings.Slug);
        }

        await using (ApplicationDbContext context = factory.CreateContext())
        {
            await CreateWorldService(context, "owner").EditAsync(worldId, new WorldFormViewModel
            {
                Name = "Renamed world",
                Visibility = WorldVisibility.Private
            });
        }

        await using ApplicationDbContext verify = factory.CreateContext();
        World world = await verify.Worlds.FindAsync(worldId) ?? throw new InvalidOperationException();
        Assert.Equal(WorldVisibility.Private, world.Visibility);
        Assert.Null(world.ShareToken);
    }

    private static WorldService CreateWorldService(ApplicationDbContext context, string userId)
    {
        var user = TestData.CurrentUser(userId);
        return new WorldService(context, user, new WorldAccessService(context, user));
    }
}
