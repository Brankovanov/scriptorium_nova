using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Implementations;
using Scriptorium_Nova.Web.Services.Interfaces;
using ScriptoriumNova.Tests.Infrastructure;

namespace ScriptoriumNova.Tests.Services;

public sealed class CustomAttributeValueValidatorTests : IDisposable
{
    private readonly TestDbFactory factory = new();

    public void Dispose() => factory.Dispose();

    [Theory]
    [InlineData(AttributeDataType.Text, "A description", true)]
    [InlineData(AttributeDataType.Number, "-12.5", true)]
    [InlineData(AttributeDataType.Number, "1,5", false)]
    [InlineData(AttributeDataType.Number, "NaN", false)]
    [InlineData(AttributeDataType.Date, "2024-02-29", true)]
    [InlineData(AttributeDataType.Date, "2025-02-29", false)]
    [InlineData(AttributeDataType.Date, "29/02/2024", false)]
    [InlineData(AttributeDataType.Choice, "Red", true)]
    [InlineData(AttributeDataType.Choice, "red", false)]
    [InlineData(AttributeDataType.EntryReference, "0", false)]
    [InlineData(AttributeDataType.EntryReference, "-1", false)]
    [InlineData((AttributeDataType)99, "value", false)]
    public async Task ValidateAsync_ChecksValuesByType(AttributeDataType type, string value, bool expected)
    {
        await using ApplicationDbContext context = factory.CreateContext();
        World world = TestData.AddUserWithWorld(context, "owner");
        CustomAttributeValueValidator validator = CreateValidator(context, "owner");

        ServiceResult result = await validator.ValidateAsync(world.Id, type, true, value, ["Red", "Blue"]);

        Assert.Equal(expected, result.Succeeded);
        if (!expected)
        {
            Assert.False(string.IsNullOrWhiteSpace(result.Error));
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task ValidateAsync_EnforcesRequiredValues(string? value)
    {
        await using ApplicationDbContext context = factory.CreateContext();
        World world = TestData.AddUserWithWorld(context, "owner");
        CustomAttributeValueValidator validator = CreateValidator(context, "owner");

        Assert.True((await validator.ValidateAsync(world.Id, AttributeDataType.Text, false, value, [])).Succeeded);
        Assert.False((await validator.ValidateAsync(world.Id, AttributeDataType.Text, true, value, [])).Succeeded);
    }

    [Fact]
    public async Task ValidateAsync_RejectsValuesOverTheLimit()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        World world = TestData.AddUserWithWorld(context, "owner");
        CustomAttributeValueValidator validator = CreateValidator(context, "owner");

        Assert.True((await validator.ValidateAsync(world.Id, AttributeDataType.Text, true,
            new string('x', EntityValidation.CustomAttribute.ValueMaxLength), [])).Succeeded);
        Assert.False((await validator.ValidateAsync(world.Id, AttributeDataType.Text, true,
            new string('x', EntityValidation.CustomAttribute.ValueMaxLength + 1), [])).Succeeded);
    }

    [Fact]
    public async Task ValidateAsync_EntryReferenceMustBeActiveAndInTheSameWorld()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        World world = TestData.AddUserWithWorld(context, "owner");
        World otherWorld = TestData.AddWorld(context, "owner", "Other world");
        Entry active = TestData.AddEntry(context, world.Id, "owner", "Active entry");
        Entry trashed = TestData.AddEntry(context, world.Id, "owner", "Trashed entry");
        Entry other = TestData.AddEntry(context, otherWorld.Id, "owner", "Other entry");
        trashed.DeletedOn = DateTime.UtcNow;
        await context.SaveChangesAsync();
        CustomAttributeValueValidator validator = CreateValidator(context, "owner");

        Assert.True((await validator.ValidateAsync(world.Id, AttributeDataType.EntryReference, true, active.Id.ToString(), [])).Succeeded);
        Assert.False((await validator.ValidateAsync(world.Id, AttributeDataType.EntryReference, true, trashed.Id.ToString(), [])).Succeeded);
        Assert.False((await validator.ValidateAsync(world.Id, AttributeDataType.EntryReference, true, other.Id.ToString(), [])).Succeeded);
    }

    [Fact]
    public async Task ValidateAsync_NonMemberCannotValidateWorldValues()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        World world = TestData.AddUserWithWorld(context, "owner");
        TestData.AddUser(context, "outsider");
        CustomAttributeValueValidator validator = CreateValidator(context, "outsider");

        await Assert.ThrowsAsync<NotFoundException>(() =>
            validator.ValidateAsync(world.Id, AttributeDataType.Text, false, null, []));
    }

    [Fact]
    public async Task ValidateAsync_ReaderCanValidateValues()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        World world = TestData.AddUserWithWorld(context, "owner");
        TestData.AddUser(context, "reader");
        TestData.AddMember(context, world.Id, "reader", WorldRole.Reader);
        CustomAttributeValueValidator validator = CreateValidator(context, "reader");

        Assert.True((await validator.ValidateAsync(world.Id, AttributeDataType.Text, true, "value", [])).Succeeded);
    }

    private static CustomAttributeValueValidator CreateValidator(ApplicationDbContext context, string userId)
    {
        ICurrentUserService currentUser = TestData.CurrentUser(userId);
        return new CustomAttributeValueValidator(context, new WorldAccessService(context, currentUser));
    }
}
