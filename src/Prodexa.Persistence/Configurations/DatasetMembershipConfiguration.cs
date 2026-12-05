using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Prodexa.Core.Importing;

namespace Prodexa.Persistence.Configurations;

/// <summary>
/// Persists dataset membership separately from canonical records and source revision identity.
/// </summary>
public sealed class DatasetMembershipConfiguration : IEntityTypeConfiguration<DatasetMembership>
{
    public void Configure(EntityTypeBuilder<DatasetMembership> builder)
    {
        builder.ToTable("dataset_memberships");
        builder.HasKey(item => new { item.SourceSystem, item.DatasetId, item.RecordType, item.SourceRecordId, item.SourceRevision });
        builder.Property(item => item.SourceSystem).HasMaxLength(100);
        builder.Property(item => item.DatasetId).HasMaxLength(100);
        builder.Property(item => item.RecordType).HasMaxLength(100);
        builder.Property(item => item.SourceRecordId).HasMaxLength(100);
        builder.Property(item => item.SourceRevision).HasMaxLength(100);

        builder.HasOne<SourceRecord>().WithMany()
            .HasForeignKey(item => new { item.SourceSystem, item.RecordType, item.SourceRecordId, item.SourceRevision })
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_dataset_memberships_source_records_revision");
        builder.HasIndex(item => new { item.SourceSystem, item.RecordType, item.SourceRecordId, item.SourceRevision }).HasDatabaseName("IX_dataset_memberships_source_revision");
    }
}
