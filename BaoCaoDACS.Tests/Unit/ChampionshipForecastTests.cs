using BaoCaoDACS.Areas.Admin.Models;
using BaoCaoDACS.Models;
using BaoCaoDACS.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BaoCaoDACS.Tests.Unit;

public class ChampionshipForecastTests
{
    private static async Task<List<Match>> GenerateBracketAsync(
        AppDbContext db, int count, BracketFormat format = BracketFormat.SingleElimination)
    {
        var request = new BracketPreviewRequest
        {
            TournamentId = 1,
            StartAt = CombatTestData.Start,
            Format = format,
            SanDau = "A",
            Trongtai = "Ref",
            ParticipantIds = Enumerable.Range(1, count).Select(i => $"P{i}").ToList()
        };
        var result = await new BracketGenerationService(db, new BracketProgressionService(db)).GenerateAsync(request);
        Assert.True(result.Succeeded, result.Error);
        db.ChangeTracker.Clear();
        return await db.match
            .Include(m => m.Participants).ThenInclude(p => p.Participant)
            .Include(m => m.Socre)
            .ToListAsync();
    }

    private static double EloWinProb(double ratingA, double ratingB) =>
        1.0 / (1.0 + Math.Pow(10.0, (ratingB - ratingA) / 400.0));

    [Fact]
    public async Task Four_equal_athletes_give_25_percent_each()
    {
        using var db = CombatTestData.Create(4);
        var matches = await GenerateBracketAsync(db, 4);

        var forecast = ChampionshipForecast.Solve(matches, new Dictionary<string, float>());

        Assert.Equal(4, forecast.Count);
        for (var i = 1; i <= 4; i++)
            Assert.Equal(0.25, forecast[$"P{i}"], 9);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(5)]
    [InlineData(8)]
    [InlineData(16)]
    public async Task Probabilities_sum_to_one_for_elimination_sizes(int count)
    {
        using var db = CombatTestData.Create(count);
        var matches = await GenerateBracketAsync(db, count);
        var strengths = Enumerable.Range(1, count)
            .ToDictionary(i => $"P{i}", i => 900f + i * 35f, StringComparer.Ordinal);

        var forecast = ChampionshipForecast.Solve(matches, strengths);

        Assert.Equal(count, forecast.Count);
        Assert.All(forecast.Values, prob => Assert.True(prob > 0));
        Assert.Equal(1.0, forecast.Values.Sum(), 9);
    }

    [Fact]
    public async Task Eight_athletes_with_different_ratings_match_brute_force()
    {
        using var db = CombatTestData.Create(8);
        var matches = await GenerateBracketAsync(db, 8);
        var ratings = new float[] { 920f, 1000f, 1075f, 1140f, 1210f, 1280f, 1345f, 1420f };
        var strengths = Enumerable.Range(1, 8)
            .ToDictionary(i => $"P{i}", i => ratings[i - 1], StringComparer.Ordinal);

        var dp = ChampionshipForecast.Solve(matches, strengths);

        // Topological order: sources before targets.
        var byId = matches.ToDictionary(m => m.MatchId, StringComparer.Ordinal);
        int Depth(Match m) => new[] { m.BlueSourceMatchId, m.RedSourceMatchId }
            .Max(id => id != null && byId.TryGetValue(id, out var src) ? Depth(src) + 1 : 0);
        var ordered = matches.OrderBy(Depth).ThenBy(m => m.MatchId, StringComparer.Ordinal).ToList();
        Assert.Equal(7, ordered.Count);

        var bruteForce = new Dictionary<string, double>(StringComparer.Ordinal);
        var totalOutcomes = 1 << ordered.Count;
        for (var mask = 0; mask < totalOutcomes; mask++)
        {
            var winners = new Dictionary<string, string>(ordered.Count, StringComparer.Ordinal);
            var outcomeProb = 1.0;

            for (var bit = 0; bit < ordered.Count; bit++)
            {
                var match = ordered[bit];
                var blue = match.BlueSourceMatchId is { } blueSrc
                    ? winners[blueSrc]
                    : match.Participants.Single(p => p.Slot == MatchParticipantSlot.Blue).ParticipantId;
                var red = match.RedSourceMatchId is { } redSrc
                    ? winners[redSrc]
                    : match.Participants.Single(p => p.Slot == MatchParticipantSlot.Red).ParticipantId;

                var redWins = (mask & (1 << bit)) != 0;
                if (redWins)
                {
                    outcomeProb *= EloWinProb(strengths[red], strengths[blue]);
                    winners[match.MatchId] = red;
                }
                else
                {
                    outcomeProb *= EloWinProb(strengths[blue], strengths[red]);
                    winners[match.MatchId] = blue;
                }
            }

            var champion = winners[ordered[^1].MatchId];
            bruteForce[champion] = bruteForce.GetValueOrDefault(champion) + outcomeProb;
        }

        Assert.Equal(8, dp.Count);
        foreach (var (id, expected) in bruteForce)
            Assert.InRange(Math.Abs(dp[id] - expected), 0.0, 1e-9);
    }

