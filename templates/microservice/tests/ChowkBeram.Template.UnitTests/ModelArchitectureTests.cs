using ChowkBeram.Template.Persistence.Contexts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using System.Reflection;
using Xunit;

namespace ChowkBeram.Template.UnitTests;

public sealed class ModelArchitectureTests
{
    private static readonly Assembly Storage = typeof(ServiceDbContext).Assembly;

    [Fact]
    public void ModelAndPersistenceAreInternal()
    {
        using var db = new ServiceDbContext(new DbContextOptionsBuilder<ServiceDbContext>().UseNpgsql().Options);
        CheckModel(db.Model);
        Assert.True(typeof(ServiceDbContext).IsNotPublic);
        foreach (var type in Storage.GetTypes())
        {
            if (type.GetInterfaces().Any(i => i.IsGenericType &&
                i.GetGenericTypeDefinition() == typeof(IEntityTypeConfiguration<>)))
                Assert.True(type.IsNotPublic, type.FullName);
            if (type.IsVisible)
            {
                Assert.Equal(typeof(Migration), type.BaseType);
                Assert.NotNull(type.GetCustomAttribute<MigrationAttribute>());
            }
        }
    }

    private static void CheckModel(IModel model)
    {
        foreach (var entity in model.GetEntityTypes())
            Assert.True(entity.ClrType.IsNotPublic, $"Public entity: {entity.ClrType.FullName}");
    }

    [Fact]
    public void ModelGuardRejectsPublicMappedType()
    {
        var builder = new ModelBuilder();
        builder.Entity<PublicProbe>().HasKey(x => x.Id);
        var model = builder.FinalizeModel();
        var failure = Assert.Throws<Xunit.Sdk.TrueException>(() => CheckModel(model));
        Assert.Contains(nameof(PublicProbe), failure.Message);
    }

    public sealed class PublicProbe
    {
        public int Id { get; set; }
    }
}
