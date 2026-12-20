using BaoCaoDACS.Reponsitory;
using Xunit;

namespace BaoCaoDACS.Tests.Unit;

public class RankingTests
{
    [Fact]
    public void Equal_ratings_give_even_odds() =>
        Assert.Equal(0.5f, EFRankingService.Expected(1000, 1000));

    [Fact]
    public void Expected_scores_favor_higher_rating_and_sum_to_one()
    {
        var higher = EFRankingService.Expected(1400, 1000);
        Assert.True(higher > 0.5f);
        Assert.Equal(1f, higher + EFRankingService.Expected(1000, 1400), 6);
    }

    [Theory]
    [InlineData(899, 0)]
    [InlineData(900, 1)]
    [InlineData(1099, 1)]
    [InlineData(1100, 2)]
    [InlineData(1299, 2)]
    [InlineData(1300, 3)]
    public void Tier_changes_at_threshold(float rating, int tier) =>
        Assert.Equal(tier, EFRankingService.CalcTier(rating));
}
