namespace Prodexa.Core.Importing;

/// <summary>
/// Records one CSV profile execution independently of the imported manufacturing batches.
/// </summary>
public sealed class CsvImportRun
{
    /// <summary>
    /// Unique execution identifier.
    /// </summary>
    public required string Id { get; init; }

    /// <summary>
    /// Upstream namespace used by the saved mapping.
    /// </summary>
    public required string SourceSystem { get; init; }

    /// <summary>
    /// Stable mapping profile identifier used for this execution.
    /// </summary>
    public required string MappingId { get; init; }

    /// <summary>
    /// Snapshot of the mapping rules used by this execution, if available.
    /// </summary>
    public string? MappingDefinitionJson { get; init; }

    /// <summary>
    /// Dataset identifier supplied by the caller.
    /// </summary>
    public required string DatasetId { get; init; }

    /// <summary>
    /// Original base filename, not a stored file path.
    /// </summary>
    public required string FileName { get; init; }

    /// <summary>
    /// Time the import attempt started.
    /// </summary>
    public required DateTimeOffset StartedAt { get; init; }

    /// <summary>
    /// Time the attempt completed or failed.
    /// </summary>
    public DateTimeOffset? FinishedAt { get; set; }

    /// <summary>
    /// Running, Completed or Failed.
    /// </summary>
    public required string Status { get; set; }

    /// <summary>
    /// Rows scanned on a completed request.
    /// </summary>
    public int? RowsScanned { get; set; }

    /// <summary>
    /// Rows excluded by filters on a completed request.
    /// </summary>
    public int? FilteredRows { get; set; }

    /// <summary>
    /// New records on a completed request.
    /// </summary>
    public int? ImportedCount { get; set; }

    /// <summary>
    /// Previously accepted records on a completed request.
    /// </summary>
    public int? SkippedCount { get; set; }

    /// <summary>
    /// Safe failure description; a failed import may have committed earlier batches.
    /// </summary>
    public string? Error { get; set; }
}
