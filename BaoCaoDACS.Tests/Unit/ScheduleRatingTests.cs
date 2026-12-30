using BaoCaoDACS.Models;
using BaoCaoDACS.Reponsitory;
using BaoCaoDACS.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BaoCaoDACS.Tests.Unit;

public class ScheduleRatingTests : IDisposable
{
    private readonly AppDbContext db = new(new DbContextOptionsBuilder<AppDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    public void Dispose() => db.Dispose();

    private sealed class Predictions(DateTime updatedAt) : IMatchPredictionService
    {
        public int Calls { get; private set; }
        public List<(float A, float B)> Ratings { get; } = new();

        public Task<IReadOnlyDictionary<(string UserId, int TournamentId), TournamentRanking>> GetRankingsAsync(
            IEnumerable<(string? UserId, int? TournamentId)> keys)
        {
            Calls++;
            var requested = keys.ToHashSet();
            Assert.Contains(("An", 1), requested);
            Assert.Contains(("Binh", 1), requested);
            return Task.FromResult<IReadOnlyDictionary<(string, int), TournamentRanking>>(
                new Dictionary<(string, int), TournamentRanking>
                {
                    [("An", 1)] = new() { UpdatedAt = updatedAt, Rating = 1500 },
                    [("Binh", 1)] = new() { UpdatedAt = updatedAt.AddDays(-1), Rating = 1400 }
                });
        }

        public float PredictWinRate(MatchTrainingSample input)
        {
            Ratings.Add((input.FighterA_Rating, input.FighterB_Rating));
            return 50;
        }
    }

    private void AddMatch(string id, DateTime date, int? tournament, string? a, string? b)
    {
        var match = new Match
        {
            MatchId = id, Date = date, TournamentID = tournament, trangthai = 0,
            Vongdau = "Final", SanDau = "A", Hangcan = "60", Trongtai = "Ref",
            LoaiHinhThiDau = new LoaiHinhThiDau { Name = "Open", MonVo = "Test" }
        };
        foreach (var (side, user) in new[] { ("B", b), ("A", a) })
            db.socre.Add(new Socre
            {
                match = match,
                participant = new Participant
                {
                    ParticipantID = id + side, FullName = side, UserId = user, Club = "Club"
                }
            });
    }

    [Fact]
    public async Task Schedule_loads_once_and_applies_cutoff_and_defaults_per_match()
    {
        var cutoff = new DateTime(2026, 1, 2);
        AddMatch("equal", cutoff, 1, "An", "Binh");
        AddMatch("before", cutoff.AddMinutes(-1), 1, "An", "Binh");
        AddMatch("missing", cutoff.AddMinutes(1), 1, null, "Unknown");
        AddMatch("unassigned", cutoff.AddMinutes(2), null, "An", "Binh");
        await db.SaveChangesAsync();
        var predictions = new Predictions(cutoff);

        await new ScheduleService(db, predictions).GetScheduleAsync();

        Assert.Equal(1, predictions.Calls);
        Assert.Equal(new[] { (1000f, 1400f), (1500f, 1400f), (1000f, 1000f), (1000f, 1000f) },
            predictions.Ratings);
    }

    [Fact]
    public async Task Rankings_skip_database_access_when_all_keys_are_invalid()
    {
        var service = new EFMatchPredictionService(db, null!);
        db.Dispose(); // Any attempt to query the context will throw.

        var rows = await service.GetRankingsAsync([(null, 1), ("  ", 2), ("An", null)]);

        Assert.Empty(rows);
    }

    [Fact]
    public async Task Rankings_return_one_untracked_row_per_distinct_tournament_for_repeated_keys()
    {
        db.TournamentRankings.AddRange(
            new TournamentRanking { UserId = "An", TournamentId = 1, Rating = 1500 },
            new TournamentRanking { UserId = "An", TournamentId = 2, Rating = 1350 });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var service = new EFMatchPredictionService(db, null!);

        var rows = await service.GetRankingsAsync([("An", 1), ("An", 2), ("An", 1)]);

        Assert.Equal(2, rows.Count);
        Assert.Equal(1500f, rows[("An", 1)].Rating);
        Assert.Equal(1350f, rows[("An", 2)].Rating);
        Assert.Empty(db.ChangeTracker.Entries<TournamentRanking>());
    }

    [Fact]
    public async Task Rankings_exclude_unrequested_pairs_even_when_both_ids_are_requested()
    {
        db.TournamentRankings.AddRange(
            new TournamentRanking { UserId = "An", TournamentId = 1 },
            new TournamentRanking { UserId = "Binh", TournamentId = 2 },
            new TournamentRanking { UserId = "An", TournamentId = 2 });
        await db.SaveChangesAsync();
        var service = new EFMatchPredictionService(db, null!);

        var rows = await service.GetRankingsAsync([("An", 1), ("Binh", 2)]);

        Assert.Contains(("An", 1), rows.Keys);
        Assert.Contains(("Binh", 2), rows.Keys);
        Assert.DoesNotContain(("An", 2), rows.Keys);
    }
}
