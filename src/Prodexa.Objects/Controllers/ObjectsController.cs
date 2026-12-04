using Microsoft.AspNetCore.Mvc;
using Prodexa.Core.Objects;
using Prodexa.Objects.Services;
using Prodexa.Objects.Models;
using Prodexa.Persistence;

namespace Prodexa.Objects.Controllers;

/// <summary>
/// Exposes the generic object catalog and bounded reads of production records.
/// New records are written through the existing provenance-aware import API.
/// </summary>
[ApiController]
[Route("api")]
public sealed class ObjectsController(ObjectQueryService objects, ObjectGraphService graph) : ControllerBase
{
    /// <summary>
    /// Returns actual warehouse counts and provenance-source summaries.
    /// </summary>
    [HttpGet("storage-overview")]
    public async Task<ActionResult<StorageOverview>> GetOverview(CancellationToken cancellationToken)
    {
        return Ok(await objects.GetOverviewAsync(cancellationToken));
    }

    /// <summary>
    /// Lists registered object types.
    /// </summary>
    [HttpGet("object-types")]
    public async Task<ActionResult<List<ObjectType>>> GetTypes([FromQuery] int offset = 0, [FromQuery] int limit = 100, CancellationToken cancellationToken = default)
    {
        if (!IsValidPage(offset, limit))
            return BadRequest("Specify offset >= 0 and limit between 1 and 500.");

        return Ok(await objects.GetTypesAsync(offset, limit, cancellationToken));
    }

    /// <summary>
    /// Lists registered relationship types.
    /// </summary>
    [HttpGet("relation-types")]
    public async Task<ActionResult<List<RelationType>>> GetRelationTypes([FromQuery] int offset = 0, [FromQuery] int limit = 100, CancellationToken cancellationToken = default)
    {
        if (!IsValidPage(offset, limit))
            return BadRequest("Specify offset >= 0 and limit between 1 and 500.");

        return Ok(await objects.GetRelationTypesAsync(offset, limit, cancellationToken));
    }

    /// <summary>
    /// Lists parameter definitions and units.
    /// </summary>
    [HttpGet("parameter-definitions")]
    public async Task<ActionResult<List<ParameterDefinition>>> GetParameterDefinitions([FromQuery] int offset = 0, [FromQuery] int limit = 100, CancellationToken cancellationToken = default)
    {
        if (!IsValidPage(offset, limit))
            return BadRequest("Specify offset >= 0 and limit between 1 and 500.");

        return Ok(await objects.GetParameterDefinitionsAsync(offset, limit, cancellationToken));
    }

    /// <summary>
    /// Lists production objects, optionally filtered by type or identifier/name substring.
    /// </summary>
    [HttpGet("objects")]
    public async Task<ActionResult<List<ProductionObject>>> GetObjects([FromQuery] string? typeId, [FromQuery] string? search, [FromQuery] int offset = 0, [FromQuery] int limit = 100, CancellationToken cancellationToken = default)
    {
        if (!IsValidPage(offset, limit))
            return BadRequest("Specify offset >= 0 and limit between 1 and 500.");

        return Ok(await objects.GetObjectsAsync(typeId, search, offset, limit, cancellationToken));
    }

    /// <summary>
    /// Returns the requested object or a not-found response.
    /// </summary>
    [HttpGet("objects/{id}")]
    public async Task<ActionResult<ProductionObject>> GetObject(string id, CancellationToken cancellationToken)
    {
        var item = await objects.GetObjectAsync(id, cancellationToken);

        if (item is null)
            return NotFound();

        return Ok(item);
    }

    /// <summary>
    /// Resolves an explicitly registered external identity without guessing from object names.
    /// </summary>
    [HttpGet("object-aliases/resolve")]
    public async Task<ActionResult<ProductionObject>> ResolveObject([FromQuery] string sourceSystem, [FromQuery] string externalId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(sourceSystem) || sourceSystem.Length > 100
            || string.IsNullOrWhiteSpace(externalId) || externalId.Length > 100)
        {
            return BadRequest("Specify a source namespace and external identifier of 1 to 100 characters.");
        }

        var item = await objects.ResolveObjectAsync(sourceSystem, externalId, cancellationToken);

        if (item is null)
            return NotFound();

        return Ok(item);
    }

    /// <summary>
    /// Lists the external identities registered for a canonical object.
    /// </summary>
    [HttpGet("objects/{id}/aliases")]
    public async Task<ActionResult<List<ObjectAlias>>> GetAliases(string id, [FromQuery] int offset = 0, [FromQuery] int limit = 100, CancellationToken cancellationToken = default)
    {
        if (!IsValidPage(offset, limit))
            return BadRequest("Specify offset >= 0 and limit between 1 and 500.");

        var aliases = await objects.GetAliasesAsync(id, offset, limit, cancellationToken);

        if (aliases is null)
            return NotFound();

        return Ok(aliases);
    }

    /// <summary>
    /// Returns the incoming and outgoing links of a registered object.
    /// </summary>
    [HttpGet("objects/{id}/relations")]
    public async Task<ActionResult<List<ObjectRelation>>> GetRelations(string id, [FromQuery] int offset = 0, [FromQuery] int limit = 100, CancellationToken cancellationToken = default)
    {
        if (!IsValidPage(offset, limit))
            return BadRequest("Specify offset >= 0 and limit between 1 and 500.");

        var relations = await objects.GetRelationsAsync(id, offset, limit, cancellationToken);

        if (relations is null)
            return NotFound();

        return Ok(relations);
    }

    /// <summary>
    /// Returns an object's parameter history in descending observation time order.
    /// </summary>
    [HttpGet("objects/{id}/parameters")]
    public async Task<ActionResult<List<ObjectParameter>>> GetParameters(string id, [FromQuery] string? parameterId, [FromQuery] int offset = 0, [FromQuery] int limit = 100, CancellationToken cancellationToken = default)
    {
        if (!IsValidPage(offset, limit))
            return BadRequest("Specify offset >= 0 and limit between 1 and 500.");

        var parameters = await objects.GetParametersAsync(id, parameterId, offset, limit, cancellationToken);

        if (parameters is null)
            return NotFound();

        return Ok(parameters);
    }

    /// <summary>
    /// Traverses production relationships in AGE and returns the reached objects and edges.
    /// </summary>
    [HttpGet("objects/{id}/graph")]
    public async Task<ActionResult<ObjectGraph>> GetGraph(string id, [FromQuery] int depth = 2, [FromQuery] string direction = "both", [FromQuery] int limit = 500, CancellationToken cancellationToken = default)
    {
        if (depth is < 0 or > 5 || limit is < 1 or > 500)
            return BadRequest("Specify depth between 0 and 5 and limit between 1 and 500.");

        if (direction is not ("outgoing" or "incoming" or "both"))
            return BadRequest("Specify direction outgoing, incoming or both.");

        var result = await graph.GetGraphAsync(id, depth, Enum.Parse<GraphDirection>(direction, ignoreCase: true), limit, cancellationToken);

        if (result is null)
            return NotFound();

        return Ok(result);
    }

    /// <summary>
    /// Limits response sizes and prevents invalid offsets.
    /// </summary>
    private static bool IsValidPage(int offset, int limit)
    {
        return offset >= 0 && limit is >= 1 and <= 500;
    }
}
