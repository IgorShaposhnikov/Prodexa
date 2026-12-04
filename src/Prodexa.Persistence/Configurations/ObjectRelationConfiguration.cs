using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Prodexa.Core.Objects;

namespace Prodexa.Persistence.Configurations;

/// <summary>
/// Maps object relations and enforces the storage invariants.
/// </summary>
public sealed class ObjectRelationConfiguration : IEntityTypeConfiguration<ObjectRelation>
{
    /// <summary>
    /// Configures relational columns, keys and constraints.
    /// </summary>
    public void Configure(EntityTypeBuilder<ObjectRelation> builder)
    {
        builder.ToTable("object_relations");

        builder.HasKey(item => item.Id);
        builder.HasAlternateKey(item => new { item.Id, item.FromObjectId });
        builder.Property(item => item.Id).HasMaxLength(100).ValueGeneratedNever();
        builder.Property(item => item.RelationTypeId).HasMaxLength(100);
        builder.Property(item => item.FromObjectId).HasMaxLength(100);
        builder.Property(item => item.ToObjectId).HasMaxLength(100);

        builder.HasIndex(item => item.RelationTypeId);
        builder.HasIndex(item => item.ToObjectId);
        builder.HasIndex(item => new { item.FromObjectId, item.RelationTypeId, item.ToObjectId }).IsUnique();

        builder.HasOne<RelationType>().WithMany().HasForeignKey(item => item.RelationTypeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ProductionObject>().WithMany().HasForeignKey(item => item.FromObjectId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ProductionObject>().WithMany().HasForeignKey(item => item.ToObjectId).OnDelete(DeleteBehavior.Restrict);
    }
}
