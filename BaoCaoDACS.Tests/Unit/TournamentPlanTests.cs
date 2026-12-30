using BaoCaoDACS.Areas.Admin.Models;
using BaoCaoDACS.Models;
using BaoCaoDACS.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BaoCaoDACS.Tests.Unit;

public class TournamentPlanTests
{
    private static Participant Player(string id, int? age, float? weight) =>
        new() { ParticipantID = id, FullName = id, Club = "CLB", tuoi = age, CanNang = weight };

    [Fact]
    public void Bands_are_half_open_and_never_merge_across_ages()
    {
        var players = new[] { 11, 12, 17, 18, 40, 41 }.SelectMany(age =>
            new[] { Player($"{age}a", age, 60), Player($"{age}b", age, 61) })
            .Append(Player("a", 18, 59)).Append(Player("b", 18, 59.9f));
        var (groups, excluded) = AthleteGrouping.GroupByClass(players.Reverse(), 5);
        Assert.Empty(excluded);
        Assert.Equal(["Dưới 12 tuổi · 60–65 kg", "12–14 tuổi · 60–65 kg", "15–17 tuổi · 60–65 kg",
            "18–40 tuổi · 55–60 kg", "18–40 tuổi · 60–65 kg", "Trên 40 tuổi · 60–65 kg"],
            groups.Select(g => g.Name));
        Assert.Equal(4, groups[4].Athletes.Count);
    }

    [Fact]
    public void Singletons_merge_with_nearest_within_step_or_are_excluded()
    {
        var (groups, excluded) = AthleteGrouping.GroupByClass([
            Player("a", 20, 51), Player("b", 20, 54), Player("c", 20, 59),
            Player("d", 20, 60), Player("e", 20, 61), Player("f", 20, 67),
            Player("g", 12, 55), Player("h", 12, 60), Player("i", 11, 60),
            Player("j", null, 60), Player("k", 0, 60), Player("l", 20, null), Player("m", 20, -1)], 5);
        Assert.Equal("12–14 tuổi · 55–65 kg", groups[0].Name);
        Assert.Equal("18–40 tuổi · 55–65 kg", groups[2].Name);
        Assert.Contains(groups[2].Athletes, p => p.ParticipantID == "c");
        Assert.Equal(["f", "i", "j", "k", "l", "m"], excluded.Select(e => e.Athlete.ParticipantID).Order());
        Assert.All(excluded, e => Assert.NotEmpty(e.Reason));
    }

    [Theory]
    [InlineData(62, false)]
    [InlineData(60, true)]
    public void Chained_merges_allow_at_most_twice_the_step(int lastWeight, bool allowed)
    {
        var (groups, excluded) = AthleteGrouping.GroupByClass([
            Player("a", 20, 50), Player("b", 20, 54), Player("c", 20, 57),
            Player("d", 20, lastWeight)], 5);

        var group = Assert.Single(groups);
        Assert.Equal(allowed ? 4 : 3, group.Athletes.Count);
        if (allowed) Assert.Empty(excluded);
        else Assert.Equal("d", Assert.Single(excluded).Athlete.ParticipantID);
    }

    [Fact]
    public void Singleton_uses_next_nearest_group_when_closest_would_be_too_wide()
    {
        var (groups, excluded) = AthleteGrouping.GroupByClass([
            Player("a", 20, 50), Player("b", 20, 54), Player("c", 20, 57),
            Player("d", 20, 61), Player("e", 20, 66), Player("f", 20, 67)], 5);

        Assert.Empty(excluded);
        Assert.Contains(groups[1].Athletes, p => p.ParticipantID == "d");
    }

    private static AppDbContext Create(int count)
    {
        var db = CombatTestData.Create(count);
        foreach (var p in db.Participants) p.tuoi = 20;
        db.SaveChanges();
        return db;
    }

    private static TournamentPlanRequest Request() => new()
    {
        TournamentId = 1, StartAt = CombatTestData.Start, Courts = "A, B", Referees = "R1\nR2"
    };

