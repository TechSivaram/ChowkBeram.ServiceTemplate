using Microsoft.EntityFrameworkCore;

namespace ServiceSeed.DL;

using ServiceSeed.BL;

public sealed class ServiceDbContext(DbContextOptions<ServiceDbContext> options) : DbContext(options), IItemStore
{
    private DbSet<Item> Items => Set<Item>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var item = modelBuilder.Entity<Item>().ToTable("items");
        item.HasKey(x => x.Id);
        item.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        item.Property(x => x.Name).HasColumnName("name").HasMaxLength(ItemService.MaxNameLength).IsRequired();
    }

    public async Task InsertAsync(Item item, CancellationToken cancellationToken)
    {
        Items.Add(item);
        await SaveChangesAsync(cancellationToken);
    }

    public Task<Item?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        Items.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task CheckSchemaAsync(CancellationToken cancellationToken) =>
        await Database.ExecuteSqlRawAsync("SELECT id, name FROM items LIMIT 0", cancellationToken);
}
