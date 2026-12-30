using BaoCaoDACS.Hubs;
using BaoCaoDACS.Models;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace BaoCaoDACS.Services;

public interface IScheduleRepairService
{
    Task<int> AfterResultAsync(string matchId, DateTime? now = null);
}

public sealed class ScheduleRepairService(
    AppDbContext db,
    IHubContext<LiveScoreHub> hub,
    ILogger<ScheduleRepairService> logger) : IScheduleRepairService
{
    private static readonly SemaphoreSlim Gate = new(1, 1);

    public async Task<int> AfterResultAsync(string matchId, DateTime? now = null)
    {
        try
        {
            var current = now ?? DateTime.UtcNow.AddHours(7);
            int? tournamentId = null;
            var moved = 0;

            await Gate.WaitAsync();
            try
            {
                db.ChangeTracker.Clear();
                var finished = await db.match.FirstOrDefaultAsync(m => m.MatchId == matchId);
                if (finished is null || finished.TournamentID is not int tid)
                    return 0;

                tournamentId = tid;
                var dayStart = finished.Date.Date;
                if (finished.DurationMinutes is not null && dayStart == current.Date)
                {
                    var dayEnd = dayStart.AddDays(1);
                    var pending = await db.match
                        .Where(m => m.TournamentID == tid
                            && m.MatchId != finished.MatchId
                            && m.trangthai != 1
                            && m.DurationMinutes != null
                            && m.Date >= dayStart
                            && m.Date < dayEnd)
                        .ToListAsync();

                    if (pending.Count > 0)
                    {
                        var shifts = ScheduleRepair.Shift(
                            pending.Select(ToRepairMatch).ToList(),
                            ToRepairMatch(finished),
                            current);

                        if (shifts.Count > 0)
                        {
                            foreach (var match in pending)
                            {
                                if (shifts.TryGetValue(match.MatchId, out var newDate))
                                    match.Date = newDate;
                            }

                            await db.SaveChangesAsync();
                            moved = shifts.Count;
                        }
                    }
                }
            }
            finally
            {
                Gate.Release();
            }

            if (tournamentId is int id)
            {
                await hub.Clients.Group(LiveScoreHub.TournamentGroup(id))
                    .SendAsync(LiveScoreHub.TournamentEvent, new { tournamentId = id, moved });
            }

            return moved;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Cannot repair schedule after match {MatchId}", matchId);
            return 0;
        }
    }

    private static RepairMatch ToRepairMatch(Match match) => new(
        match.MatchId,
        match.Date,
        match.DurationMinutes!.Value,
        match.RestMinutes ?? 0,
        match.SanDau ?? string.Empty,
        match.Trongtai ?? string.Empty,
        Sources(match));

    private static IReadOnlyList<string> Sources(Match match)
    {
        if (match.BlueSourceMatchId is null && match.RedSourceMatchId is null)
            return [];
        if (match.BlueSourceMatchId is not null && match.RedSourceMatchId is not null)
            return [match.BlueSourceMatchId, match.RedSourceMatchId];
        return [match.BlueSourceMatchId ?? match.RedSourceMatchId!];
    }
}
