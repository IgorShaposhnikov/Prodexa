using Microsoft.EntityFrameworkCore;
using Prodexa.Core.Importing;

namespace Prodexa.Persistence;

/// <summary>
/// Defines the common source and dataset scope for read-only canonical queries.
/// </summary>
public static class SourceRecordQueries
{
    /// <summary>
    /// Filters accepted revisions by source and optional dataset membership.
    /// A dataset identifier is only meaningful within an explicitly selected source.
    /// </summary>
    public static IQueryable<SourceRecord> InScope(this ProdexaDbContext context, string? sourceSystem, string? datasetId)
    {
        var records = context.SourceRecords.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(sourceSystem))
        {
            records = records.Where(item => item.SourceSystem == sourceSystem);
        }

        if (!string.IsNullOrWhiteSpace(datasetId))
        {
            records = records.Where(record => context.DatasetMemberships.Any(item =>
                item.SourceSystem == record.SourceSystem && item.DatasetId == datasetId
                && item.RecordType == record.RecordType && item.SourceRecordId == record.SourceRecordId
                && item.SourceRevision == record.SourceRevision));
        }

        return records;
    }
}
