using BaoCaoDACS.Models;
using BaoCaoDACS.Reponsitory;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BaoCaoDACS.Tests.Unit;

public class EloUpdateTests
{
    private static Match Game(int index, byte? first, byte? second) => new()
    {
        MatchId = $"M{index}", TournamentID = 1, LoaiHinhThiDauId = 1, Hangcan = "60 kg",
        Date = CombatTestData.Start.AddHours(index), Vongdau = "Round", SanDau = "A", Trongtai = "Ref",
        Socre =
        {
            new Socre { ParticipantId = "P1", Kq = first },
            new Socre { ParticipantId = "P2", Kq = second }
        }
    };

    // Replay uses the same Elo calculation without the relational ExecuteUpdate claim.
    private static async Task<Dictionary<string, TournamentRanking>> Replay(params Match[] matches)
    {
        using var db = CombatTestData.Create(2);
        db.match.AddRange(matches);
        await db.SaveChangesAsync();
        await new EFRankingService(db).RebuildTournamentAsync(1);
        return await db.TournamentRankings.AsNoTracking().ToDictionaryAsync(r => r.UserId);
    }

    [Fact]
    public async Task Equal_ratings_transfer_twenty_points_to_winner()
    {
        var ratings = await Replay(Game(1, 0, 1));
        Assert.Equal(1020f, ratings["U2"].Rating);
        Assert.Equal(980f, ratings["U1"].Rating);
        Assert.Equal(1, ratings["U2"].Wins);
        Assert.Equal(1, ratings["U1"].Losses);
    }

    [Fact]
    public async Task Upset_transfers_more_points_than_favorite_win()
    {
        var upset = await Replay(Game(1, 1, 0), Game(2, 0, 1));
        var favorite = await Replay(Game(1, 1, 0), Game(2, 1, 0));

        Assert.True(upset["U2"].Rating - 980f > favorite["U1"].Rating - 1020f);
        Assert.Equal(2000f, upset.Values.Sum(r => r.Rating), 3);
        Assert.Equal(2000f, favorite.Values.Sum(r => r.Rating), 3);
    }

    [Fact]
    public async Task Rebuilding_after_a_correction_replaces_the_previous_result()
    {
        using var db = CombatTestData.Create(2);
        var game = Game(1, 1, 0);
        db.match.Add(game);
        await db.SaveChangesAsync();
        var service = new EFRankingService(db);
        await service.RebuildTournamentAsync(1);

        game.Socre.Single(s => s.ParticipantId == "P1").Kq = 0;
        game.Socre.Single(s => s.ParticipantId == "P2").Kq = 1;
        await db.SaveChangesAsync();
        await service.RebuildTournamentAsync(1);

        var ratings = await db.TournamentRankings.AsNoTracking().ToDictionaryAsync(r => r.UserId);
        Assert.Equal(980f, ratings["U1"].Rating);
        Assert.Equal(1020f, ratings["U2"].Rating);
        Assert.Equal(0, ratings["U1"].Wins);
        Assert.Equal(0, ratings["U2"].Losses);
        Assert.All(ratings.Values, r => Assert.Equal(1, r.MatchesPlayed));
    }

    [Fact]
    public async Task Bye_does_not_award_elo_or_a_ranked_win()
    {
        var bye = Game(1, 1, null);
        bye.Socre.Remove(bye.Socre.Single(s => s.ParticipantId == "P2"));
        var ratings = await Replay(bye, Game(2, 0, 1));

        Assert.Equal(980f, ratings["U1"].Rating);
        Assert.Equal(0, ratings["U1"].Wins);
        Assert.Equal(1, ratings["U1"].MatchesPlayed);
    }

    [Fact]
    public async Task Only_decided_matches_count_toward_records()
    {
        var ratings = await Replay(Game(1, 1, 0), Game(2, 1, null), Game(3, 1, 1), Game(4, 0, 1));
        Assert.Equal(2, ratings.Count);
        Assert.All(ratings.Values, r =>
        {
            Assert.Equal(2, r.MatchesPlayed);
            Assert.Equal(1, r.Wins);
            Assert.Equal(1, r.Losses);
        });
    }
}
