namespace Prodexa.Core.Importing;

/// <summary>
/// Associates an accepted source revision with a dataset in its source namespace.
/// A revision may be shared by several datasets without duplicating its canonical record.
/// </summary>
public sealed class DatasetMembership
{
    /// <summary>
    /// Namespace of the source revision.
    /// </summary>
    public required string SourceSystem { get; init; }

    /// <summary>
    /// Dataset identifier within the source namespace.
    /// </summary>
    public required string DatasetId { get; init; }

    /// <summary>
    /// Type of the accepted record.
    /// </summary>
    public required string RecordType { get; init; }

    /// <summary>
    /// External record identity.
    /// </summary>
    public required string SourceRecordId { get; init; }

    /// <summary>
    /// Accepted revision identity.
    /// </summary>
    public required string SourceRevision { get; init; }
}
