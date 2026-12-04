namespace Prodexa.Core.Objects;

/// <summary>
/// Associates an explicitly identified external object with a canonical production object.
/// Aliases are immutable so imported references retain their meaning.
/// </summary>
public sealed class ObjectAlias
{
    /// <summary>
    /// Stable identifier of the alias record.
    /// </summary>
    public required string Id { get; init; }

    /// <summary>
    /// Source namespace within which external identifiers are unique.
    /// </summary>
    public required string SourceSystem { get; init; }

    /// <summary>
    /// Object identifier assigned by that source, compared case-sensitively.
    /// </summary>
    public required string ExternalId { get; init; }

    /// <summary>
    /// Canonical object to which the external identity resolves.
    /// </summary>
    public required string ObjectId { get; init; }
}
