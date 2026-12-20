using BaoCaoDACS.Models;
using Xunit;

namespace BaoCaoDACS.Tests.Unit;

public class PagingTests
{
    [Fact]
    public void PageQuery_clamps_bounds_and_returns_remaining_items()
    {
        var numbers = Enumerable.Range(1, 23).AsQueryable();
        var count = numbers.Count();
        Assert.Equal(new[] { 21, 22, 23 }, numbers.PageQuery(3, 10, count).Query);
        Assert.Equal(1, Assert.Single(numbers.PageQuery(0, 0, count).Query));
        Assert.Equal(100, numbers.PageQuery(int.MaxValue, 101, count).PageSize);
        Assert.Equal(3, numbers.PageQuery(int.MaxValue, 10, count).Page);
        Assert.Empty(numbers.Take(0).PageQuery(1, 10, 0).Query);
    }
}
