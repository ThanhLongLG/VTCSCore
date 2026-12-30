using System.Reflection;
using System.Text.Json;
using BAO_CAO.Areas.Admin.Controllers;
using BaoCaoDACS.Areas.Admin.Controllers;
using BaoCaoDACS.Controllers;
using BaoCaoDACS.Models;
using BaoCaoDACS.Reponsitory;
using BaoCaoDACS.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace BaoCaoDACS.Tests.Unit;

public class ControllerContracts : IDisposable
{
    private readonly AppDbContext db = new(new DbContextOptionsBuilder<AppDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    public void Dispose() => db.Dispose();

    private ChamDiemController Scoring => new(NullLogger<HomeController>.Instance,
        new ScoringService(db, new EFRankingService(db), new BracketProgressionService(db),
            NullLogger<HomeController>.Instance), null!, null!);

    private Match AddMatch(string id, params string[] players)
    {
        var match = new Match
        {
            MatchId = id, Date = DateTime.UtcNow.AddDays(-2), Vongdau = "Final",
            LoaiHinhThiDau = new LoaiHinhThiDau { Name = "Open", MonVo = "Test" },
            SanDau = "A", Hangcan = "60", Trongtai = "Ref", trangthai = 0
        };
        db.match.Add(match);
        foreach (var player in players)
            db.socre.Add(new Socre
            {
                match = match,
                participant = new Participant
                {
                    ParticipantID = player, FullName = player, UserId = player, Club = "Club"
                }
            });
        return match;
    }

    private sealed class Ratings : IMatchPredictionService
    {
        public Task<IReadOnlyDictionary<(string UserId, int TournamentId), TournamentRanking>> GetRankingsAsync(
            IEnumerable<(string? UserId, int? TournamentId)> keys)
            => Task.FromResult<IReadOnlyDictionary<(string, int), TournamentRanking>>(
                new Dictionary<(string, int), TournamentRanking>
                {
                    [("An", 1)] = new() { Rating = 1500, UpdatedAt = DateTime.MinValue },
                    [("Binh", 1)] = new() { Rating = 1400, UpdatedAt = DateTime.MinValue }
                });

        public float PredictWinRate(MatchTrainingSample input) => input.RatingDiff > 0 ? 75f : 25f;
    }

    [Fact]
    public async Task Schedule_maps_prediction_for_first_player_by_id_even_when_inserted_last()
    {
        AddMatch("final", "Binh", "An").TournamentID = 1;
        await db.SaveChangesAsync();
        var home = new HomeController(NullLogger<HomeController>.Instance, null!, null!,
            new ScheduleService(db, new Ratings()), null!, null!);

        var view = Assert.IsType<ViewResult>(await home.LichThiDau());

        Assert.Equal("final", Assert.Single(Assert.IsType<List<Match>>(view.Model)).MatchId);
        Assert.IsType<DateTime>(view.ViewData["VietnamToday"]);
        Assert.Equal(75f, Assert.IsType<Dictionary<string, float>>(view.ViewData["WinRateMap"])["final"]);
    }

    [Fact]
    public async Task Tournament_partial_filters_unassigned_matches_by_trimmed_player_name()
    {
        AddMatch("solo", "An", "Binh");
        AddMatch("cup", "Anh").TournamentID = 7;
        await db.SaveChangesAsync();
        var repository = new EFKetquareponsitory(db);
        var logger = NullLogger<KetQuaController>.Instance;
        var controller = new KetQuaController(null!, repository, logger,
            new ResultManagementService(db, repository, new EFRankingService(db), new BracketProgressionService(db), logger));

        var view = Assert.IsType<PartialViewResult>(await controller.TournamentResults(null, " An "));

        Assert.Equal("_TournamentResults", view.ViewName);
        var score = Assert.Single(Assert.IsType<List<Socre>>(view.Model));
        Assert.Equal("An", score.participant.FullName);
        Assert.Equal("solo", score.match.MatchId);
    }

    [Fact]
    public async Task Solo_match_returns_only_one_player_with_history_across_matches()
    {
        AddMatch("solo", "An");
        db.socre.Add(new Socre { match = AddMatch("win"), ParticipantId = "An", Kq = 1 });
        db.socre.Add(new Socre { match = AddMatch("loss"), ParticipantId = "An", Kq = 0 });
        await db.SaveChangesAsync();

        var response = Assert.IsType<OkObjectResult>(await Scoring.GetMatchParticipants("solo"));
        var body = JsonSerializer.SerializeToElement(response.Value);
        var player = body.GetProperty("VanDongVien1");
        Assert.False(body.TryGetProperty("VanDongVien2", out _));
        Assert.Equal("solo", player.GetProperty("Matchid").GetString());
        Assert.Equal("An", player.GetProperty("HoTen").GetString());
        Assert.Equal(1, player.GetProperty("SoTranThang").GetInt32());
        Assert.Equal(1, player.GetProperty("SoTranThua").GetInt32());
    }

    [Fact]
    public async Task Future_submission_returns_conflict_with_scoring_date()
    {
        var match = AddMatch("later");
        match.Date = DateTime.UtcNow.AddDays(3);
        await db.SaveChangesAsync();

        var response = Assert.IsType<ConflictObjectResult>(await Scoring.SubmitMatchResult(
            new Scoreupdate { MatchId = "later", BlueParticipantId = "An", RedParticipantId = "Binh" }));

        Assert.Equal($"Trận đấu chỉ được chấm điểm từ ngày {match.Date:dd/MM/yyyy}.",
            JsonSerializer.SerializeToElement(response.Value).GetProperty("message").GetString());
    }

    [Fact]
    public void DeleteConfirmed_still_handles_post_to_Delete()
    {
        var method = typeof(GiaiDauController).GetMethod(nameof(GiaiDauController.DeleteConfirmed))!;
        Assert.NotNull(method.GetCustomAttribute<HttpPostAttribute>());
        Assert.Equal("Delete", method.GetCustomAttribute<ActionNameAttribute>()?.Name);
    }

    [Fact]
    public void Both_payment_actions_keep_antiforgery_exemptions()
    {
        foreach (var action in new[] { nameof(HomeController.ThanhToan), nameof(HomeController.ThanhToansucces) })
            Assert.NotNull(typeof(HomeController).GetMethod(action)!.GetCustomAttribute<IgnoreAntiforgeryTokenAttribute>());
    }
}
