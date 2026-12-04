namespace Prodexa.Core.Objects;

/// <summary>
/// Records a directed, typed link between two stable production objects.
/// </summary>
public sealed class ObjectRelation
{
    /// <summary>
    /// Stable relationship identifier.
    /// </summary>
    public required string Id { get; init; }

    /// <summary>
    /// Identifier defining the relationship semantics.
    /// </summary>
    public required string RelationTypeId { get; init; }

    /// <summary>
    /// Source object of the directed link.
    /// </summary>
    public required string FromObjectId { get; init; }

    /// <summary>
    /// Destination object of the directed link.
    /// </summary>
    public required string ToObjectId { get; init; }
}
