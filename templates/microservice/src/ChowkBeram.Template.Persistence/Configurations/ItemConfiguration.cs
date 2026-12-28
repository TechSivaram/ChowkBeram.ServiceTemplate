using ChowkBeram.Template.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ChowkBeram.Template.Persistence.Configurations;

internal sealed class ItemConfiguration : IEntityTypeConfiguration<ItemEntity>
{
    public void Configure(EntityTypeBuilder<ItemEntity> item)
    {
        item.ToTable("items", table => table.HasCheckConstraint("items_name_check", "length(btrim(name)) > 0"));
        item.HasKey(x => x.Id).HasName("items_pkey");
        item.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        item.Property(x => x.Name).HasColumnName("name").HasMaxLength(ItemEntity.MaxNameLength).IsRequired();
        item.Property(x => x.CreatedUtc).HasColumnName("created_utc");
    }
}
