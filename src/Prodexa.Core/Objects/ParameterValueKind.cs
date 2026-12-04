using System.Text.Json.Serialization;

namespace Prodexa.Core.Objects;

/// <summary>
/// Supported scalar types of production parameter observations.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<ParameterValueKind>))]
public enum ParameterValueKind
{
    /// <summary>
    /// Decimal number with an optional unit of measurement.
    /// </summary>
    Number = 1,

    /// <summary>
    /// Textual value.
    /// </summary>
    Text = 2,

    /// <summary>
    /// True or false.
    /// </summary>
    Boolean = 3,

    /// <summary>
    /// Date and time represented as an instant.
    /// </summary>
    DateTime = 4
}