    [Fact]
    public async Task Confirm_reproduces_preview_advances_byes_and_rejects_replay()
    {
        using var db = Create(5);
        db.Participants.Find("P4")!.CanNang = 75;
        db.Participants.Find("P5")!.CanNang = 76;
        db.SaveChanges();
        var service = new TournamentPlanService(db, new BracketProgressionService(db));
        var request = Request();
        var preview = await service.PreviewAsync(request);
        Assert.Null(preview.Error);
        Assert.Empty(db.match);
        Assert.Empty(db.socre);
        Assert.False(db.ChangeTracker.HasChanges());
        Assert.Equal(2, preview.Groups.Count);
        Assert.Equal(4, preview.MatchCount);
        Assert.Equal("Thắng trận 2", preview.Matches.Last().Red);
        request.Fingerprint = preview.Fingerprint;
        var result = await service.ConfirmAsync(request);
        Assert.True(result.Succeeded, result.Error);
        db.ChangeTracker.Clear();
        var saved = await db.match.Include(m => m.Participants).ThenInclude(a => a.Participant).ToListAsync();
        Assert.Equal(preview.MatchCount, saved.Count);
        foreach (var row in preview.Matches)
        {
            var match = Assert.Single(saved, m => m.Hangcan == row.Group && m.Date == row.Start && m.SanDau == row.Court);
            Assert.Equal(row.Referee, match.Trongtai);
            Assert.Equal(row.Round, match.Vongdau);
            foreach (var a in match.Participants)
                Assert.Equal(a.Slot == MatchParticipantSlot.Blue ? row.Blue : row.Red, a.Participant.FullName);
        }
        var bye = Assert.Single(saved, m => m.trangthai == 1);
        Assert.Equal("Miễn đấu", bye.SanDau);
        Assert.Equal("Miễn đấu", bye.Trongtai);
        var final = saved.Single(m => m.BlueSourceMatchId == bye.MatchId);
        Assert.Equal("P1", Assert.Single(final.Participants).ParticipantId);
        Assert.Equal(6, db.socre.Count());
        Assert.False((await service.ConfirmAsync(request)).Succeeded);
        Assert.Equal(4, db.match.Count());
        Assert.Equal(6, db.socre.Count());
    }

    [Fact]
    public async Task Missing_or_stale_fingerprint_cannot_save()
    {
        using var db = Create(2);
        var service = new TournamentPlanService(db, new BracketProgressionService(db));
        var request = Request();
        Assert.False((await service.ConfirmAsync(request)).Succeeded);
        request.Fingerprint = (await service.PreviewAsync(request)).Fingerprint;
        request.StartAt = CombatTestData.Start.AddMinutes(5);
        Assert.Equal("Dữ liệu đã thay đổi, vui lòng xem trước lại.", (await service.ConfirmAsync(request)).Error);
        Assert.Empty(db.match);
        Assert.Empty(db.socre);
    }

    [Fact]
    public async Task Legacy_score_alone_excludes_an_athlete_from_the_tournament()
    {
        using var db = Create(3);
        db.match.Add(new Match
        {
            TournamentID = 1, Date = CombatTestData.Start, SanDau = "A", Trongtai = "R1",
            Vongdau = "Vòng 1", Hangcan = "60", trangthai = 1,
            Socre = [new Socre { ParticipantId = "P3" }]
        });
        await db.SaveChangesAsync();
        Assert.Empty(db.MatchParticipants);

        var service = new TournamentPlanService(db, new BracketProgressionService(db));
        var preview = await service.PreviewAsync(Request());
        Assert.Equal(new PlanExcluded("Player 3", "Đã có trận trong giải"), Assert.Single(preview.Excluded));
        Assert.Equal(["Player 1", "Player 2"], Assert.Single(preview.Groups).Athletes.Select(a => a.Name));
    }

