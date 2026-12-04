using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using NSubstitute;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Controllers;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.EntryTypes;

namespace ScriptoriumNova.Tests.Controllers;

public class WorldEntryTypesControllerTests
{
    private readonly IWorldEntryTypeService service = Substitute.For<IWorldEntryTypeService>();
    private readonly WorldEntryTypesController controller;

    public WorldEntryTypesControllerTests()
    {
        controller = new WorldEntryTypesController(service)
        {
            TempData = new TempDataDictionary(new DefaultHttpContext(), Substitute.For<ITempDataProvider>())
        };
        service.GetForCreateAsync(1).Returns(new EntryTypeFormViewModel { WorldId = 1, WorldName = "World" });
        service.GetForEditAsync(1, 2).Returns(new EntryTypeFormViewModel { Id = 2, WorldId = 1, WorldName = "World", Name = "Spell" });
    }

    [Fact]
    public void Routes_RequireAuthenticationRouteIdsAndAntiforgeryOnWrites()
    {
        Assert.NotNull(typeof(WorldEntryTypesController).GetCustomAttribute<AuthorizeAttribute>());
        Assert.Equal("Worlds/{worldId:int}/EntryTypes", typeof(WorldEntryTypesController).GetCustomAttribute<RouteAttribute>()!.Template);
        foreach (var method in typeof(WorldEntryTypesController).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
        {
            foreach (var parameter in method.GetParameters().Where(parameter => parameter.Name == "worldId" || parameter.Name == "id"))
            {
                Assert.NotNull(parameter.GetCustomAttribute<FromRouteAttribute>());
            }
            if (method.GetCustomAttribute<HttpPostAttribute>() != null)
            {
                Assert.NotNull(method.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>());
            }
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task InvalidForm_RetainsInputAndTrustedWorldContextWithoutSaving(bool edit)
    {
        var form = new EntryTypeFormViewModel { Id = 99, WorldId = 99, WorldName = "Forged", Name = "Input" };
        controller.ModelState.AddModelError("Name", "Invalid name");
        var result = Assert.IsType<ViewResult>(edit ? await controller.Edit(1, 2, form) : await controller.Create(1, form));
        Assert.Same(form, result.Model);
        Assert.Equal(edit ? 2 : 0, form.Id);
        Assert.Equal(1, form.WorldId);
        Assert.Equal("World", form.WorldName);
        Assert.Equal("Input", form.Name);
        await service.DidNotReceive().CreateAsync(Arg.Any<int>(), Arg.Any<EntryTypeFormViewModel>());
        await service.DidNotReceive().EditAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<EntryTypeFormViewModel>());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DuplicateName_ShowsValidationInsteadOfRedirecting(bool edit)
    {
        service.CreateAsync(1, Arg.Any<EntryTypeFormViewModel>()).Returns(ServiceResult.Failure("Duplicate name"));
        service.EditAsync(1, 2, Arg.Any<EntryTypeFormViewModel>()).Returns(ServiceResult.Failure("Duplicate name"));
        var form = new EntryTypeFormViewModel { Name = "Spell" };
        Assert.IsType<ViewResult>(edit ? await controller.Edit(1, 2, form) : await controller.Create(1, form));
        Assert.True(controller.ModelState.ContainsKey(nameof(form.Name)));
        Assert.Equal("World", form.WorldName);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SuccessfulWrite_ReturnsToSameWorldWithMessage(bool edit)
    {
        service.CreateAsync(1, Arg.Any<EntryTypeFormViewModel>()).Returns(ServiceResult.Success());
        service.EditAsync(1, 2, Arg.Any<EntryTypeFormViewModel>()).Returns(ServiceResult.Success());
        var form = new EntryTypeFormViewModel { Name = "Spell" };
        var redirect = Assert.IsType<RedirectToActionResult>(edit ? await controller.Edit(1, 2, form) : await controller.Create(1, form));
        Assert.Equal("Index", redirect.ActionName);
        Assert.Equal(1, redirect.RouteValues!["worldId"]);
        Assert.NotNull(controller.TempData["Success"]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Delete_ReturnsToSameWorldAndReportsResult(bool success)
    {
        service.DeleteAsync(1, 2).Returns(success ? ServiceResult.Success() : ServiceResult.Failure("Reassign entries first"));
        var redirect = Assert.IsType<RedirectToActionResult>(await controller.DeleteConfirmed(1, 2));
        Assert.Equal(1, redirect.RouteValues!["worldId"]);
        Assert.NotNull(controller.TempData[success ? "Success" : "Error"]);
    }

    [Fact]
    public async Task InvalidForm_StillRequiresWorldAccess()
    {
        service.GetForCreateAsync(1).Returns<Task<EntryTypeFormViewModel>>(_ => throw new ForbiddenException("Not owner"));
        controller.ModelState.AddModelError("Name", "Invalid name");
        await Assert.ThrowsAsync<ForbiddenException>(() => controller.Create(1, new EntryTypeFormViewModel()));
    }
}
