using BaoCaoDACS.Areas.Admin.Models;
using BaoCaoDACS.Models;
using BaoCaoDACS.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BaoCaoDACS.Tests.Unit;

public class BracketSeedingTests
{
    private static Participant[] Entrants(int count) => Enumerable.Range(1, count)
        .Select(i => new Participant { ParticipantID = $"P{i}", FullName = "Player", Club = "" })
        .ToArray();

    [Fact]
    public void Equal_ratings_use_ordinal_name_then_ordinal_id_regardless_of_input_order()
    {
        var athletes = Entrants(3);
        athletes[0].FullName = "alpha";
        athletes[1].FullName = athletes[2].FullName = "Zulu";
        athletes[1].ParticipantID = "a";
        athletes[2].ParticipantID = "Z";
        var ratings = new Dictionary<string, float>();
        var expected = new[] { "Z", "a", "P1" };

        Assert.Equal(expected, BracketSeeding.Rank(athletes, ratings).Select(p => p.ParticipantID));
        Assert.Equal(expected, BracketSeeding.Rank(athletes.Reverse(), ratings).Select(p => p.ParticipantID));
    }

    [Fact]
    public void Red_swap_skips_nearest_seed_when_it_would_transfer_the_conflict()
    {
        var ranked = Entrants(8);
        ranked[0].Club = ranked[7].Club = ranked[1].Club = "Team";

        // Moving seed 8 to face seed 2 would still leave one same-club match.
        var pairs = BracketSeeding.Pair(ranked);

        Assert.Equal(new[] { "P1", "P4", "P2", "P3" }, pairs.Select(p => p.Blue.ParticipantID));
        Assert.Equal(new[] { "P6", "P5", "P7", "P8" }, pairs.Select(p => p.Red!.ParticipantID));
    }

    [Fact]
    public async Task Without_tournament_only_requested_users_latest_meaningful_ratings_are_loaded()
    {
        using var db = CombatTestData.Create(3);
        var start = CombatTestData.Start;
        db.TournamentRankings.AddRange(
            new TournamentRanking { UserId = "U1", TournamentId = 1, Rating = 1500, UpdatedAt = start },
            new TournamentRanking { UserId = "U1", TournamentId = 2, Rating = 950, UpdatedAt = start.AddDays(1) },
            new TournamentRanking { UserId = "U1", TournamentId = 3, UpdatedAt = start.AddDays(2) },
            new TournamentRanking { UserId = "U2", TournamentId = 1, Rating = 1300 });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var ratings = await AthleteRatings.LoadAsync(db, ["U1", "U1", null, "U3"], null);

        Assert.Single(ratings);
        Assert.Equal(950f, ratings["U1"]);
        Assert.Empty(db.ChangeTracker.Entries<TournamentRanking>());
    }

    [Fact]
    public void Eight_seeds_follow_standard_order()
    {
        var pairs = BracketSeeding.Pair(Entrants(8));
        Assert.Equal(new[] { "P1", "P8", "P4", "P5", "P2", "P7", "P3", "P6" },
            pairs.SelectMany(p => new[] { p.Blue.ParticipantID, p.Red!.ParticipantID }));
    }

    [Fact]
    public void Each_entrant_appears_once_and_top_seeds_receive_byes_in_opposite_halves()
    {
        for (var count = 2; count <= 33; count++)
        {
            var ranked = Entrants(count);
            var pairs = BracketSeeding.Pair(ranked);
            var size = 1;
            while (size < count) size *= 2;
            Assert.Equal(size / 2, pairs.Count);
            var slots = pairs.SelectMany(p => new[] { p.Blue, p.Red }).ToArray();
            Assert.Contains(ranked[0], slots.Take(size / 2));
            Assert.Contains(ranked[1], slots.Skip(size / 2));
            Assert.Equal(ranked.Select(p => p.ParticipantID).Order(),
                slots.OfType<Participant>().Select(p => p.ParticipantID).Order());
            Assert.Equal(ranked.Take(size - count).Select(p => p.ParticipantID).Order(),
                pairs.Where(p => p.Red is null).Select(p => p.Blue.ParticipantID).Order());
        }
    }

