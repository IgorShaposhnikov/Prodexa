using Microsoft.AspNetCore.Mvc;
using Prodexa.Core.Objects;
using Prodexa.Objects.Services;

namespace Prodexa.Objects.Controllers;

/// <summary>
/// Exposes the generic object catalog and bounded reads of production records.
/// New records are written through the existing provenance-aware import API.
/// </summary>
[ApiController]
[Route("api")]
public sealed class ObjectsController(ObjectQueryService objects) : ControllerBase
{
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
    /// Limits response sizes and prevents invalid offsets.
    /// </summary>
    private static bool IsValidPage(int offset, int limit)
    {
        return offset >= 0 && limit is >= 1 and <= 500;
    }
}
