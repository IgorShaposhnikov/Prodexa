using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Prodexa.Core.Importing;

namespace Prodexa.Persistence.Configurations;

/// <summary>
/// Maps import sources.
/// </summary>
public sealed class ImportSourceConfiguration : IEntityTypeConfiguration<ImportSource>
{
    /// <summary>
    /// Configures persistent identity and field limits.
    /// </summary>
    public void Configure(EntityTypeBuilder<ImportSource> builder)
    {
        builder.ToTable("import_sources");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Id).HasMaxLength(100).ValueGeneratedNever();
        builder.Property(item => item.Name).HasMaxLength(200);
    }
}
