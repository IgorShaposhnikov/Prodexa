using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Prodexa.Core.Objects;

namespace Prodexa.Persistence.Configurations;

/// <summary>
/// Maps parameter definitions and enforces the storage invariants.
/// </summary>
public sealed class ParameterDefinitionConfiguration : IEntityTypeConfiguration<ParameterDefinition>
{
    /// <summary>
    /// Configures relational columns, keys and constraints.
    /// </summary>
    public void Configure(EntityTypeBuilder<ParameterDefinition> builder)
    {
        builder.ToTable("parameter_definitions", table =>
        {
            table.HasCheckConstraint("ck_parameter_definitions_kind", "\"ValueKind\" IN ('Number', 'Text', 'Boolean', 'DateTime')");
            table.HasCheckConstraint("ck_parameter_definitions_unit", "\"UnitId\" IS NULL OR \"ValueKind\" = 'Number'");
        });

        builder.HasKey(item => item.Id);
        builder.HasAlternateKey(item => new { item.Id, item.ValueKind });
        builder.Property(item => item.Id).HasMaxLength(100).ValueGeneratedNever();
        builder.Property(item => item.Name).HasMaxLength(200);
        builder.Property(item => item.ValueKind).HasConversion<string>().HasMaxLength(32);
        builder.Property(item => item.UnitId).HasMaxLength(50);
    }
}
