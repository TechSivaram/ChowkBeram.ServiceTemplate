using Xunit;

namespace ServiceSeed.Tests;

using ServiceSeed.BL;

public sealed class ItemServiceTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    [InlineData("bad\0name")]
    public async Task RejectsInvalidNamesWithoutWriting(string? value)
    {
        var store = new MemoryStore();
        var result = await new ItemService(store).CreateAsync(value, default);
        Assert.False(result.IsSuccess);
        Assert.Equal("item.name", result.Error.Code);
        Assert.Null(store.Saved);
    }

    [Fact]
    public async Task EnforcesTrimmedLengthAndPersistsNormalizedName()
    {
        var store = new MemoryStore();
        var service = new ItemService(store);
        var max = new string('a', ItemService.MaxNameLength);
        Assert.False((await service.CreateAsync(max + "a", default)).IsSuccess);
        var created = await service.CreateAsync(" " + max + " ", default);
        Assert.True(created.IsSuccess);
        Assert.Equal(max, created.Value!.Name);
        Assert.NotEqual(Guid.Empty, created.Value.Id);
        Assert.Equal(created.Value, await service.FindAsync(created.Value.Id, default));
    }

    private sealed class MemoryStore : IItemStore
    {
        public Item? Saved { get; private set; }

        public Task InsertAsync(Item item, CancellationToken cancellationToken)
        {
            Saved = item;
            return Task.CompletedTask;
        }

        public Task<Item?> FindAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult(Saved?.Id == id ? Saved : null);
    }
}
