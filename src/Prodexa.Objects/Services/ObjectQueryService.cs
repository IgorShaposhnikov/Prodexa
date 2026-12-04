using Microsoft.EntityFrameworkCore;
using Prodexa.Core.Objects;
using Prodexa.Persistence;
using Prodexa.Objects.Models;

namespace Prodexa.Objects.Services;

/// <summary>
/// Reads production objects and their relational metadata without changing stored records.
/// </summary>
public sealed class ObjectQueryService(ProdexaDbContext context)
{
    /// <summary>
    /// Counts stored records, including legacy manufacturing data that is not projected into AGE.
    /// </summary>
    public async Task<StorageOverview> GetOverviewAsync(CancellationToken cancellationToken)
    {
        // Aggregate in SQL; construct nested response records only after materializing the grouped rows.
        var groups = await context.SourceRecords
            .GroupBy(item => new { item.SourceSystem, item.RecordType })
            .Select(group => new
            {
                group.Key.SourceSystem,
                group.Key.RecordType,
                Count = group.LongCount(),
                LatestReceivedAt = group.Max(item => item.ReceivedAt)
            })
            .ToListAsync(cancellationToken);

        var sources = groups.GroupBy(item => item.SourceSystem, StringComparer.Ordinal)
            .OrderBy(group => group.Key, StringComparer.Ordinal)
            .Select(group => new StorageSource(
                group.Key,
                group.Sum(item => item.Count),
                group.Max(item => item.LatestReceivedAt),
                group.OrderBy(item => item.RecordType, StringComparer.Ordinal)
                    .Select(item => new StorageRecordType(item.RecordType, item.Count)).ToList()))
            .ToList();

        return new StorageOverview(
            await context.ProductionObjects.LongCountAsync(cancellationToken),
            await context.ObjectRelations.LongCountAsync(cancellationToken),
            await context.ObjectParameters.LongCountAsync(cancellationToken),
            await context.Equipment.LongCountAsync(cancellationToken),
            await context.Downtimes.LongCountAsync(cancellationToken),
            await context.PlanTasks.LongCountAsync(cancellationToken),
            sources.Sum(item => item.Count),
            await context.CsvMappingProfiles.LongCountAsync(cancellationToken),
            sources);
    }

    /// <summary>
    /// Lists registered object types in stable identifier order.
    /// </summary>
    public Task<List<ObjectType>> GetTypesAsync(int offset, int limit, CancellationToken cancellationToken)
    {
        return context.ObjectTypes.AsNoTracking().OrderBy(item => item.Id)
            .Skip(offset).Take(limit).ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Lists registered relationship types in stable identifier order.
    /// </summary>
    public Task<List<RelationType>> GetRelationTypesAsync(int offset, int limit, CancellationToken cancellationToken)
    {
        return context.RelationTypes.AsNoTracking().OrderBy(item => item.Id)
            .Skip(offset).Take(limit).ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Lists parameter definitions including their value kinds and units.
    /// </summary>
    public Task<List<ParameterDefinition>> GetParameterDefinitionsAsync(int offset, int limit, CancellationToken cancellationToken)
    {
        return context.ParameterDefinitions.AsNoTracking().OrderBy(item => item.Id)
            .Skip(offset).Take(limit).ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Lists objects optionally restricted to an explicitly registered type or a literal substring.
    /// </summary>
    public Task<List<ProductionObject>> GetObjectsAsync(string? typeId, string? search, int offset, int limit, CancellationToken cancellationToken)
    {
        var query = context.ProductionObjects.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(typeId))
        {
            query = query.Where(item => item.TypeId == typeId);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(item => item.Id.Contains(search) || item.Name.Contains(search));
        }

        return query.OrderBy(item => item.Id).Skip(offset).Take(limit).ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Retrieves a single stable production object.
    /// </summary>
    public Task<ProductionObject?> GetObjectAsync(string id, CancellationToken cancellationToken)
    {
        return context.ProductionObjects.AsNoTracking().SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
    }

    /// <summary>
    /// Resolves a registered external identity to its canonical object.
    /// </summary>
    public async Task<ProductionObject?> ResolveObjectAsync(string sourceSystem, string externalId, CancellationToken cancellationToken)
    {
        var objectId = await context.ObjectAliases.AsNoTracking()
            .Where(item => item.SourceSystem == sourceSystem && item.ExternalId == externalId)
            .Select(item => item.ObjectId).SingleOrDefaultAsync(cancellationToken);

        if (objectId is null)
            return null;

        return await GetObjectAsync(objectId, cancellationToken);
    }

    /// <summary>
    /// Returns external identities of a known object in stable order.
    /// </summary>
    public async Task<List<ObjectAlias>?> GetAliasesAsync(string id, int offset, int limit, CancellationToken cancellationToken)
    {
        if (!await context.ProductionObjects.AnyAsync(item => item.Id == id, cancellationToken))
            return null;

        return await context.ObjectAliases.AsNoTracking().Where(item => item.ObjectId == id)
            .OrderBy(item => item.SourceSystem).ThenBy(item => item.ExternalId)
            .Skip(offset).Take(limit).ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Retrieves an object's incoming and outgoing directed relationships.
    /// </summary>
    public async Task<List<ObjectRelation>?> GetRelationsAsync(string id, int offset, int limit, CancellationToken cancellationToken)
    {
        if (!await context.ProductionObjects.AnyAsync(item => item.Id == id, cancellationToken))
            return null;

        return await context.ObjectRelations.AsNoTracking()
            .Where(item => item.FromObjectId == id || item.ToObjectId == id)
            .OrderBy(item => item.Id).Skip(offset).Take(limit).ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Returns historical observations, newest first, optionally for one parameter definition.
    /// </summary>
    public async Task<List<ObjectParameter>?> GetParametersAsync(string id, string? parameterId, int offset, int limit, CancellationToken cancellationToken)
    {
        if (!await context.ProductionObjects.AnyAsync(item => item.Id == id, cancellationToken))
            return null;

        var query = context.ObjectParameters.AsNoTracking().Where(item => item.ObjectId == id);

        if (!string.IsNullOrWhiteSpace(parameterId))
        {
            query = query.Where(item => item.ParameterId == parameterId);
        }

        return await query.OrderByDescending(item => item.ObservedAt).ThenBy(item => item.Id)
            .Skip(offset).Take(limit).ToListAsync(cancellationToken);
    }
}
