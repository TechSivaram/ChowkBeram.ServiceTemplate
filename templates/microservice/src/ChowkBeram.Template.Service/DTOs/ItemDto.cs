namespace ChowkBeram.Template.Service.DTOs;

public sealed record ItemDto(Guid Id, string Name, DateTimeOffset CreatedUtc);
public sealed record CreateItemDto(string? Name);
