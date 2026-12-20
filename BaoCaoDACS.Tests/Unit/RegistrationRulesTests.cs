using BaoCaoDACS.Services;
using Xunit;

namespace BaoCaoDACS.Tests.Unit;

public class RegistrationRulesTests
{
    private static readonly DateTime End = new(2026, 6, 1);

    [Fact]
    public void No_current_tournament_allows_registration() =>
        Assert.Null(RegistrationRules.CanRegister(false, null, null));

    [Fact]
    public void Missing_current_end_blocks_registration() =>
        Assert.Equal("Bạn đang tham gia một giải đang diễn ra. Vui lòng đợi giải đó kết thúc trước khi đăng ký giải khác.",
            RegistrationRules.CanRegister(true, null, End));

    [Fact]
    public void Missing_target_start_blocks_registration() =>
        Assert.Equal("Giải đăng ký chưa có ngày bắt đầu. Không thể đăng ký tại thời điểm này.",
            RegistrationRules.CanRegister(true, End, null));

    [Fact]
    public void Next_day_allows_registration() =>
        Assert.Null(RegistrationRules.CanRegister(true, End, End.AddDays(1)));

    [Fact]
    public void Same_day_blocks_registration() =>
        Assert.Equal("Bạn đang tham gia một giải đấu khác và chưa kết thúc. Chỉ có thể đăng ký giải có thời gian bắt đầu sau khi giải hiện tại kết thúc.",
            RegistrationRules.CanRegister(true, End, End));
}
