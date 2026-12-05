using Microsoft.AspNetCore.Mvc;
using Prodexa.Equipment.Models;
using Prodexa.Core.Resources;
using EquipmentPosition = Prodexa.Core.Resources.Equipment;
using Prodexa.Equipment.Services;

namespace Prodexa.Equipment.Controllers;

/// <summary>
/// Exposes calculated equipment availability rather than raw downtime CRUD operations.
/// </summary>
[ApiController]
[Route("api/equipment")]
public sealed class EquipmentController(EquipmentAnalysisService analysis) : ControllerBase
{
    /// <summary>
    /// Returns observed time ranges and equipment identifiers.
    /// </summary>
    [HttpGet("coverage")]
    public async Task<ActionResult<List<EquipmentCoverage>>> GetCoverage([FromQuery] string? sourceSystem, CancellationToken cancellationToken, [FromQuery] string? datasetId = null)
    {
        if (!string.IsNullOrWhiteSpace(datasetId) && string.IsNullOrWhiteSpace(sourceSystem))
        {
            return BadRequest("Select a source when filtering by dataset.");
        }

        return Ok(await analysis.GetCoverageAsync(sourceSystem, cancellationToken, datasetId));
    }

    /// <summary>
    /// Lists canonical equipment positions with optional source filtering.
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<List<EquipmentPosition>>> GetEquipment([FromQuery] string? sourceSystem, CancellationToken cancellationToken, [FromQuery] int offset = 0, [FromQuery] int limit = 50, [FromQuery] string? search = null, [FromQuery] bool descending = false, [FromQuery] string? datasetId = null)
    {
        if (!string.IsNullOrWhiteSpace(datasetId) && string.IsNullOrWhiteSpace(sourceSystem))
        {
            return BadRequest("Select a source when filtering by dataset.");
        }

        if (offset < 0 || limit is < 1 or > 500)
        {
            return BadRequest("Specify offset >= 0 and limit between 1 and 500.");
        }

        return Ok(await analysis.GetEquipmentAsync(sourceSystem, offset, limit, cancellationToken, search, descending, datasetId));
    }

    /// <summary>
    /// Exposes a paginated read-only view of stored downtime events.
    /// </summary>
    [HttpGet("events")]
    public async Task<ActionResult<List<Downtime>>> GetEvents([FromQuery] string? sourceSystem, [FromQuery] string? equipmentId, CancellationToken cancellationToken, [FromQuery] int offset = 0, [FromQuery] int limit = 50, [FromQuery] string? search = null, [FromQuery] bool descending = false, [FromQuery] string? datasetId = null)
    {
        if (!string.IsNullOrWhiteSpace(datasetId) && string.IsNullOrWhiteSpace(sourceSystem))
        {
            return BadRequest("Select a source when filtering by dataset.");
        }

        if (offset < 0 || limit is < 1 or > 500)
        {
            return BadRequest("Specify offset >= 0 and limit between 1 and 500.");
        }

        return Ok(await analysis.GetEventsAsync(sourceSystem, equipmentId, offset, limit, cancellationToken, search, descending, datasetId));
    }

    /// <summary>
    /// Returns equal-duration UTC buckets of distinct downtime and availability.
    /// </summary>
    [HttpGet("{equipmentId}/trend")]
    public async Task<ActionResult<List<EquipmentDowntimeReport>>> GetTrend(string equipmentId, [FromQuery] DateTimeOffset periodStart, [FromQuery] DateTimeOffset periodEnd, CancellationToken cancellationToken, [FromQuery] int buckets = 12, [FromQuery] string? sourceSystem = null, [FromQuery] string? datasetId = null)
    {
        if (!string.IsNullOrWhiteSpace(datasetId) && string.IsNullOrWhiteSpace(sourceSystem))
        {
            return BadRequest("Select a source when filtering by dataset.");
        }

        if (buckets is < 1 or > 60 || (periodEnd - periodStart).Ticks < buckets)
        {
            return BadRequest("Specify a positive reporting window and 1 to 60 buckets.");
        }

        var reports = await analysis.GetTrendAsync(equipmentId, periodStart, periodEnd, buckets, sourceSystem, cancellationToken, datasetId);
        if (reports is null)
        {
            return NotFound();
        }

        return Ok(reports);
    }

    /// <summary>
    /// Returns total downtime and availability for an equipment position and time window.
    /// </summary>
    [HttpGet("{equipmentId}/downtime")]
    public async Task<ActionResult<EquipmentDowntimeReport>> GetDowntime(
        string equipmentId,
        [FromQuery] DateTimeOffset? periodStart,
        [FromQuery] DateTimeOffset? periodEnd,
        CancellationToken cancellationToken,
        [FromQuery] string? sourceSystem = null, [FromQuery] string? datasetId = null)
    {
        if (!string.IsNullOrWhiteSpace(datasetId) && string.IsNullOrWhiteSpace(sourceSystem))
        {
            return BadRequest("Select a source when filtering by dataset.");
        }

        if (!periodStart.HasValue || !periodEnd.HasValue || periodStart.Value >= periodEnd.Value)
        {
            return BadRequest("Specify a valid reporting window using periodStart and periodEnd query parameters.");
        }

        var report = await analysis.GetDowntimeReportAsync(equipmentId, periodStart.Value, periodEnd.Value, cancellationToken, sourceSystem, datasetId);

        if (report is null)
        {
            return NotFound();
        }

        return Ok(report);
    }
}
