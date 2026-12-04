using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Prodexa.Core.Objects;

namespace Prodexa.Persistence.Configurations;

/// <summary>
/// Maps relation types and enforces the storage invariants.
/// </summary>
public sealed class RelationTypeConfiguration : IEntityTypeConfiguration<RelationType>
{
    /// <summary>
    /// Configures relational columns, keys and constraints.
    /// </summary>
    public void Configure(EntityTypeBuilder<RelationType> builder)
    {
        builder.ToTable("relation_types");

        builder.HasKey(item => item.Id);
        builder.Property(item => item.Id).HasMaxLength(100).ValueGeneratedNever();
        builder.Property(item => item.Name).HasMaxLength(200);
    }
}