    [Fact]
    public async Task Existing_athletes_are_skipped_and_only_referee_is_busy_at_another_location()
    {
        using var db = Create(3);
        var other = new Tournament();
        db.Entry(other).CurrentValues.SetValues(db.Tournaments.Single());
        other.TournamentID = 2;
        other.Location = "Hà Nội";
        db.Tournaments.Add(other);
        db.match.Add(new Match
        {
            TournamentID = 2, Date = CombatTestData.Start.AddMinutes(-5), SanDau = "A", Trongtai = "R1",
            Vongdau = "Vòng 1", Hangcan = "60", trangthai = 0
        });
        db.match.Add(new Match
        {
            TournamentID = 1, Date = CombatTestData.Start, SanDau = "B", Trongtai = "R2",
            Vongdau = "Vòng 1", Hangcan = "60", trangthai = 1,
            Participants = [new MatchParticipant { ParticipantId = "P3", Slot = MatchParticipantSlot.Blue }]
        });
        db.SaveChanges();
        var service = new TournamentPlanService(db, new BracketProgressionService(db));
        var request = Request();
        var preview = await service.PreviewAsync(request);
        Assert.Equal(new PlanExcluded("Player 3", "Đã có trận trong giải"), Assert.Single(preview.Excluded));
        var row = Assert.Single(preview.Matches);
        Assert.Equal(CombatTestData.Start, row.Start);
        Assert.Equal("A", row.Court);
        Assert.Equal("R2", row.Referee);
        request.Referees = "R1";
        Assert.Equal(CombatTestData.Start.AddMinutes(15), Assert.Single((await service.PreviewAsync(request)).Matches).Start);
    }

    [Fact]
    public async Task Replacing_an_athlete_with_a_namesake_invalidates_the_preview()
    {
        using var db = Create(3);
        var original = db.Participants.Find("P2")!;
        var replacement = db.Participants.Find("P3")!;
        replacement.FullName = original.FullName;
        replacement.CanNang = null;
        db.SaveChanges();
        var service = new TournamentPlanService(db, new BracketProgressionService(db));
        var request = Request();
        var preview = await service.PreviewAsync(request);
        Assert.Null(preview.Error);
        Assert.Matches("^[0-9a-fA-F]{64}$", preview.Fingerprint!);
        request.Fingerprint = preview.Fingerprint;

        replacement.CanNang = original.CanNang;
        original.CanNang = null;
        db.SaveChanges();
        var updated = await service.PreviewAsync(request);
        Assert.Equal(Assert.Single(preview.Matches), Assert.Single(updated.Matches));
        Assert.NotEqual(preview.Fingerprint, updated.Fingerprint);
        var result = await service.ConfirmAsync(request);
        Assert.False(result.Succeeded);
        Assert.Equal("Dữ liệu đã thay đổi, vui lòng xem trước lại.", result.Error);
        Assert.Empty(db.match);
        Assert.Empty(db.MatchParticipants);
        Assert.Empty(db.socre);
    }

    [Fact]
    public async Task Another_tournament_at_the_same_location_blocks_the_court_until_the_overlap_ends()
    {
        using var db = Create(2);
        var other = new Tournament();
        db.Entry(other).CurrentValues.SetValues(db.Tournaments.Single());
        other.TournamentID = 2;
        db.Tournaments.Add(other);
        db.match.Add(new Match
        {
            TournamentID = 2, Date = CombatTestData.Start.AddMinutes(-5), SanDau = "A",
            Trongtai = "R3", Vongdau = "Vòng 1", Hangcan = "60", trangthai = 0
        });
        db.SaveChanges();
        var service = new TournamentPlanService(db, new BracketProgressionService(db));
        var request = Request();
        request.Courts = "A";
        request.MatchMinutes = 25;
        var preview = await service.PreviewAsync(request);
        Assert.Null(preview.Error);
        var match = Assert.Single(preview.Matches);
        Assert.Equal("A", match.Court);
        Assert.Equal(CombatTestData.Start.AddMinutes(20), match.Start);
    }

    [Fact]
    public async Task No_time_left_returns_optimizer_error()
    {
        using var db = Create(2);
        var service = new TournamentPlanService(db, new BracketProgressionService(db));
        var request = Request();
        request.StartAt = db.Tournaments.Single().EndDate.Date.AddHours(17);
        Assert.StartsWith("Không đủ thời gian", (await service.PreviewAsync(request)).Error);
    }
}
