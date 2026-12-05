using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;
using Prodexa.Core.Importing;
using Prodexa.Persistence;

namespace Prodexa.API.Controllers;

/// <summary>
/// Exposes read-only pages of accepted source revisions for inspection.
/// </summary>
[ApiController]
[Route("api/explorer")]
public sealed class ExplorerController(ProdexaDbContext context) : ControllerBase
{
    /// <summary>
    /// Lists a page of canonical records from an explicitly supported entity set.
    /// </summary>
    [HttpGet("records/{recordType}")]
    public async Task<IActionResult> GetRecords(string recordType, [FromQuery] string? sourceSystem, CancellationToken cancellationToken, [FromQuery] int offset = 0, [FromQuery] int limit = 50)
    {
        if (offset < 0 || limit is < 1 or > 500)
        {
            return BadRequest("Specify offset >= 0 and limit between 1 and 500.");
        }

        var targets = context.SourceRecords.Where(item => item.RecordType == recordType && item.SourceSystem == sourceSystem)
            .Select(item => item.TargetId);

        switch (recordType)
        {
            case "PlanTask":
                return Ok(await PageAsync(context.PlanTasks, item => item.Id, sourceSystem, targets, offset, limit, cancellationToken));
            case "PlanTaskRevision":
                return Ok(await PageAsync(context.PlanTaskRevisions, item => item.Id, sourceSystem, targets, offset, limit, cancellationToken));
            case "Execution":
                return Ok(await PageAsync(context.Executions, item => item.Id, sourceSystem, targets, offset, limit, cancellationToken));
            case "MaterialDefinition":
                return Ok(await PageAsync(context.MaterialDefinitions, item => item.Id, sourceSystem, targets, offset, limit, cancellationToken));
            case "MaterialLot":
                return Ok(await PageAsync(context.MaterialLots, item => item.Id, sourceSystem, targets, offset, limit, cancellationToken));
            case "MaterialMovement":
                return Ok(await PageAsync(context.MaterialMovements, item => item.Id, sourceSystem, targets, offset, limit, cancellationToken));
            case "MaterialDefinitionVersion":
                return Ok(await PageAsync(context.MaterialDefinitionVersions, item => item.Id, sourceSystem, targets, offset, limit, cancellationToken));
            case "ConsumptionNorm":
                return Ok(await PageAsync(context.ConsumptionNorms, item => item.Id, sourceSystem, targets, offset, limit, cancellationToken));
            case "ObjectType":
                return Ok(await PageAsync(context.ObjectTypes, item => item.Id, sourceSystem, targets, offset, limit, cancellationToken));
            case "RelationType":
                return Ok(await PageAsync(context.RelationTypes, item => item.Id, sourceSystem, targets, offset, limit, cancellationToken));
            case "ParameterDefinition":
                return Ok(await PageAsync(context.ParameterDefinitions, item => item.Id, sourceSystem, targets, offset, limit, cancellationToken));
            case "ProductionObject":
                return Ok(await PageAsync(context.ProductionObjects, item => item.Id, sourceSystem, targets, offset, limit, cancellationToken));
            case "ObjectRelation":
                return Ok(await PageAsync(context.ObjectRelations, item => item.Id, sourceSystem, targets, offset, limit, cancellationToken));
            case "ObjectParameter":
                return Ok(await PageAsync(context.ObjectParameters, item => item.Id, sourceSystem, targets, offset, limit, cancellationToken));
            case "ObjectAlias":
                return Ok(await PageAsync(context.ObjectAliases, item => item.Id, sourceSystem, targets, offset, limit, cancellationToken));
            default:
                return NotFound("Unsupported record type.");
        }
    }

    /// <summary>
    /// Applies source provenance and deterministic ordering before materializing a bounded page.
    /// </summary>
    private static async Task<List<T>> PageAsync<T>(DbSet<T> set, Expression<Func<T, string>> key, string? sourceSystem, IQueryable<string> targets, int offset, int limit, CancellationToken cancellationToken) where T : class
    {
        var query = set.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(sourceSystem))
        {
            var contains = Expression.Call(typeof(Queryable), nameof(Queryable.Contains), [typeof(string)], targets.Expression, key.Body);
            query = query.Where(Expression.Lambda<Func<T, bool>>(contains, key.Parameters));
        }

        return await query.OrderBy(key).Skip(offset).Take(limit).ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Lists provenance records with optional exact source, type and canonical target filters.
    /// </summary>
    [HttpGet("provenance")]
    public async Task<ActionResult<List<SourceRecord>>> GetProvenance([FromQuery] string? sourceSystem, [FromQuery] string? recordType, [FromQuery] string? targetId, CancellationToken cancellationToken, [FromQuery] int offset = 0, [FromQuery] int limit = 50)
    {
        if (offset < 0 || limit is < 1 or > 500)
        {
            return BadRequest("Specify offset >= 0 and limit between 1 and 500.");
        }

        var records = context.SourceRecords.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(sourceSystem))
        {
            records = records.Where(item => item.SourceSystem == sourceSystem);
        }

        if (!string.IsNullOrWhiteSpace(recordType))
        {
            records = records.Where(item => item.RecordType == recordType);
        }

        if (!string.IsNullOrWhiteSpace(targetId))
        {
            records = records.Where(item => item.TargetId == targetId);
        }

        return Ok(await records.OrderBy(item => item.SourceSystem).ThenBy(item => item.RecordType)
            .ThenBy(item => item.SourceRecordId).ThenBy(item => item.SourceRevision)
            .Skip(offset).Take(limit).ToListAsync(cancellationToken));
    }
}
