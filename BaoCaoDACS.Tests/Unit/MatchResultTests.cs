using BaoCaoDACS.Controllers;
using BaoCaoDACS.Models;
using BaoCaoDACS.Reponsitory;
using BaoCaoDACS.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace BaoCaoDACS.Tests.Unit;

public class MatchResultTests : IDisposable
{
    private readonly AppDbContext db = CombatTestData.Create(2);

    public void Dispose() => db.Dispose();

    // Elo uses ExecuteUpdate, which the in-memory provider does not support.
    private sealed class NoRanking : IRankingService
    {
        public Task<TournamentRanking> GetOrCreateAsync(string userId, int tournamentId) => throw new NotSupportedException();
        public Task<TournamentRanking> CreateAsync(string userId, int tournamentId, float rating) => throw new NotSupportedException();
        public Task<bool> DeleteAsync(string userId, int tournamentId) => throw new NotSupportedException();
        public Task UpdateAfterMatchAsync(string matchId) => Task.CompletedTask;
        public Task RebuildTournamentAsync(int tournamentId) => Task.CompletedTask;
        public Task<List<LeaderboardRowDto>> GetLeaderboardAsync(int tournamentId, int take) => throw new NotSupportedException();
        public Task<List<OpponentSuggestionDto>> SuggestOpponentsAsync(string userId, int tournamentId, string matchId, int take)
            => throw new NotSupportedException();
    }

    private ScoringService Service => new(db, new NoRanking(), new BracketProgressionService(db),
        NullLogger<HomeController>.Instance);

    private async Task SeedAsync()
    {
        db.match.Add(new Match
        {
            MatchId = "m", TournamentID = 1, LoaiHinhThiDauId = 1, Date = DateTime.UtcNow.AddDays(-2),
            Vongdau = "Final", SanDau = "A", Hangcan = "60", Trongtai = "Ref", trangthai = 0,
            // Red is stored first to prove that corners come from the slot, not from insertion order.
            Socre = { new Socre { ParticipantId = "P2" }, new Socre { ParticipantId = "P1" } },
            Participants =
            {
                new MatchParticipant { ParticipantId = "P2", Slot = MatchParticipantSlot.Red },
                new MatchParticipant { ParticipantId = "P1", Slot = MatchParticipantSlot.Blue }
            }
        });
        await db.SaveChangesAsync();
    }

    private static Scoreupdate Submission(string blue, string red, string method = "SCORING", string? winner = null) => new()
    {
        MatchId = "m", BlueParticipantId = "P1", RedParticipantId = "P2", BlueScore = blue, RedScore = red,
        BlueCautions = 2, RedCautions = 1, Result = method, Winner = winner
    };

    [Theory]
    [InlineData(5, 3, "SCORING", null, true)]
    [InlineData(3, 5, null, null, false)]
    [InlineData(5, 5, "SCORING", "red", false)]
    [InlineData(1, 9, "KO", "blue", true)]
    public void Winner_is_resolved(float blue, float red, string? method, string? winner, bool blueWins)
        => Assert.Equal((blueWins, null), ScoringService.ResolveWinner(blue, red, method, winner));

    [Theory]
    [InlineData(5, 5, "SCORING", null)]
    [InlineData(5, 3, "WO", "")]
    [InlineData(5, 3, "SCORING", "red")]
    public void Undecided_or_contradictory_winner_is_rejected(float blue, float red, string method, string? winner)
        => Assert.NotNull(ScoringService.ResolveWinner(blue, red, method, winner).Error);

    [Fact]
    public async Task Draw_without_a_chosen_winner_leaves_the_match_open()
    {
        await SeedAsync();

        var result = await Service.SubmitMatchAsync(Submission("5", "5"));

        Assert.True(result.IsInvalid);
        Assert.Equal(0, (await db.match.AsNoTracking().SingleAsync()).trangthai);
        Assert.All(await db.socre.AsNoTracking().ToListAsync(), s => Assert.Null(s.Kq));
    }

    [Fact]
    public async Task Knockout_winner_may_have_fewer_points_and_cautions_stay_with_their_corner()
    {
        await SeedAsync();

        Assert.Null((await Service.SubmitMatchAsync(Submission("1", "9", "KO", "blue"))).Error);

        var blue = await db.socre.AsNoTracking().SingleAsync(s => s.ParticipantId == "P1");
        var red = await db.socre.AsNoTracking().SingleAsync(s => s.ParticipantId == "P2");
        Assert.Equal(((byte?)1, "Thắng (KO)", "2"), (blue.Kq, blue.KietQua, blue.Danhgia));
        Assert.Equal(((byte?)0, "Thua (KO)", "1"), (red.Kq, red.KietQua, red.Danhgia));
    }

    [Fact]
    public async Task Decided_match_cannot_be_scored_again()
    {
        await SeedAsync();
        await Service.SubmitMatchAsync(Submission("5", "3"));

        var again = await Service.SubmitMatchAsync(Submission("3", "5"));

        Assert.True(again.IsInvalid);
        Assert.Equal((byte?)1, (await db.socre.AsNoTracking().SingleAsync(s => s.ParticipantId == "P1")).Kq);
    }

    [Fact]
    public async Task Participants_are_listed_blue_then_red()
    {
        await SeedAsync();

        var players = await Service.GetParticipantsAsync("m");

        Assert.Equal(new[] { "P1", "P2" },
            players.Select(p => p.GetType().GetProperty("ParticipantId")!.GetValue(p)));
    }
}
