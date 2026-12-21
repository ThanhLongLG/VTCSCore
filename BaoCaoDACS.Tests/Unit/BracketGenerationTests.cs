using BaoCaoDACS.Areas.Admin.Models;
using BaoCaoDACS.Models;
using BaoCaoDACS.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit;

namespace BaoCaoDACS.Tests.Unit;

internal static class CombatTestData
{
    internal static readonly DateTime Start = new(2026, 6, 1, 9, 0, 0);

    internal static AppDbContext Create(int count)
    {
        var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning)).Options);
        db.Tournaments.Add(new Tournament
        {
            TournamentID = 1, Name = "Open", StartDate = Start, EndDate = Start.AddDays(2),
            Location = "HCMC", HinhThucThiDau = "Open", DoiTuongThamGia = "Adults",
            QuyMoiaiDa = "32", BanToChuc = "Club",
            LoaiHinhThiDau = new LoaiHinhThiDau { LoaiHinhThiDauId = 1, Name = "Đối Kháng", MonVo = "Karate" }
        });
        for (var i = 1; i <= count; i++)
            db.Participants.Add(new Participant
            {
                ParticipantID = $"P{i}", FullName = $"Player {i}", UserId = $"U{i}",
                TournamentID = 1, CanNang = 60, Club = "Club"
            });
        db.SaveChanges();
        return db;
    }
}

public class BracketGenerationTests
{
    private static BracketPreviewRequest Request(int count) => new()
    {
        TournamentId = 1, StartAt = CombatTestData.Start, Format = BracketFormat.SingleElimination,
        SanDau = "A", Trongtai = "Ref", ParticipantIds = Enumerable.Range(1, count).Select(i => $"P{i}").ToList()
    };

    [Fact]
    public async Task Single_participant_is_rejected()
    {
        using var db = CombatTestData.Create(1);
        var result = await new BracketGenerationService(db, new BracketProgressionService(db)).GenerateAsync(Request(1));

        Assert.False(result.Succeeded);
        Assert.Empty(db.match);
        Assert.Empty(db.socre);
    }

    [Theory]
    [InlineData(2, 2)]
    [InlineData(3, 4)]
    [InlineData(4, 4)]
    [InlineData(5, 8)]
    [InlineData(8, 8)]
    public async Task First_round_places_each_entrant_once_and_advances_byes(int count, int size)
    {
        using var db = CombatTestData.Create(count);
        var request = Request(count);
        var service = new BracketGenerationService(db, new BracketProgressionService(db));
        var result = await service.GenerateAsync(request);

        Assert.True(result.Succeeded, result.Error);
        Assert.Equal(size - 1, result.MatchCount);
        db.ChangeTracker.Clear();
        var matches = await db.match.Include(m => m.Participants).Include(m => m.Socre).ToListAsync();
        Assert.Equal(size - 1, matches.Count);
        var first = matches.Where(m => m.BlueSourceMatchId == null && m.RedSourceMatchId == null).ToList();
        Assert.Equal(size / 2, first.Count);
        Assert.Equal(request.ParticipantIds.Order(), first.SelectMany(m => m.Participants).Select(p => p.ParticipantId).Order());
        var byes = first.Where(m => m.Participants.Count == 1).ToList();
        Assert.Equal(size - count, byes.Count);
        foreach (var bye in byes)
        {
            var id = Assert.Single(bye.Participants).ParticipantId;
            Assert.Equal(1, bye.trangthai);
            Assert.Equal((byte)1, Assert.Single(bye.Socre).Kq);
            var next = Assert.Single(matches, m => m.BlueSourceMatchId == bye.MatchId || m.RedSourceMatchId == bye.MatchId);
            Assert.Contains(next.Participants, p => p.ParticipantId == id);
        }
    }

