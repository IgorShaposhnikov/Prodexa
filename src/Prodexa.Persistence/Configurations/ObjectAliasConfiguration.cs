using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Prodexa.Core.Objects;

namespace Prodexa.Persistence.Configurations;

/// <summary>
/// Enforces unique external identities and references to existing canonical objects.
/// </summary>
public sealed class ObjectAliasConfiguration : IEntityTypeConfiguration<ObjectAlias>
{
    /// <summary>
    /// Maps alias keys and their canonical object reference.
    /// </summary>
    public void Configure(EntityTypeBuilder<ObjectAlias> builder)
    {
        builder.ToTable("object_aliases");

        builder.HasKey(item => item.Id);
        builder.Property(item => item.Id).HasMaxLength(100).ValueGeneratedNever();
        builder.Property(item => item.SourceSystem).HasMaxLength(100);
        builder.Property(item => item.ExternalId).HasMaxLength(100);
        builder.Property(item => item.ObjectId).HasMaxLength(100);

        builder.HasIndex(item => new { item.SourceSystem, item.ExternalId }).IsUnique();
        builder.HasIndex(item => item.ObjectId);

        builder.HasOne<ProductionObject>().WithMany().HasForeignKey(item => item.ObjectId).OnDelete(DeleteBehavior.Restrict);
    }
}
