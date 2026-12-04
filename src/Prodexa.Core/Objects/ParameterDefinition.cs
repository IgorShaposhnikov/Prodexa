namespace Prodexa.Core.Objects;

/// <summary>
/// Defines a parameter's value kind and optional unit of measurement.
/// </summary>
public sealed class ParameterDefinition
{
    /// <summary>
    /// Stable parameter identifier.
    /// </summary>
    public required string Id { get; init; }

    /// <summary>
    /// Human-readable parameter name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Required kind of every recorded value.
    /// </summary>
    public required ParameterValueKind ValueKind { get; init; }

    /// <summary>
    /// Optional unit shared by all values of this parameter.
    /// </summary>
    public string? UnitId { get; init; }
}
