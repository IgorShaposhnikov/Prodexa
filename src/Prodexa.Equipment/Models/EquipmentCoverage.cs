namespace Prodexa.Equipment.Models;

/// <summary>
/// Describes the observed downtime bounds of an equipment position, not its production calendar.
/// </summary>
public sealed record EquipmentCoverage(string EquipmentId, DateTimeOffset FirstAt, DateTimeOffset? LastAt, int EventCount);
