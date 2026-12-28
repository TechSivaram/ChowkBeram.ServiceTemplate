using ChowkBeram.Common.Core.Primitives;
using ChowkBeram.Template.Service.DTOs;

namespace ChowkBeram.Template.Service.Interfaces;

public interface IItemService
{
    Task<Result<ItemDto>> CreateAsync(CreateItemDto request, CancellationToken cancellationToken);
    Task<ItemDto?> FindAsync(Guid id, CancellationToken cancellationToken);
}
