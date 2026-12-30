using BaoCaoDACS.Models;
using BaoCaoDACS.Reponsitory;
using BaoCaoDACS.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BaoCaoDACS.Tests.Unit;

public class ScheduleServiceTests : IDisposable
{
    private readonly AppDbContext db = new(new DbContextOptionsBuilder<AppDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    public void Dispose() => db.Dispose();

    private static DateTime VietnamDay(int offsetDays) =>
        DateTime.UtcNow.AddHours(7).Date.AddDays(offsetDays).AddHours(9);

    private Match AddMatch(string id, int offsetDays, int? status, params string[] players)
    {
        var match = new Match
        {
            MatchId = id,
            Date = VietnamDay(offsetDays),
            Vongdau = "Chung kết",
            LoaiHinhThiDau = new LoaiHinhThiDau { Name = "Đối Kháng", MonVo = "Võ cổ truyền" },
            SanDau = "A",
            Hangcan = "60kg",
            Trongtai = "Trọng tài A",
            trangthai = status
        };
        db.match.Add(match);

        for (var i = 0; i < players.Length; i++)
        {
            var participant = new Participant
            {
                ParticipantID = $"{id}-{players[i]}",
                FullName = players[i],
                UserId = players[i],
                Club = "CLB A"
            };
            db.socre.Add(new Socre
            {
                match = match,
                participant = participant,
                Diem = status == 1 ? 10 - i : null,
                Kq = status == 1 ? (byte)(i == 0 ? 1 : 0) : null
            });
            db.MatchParticipants.Add(new MatchParticipant
            {
                Match = match,
                Participant = participant,
                Slot = i == 0 ? MatchParticipantSlot.Blue : MatchParticipantSlot.Red
            });
        }

        return match;
    }

    private sealed class CountingPrediction : IMatchPredictionService
    {
        public int Calls { get; private set; }

        public Task<IReadOnlyDictionary<(string UserId, int TournamentId), TournamentRanking>> GetRankingsAsync(
            IEnumerable<(string? UserId, int? TournamentId)> keys)
            => Task.FromResult<IReadOnlyDictionary<(string, int), TournamentRanking>>(
                new Dictionary<(string, int), TournamentRanking>());

        public float PredictWinRate(MatchTrainingSample input)
        {
            Calls++;
            return 62f;
        }
    }

    [Fact]
    public async Task GetScheduleAsync_includes_finished_match_from_last_14_days()
    {
        AddMatch("recent-done", -5, 1, "An", "Binh");
        AddMatch("upcoming", 2, 0, "An", "Binh");
        await db.SaveChangesAsync();

        var service = new ScheduleService(db, new CountingPrediction());
        var schedule = await service.GetScheduleAsync();

        Assert.Equal(new[] { "recent-done", "upcoming" }, schedule.Matches.Select(m => m.MatchId));
    }

    [Fact]
    public async Task GetScheduleAsync_excludes_finished_match_older_than_14_days()
    {
        AddMatch("old-done", -20, 1, "An", "Binh");
        AddMatch("recent-done", -3, 1, "An", "Binh");
        AddMatch("upcoming", 1, 0, "An", "Binh");
        await db.SaveChangesAsync();

        var service = new ScheduleService(db, new CountingPrediction());
        var schedule = await service.GetScheduleAsync();

        Assert.DoesNotContain(schedule.Matches, m => m.MatchId == "old-done");
        Assert.Equal(new[] { "recent-done", "upcoming" }, schedule.Matches.Select(m => m.MatchId));
    }

    [Fact]
    public async Task GetScheduleAsync_hides_byes_but_keeps_open_and_solo_matches()
    {
        AddMatch("bye", 0, 1, "An").BracketId = Guid.NewGuid();
        AddMatch("solo-done", 1, 1, "Binh");
        AddMatch("final-waiting", 2, 0, "An").BracketId = Guid.NewGuid();
        await db.SaveChangesAsync();

        var schedule = await new ScheduleService(db, new CountingPrediction()).GetScheduleAsync();

        Assert.Equal(new[] { "solo-done", "final-waiting" }, schedule.Matches.Select(m => m.MatchId));
    }

    [Fact]
    public async Task GetScheduleAsync_skips_prediction_for_finished_matches()
    {
        AddMatch("recent-done", -2, 1, "An", "Binh");
        AddMatch("upcoming", 1, 0, "An", "Binh");
        await db.SaveChangesAsync();

        var predictor = new CountingPrediction();
        var service = new ScheduleService(db, predictor);
        var schedule = await service.GetScheduleAsync();

        Assert.False(schedule.WinRates.ContainsKey("recent-done"));
        Assert.Equal(62f, schedule.WinRates["upcoming"]);
        Assert.Equal(1, predictor.Calls);
    }
}
