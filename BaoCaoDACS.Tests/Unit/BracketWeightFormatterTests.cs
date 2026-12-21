using BaoCaoDACS.Models;
using BaoCaoDACS.Services;
using Xunit;

namespace BaoCaoDACS.Tests.Unit;

public class BracketWeightFormatterTests
{
    private static BracketWeightResult Format(params float?[] weights) =>
        BracketWeightFormatter.FromParticipants(weights.Select(w => new Participant { CanNang = w }));

    [Theory]
    [InlineData(null)]
    [InlineData(0f)]
    [InlineData(-1f)]
    public void Any_invalid_weight_rejects_the_group(float? weight)
    {
        var result = Format(60, weight);
        Assert.False(result.Succeeded);
        Assert.Null(result.Value);
        Assert.False(string.IsNullOrWhiteSpace(result.Error));
    }

    [Fact]
    public void Empty_group_returns_failure()
    {
        var result = Format();
        Assert.False(result.Succeeded);
        Assert.Null(result.Value);
        Assert.False(string.IsNullOrWhiteSpace(result.Error));
        Assert.Equal("Chưa có vận động viên nào được chọn để lập sơ đồ.", result.Error);
    }

    [Theory]
    [InlineData(60f, 60f, "60 kg")]
    [InlineData(60.5f, 60.505f, "60.5 kg")]
    [InlineData(72.36f, 60f, "60–72.4 kg")]
    public void Formats_equal_or_unsorted_weights(float first, float second, string expected)
    {
        var result = Format(first, second);
        Assert.True(result.Succeeded, result.Error);
        Assert.Equal(expected, result.Value);
    }
}
