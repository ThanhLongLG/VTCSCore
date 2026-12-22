using System.Collections.Concurrent;

namespace BaoCaoDACS.Services;

/// <summary>What the referee's page sends after every change.</summary>
public sealed record LiveScoreUpdate(
    string MatchId, int BlueScore, int RedScore, int BlueCautions, int RedCautions,
    int RemainingSeconds, bool TimerRunning);

/// <summary>What viewers receive. Winner is "blue" or "red", and only set on a finished match.</summary>
public sealed record LiveScoreSnapshot(
    string MatchId, float BlueScore, float RedScore, int BlueCautions, int RedCautions,
    int RemainingSeconds, bool TimerRunning, bool Finished = false, string? Winner = null)
{
    /// <summary>The clock keeps running between updates, so late viewers need the elapsed time removed.</summary>
    public LiveScoreSnapshot After(TimeSpan elapsed)
    {
        if (!TimerRunning)
            return this;

        var remaining = Math.Max(0, RemainingSeconds - (int)elapsed.TotalSeconds);
        return this with { RemainingSeconds = remaining, TimerRunning = remaining > 0 };
    }
}

/// <summary>
/// Scores of matches in progress. Kept in memory because only the final result is stored, so this works
/// for one server instance; after a restart the referee's page sends its current score again.
/// </summary>
public sealed class LiveScoreStore
{
    private readonly ConcurrentDictionary<string, (LiveScoreSnapshot Score, DateTime UpdatedAt)> _scores = new();

    public IReadOnlyList<string> MatchIds => _scores.Keys.ToList();

    public void Set(LiveScoreSnapshot score) => _scores[score.MatchId] = (score, DateTime.UtcNow);

    public LiveScoreSnapshot? Get(string matchId) =>
        _scores.TryGetValue(matchId, out var entry) ? entry.Score.After(DateTime.UtcNow - entry.UpdatedAt) : null;

    public void Remove(string matchId) => _scores.TryRemove(matchId, out _);
}
