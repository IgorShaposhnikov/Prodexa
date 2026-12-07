using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Prodexa.Core.Importing;

namespace Prodexa.Persistence.Configurations;

/// <summary>
/// Maps csv import runs.
/// </summary>
public sealed class CsvImportRunConfiguration : IEntityTypeConfiguration<CsvImportRun>
{
    /// <summary>
    /// Configures persistent identity and field limits.
    /// </summary>
    public void Configure(EntityTypeBuilder<CsvImportRun> builder)
    {
        builder.ToTable("csv_import_runs");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Id).HasMaxLength(100).ValueGeneratedNever();
        builder.Property(item => item.SourceSystem).HasMaxLength(100);
        builder.Property(item => item.MappingId).HasMaxLength(100);
        builder.Property(item => item.MappingDefinitionJson).HasColumnType("jsonb");
        builder.Property(item => item.DatasetId).HasMaxLength(100);
        builder.Property(item => item.FileName).HasMaxLength(255);
        builder.Property(item => item.Status).HasMaxLength(20);
        builder.Property(item => item.Error).HasMaxLength(1000);
        builder.HasIndex(item => new { item.SourceSystem, item.StartedAt });
    }
}