    [Theory]
    [InlineData(3)]
    [InlineData(4)]
    public async Task Round_robin_pairs_every_opponent_once(int count)
    {
        using var db = CombatTestData.Create(count);
        var request = Request(count);
        request.Format = BracketFormat.RoundRobin;
        var result = await new BracketGenerationService(db, new BracketProgressionService(db)).GenerateAsync(request);

        Assert.True(result.Succeeded, result.Error);
        var pairs = new HashSet<(string, string)>();
        foreach (var match in await db.match.Include(m => m.Participants).ToListAsync())
        {
            var ids = match.Participants.Select(p => p.ParticipantId).Order().ToArray();
            Assert.Equal(2, ids.Length);
            Assert.NotEqual(ids[0], ids[1]);
            Assert.True(pairs.Add((ids[0], ids[1])));
        }
        Assert.Equal(count * (count - 1) / 2, pairs.Count);
    }

    [Fact]
    public async Task Duplicate_and_blank_ids_do_not_create_extra_slots()
    {
        using var db = CombatTestData.Create(2);
        var request = Request(2);
        request.ParticipantIds.Add("P1");
        request.ParticipantIds.Add("  ");
        var result = await new BracketGenerationService(db, new BracketProgressionService(db)).GenerateAsync(request);

        Assert.True(result.Succeeded, result.Error);
        Assert.Single(db.match);
        Assert.Equal(new[] { "P1", "P2" }, db.MatchParticipants.OrderBy(p => p.ParticipantId).Select(p => p.ParticipantId));
    }

    [Fact]
    public async Task Semifinal_winners_fill_distinct_final_slots_with_fresh_scores()
    {
        using var db = CombatTestData.Create(4);
        var progression = new BracketProgressionService(db);
        var result = await new BracketGenerationService(db, progression).GenerateAsync(Request(4));
        Assert.True(result.Succeeded, result.Error);
        var final = await db.match.SingleAsync(m => m.BlueSourceMatchId != null);
        var winners = new Dictionary<MatchParticipantSlot, string>();
        foreach (var semifinal in await db.match.Include(m => m.Socre).Where(m => m.BlueSourceMatchId == null).ToListAsync())
        {
            var scores = semifinal.Socre.OrderBy(s => s.ParticipantId).ToArray();
            scores[0].Kq = 0;
            scores[1].Kq = 1;
            semifinal.trangthai = 1;
            var slot = semifinal.MatchId == final.BlueSourceMatchId ? MatchParticipantSlot.Blue : MatchParticipantSlot.Red;
            winners.Add(slot, scores[1].ParticipantId);
            await db.SaveChangesAsync();
            await progression.AdvanceWinnerAsync(semifinal.MatchId);
            await db.SaveChangesAsync();
        }

        db.ChangeTracker.Clear();
        var saved = await db.match.Include(m => m.Participants).Include(m => m.Socre)
            .SingleAsync(m => m.MatchId == final.MatchId);
        Assert.Equal(2, saved.Participants.Count);
        foreach (var (slot, winner) in winners)
            Assert.Equal(winner, Assert.Single(saved.Participants, p => p.Slot == slot).ParticipantId);
        Assert.Equal(winners.Values.Order(), saved.Socre.Select(s => s.ParticipantId).Order());
        Assert.All(saved.Socre, score => Assert.Null(score.Kq));
    }

    [Fact]
    public async Task Preview_fills_unused_slots_with_byes()
    {
        using var db = CombatTestData.Create(5);
        var (rounds, error) = await new BracketPreviewService(db).BuildAsync(Request(5));

        Assert.Null(error);
        Assert.Equal(new[] { 4, 2, 1 }, rounds.Select(r => r.Matches.Count));
        var slots = rounds[0].Matches.SelectMany(m => new[] { m.Blue, m.Red }).ToList();
        Assert.Equal(3, slots.Count(s => s == "BYE"));
        Assert.Equal(db.Participants.Select(p => p.FullName).ToList().Order(), slots.Where(s => s != "BYE").Order());
    }
}
