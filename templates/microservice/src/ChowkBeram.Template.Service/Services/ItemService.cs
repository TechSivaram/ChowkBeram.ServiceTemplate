using ChowkBeram.Common.Core.Primitives;
using ChowkBeram.Template.Persistence.Contexts;
using ChowkBeram.Template.Persistence.Entities;
using ChowkBeram.Template.Service.DTOs;
using ChowkBeram.Template.Service.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace ChowkBeram.Template.Service.Services;

internal sealed class ItemService(ServiceDbContext db) : IItemService
{
    internal static Result<ItemDto> Prepare(CreateItemDto request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var name = request.Name?.Trim();
        if (string.IsNullOrEmpty(name) || name.Length > ItemEntity.MaxNameLength || name.Contains('\0'))
            return Result.Failure<ItemDto>(new CommonError("item.name", "Provide a name of 1 to 120 characters."));

        return Result.Success(new ItemDto(Guid.NewGuid(), name, DateTimeOffset.UtcNow));
    }

    public async Task<Result<ItemDto>> CreateAsync(CreateItemDto request, CancellationToken cancellationToken)
    {
        var result = Prepare(request, cancellationToken);
        if (!result.IsSuccess)
            return result;

        var item = result.Value!;
        db.Items.Add(new ItemEntity { Id = item.Id, Name = item.Name, CreatedUtc = item.CreatedUtc });
        await db.SaveChangesAsync(cancellationToken);
        return result;
    }

    public Task<ItemDto?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        db.Items.AsNoTracking().Where(x => x.Id == id)
            .Select(x => new ItemDto(x.Id, x.Name, x.CreatedUtc))
            .SingleOrDefaultAsync(cancellationToken);
}
