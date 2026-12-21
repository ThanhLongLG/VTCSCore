using BaoCaoDACS.Areas.Admin.Models;
using BaoCaoDACS.Models;
using BaoCaoDACS.Services;
using Xunit;

namespace BaoCaoDACS.Tests.Unit;

public class MatchCreationTests
{
    private static CreateMatchViewModel Request(string? red) => new()
    {
        TournamentID = 1, LoaiHinhThiDauId = 1, Date = CombatTestData.Start,
        Vongdau = "Final", Hangcan = "60 kg", SanDau = "A", Trongtai = "Ref",
        BlueParticipantId = "P1", RedParticipantId = red
    };

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    [InlineData(" P1 ")]
    [InlineData("unknown")]
    public async Task Combat_requires_two_distinct_registered_entrants(string? red)
    {
        using var db = CombatTestData.Create(2);
        var result = await new MatchCreationService(db).CreateAsync(Request(red));

        Assert.False(result.Succeeded);
        Assert.Empty(db.match);
        Assert.Empty(db.MatchParticipants);
        Assert.Empty(db.socre);
    }

    [Fact]
    public async Task Combat_saves_both_slots_and_unscored_results()
    {
        using var db = CombatTestData.Create(2);
        var result = await new MatchCreationService(db).CreateAsync(Request(" P2 "));

        Assert.True(result.Succeeded, result.Error);
        var match = Assert.Single(db.match);
        Assert.Equal("P1", db.MatchParticipants.Single(p => p.Slot == MatchParticipantSlot.Blue).ParticipantId);
        Assert.Equal("P2", db.MatchParticipants.Single(p => p.Slot == MatchParticipantSlot.Red).ParticipantId);
        Assert.Equal(new[] { "P1", "P2" }, db.socre.OrderBy(s => s.ParticipantId).Select(s => s.ParticipantId));
        Assert.All(db.socre, s =>
        {
            Assert.Equal(match.MatchId, s.MatchId);
            Assert.Null(s.Kq);
        });
    }

    [Theory]
    [InlineData("Ref", "P3")]
    [InlineData("Other", "P2")]
    public async Task Different_venue_still_blocks_busy_referee_or_athlete(string referee, string blue)
    {
        using var db = CombatTestData.Create(4);
        var service = new MatchCreationService(db);
        Assert.True((await service.CreateAsync(Request("P2"))).Succeeded);
        var next = Request("P4");
        next.BlueParticipantId = blue;
        next.SanDau = "B";
        next.Trongtai = referee;

        var result = await service.CreateAsync(next);

        Assert.False(result.Succeeded);
        Assert.Single(db.match);
        Assert.Equal(2, db.socre.Count());
    }

    [Theory]
    [InlineData(60, false)]
    [InlineData(61, true)]
    public async Task Venue_conflict_includes_sixty_minutes(int minutes, bool allowed)
    {
        using var db = CombatTestData.Create(4);
        var service = new MatchCreationService(db);
        Assert.True((await service.CreateAsync(Request("P2"))).Succeeded);
        var next = Request("P4");
        next.BlueParticipantId = "P3";
        next.Trongtai = "Other";
        next.Date = next.Date.AddMinutes(minutes);

        var result = await service.CreateAsync(next);

        Assert.Equal(allowed, result.Succeeded);
        Assert.Equal(allowed ? 2 : 1, db.match.Count());
    }
}
