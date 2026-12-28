namespace ChowkBeram.Template.Persistence.Entities;

internal sealed class ItemEntity
{
    internal const int MaxNameLength = 120;
    public Guid Id { get; init; }
    public required string Name { get; init; }
    public DateTimeOffset CreatedUtc { get; init; }
}