    [Fact]
    public void Closest_safe_red_swaps_without_moving_byes_or_blue()
    {
        var ranked = Entrants(7);
        ranked[1].Club = " Team ";
        ranked[6].Club = "team";
        var pairs = BracketSeeding.Pair(ranked);
        Assert.Equal(new[] { "P1", "P4", "P2", "P3" }, pairs.Select(p => p.Blue.ParticipantID));
        Assert.Equal(new string?[] { null, "P5", "P6", "P7" }, pairs.Select(p => p.Red?.ParticipantID));
    }

    [Fact]
    public void Unavoidable_conflicts_leave_order_unchanged()
    {
        var ranked = Entrants(4);
        foreach (var athlete in ranked) athlete.Club = "Team";
        var pairs = BracketSeeding.Pair(ranked);
        Assert.Same(ranked[3], pairs[0].Red);
        Assert.Same(ranked[2], pairs[1].Red);
    }

    [Fact]
    public void Missing_ratings_use_default_then_name_and_id_break_ties()
    {
        var athletes = Entrants(4);
        athletes[2].FullName = "A";
        athletes[3].UserId = "U4";
        var ranked = BracketSeeding.Rank(athletes.Reverse(), new Dictionary<string, float> { ["U4"] = 999 });
        Assert.Equal(new[] { "P3", "P1", "P2", "P4" }, ranked.Select(p => p.ParticipantID));
    }

    [Fact]
    public async Task Current_rating_wins_then_latest_meaningful_rating()
    {
        using var db = CombatTestData.Create(3);
        var start = CombatTestData.Start;
        db.TournamentRankings.AddRange(
            new TournamentRanking { UserId = "U1", TournamentId = 1, Rating = 1000, MatchesPlayed = 1, UpdatedAt = start },
            new TournamentRanking { UserId = "U1", TournamentId = 2, Rating = 1400, UpdatedAt = start.AddDays(1) },
            new TournamentRanking { UserId = "U2", TournamentId = 1 },
            new TournamentRanking { UserId = "U2", TournamentId = 2, Rating = 1300, UpdatedAt = start },
            new TournamentRanking { UserId = "U2", TournamentId = 3, Rating = 900, UpdatedAt = start.AddDays(1) },
            new TournamentRanking { UserId = "U3", TournamentId = 1 });
        await db.SaveChangesAsync();

        var ratings = await AthleteRatings.LoadAsync(db, ["U1", "U2", "U3", null], 1);
        Assert.Equal(1000f, ratings["U1"]);
        Assert.Equal(900f, ratings["U2"]);
        Assert.False(ratings.ContainsKey("U3"));
    }

    [Fact]
    public async Task Preview_matches_generated_first_round_in_schedule_order()
    {
        using var db = CombatTestData.Create(7);
        db.TournamentRankings.Add(new TournamentRanking { UserId = "U7", TournamentId = 1, Rating = 1500 });
        await db.SaveChangesAsync();
        var names = await db.Participants.ToDictionaryAsync(p => p.ParticipantID, p => p.FullName);
        var request = new BracketPreviewRequest
        {
            TournamentId = 1, StartAt = CombatTestData.Start, Format = BracketFormat.SingleElimination,
            SanDau = "A", Trongtai = "Ref", ParticipantIds = names.Keys.ToList()
        };
        var (rounds, error) = await new BracketPreviewService(db).BuildAsync(request);
        Assert.Null(error);
        Assert.Equal("Player 7", rounds[0].Matches[0].Blue);
        Assert.Equal("BYE", rounds[0].Matches[0].Red);

        var result = await new BracketGenerationService(db, new BracketProgressionService(db)).GenerateAsync(request);
        Assert.True(result.Succeeded, result.Error);
        db.ChangeTracker.Clear();
        var first = await db.match.Include(m => m.Participants)
            .Where(m => m.BlueSourceMatchId == null).OrderBy(m => m.Date).ToListAsync();
        Assert.Equal(rounds[0].Matches.Select(m => (m.Blue, m.Red)), first.Select(m =>
        {
            var blue = m.Participants.Single(p => p.Slot == MatchParticipantSlot.Blue);
            var red = m.Participants.SingleOrDefault(p => p.Slot == MatchParticipantSlot.Red);
            return (names[blue.ParticipantId], red is null ? "BYE" : names[red.ParticipantId]);
        }));
    }
}
