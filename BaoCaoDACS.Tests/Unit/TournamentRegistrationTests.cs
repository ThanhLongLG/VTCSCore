using BAO_CAO.Models;
using BaoCaoDACS.Models;
using BaoCaoDACS.Reponsitory;
using BaoCaoDACS.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BaoCaoDACS.Tests.Unit;

public class TournamentRegistrationTests : IDisposable
{
    private readonly AppDbContext db = new(new DbContextOptionsBuilder<AppDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    private readonly ApplicationUser user = new() { Id = "user", Email = "account@example.com" };
    private readonly FakeRankingService ranking = new();
    private static readonly DateTime Today = new(2026, 6, 1);

    public void Dispose() => db.Dispose();

    private Task<RegistrationResult> RegisterAsync() =>
        new TournamentRegistrationService(db, ranking).RegisterAsync(user,
            new Participant { TournamentID = 1, email = "input@example.com" }, Today);

    private static Tournament TournamentFor(int id) => new()
    {
        TournamentID = id, Name = $"Tournament {id}", StartDate = Today, EndDate = Today.AddDays(2),
        Location = "HCMC", HinhThucThiDau = "Open", DoiTuongThamGia = "Adults",
        QuyMoiaiDa = "32", BanToChuc = "Club"
    };

    [Fact]
    public async Task Missing_tournament_is_rejected()
    {
        var result = await RegisterAsync();
        Assert.False(result.Success);
        Assert.Equal("Giải đấu không tồn tại.", result.ErrorMessage);
        Assert.Empty(ranking.Calls);
    }

    [Theory]
    [InlineData(1, "Bạn đã đăng ký tham gia giải này.")]
    [InlineData(2, "Bạn đang tham gia một giải đấu khác và chưa kết thúc. Chỉ có thể đăng ký giải có thời gian bắt đầu sau khi giải hiện tại kết thúc.")]
    public async Task Duplicate_or_overlapping_registration_is_rejected(int existingId, string error)
    {
        db.Tournaments.Add(TournamentFor(1));
        if (existingId != 1)
            db.Tournaments.Add(TournamentFor(existingId));
        db.Participants.Add(new Participant
        {
            ParticipantID = "existing", UserId = user.Id, TournamentID = existingId,
            FullName = "Test", Club = "Club"
        });
        await db.SaveChangesAsync();

        var result = await RegisterAsync();

        Assert.False(result.Success);
        Assert.Equal(error, result.ErrorMessage);
        Assert.Single(db.Participants);
        Assert.Empty(ranking.Calls);
    }

    [Fact]
    public async Task Registration_saves_account_email_and_initializes_ranking()
    {
        db.Tournaments.Add(TournamentFor(1));
        await db.SaveChangesAsync();

        var result = await RegisterAsync();

        Assert.True(result.Success);
        var saved = Assert.Single(db.Participants.AsNoTracking());
        Assert.Equal(result.Participant!.ParticipantID, saved.ParticipantID);
        Assert.Equal(user.Email, saved.email);
        Assert.Equal(user.Id, saved.UserId);
        Assert.Equal(1, saved.TournamentID);
        Assert.Equal((user.Id, 1), Assert.Single(ranking.Calls));
    }

    private sealed class FakeRankingService : IRankingService
    {
        public List<(string, int)> Calls { get; } = new();

        public Task<TournamentRanking> GetOrCreateAsync(string userId, int tournamentId)
        {
            Calls.Add((userId, tournamentId));
            return Task.FromResult(new TournamentRanking());
        }

        public Task UpdateAfterMatchAsync(string matchId) => throw new NotSupportedException();
        public Task<TournamentRanking> CreateAsync(string userId, int tournamentId, float rating) => throw new NotSupportedException();
        public Task<bool> DeleteAsync(string userId, int tournamentId) => throw new NotSupportedException();
        public Task RebuildTournamentAsync(int tournamentId) => throw new NotSupportedException();
        public Task<List<LeaderboardRowDto>> GetLeaderboardAsync(int tournamentId, int take) => throw new NotSupportedException();
        public Task<List<OpponentSuggestionDto>> SuggestOpponentsAsync(string userId, int tournamentId, string matchId, int take) => throw new NotSupportedException();
    }
}
