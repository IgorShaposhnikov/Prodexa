namespace Prodexa.Core.Objects;

/// <summary>
/// Defines the meaning and direction of a production relationship.
/// </summary>
public sealed class RelationType
{
    /// <summary>
    /// Stable relationship type identifier.
    /// </summary>
    public required string Id { get; init; }

    /// <summary>
    /// Human-readable name for the forward relationship.
    /// </summary>
    public required string Name { get; init; }
}