    [Fact]
    public async Task Decided_semifinal_removes_loser()
    {
        using var db = CombatTestData.Create(4);
        var progression = new BracketProgressionService(db);
        var request = new BracketPreviewRequest
        {
            TournamentId = 1,
            StartAt = CombatTestData.Start,
            Format = BracketFormat.SingleElimination,
            SanDau = "A",
            Trongtai = "Ref",
            ParticipantIds = ["P1", "P2", "P3", "P4"]
        };
        var generated = await new BracketGenerationService(db, progression).GenerateAsync(request);
        Assert.True(generated.Succeeded, generated.Error);

        var semifinal = await db.match.Include(m => m.Socre)
            .FirstAsync(m => m.BlueSourceMatchId == null && m.RedSourceMatchId == null);
        var scores = semifinal.Socre.OrderBy(s => s.ParticipantId, StringComparer.Ordinal).ToArray();
        var loserId = scores[0].ParticipantId;
        var winnerId = scores[1].ParticipantId;
        scores[0].Kq = 0;
        scores[1].Kq = 1;
        semifinal.trangthai = 1;
        await db.SaveChangesAsync();
        await progression.AdvanceWinnerAsync(semifinal.MatchId);
        await db.SaveChangesAsync();

        db.ChangeTracker.Clear();
        var matches = await db.match
            .Include(m => m.Participants).ThenInclude(p => p.Participant)
            .Include(m => m.Socre)
            .ToListAsync();

        var forecast = ChampionshipForecast.Solve(matches, new Dictionary<string, float>());

        Assert.False(forecast.ContainsKey(loserId));
        Assert.Equal(3, forecast.Count);
        Assert.Equal(0.5, forecast[winnerId], 9);
        Assert.Equal(1.0, forecast.Values.Sum(), 9);
    }

    [Fact]
    public void Bye_passes_other_side_through_unchanged()
    {
        var sf1 = new Match
        {
            MatchId = "SF1",
            Vongdau = "Bán kết",
            SanDau = "A",
            Trongtai = "Ref",
            Date = CombatTestData.Start,
            Participants = [new MatchParticipant { MatchId = "SF1", ParticipantId = "P1", Slot = MatchParticipantSlot.Blue }]
        };
        var sf2 = new Match
        {
            MatchId = "SF2",
            Vongdau = "Bán kết",
            SanDau = "A",
            Trongtai = "Ref",
            Date = CombatTestData.Start,
            Participants =
            [
                new MatchParticipant { MatchId = "SF2", ParticipantId = "P2", Slot = MatchParticipantSlot.Blue },
                new MatchParticipant { MatchId = "SF2", ParticipantId = "P3", Slot = MatchParticipantSlot.Red }
            ]
        };
        var final = new Match
        {
            MatchId = "F1",
            Vongdau = "Chung kết",
            SanDau = "A",
            Trongtai = "Ref",
            Date = CombatTestData.Start.AddHours(1),
            BlueSourceMatchId = "SF1",
            RedSourceMatchId = "SF2"
        };

        var forecast = ChampionshipForecast.Solve([sf1, sf2, final], new Dictionary<string, float>());

        Assert.Equal(3, forecast.Count);
        Assert.Equal(0.5, forecast["P1"], 9);
        Assert.Equal(0.25, forecast["P2"], 9);
        Assert.Equal(0.25, forecast["P3"], 9);
    }

