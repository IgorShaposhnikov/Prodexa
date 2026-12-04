using Prodexa.Core.Objects;

namespace Prodexa.Objects.Models;

/// <summary>
/// Contains the bounded neighborhood of a production object, with canonical relational metadata.
/// </summary>
public sealed class ObjectGraph
{
    /// <summary>
    /// Starting object of the traversal.
    /// </summary>
    public required string RootId { get; init; }

    /// <summary>
    /// Maximum number of edges to traverse from the root.
    /// </summary>
    public required int Depth { get; init; }

    /// <summary>
    /// Requested traversal direction: outgoing, incoming or both.
    /// </summary>
    public required string Direction { get; init; }

    /// <summary>
    /// Whether the edge budget prevented completion of the requested traversal.
    /// </summary>
    public required bool Truncated { get; init; }

    /// <summary>
    /// Root and all reached production objects, without duplicates.
    /// </summary>
    public required IReadOnlyList<ProductionObject> Objects { get; init; }

    /// <summary>
    /// Traversed relationships, retaining their original orientation.
    /// </summary>
    public required IReadOnlyList<ObjectRelation> Relations { get; init; }
}
