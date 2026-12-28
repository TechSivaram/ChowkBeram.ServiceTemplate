using ChowkBeram.Template.Service.Services;
using Xunit;

namespace ChowkBeram.Template.UnitTests;

public sealed class ItemServiceTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    [InlineData("bad\0name")]
    public void RejectsInvalidNames(string? value)
    {
        var result = ItemService.Prepare(new(value), default);
        Assert.False(result.IsSuccess);
        Assert.Equal("item.name", result.Error.Code);
    }

    [Fact]
    public void NormalizesBeforeCheckingLengthAndAssignsServerFields()
    {
        var max = new string('a', 120);
        Assert.False(ItemService.Prepare(new(max + "a"), default).IsSuccess);
        var result = ItemService.Prepare(new(" " + max + " "), default);
        Assert.True(result.IsSuccess);
        Assert.Equal(max, result.Value!.Name);
        Assert.NotEqual(Guid.Empty, result.Value.Id);
        Assert.Equal(TimeSpan.Zero, result.Value.CreatedUtc.Offset);
    }

    [Fact]
    public void CancellationPreventsCreation() =>
        Assert.ThrowsAny<OperationCanceledException>(() => ItemService.Prepare(new("item"), new(true)));
}
