namespace Prodexa.Core.Objects;

/// <summary>
/// Identifies a production object with a data-defined type and optional canonical relational reference.
/// </summary>
public sealed class ProductionObject
{
    /// <summary>
    /// Stable internal object identifier.
    /// </summary>
    public required string Id { get; init; }

    /// <summary>
    /// Identifier of the registered object type.
    /// </summary>
    public required string TypeId { get; init; }

    /// <summary>
    /// Human-readable object name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Optional reference to an existing equipment position, not a copy.
    /// </summary>
    public string? EquipmentId { get; init; }

    /// <summary>
    /// Optional reference to an existing material lot, not a copy.
    /// </summary>
    public string? MaterialLotId { get; init; }
}
