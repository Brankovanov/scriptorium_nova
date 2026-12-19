using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.Entries;

namespace Scriptorium_Nova.Web.Services.Implementations;

public sealed class CustomAttributeService : ICustomAttributeService
{
    private readonly ApplicationDbContext context;
    private readonly IWorldAccessService worldAccess;
    private readonly ICustomAttributeValueValidator valueValidator;

    public CustomAttributeService(
        ApplicationDbContext context,
        IWorldAccessService worldAccess,
        ICustomAttributeValueValidator valueValidator)
    {
        this.context = context;
        this.worldAccess = worldAccess;
        this.valueValidator = valueValidator;
    }

    public async Task<IReadOnlyList<EntryAttributeInputViewModel>> GetInputsAsync(int entryTypeId, int worldId, int? entryId = null)
    {
        await worldAccess.RequireRoleAsync(worldId, WorldRole.Reader);
        List<AttributeDefinition> definitions = await context.AttributeDefinitions
            .AsNoTracking()
            .Where(definition => definition.EntryTypeId == entryTypeId && definition.EntryType.WorldId == worldId)
            .OrderBy(definition => definition.Order).ThenBy(definition => definition.Id)
            .ToListAsync();

        Dictionary<int, string> values = entryId.HasValue
            ? await context.AttributeValues.AsNoTracking()
                .Where(value => value.EntryId == entryId.Value)
                .ToDictionaryAsync(value => value.DefinitionId, value => value.Value)
            : [];

        return definitions.Select(definition => ToInput(definition, values.GetValueOrDefault(definition.Id))).ToList();
    }

    public async Task<IReadOnlyList<EntryAttributeInputViewModel>> GetDisplayAsync(int entryId)
    {
        Entry? entry = await context.Entries.AsNoTracking()
            .Include(candidate => candidate.AttributeValues)
            .ThenInclude(value => value.Definition)
            .FirstOrDefaultAsync(candidate => candidate.Id == entryId);
        if (entry == null)
        {
            return [];
        }

        await worldAccess.RequireRoleAsync(entry.WorldId, WorldRole.Reader);
        return entry.AttributeValues
            .Where(value => value.Value != string.Empty)
            .Select(value => new EntryAttributeInputViewModel
            {
                DefinitionId = value.DefinitionId,
                Name = value.Definition.Name,
                DataType = value.Definition.DataType,
                Required = value.Definition.Required,
                Value = value.Value
            })
            .OrderBy(value => value.Name)
            .ToList();
    }

    public async Task<ServiceResult> SaveAsync(int entryId, int entryTypeId, int worldId, IReadOnlyList<EntryAttributeInputViewModel> inputs)
    {
        await worldAccess.RequireRoleAsync(worldId, WorldRole.Author);
        Dictionary<int, EntryAttributeInputViewModel> posted = inputs.ToDictionary(input => input.DefinitionId);
        List<AttributeDefinition> definitions = await context.AttributeDefinitions
            .Where(definition => definition.EntryTypeId == entryTypeId && definition.EntryType.WorldId == worldId)
            .ToListAsync();

        foreach (AttributeDefinition definition in definitions)
        {
            EntryAttributeInputViewModel? input = posted.GetValueOrDefault(definition.Id);
            string? value = input?.Value?.Trim();
            IReadOnlyCollection<string> choices = ParseChoices(definition.ChoicesJson);
            ServiceResult validation = await valueValidator.ValidateAsync(worldId, definition.DataType, definition.Required, value, choices);
            if (!validation.Succeeded)
            {
                return ServiceResult.Failure($"{definition.Name}: {validation.Error}");
            }

            AttributeValue? existing = await context.AttributeValues
                .FirstOrDefaultAsync(candidate => candidate.EntryId == entryId && candidate.DefinitionId == definition.Id);
            if (string.IsNullOrWhiteSpace(value))
            {
                if (existing != null)
                {
                    context.AttributeValues.Remove(existing);
                }
            }
            else if (existing == null)
            {
                context.AttributeValues.Add(new AttributeValue
                {
                    EntryId = entryId,
                    DefinitionId = definition.Id,
                    Value = value!
                });
            }
            else
            {
                existing.Value = value!;
            }
        }

        await context.SaveChangesAsync();
        return ServiceResult.Success();
    }

    public async Task<IReadOnlyList<AttributeDefinition>> GetDefinitionsAsync(int entryTypeId)
    {
        return await context.AttributeDefinitions.AsNoTracking()
            .Where(definition => definition.EntryTypeId == entryTypeId)
            .OrderBy(definition => definition.Order).ThenBy(definition => definition.Id)
            .ToListAsync();
    }

    public async Task<ServiceResult> CreateDefinitionAsync(int worldId, int entryTypeId, string name, AttributeDataType dataType, bool required, int order, string? choices)
    {
        await RequireOwnerAsync(worldId);
        EntryType type = await context.EntryTypes
            .SingleOrDefaultAsync(candidate => candidate.Id == entryTypeId && candidate.WorldId == worldId)
            ?? throw new NotFoundException("Entry type was not found in this world.");
        string trimmed = name.Trim();
        string normalized = UniqueNameNormalizer.Normalize(trimmed);
        if (await context.AttributeDefinitions.AnyAsync(definition => definition.EntryTypeId == entryTypeId && definition.NameNormalized == normalized))
        {
            return ServiceResult.Failure("An attribute with this name already exists for this entry type.");
        }

        if (dataType == AttributeDataType.Choice)
        {
            List<string> parsed = (choices ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Distinct(StringComparer.Ordinal).Take(50).ToList();
            if (parsed.Count == 0)
            {
                return ServiceResult.Failure("Choice attributes require at least one choice.");
            }
            choices = JsonSerializer.Serialize(parsed);
        }
        else
        {
            choices = null;
        }

        context.AttributeDefinitions.Add(new AttributeDefinition
        {
            EntryTypeId = type.Id,
            Name = trimmed,
            DataType = dataType,
            Required = required,
            Order = Math.Max(0, order),
            ChoicesJson = choices
        });
        await context.SaveChangesAsync();
        return ServiceResult.Success();
    }

    public async Task<ServiceResult> DeleteDefinitionAsync(int worldId, int entryTypeId, int definitionId)
    {
        await RequireOwnerAsync(worldId);
        AttributeDefinition? definition = await context.AttributeDefinitions
            .SingleOrDefaultAsync(candidate => candidate.Id == definitionId && candidate.EntryTypeId == entryTypeId && candidate.EntryType.WorldId == worldId);
        if (definition == null)
        {
            return ServiceResult.Failure("Attribute definition was not found.");
        }

        if (await context.AttributeValues.AnyAsync(value => value.DefinitionId == definitionId))
        {
            return ServiceResult.Failure("This attribute is in use. Remove its values from entries before deleting it.");
        }

        context.AttributeDefinitions.Remove(definition);
        await context.SaveChangesAsync();
        return ServiceResult.Success();
    }

    private async Task RequireOwnerAsync(int worldId)
    {
        await worldAccess.RequireRoleAsync(worldId, WorldRole.Owner);
    }

    private static EntryAttributeInputViewModel ToInput(AttributeDefinition definition, string? value) => new()
    {
        DefinitionId = definition.Id,
        Name = definition.Name,
        DataType = definition.DataType,
        Required = definition.Required,
        Value = value,
        Choices = ParseChoices(definition.ChoicesJson)
    };

    private static IReadOnlyList<string> ParseChoices(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<List<string>>(json) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }
}
