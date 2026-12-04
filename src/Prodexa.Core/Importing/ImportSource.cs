namespace Prodexa.Core.Importing;

/// <summary>
/// Explicit registration of an upstream identity namespace.
/// </summary>
public sealed class ImportSource
{
    /// <summary>
    /// Stable source namespace, identical to SourceSystem in import records.
    /// </summary>
    public required string Id { get; init; }

    /// <summary>
    /// Human-readable name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Registration time.
    /// </summary>
    public required DateTimeOffset CreatedAt { get; init; }
}
