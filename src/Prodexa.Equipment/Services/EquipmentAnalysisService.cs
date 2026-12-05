using Microsoft.EntityFrameworkCore;
using Prodexa.Core.Resources;
using EquipmentPosition = Prodexa.Core.Resources.Equipment;
using Prodexa.Equipment.Models;
using Prodexa.Persistence;

namespace Prodexa.Equipment.Services;

/// <summary>
/// Builds equipment downtime reports from events persisted in PostgreSQL.
/// </summary>
public sealed class EquipmentAnalysisService(ProdexaDbContext context, DowntimeCalculator calculator)
{
    /// <summary>
    /// Limits canonical events to explicitly recorded source provenance without duplicating revisions.
    /// </summary>
    private IQueryable<Downtime> Events(string? sourceSystem, string? datasetId)
    {
        var events = context.Downtimes.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(sourceSystem))
        {
            var targets = context.InScope(sourceSystem, datasetId).Where(record => record.RecordType == nameof(Downtime))
                .Select(record => record.TargetId);
            events = events.Where(item => targets.Contains(item.Id));
        }

        return events;
    }

    /// <summary>
    /// Returns equipment with observed downtime bounds for the selected source.
    /// </summary>
    public async Task<List<EquipmentCoverage>> GetCoverageAsync(string? sourceSystem, CancellationToken cancellationToken, string? datasetId = null)
    {
        return await Events(sourceSystem, datasetId).GroupBy(item => item.EquipmentId)
            .OrderBy(group => group.Key)
            .Select(group => new EquipmentCoverage(group.Key, group.Min(item => item.StartAt), group.Max(item => item.EndAt), group.Count()))
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Lists equipment positions, optionally restricted to their recorded source provenance.
    /// </summary>
    public async Task<List<EquipmentPosition>> GetEquipmentAsync(string? sourceSystem, int offset, int limit, CancellationToken cancellationToken, string? search = null, bool descending = false, string? datasetId = null)
    {
        var equipment = context.Equipment.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(sourceSystem))
        {
            var targets = context.InScope(sourceSystem, datasetId).Where(record => record.RecordType == nameof(Prodexa.Core.Resources.Equipment))
                .Select(record => record.TargetId);
            equipment = equipment.Where(item => targets.Contains(item.Id));
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            equipment = equipment.Where(item => item.Id.Contains(search));
        }

        var ordered = descending ? equipment.OrderByDescending(item => item.Id) : equipment.OrderBy(item => item.Id);
        return await ordered.Skip(offset).Take(limit).ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Lists canonical downtime records in a bounded, deterministic page.
    /// </summary>
    public async Task<List<Downtime>> GetEventsAsync(string? sourceSystem, string? equipmentId, int offset, int limit, CancellationToken cancellationToken, string? search = null, bool descending = false, string? datasetId = null)
    {
        var events = Events(sourceSystem, datasetId);

        if (!string.IsNullOrWhiteSpace(equipmentId))
        {
            events = events.Where(item => item.EquipmentId == equipmentId);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            events = events.Where(item => item.Id.Contains(search) || item.EquipmentId.Contains(search) || item.ReasonCode.Contains(search));
        }

        var ordered = descending ? events.OrderByDescending(item => item.StartAt) : events.OrderBy(item => item.StartAt);
        return await ordered.ThenBy(item => item.Id).Skip(offset).Take(limit).ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Calculates downtime and availability for an existing equipment position.
    /// </summary>
    /// <param name="equipmentId">Equipment position to analyze.</param>
    /// <param name="periodStart">Inclusive start of the reporting period.</param>
    /// <param name="periodEnd">Exclusive end of the reporting period.</param>
    /// <param name="cancellationToken">Token used to cancel database operations.</param>
    /// <returns>A report, or null when the equipment position does not exist.</returns>
    public async Task<EquipmentDowntimeReport?> GetDowntimeReportAsync(string equipmentId, DateTimeOffset periodStart, DateTimeOffset periodEnd, CancellationToken cancellationToken, string? sourceSystem = null, string? datasetId = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(equipmentId);

        if (periodEnd <= periodStart)
        {
            throw new ArgumentException("The reporting window must have a positive duration.", nameof(periodEnd));
        }

        var exists = await context.Equipment.AsNoTracking()
            .AnyAsync(equipment => equipment.Id == equipmentId, cancellationToken);

        if (!exists)
        {
            return null;
        }

        // Normalize query bounds because PostgreSQL timestamp with time zone uses UTC instants.
        var periodStartUtc = periodStart.ToUniversalTime();
        var periodEndUtc = periodEnd.ToUniversalTime();

        if (!string.IsNullOrWhiteSpace(datasetId) && !await Events(sourceSystem, datasetId).AnyAsync(item => item.EquipmentId == equipmentId, cancellationToken))
        {
            return null;
        }

        var downtimes = await Events(sourceSystem, datasetId)
            .Where(downtime => downtime.EquipmentId == equipmentId
                && downtime.StartAt < periodEndUtc
                && (downtime.EndAt == null || downtime.EndAt > periodStartUtc))
            .ToListAsync(cancellationToken);

        return CalculateReport(downtimes, equipmentId, periodStart, periodEnd);
    }

    /// <summary>
    /// Calculates bounded time buckets from one query using the same interval-union semantics as the main report.
    /// </summary>
    public async Task<List<EquipmentDowntimeReport>?> GetTrendAsync(string equipmentId, DateTimeOffset start, DateTimeOffset end, int buckets, string? sourceSystem, CancellationToken cancellationToken, string? datasetId = null)
    {
        if (!await context.Equipment.AsNoTracking().AnyAsync(item => item.Id == equipmentId, cancellationToken))
        {
            return null;
        }

        if (!string.IsNullOrWhiteSpace(datasetId) && !await Events(sourceSystem, datasetId).AnyAsync(item => item.EquipmentId == equipmentId, cancellationToken))
        {
            return null;
        }

        start = start.ToUniversalTime();
        end = end.ToUniversalTime();
        var events = await Events(sourceSystem, datasetId).Where(item => item.EquipmentId == equipmentId && item.StartAt < end && (item.EndAt == null || item.EndAt > start)).ToListAsync(cancellationToken);
        var reports = new List<EquipmentDowntimeReport>(buckets);
        var ticks = (end - start).Ticks;
        var step = ticks / buckets;

        for (var index = 0; index < buckets; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var from = start.AddTicks(step * index);
            var to = index == buckets - 1 ? end : start.AddTicks(step * (index + 1));
            var overlapping = events.Where(item => item.StartAt < to && (item.EndAt == null || item.EndAt > from)).ToList();
            reports.Add(CalculateReport(overlapping, equipmentId, from, to));
        }

        return reports;
    }

    /// <summary>
    /// Computes availability and distinct downtime for an already filtered reporting window.
    /// </summary>
    private EquipmentDowntimeReport CalculateReport(List<Downtime> downtimes, string equipmentId, DateTimeOffset periodStart, DateTimeOffset periodEnd)
    {
        var periodStartUtc = periodStart.ToUniversalTime();
        var periodEndUtc = periodEnd.ToUniversalTime();
        var downtimeDuration = calculator.CalculateTotalDuration(downtimes, equipmentId, periodStartUtc, periodEndUtc);
        var plannedDuration = calculator.CalculateTotalDuration(
            downtimes.Where(downtime => downtime.IsPlanned),
            equipmentId,
            periodStartUtc,
            periodEndUtc);

        var unplannedDuration = calculator.CalculateTotalDuration(
            downtimes.Where(downtime => !downtime.IsPlanned),
            equipmentId,
            periodStartUtc,
            periodEndUtc);

        var reportingDuration = periodEndUtc - periodStartUtc;
        var availabilityPercent = 100m * (reportingDuration.Ticks - downtimeDuration.Ticks) / reportingDuration.Ticks;

        return new EquipmentDowntimeReport
        {
            EquipmentId = equipmentId,
            PeriodStart = periodStart,
            PeriodEnd = periodEnd,
            EventCount = downtimes.Count,
            DowntimeMinutes = downtimeDuration.Ticks / (decimal)TimeSpan.TicksPerMinute,
            PlannedDowntimeMinutes = plannedDuration.Ticks / (decimal)TimeSpan.TicksPerMinute,
            UnplannedDowntimeMinutes = unplannedDuration.Ticks / (decimal)TimeSpan.TicksPerMinute,
            AvailabilityPercent = Math.Round(availabilityPercent, 2)
        };
    }
}