    [Fact]
    public async Task Round_robin_returns_empty()
    {
        using var db = CombatTestData.Create(4);
        var matches = await GenerateBracketAsync(db, 4, BracketFormat.RoundRobin);

        var forecast = ChampionshipForecast.Solve(matches, new Dictionary<string, float>());

        Assert.Empty(forecast);
    }

    [Fact]
    public void Missing_source_and_cycle_return_empty()
    {
        var missingSource = new Match
        {
            MatchId = "F1",
            Vongdau = "Chung kết",
            SanDau = "A",
            Trongtai = "Ref",
            Date = CombatTestData.Start,
            BlueSourceMatchId = "DOES_NOT_EXIST"
        };
        Assert.Empty(ChampionshipForecast.Solve([missingSource], new Dictionary<string, float>()));

        var cycleA = new Match
        {
            MatchId = "A",
            Vongdau = "V1",
            SanDau = "A",
            Trongtai = "Ref",
            Date = CombatTestData.Start,
            BlueSourceMatchId = "B"
        };
        var cycleB = new Match
        {
            MatchId = "B",
            Vongdau = "V1",
            SanDau = "A",
            Trongtai = "Ref",
            Date = CombatTestData.Start,
            BlueSourceMatchId = "A"
        };
        var root = new Match
        {
            MatchId = "F",
            Vongdau = "Chung kết",
            SanDau = "A",
            Trongtai = "Ref",
            Date = CombatTestData.Start.AddHours(1),
            BlueSourceMatchId = "A"
        };
        Assert.Empty(ChampionshipForecast.Solve([cycleA, cycleB, root], new Dictionary<string, float>()));
    }

    [Fact]
    public async Task LoadStrengthAsync_combines_prior_rating_with_current_tournament_change()
    {
        using var db = CombatTestData.Create(3);
        var t1 = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var t2 = new DateTime(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc);
        var t3 = new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc);

        db.TournamentRankings.AddRange(
            // U1: older prior 1100, latest prior 1200, current tournament +35 => 1235
            new TournamentRanking { UserId = "U1", TournamentId = 1, Rating = 1100f, MatchesPlayed = 2, UpdatedAt = t1 },
            new TournamentRanking { UserId = "U1", TournamentId = 3, Rating = 1200f, MatchesPlayed = 4, UpdatedAt = t2 },
            new TournamentRanking { UserId = "U1", TournamentId = 2, Rating = 1035f, MatchesPlayed = 1, UpdatedAt = t3 },
            // U2: prior 1150, untouched row in current tournament => 1150
            new TournamentRanking { UserId = "U2", TournamentId = 1, Rating = 1150f, MatchesPlayed = 3, UpdatedAt = t1 },
            new TournamentRanking { UserId = "U2", TournamentId = 2, Rating = 1000f, MatchesPlayed = 0, UpdatedAt = t3 },
            // U3: only untouched row => absent
            new TournamentRanking { UserId = "U3", TournamentId = 2, Rating = 1000f, MatchesPlayed = 0, UpdatedAt = t3 });
        await db.SaveChangesAsync();

        var strengths = await AthleteRatings.LoadStrengthAsync(db, ["U1", "U2", "U3", "U4", null], tournamentId: 2);

        Assert.Equal(2, strengths.Count);
        Assert.Equal(1235f, strengths["U1"]);
        Assert.Equal(1150f, strengths["U2"]);
        Assert.False(strengths.ContainsKey("U3"));
        Assert.False(strengths.ContainsKey("U4"));
    }
}
