using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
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
