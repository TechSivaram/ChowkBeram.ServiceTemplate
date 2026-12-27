using ChowkBeram.Common.Core.Primitives;

namespace ServiceSeed.BL;

public sealed record Item(Guid Id, string Name);

public interface IItemStore
{
    Task InsertAsync(Item item, CancellationToken cancellationToken);
    Task<Item?> FindAsync(Guid id, CancellationToken cancellationToken);
}

public sealed class ItemService(IItemStore store)
{
    public const int MaxNameLength = 120;

    public async Task<Result<Item>> CreateAsync(string? name, CancellationToken cancellationToken)
    {
        var value = name?.Trim();
        if (string.IsNullOrEmpty(value) || value.Length > MaxNameLength || value.Contains('\0'))
            return Result.Failure<Item>(new CommonError("item.name", "Provide a name of 1 to 120 characters."));

        var item = new Item(Guid.NewGuid(), value);
        await store.InsertAsync(item, cancellationToken);
        return Result.Success(item);
    }

    public Task<Item?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        store.FindAsync(id, cancellationToken);
}
