using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Prodexa.Core.Objects;

namespace Prodexa.Persistence.Configurations;

/// <summary>
/// Maps object parameters and enforces the storage invariants.
/// </summary>
public sealed class ObjectParameterConfiguration : IEntityTypeConfiguration<ObjectParameter>
{
    /// <summary>
    /// Configures relational columns, keys and constraints.
    /// </summary>
    public void Configure(EntityTypeBuilder<ObjectParameter> builder)
    {
        builder.ToTable("object_parameters", table =>
        {
            table.HasCheckConstraint("ck_object_parameters_value", "num_nonnulls(\"NumberValue\", \"TextValue\", \"BooleanValue\", \"DateTimeValue\") = 1 AND ((\"ValueKind\" = 'Number' AND \"NumberValue\" IS NOT NULL) OR (\"ValueKind\" = 'Text' AND \"TextValue\" IS NOT NULL) OR (\"ValueKind\" = 'Boolean' AND \"BooleanValue\" IS NOT NULL) OR (\"ValueKind\" = 'DateTime' AND \"DateTimeValue\" IS NOT NULL))");
        });

        builder.HasKey(item => item.Id);
        builder.Property(item => item.Id).HasMaxLength(100).ValueGeneratedNever();
        builder.Property(item => item.ObjectId).HasMaxLength(100);
        builder.Property(item => item.ParameterId).HasMaxLength(100);
        builder.Property(item => item.ValueKind).HasConversion<string>().HasMaxLength(32);
        builder.Property(item => item.RelationId).HasMaxLength(100);
        builder.Property(item => item.TextValue).HasMaxLength(2000);

        builder.HasIndex(item => new { item.ObjectId, item.ParameterId, item.ObservedAt });
        builder.HasIndex(item => new { item.ParameterId, item.ValueKind });
        builder.HasIndex(item => new { item.RelationId, item.ObjectId });

        builder.HasOne<ProductionObject>().WithMany().HasForeignKey(item => item.ObjectId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ParameterDefinition>().WithMany().HasForeignKey(item => new { item.ParameterId, item.ValueKind }).HasPrincipalKey(item => new { item.Id, item.ValueKind }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ObjectRelation>().WithMany().HasForeignKey(item => new { item.RelationId, item.ObjectId }).HasPrincipalKey(item => new { item.Id, item.FromObjectId }).OnDelete(DeleteBehavior.Restrict);
    }
}
