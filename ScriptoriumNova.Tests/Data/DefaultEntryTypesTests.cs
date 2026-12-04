using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Data.Seeding;

namespace ScriptoriumNova.Tests.Data;

public sealed class DefaultEntryTypesTests
{
    [Fact]
    public void Create_ReturnsTheFiveDefaultsWithoutDatabaseIds()
    {
        var types = DefaultEntryTypes.Create();

        Assert.Equal(new[] { "Faction", "Location", "Character", "Artifact", "Event" },
            types.Select(type => type.Name));
        Assert.All(types, type =>
        {
            Assert.Equal(0, type.Id);
            Assert.Equal(UniqueNameNormalizer.Normalize(type.Name), type.NameNormalized);
            Assert.Null(type.Description);
            Assert.Empty(type.Entries);
        });
    }

    [Fact]
    public void Create_ReturnsIndependentInstances()
    {
        var first = DefaultEntryTypes.Create();
        var second = DefaultEntryTypes.Create();

        first[0].Name = "Guild";
        first.RemoveAt(1);

        Assert.Equal(5, second.Count);
        Assert.Equal("Faction", second[0].Name);
        Assert.Equal("FACTION", second[0].NameNormalized);
        Assert.Equal("Location", second[1].Name);
        Assert.NotSame(first[0], second[0]);
    }

    [Fact]
    public void DefaultDefinitions_PreserveTheCurrentMigrationModel()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<ApplicationDbContext>(options => options.UseSqlServer(
            "Server=(localdb)\\MSSQLLocalDB;Database=DefaultEntryTypesModelTest;Trusted_Connection=True;"));
        services.AddDefaultIdentity<ApplicationUser>()
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<ApplicationDbContext>();
        using ServiceProvider provider = services.BuildServiceProvider();
        using IServiceScope scope = provider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        Assert.False(context.Database.HasPendingModelChanges());
    }
}
