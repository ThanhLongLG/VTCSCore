using BAO_CAO.Areas.Admin.Controllers;
using BaoCaoDACS.Areas.Admin.Models;
using BaoCaoDACS.Models;
using BaoCaoDACS.Reponsitory;
using BaoCaoDACS.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace BaoCaoDACS.Tests.Unit;

public class ResultCorrectionTests : IDisposable
{
    private readonly AppDbContext db = CombatTestData.Create(4);
    private readonly BracketProgressionService progression;
    private readonly ResultManagementService service;

    public ResultCorrectionTests()
    {
        progression = new BracketProgressionService(db);
        service = new ResultManagementService(db, new EFKetquareponsitory(db), new EFRankingService(db),
            progression, NullLogger<KetQuaController>.Instance);
    }

    public void Dispose() => db.Dispose();

    // Plays the first semifinal of a four-person bracket and returns the winning and losing rows.
    private async Task<(Socre Winner, Socre Loser, Match Final)> PlaySemifinalAsync()
    {
        var generated = await new BracketGenerationService(db, progression).GenerateAsync(new BracketPreviewRequest
        {
            TournamentId = 1, StartAt = CombatTestData.Start, Format = BracketFormat.SingleElimination,
            SanDau = "A", Trongtai = "Ref", ParticipantIds = ["P1", "P2", "P3", "P4"]
        });
        Assert.True(generated.Succeeded, generated.Error);
        var final = await db.match.SingleAsync(m => m.BlueSourceMatchId != null);
        var semifinal = await db.match.Include(m => m.Socre).SingleAsync(m => m.MatchId == final.BlueSourceMatchId);
        var scores = semifinal.Socre.OrderBy(s => s.ParticipantId).ToArray();
        (scores[0].Kq, scores[0].KietQua, scores[1].Kq, scores[1].KietQua) = (1, "Thắng", 0, "Thua");
        semifinal.trangthai = 1;
        await db.SaveChangesAsync();
        await progression.AdvanceWinnerAsync(semifinal.MatchId);
        await db.SaveChangesAsync();
        await new EFRankingService(db).RebuildTournamentAsync(1);
        return (scores[0], scores[1], final);
    }

    private static Socre Edit(Socre row, byte? result) => new()
    {
        ScoreId = row.ScoreId, MatchId = row.MatchId, ParticipantId = row.ParticipantId,
        Diem = row.Diem, Danhgia = row.Danhgia, KietQua = row.KietQua, Kq = result
    };

    private async Task<float> RatingAsync(string participantId) =>
        (await db.TournamentRankings.AsNoTracking().SingleAsync(r => r.UserId == participantId.Replace('P', 'U'))).Rating;

    [Fact]
    public async Task Reversing_a_result_updates_opponent_elo_and_next_match()
    {
        var (winner, loser, final) = await PlaySemifinalAsync();
        Assert.Equal(1020f, await RatingAsync(winner.ParticipantId));

        Assert.Equal((true, null), await service.UpdateAsync(winner.ScoreId, Edit(winner, 0)));

        db.ChangeTracker.Clear();
        var opponent = await db.socre.AsNoTracking().SingleAsync(s => s.ScoreId == loser.ScoreId);
        Assert.Equal(((byte?)1, "Thắng"), (opponent.Kq, opponent.KietQua));
        Assert.Equal(980f, await RatingAsync(winner.ParticipantId));
        Assert.Equal(1020f, await RatingAsync(loser.ParticipantId));
        Assert.Equal(loser.ParticipantId, (await db.MatchParticipants.SingleAsync(p => p.MatchId == final.MatchId)).ParticipantId);
        Assert.Equal(loser.ParticipantId, (await db.socre.SingleAsync(s => s.MatchId == final.MatchId)).ParticipantId);
    }

    [Fact]
    public async Task Clearing_a_result_reopens_the_match_and_empties_the_next_slot()
    {
        var (winner, _, final) = await PlaySemifinalAsync();

        await service.UpdateAsync(winner.ScoreId, Edit(winner, null));

        Assert.Equal(0, (await db.match.AsNoTracking().SingleAsync(m => m.MatchId == winner.MatchId)).trangthai);
        Assert.All(await db.socre.AsNoTracking().Where(s => s.MatchId == winner.MatchId).ToListAsync(), s => Assert.Null(s.Kq));
        Assert.False(await db.MatchParticipants.AnyAsync(p => p.MatchId == final.MatchId));
        Assert.Equal(1000f, await RatingAsync(winner.ParticipantId));
    }

    [Fact]
    public async Task Result_is_locked_once_the_next_match_is_decided()
    {
        var (winner, _, final) = await PlaySemifinalAsync();
        final.trangthai = 1;
        await db.SaveChangesAsync();

        Assert.NotNull((await service.UpdateAsync(winner.ScoreId, Edit(winner, 0))).Error);
        Assert.NotNull(await service.DeleteAsync(winner.ScoreId));

        Assert.Equal((byte?)1, (await db.socre.AsNoTracking().SingleAsync(s => s.ScoreId == winner.ScoreId)).Kq);
        Assert.Equal(winner.ParticipantId, (await db.MatchParticipants.SingleAsync(p => p.MatchId == final.MatchId)).ParticipantId);
    }

    [Fact]
    public async Task Notes_can_be_edited_without_touching_the_result()
    {
        var (winner, _, final) = await PlaySemifinalAsync();
        final.trangthai = 1;
        await db.SaveChangesAsync();
        var edit = Edit(winner, 1);
        edit.Danhgia = "Đòn chân tốt";

        Assert.Equal((true, null), await service.UpdateAsync(winner.ScoreId, edit));
        Assert.Equal("Đòn chân tốt", (await db.socre.AsNoTracking().SingleAsync(s => s.ScoreId == winner.ScoreId)).Danhgia);
    }
}
