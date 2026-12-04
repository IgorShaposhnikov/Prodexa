namespace Prodexa.Core.Objects;

/// <summary>
/// Defines a production object category independently of an industry-specific C# class.
/// </summary>
public sealed class ObjectType
{
    /// <summary>
    /// Stable type identifier.
    /// </summary>
    public required string Id { get; init; }

    /// <summary>
    /// Human-readable type name.
    /// </summary>
    public required string Name { get; init; }
}
