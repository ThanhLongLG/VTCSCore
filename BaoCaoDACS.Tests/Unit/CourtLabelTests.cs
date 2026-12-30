using BaoCaoDACS.Services;
using Xunit;

namespace BaoCaoDACS.Tests.Unit;

public class CourtLabelTests
{
    [Theory]
    [InlineData("A", "Sàn A")]
    [InlineData(" Sàn A ", "Sàn A")]
    [InlineData("sân 1", "sân 1")]
    [InlineData(null, "Sàn")]
    public void Format_adds_the_prefix_only_once(string? court, string expected) =>
        Assert.Equal(expected, CourtLabel.Format(court));
}
