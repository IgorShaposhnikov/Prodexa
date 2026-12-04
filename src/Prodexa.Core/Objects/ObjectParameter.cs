namespace Prodexa.Core.Objects;

/// <summary>
/// Records a typed observation at a particular time without overwriting previous values.
/// </summary>
public sealed class ObjectParameter
{
    /// <summary>
    /// Stable observation identifier.
    /// </summary>
    public required string Id { get; init; }

    /// <summary>
    /// Object whose parameter was observed.
    /// </summary>
    public required string ObjectId { get; init; }

    /// <summary>
    /// Registered definition of the parameter.
    /// </summary>
    public required string ParameterId { get; init; }

    /// <summary>
    /// Value kind matching the parameter definition.
    /// </summary>
    public required ParameterValueKind ValueKind { get; init; }

    /// <summary>
    /// Instant when the value was observed.
    /// </summary>
    public required DateTimeOffset ObservedAt { get; init; }

    /// <summary>
    /// Optional processing relationship whose source is the observed object.
    /// </summary>
    public string? RelationId { get; init; }

    /// <summary>
    /// Numeric value, using the unit from the definition.
    /// </summary>
    public decimal? NumberValue { get; init; }

    /// <summary>
    /// Textual value.
    /// </summary>
    public string? TextValue { get; init; }

    /// <summary>
    /// Boolean value.
    /// </summary>
    public bool? BooleanValue { get; init; }

    /// <summary>
    /// Date and time value.
    /// </summary>
    public DateTimeOffset? DateTimeValue { get; init; }
}
