using BaoCaoDACS.Areas.Admin.Models;
using BaoCaoDACS.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace BaoCaoDACS.Hubs;

/// <summary>Anyone may watch; only referees and admins may publish.</summary>
public sealed class LiveScoreHub(ILiveScoreService live) : Hub
{
    public const string ScoreEvent = "score";
    public const string TournamentEvent = "tournament";
    public const string AllMatchesGroup = "all";

    public static string MatchGroup(string matchId) => $"match:{matchId}";
    public static string TournamentGroup(int id) => $"tournament:{id}";

    /// <summary>Subscribes before reading, so no change is lost in between.</summary>
    public async Task<LiveScoreSnapshot?> Watch(string matchId)
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, MatchGroup(matchId));
        return (await live.GetAsync(matchId))?.Score;
    }

    public async Task<IEnumerable<LiveScoreSnapshot>> WatchAll()
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, AllMatchesGroup);
        return (await live.ListAsync()).Select(m => m.Score).OfType<LiveScoreSnapshot>();
    }

    public Task WatchTournament(int tournamentId) =>
        Groups.AddToGroupAsync(Context.ConnectionId, TournamentGroup(tournamentId));

    [Authorize(Roles = SD.Role_Admin + "," + SD.Role_Employee)]
    public async Task Publish(LiveScoreUpdate update)
    {
        if (await live.PublishAsync(update) is { } error)
            throw new HubException(error);
    }
}
