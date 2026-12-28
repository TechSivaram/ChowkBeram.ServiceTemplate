using ChowkBeram.Template.Service.DTOs;

namespace ChowkBeram.Template.API.Contracts;

public sealed record CreateItem(string? Name);

public sealed record ItemResponse(Guid Id, string Name, DateTimeOffset CreatedUtc)
{
    public static ItemResponse From(ItemDto item) => new(item.Id, item.Name, item.CreatedUtc);
}
