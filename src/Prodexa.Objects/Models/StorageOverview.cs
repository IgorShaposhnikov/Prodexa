namespace Prodexa.Objects.Models;

/// <summary>
/// Counts of canonical records and accepted source revisions in the current warehouse.
/// </summary>
public sealed record StorageOverview(long Objects, long Relations, long Observations, long Equipment, long Downtimes, long Tasks, long SourceRecords, long MappingProfiles, IReadOnlyList<StorageSource> Sources);

/// <summary>
/// Accepted revisions grouped by their provenance source, not by import job.
/// </summary>
public sealed record StorageSource(string SourceSystem, long Count, DateTimeOffset LatestReceivedAt, IReadOnlyList<StorageRecordType> RecordTypes);

/// <summary>
/// Number of accepted revisions of a particular record type in a source.
/// </summary>
public sealed record StorageRecordType(string RecordType, long Count);
