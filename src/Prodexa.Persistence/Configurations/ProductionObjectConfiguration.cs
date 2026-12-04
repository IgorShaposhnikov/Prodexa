using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Prodexa.Core.Objects;
using Prodexa.Core.Materials;
using Prodexa.Core.Resources;

namespace Prodexa.Persistence.Configurations;

/// <summary>
/// Maps production objects and enforces the storage invariants.
/// </summary>
public sealed class ProductionObjectConfiguration : IEntityTypeConfiguration<ProductionObject>
{
    /// <summary>
    /// Configures relational columns, keys and constraints.
    /// </summary>
    public void Configure(EntityTypeBuilder<ProductionObject> builder)
    {
        builder.ToTable("production_objects", table =>
        {
            table.HasCheckConstraint("ck_production_objects_reference", "num_nonnulls(\"EquipmentId\", \"MaterialLotId\") <= 1");
        });

        builder.HasKey(item => item.Id);
        builder.Property(item => item.Id).HasMaxLength(100).ValueGeneratedNever();
        builder.Property(item => item.TypeId).HasMaxLength(100);
        builder.Property(item => item.Name).HasMaxLength(200);
        builder.Property(item => item.EquipmentId).HasMaxLength(100);
        builder.Property(item => item.MaterialLotId).HasMaxLength(100);

        builder.HasIndex(item => item.TypeId);
        builder.HasIndex(item => item.EquipmentId).IsUnique();
        builder.HasIndex(item => item.MaterialLotId).IsUnique();

        builder.HasOne<ObjectType>().WithMany().HasForeignKey(item => item.TypeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Equipment>().WithMany().HasForeignKey(item => item.EquipmentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MaterialLot>().WithMany().HasForeignKey(item => item.MaterialLotId).OnDelete(DeleteBehavior.Restrict);
    }
}
