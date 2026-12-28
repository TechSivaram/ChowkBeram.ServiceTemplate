using ChowkBeram.Template.Persistence.Configurations;
using ChowkBeram.Template.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace ChowkBeram.Template.Persistence.Contexts;

internal sealed class ServiceDbContext(DbContextOptions<ServiceDbContext> options) : DbContext(options)
{
    internal DbSet<ItemEntity> Items => Set<ItemEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfiguration(new ItemConfiguration());
}
