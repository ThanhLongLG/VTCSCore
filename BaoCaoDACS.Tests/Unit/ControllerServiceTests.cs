using BAO_CAO.Areas.Admin.Controllers;
using BaoCaoDACS.Controllers;
using BaoCaoDACS.Models;
using BaoCaoDACS.Reponsitory;
using BaoCaoDACS.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace BaoCaoDACS.Tests.Unit;

public class ControllerServiceTests : IDisposable
{
    private readonly AppDbContext db = new(new DbContextOptionsBuilder<AppDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    public void Dispose() => db.Dispose();

    private ScoringService Scoring => new(db, new EFRankingService(db),
        new BracketProgressionService(db), NullLogger<HomeController>.Instance);

    private static Match MatchFor(string id, int days) => new()
    {
        MatchId = id, Date = DateTime.UtcNow.AddDays(days), Vongdau = "Final",
        LoaiHinhThiDau = new LoaiHinhThiDau { Name = "Open", MonVo = "Test" },
        SanDau = "A", Hangcan = "60", Trongtai = "Ref", trangthai = 0
    };

    [Fact]
    public async Task Profile_prefers_active_registration_over_upcoming()
    {
        var service = new ParticipantProfileService(db,
            new TournamentRegistrationService(db, new EFRankingService(db)), NullLogger<HomeController>.Instance);
        foreach (var days in new[] { 5, -2 })
        {
            db.Participants.Add(new Participant
            {
                ParticipantID = days.ToString(), UserId = "user", FullName = "A", Club = "Club",
                Tournament = new Tournament
                {
                    Name = "Cup", Location = "HCMC", HinhThucThiDau = "Open", DoiTuongThamGia = "Adults",
                    QuyMoiaiDa = "32", BanToChuc = "Club", StartDate = DateTime.UtcNow.AddDays(days),
                    EndDate = DateTime.UtcNow.AddDays(days + 4)
                }
            });
        }
        await db.SaveChangesAsync();

        Assert.Equal("-2", (await service.GetProfileAsync("user"))?.ParticipantID);
    }

    [Fact]
    public async Task Schedule_excludes_old_completed_matches_and_skips_prediction_for_empty_matches()
    {
        var completed = MatchFor("closed", -20);
        completed.trangthai = 1;
        db.match.AddRange(completed, MatchFor("later", 2), MatchFor("first", -1));
        await db.SaveChangesAsync();

        var service = new ScheduleService(db, new PredictionStub());
        var schedule = await service.GetScheduleAsync();

        Assert.Equal(new[] { "first", "later" }, schedule.Matches.Select(m => m.MatchId));
        Assert.Empty(schedule.WinRates);
        Assert.Single(await service.GetMatchesAsync());
    }

    [Fact]
    public async Task Duplicate_result_is_rejected_before_saving()
    {
        db.socre.Add(new Socre { MatchId = "m", ParticipantId = "p" });
        await db.SaveChangesAsync();
        var service = new ResultManagementService(db, new EFKetquareponsitory(db),
            new EFRankingService(db), new BracketProgressionService(db), NullLogger<KetQuaController>.Instance);

        var result = await service.AddAsync(new Socre { MatchId = "m", ParticipantId = "p" }, true);

        Assert.Equal(("", "Vận động viên này đã có điểm số trong trận đấu này."), Assert.Single(result.Errors));
        Assert.Single(db.socre);
    }

    [Fact]
    public async Task Future_match_rejects_scoring()
    {
        db.match.Add(MatchFor("later", 2));
        await db.SaveChangesAsync();

        var result = await Scoring.SubmitMatchAsync(new Scoreupdate { MatchId = "later" });

        Assert.True(result.IsFuture);
        Assert.NotNull(result.Error);
        Assert.Equal(0, (await db.match.AsNoTracking().SingleAsync()).trangthai);
    }

    [Theory]
    [InlineData(null, 9)]
    [InlineData("DQ", 0)]
    public async Task Performance_score_finishes_match_and_clears_win_flag(string? elimination, int expected)
    {
        db.match.Add(MatchFor("m", -2));
        db.socre.Add(new Socre { MatchId = "m", ParticipantId = "p", Kq = 1 });
        await db.SaveChangesAsync();

        var result = await Scoring.SubmitPerformanceAsync(new PerformanceScoreDto
        {
            MatchId = "m", ParticipantId = "p", FinalScore = 9, loaitructiep = elimination, Danhgia = "OK"
        });

        var saved = await db.socre.AsNoTracking().SingleAsync();
        Assert.Equal(saved.ScoreId, result.ScoreId);
        Assert.Equal((float)expected, saved.Diem);
        Assert.Null(saved.Kq);
        Assert.Equal(1, (await db.match.AsNoTracking().SingleAsync()).trangthai);
    }

    private sealed class PredictionStub : IMatchPredictionService
    {
        public float PredictWinRate(MatchTrainingSample input) => throw new NotSupportedException();
        public Task<IReadOnlyDictionary<(string UserId, int TournamentId), TournamentRanking>> GetRankingsAsync(
            IEnumerable<(string? UserId, int? TournamentId)> keys)
            => Task.FromResult<IReadOnlyDictionary<(string, int), TournamentRanking>>(
                new Dictionary<(string, int), TournamentRanking>());
    }
}
