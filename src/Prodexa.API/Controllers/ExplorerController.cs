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
    /// Lists datasets with recorded membership, not historical import attempts.
    /// </summary>
    [HttpGet("datasets")]
    public async Task<IActionResult> GetDatasets([FromQuery] string? sourceSystem, CancellationToken cancellationToken)
    {
        var memberships = context.DatasetMemberships.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(sourceSystem))
        {
            memberships = memberships.Where(item => item.SourceSystem == sourceSystem);
        }

        var datasets = await memberships.GroupBy(item => new { item.SourceSystem, item.DatasetId })
            .OrderBy(group => group.Key.SourceSystem).ThenBy(group => group.Key.DatasetId)
            .Select(group => new { group.Key.SourceSystem, group.Key.DatasetId, RecordCount = group.Count() })
            .ToListAsync(cancellationToken);

        return Ok(datasets);
    }

    /// <summary>
    /// Lists a page of canonical records from an explicitly supported entity set.
    /// </summary>
    [HttpGet("records/{recordType}")]
    public async Task<IActionResult> GetRecords(string recordType, [FromQuery] string? sourceSystem, CancellationToken cancellationToken, [FromQuery] int offset = 0, [FromQuery] int limit = 50, [FromQuery] string? search = null, [FromQuery] bool descending = false, [FromQuery] string? datasetId = null)
    {
        if (!string.IsNullOrWhiteSpace(datasetId) && string.IsNullOrWhiteSpace(sourceSystem))
        {
            return BadRequest("Select a source when filtering by dataset.");
        }

        if (offset < 0 || limit is < 1 or > 500)
        {
            return BadRequest("Specify offset >= 0 and limit between 1 and 500.");
        }

        var targets = context.InScope(sourceSystem, datasetId).Where(item => item.RecordType == recordType)
            .Select(item => item.TargetId);

        switch (recordType)
        {
            case "PlanTask":
                return Ok(await PageAsync(context.PlanTasks, item => item.Id, sourceSystem, targets, offset, limit, cancellationToken, search, descending));
            case "PlanTaskRevision":
                return Ok(await PageAsync(context.PlanTaskRevisions, item => item.Id, sourceSystem, targets, offset, limit, cancellationToken, search, descending));
            case "Execution":
                return Ok(await PageAsync(context.Executions, item => item.Id, sourceSystem, targets, offset, limit, cancellationToken, search, descending));
            case "MaterialDefinition":
                return Ok(await PageAsync(context.MaterialDefinitions, item => item.Id, sourceSystem, targets, offset, limit, cancellationToken, search, descending));
            case "MaterialLot":
                return Ok(await PageAsync(context.MaterialLots, item => item.Id, sourceSystem, targets, offset, limit, cancellationToken, search, descending));
            case "MaterialMovement":
                return Ok(await PageAsync(context.MaterialMovements, item => item.Id, sourceSystem, targets, offset, limit, cancellationToken, search, descending));
            case "MaterialDefinitionVersion":
                return Ok(await PageAsync(context.MaterialDefinitionVersions, item => item.Id, sourceSystem, targets, offset, limit, cancellationToken, search, descending));
            case "ConsumptionNorm":
                return Ok(await PageAsync(context.ConsumptionNorms, item => item.Id, sourceSystem, targets, offset, limit, cancellationToken, search, descending));
            case "ObjectType":
                return Ok(await PageAsync(context.ObjectTypes, item => item.Id, sourceSystem, targets, offset, limit, cancellationToken, search, descending));
            case "RelationType":
                return Ok(await PageAsync(context.RelationTypes, item => item.Id, sourceSystem, targets, offset, limit, cancellationToken, search, descending));
            case "ParameterDefinition":
                return Ok(await PageAsync(context.ParameterDefinitions, item => item.Id, sourceSystem, targets, offset, limit, cancellationToken, search, descending));
            case "ProductionObject":
                return Ok(await PageAsync(context.ProductionObjects, item => item.Id, sourceSystem, targets, offset, limit, cancellationToken, search, descending));
            case "ObjectRelation":
                return Ok(await PageAsync(context.ObjectRelations, item => item.Id, sourceSystem, targets, offset, limit, cancellationToken, search, descending));
            case "ObjectParameter":
                return Ok(await PageAsync(context.ObjectParameters, item => item.Id, sourceSystem, targets, offset, limit, cancellationToken, search, descending));
            case "ObjectAlias":
                return Ok(await PageAsync(context.ObjectAliases, item => item.Id, sourceSystem, targets, offset, limit, cancellationToken, search, descending));
            case "PlanTaskNorm":
                var norms = context.PlanTaskNorms.AsNoTracking();

                if (!string.IsNullOrWhiteSpace(sourceSystem))
                {
                    norms = norms.Where(item => targets.Contains(item.TaskRevisionId + "/" + item.MaterialId));
                }

                if (!string.IsNullOrWhiteSpace(search))
                {
                    norms = norms.Where(item => (item.TaskRevisionId + "/" + item.MaterialId).Contains(search));
                }

                var ordered = descending
                    ? norms.OrderByDescending(item => item.TaskRevisionId).ThenByDescending(item => item.MaterialId)
                    : norms.OrderBy(item => item.TaskRevisionId).ThenBy(item => item.MaterialId);

                return Ok(await ordered.Skip(offset).Take(limit).ToListAsync(cancellationToken));
            default:
                return NotFound("Unsupported record type.");
        }
    }

    /// <summary>
    /// Applies source provenance and deterministic ordering before materializing a bounded page.
    /// </summary>
    private static async Task<List<T>> PageAsync<T>(DbSet<T> set, Expression<Func<T, string>> key, string? sourceSystem, IQueryable<string> targets, int offset, int limit, CancellationToken cancellationToken, string? search, bool descending) where T : class
    {
        var query = set.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(sourceSystem))
        {
            var contains = Expression.Call(typeof(Queryable), nameof(Queryable.Contains), [typeof(string)], targets.Expression, key.Body);
            query = query.Where(Expression.Lambda<Func<T, bool>>(contains, key.Parameters));
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            // Capture the search term as a query parameter rather than embedding a SQL literal.
            Expression<Func<string, bool>> matches = value => value.Contains(search);
            var body = new ReplaceParameterVisitor(matches.Parameters[0], key.Body).Visit(matches.Body)!;
            query = query.Where(Expression.Lambda<Func<T, bool>>(body, key.Parameters));
        }

        var ordered = descending ? query.OrderByDescending(key) : query.OrderBy(key);
        return await ordered.Skip(offset).Take(limit).ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Substitutes an entity key into a reusable predicate without invoking it client-side.
    /// </summary>
    private sealed class ReplaceParameterVisitor(ParameterExpression parameter, Expression replacement) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node)
        {
            return node == parameter ? replacement : base.VisitParameter(node);
        }
    }

    /// <summary>
    /// Lists provenance records with optional exact source, type and canonical target filters.
    /// </summary>
    [HttpGet("provenance")]
    public async Task<ActionResult<List<SourceRecord>>> GetProvenance([FromQuery] string? sourceSystem, [FromQuery] string? recordType, [FromQuery] string? targetId, CancellationToken cancellationToken, [FromQuery] int offset = 0, [FromQuery] int limit = 50, [FromQuery] string? search = null, [FromQuery] bool descending = false, [FromQuery] string? datasetId = null)
    {
        if (!string.IsNullOrWhiteSpace(datasetId) && string.IsNullOrWhiteSpace(sourceSystem))
        {
            return BadRequest("Select a source when filtering by dataset.");
        }

        if (offset < 0 || limit is < 1 or > 500)
        {
            return BadRequest("Specify offset >= 0 and limit between 1 and 500.");
        }

        var records = context.InScope(sourceSystem, datasetId);

        if (!string.IsNullOrWhiteSpace(recordType))
        {
            records = records.Where(item => item.RecordType == recordType);
        }

        if (!string.IsNullOrWhiteSpace(targetId))
        {
            records = records.Where(item => item.TargetId == targetId);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            records = records.Where(item => item.SourceRecordId.Contains(search) || item.TargetId.Contains(search));
        }

        var ordered = descending ? records.OrderByDescending(item => item.ReceivedAt) : records.OrderBy(item => item.ReceivedAt);
        return Ok(await ordered.ThenBy(item => item.SourceSystem).ThenBy(item => item.RecordType)
            .ThenBy(item => item.SourceRecordId).ThenBy(item => item.SourceRevision)
            .Skip(offset).Take(limit).ToListAsync(cancellationToken));
    }
}
