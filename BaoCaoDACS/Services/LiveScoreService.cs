using BaoCaoDACS.Hubs;
using BaoCaoDACS.Models;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace BaoCaoDACS.Services;

/// <summary>One combat match as shown to viewers. Score is null until the referee starts.</summary>
public sealed record LiveMatchViewModel(
    string MatchId, string? Tournament, string Round, string Court, string? WeightClass, DateTime Date,
    string BlueName, string BlueClub, string RedName, string RedClub, LiveScoreSnapshot? Score);

public interface ILiveScoreService
{
    /// <summary>Today's combat matches and any other match being scored right now.</summary>
    Task<IReadOnlyList<LiveMatchViewModel>> ListAsync();

    Task<LiveMatchViewModel?> GetAsync(string matchId);

    /// <summary>Sends a score change to viewers. Returns an error message when the match cannot be scored.</summary>
    Task<string?> PublishAsync(LiveScoreUpdate update);

    /// <summary>Sends the stored final result to viewers. Never throws: the result is already saved.</summary>
    Task FinishAsync(string matchId);
}

public sealed class LiveScoreService(
    AppDbContext _context,
    LiveScoreStore _store,
    IHubContext<LiveScoreHub> _hub,
    ILogger<LiveScoreService> _logger) : ILiveScoreService
{
    private static DateTime VietnamToday => DateTime.UtcNow.AddHours(7).Date;

    public async Task<IReadOnlyList<LiveMatchViewModel>> ListAsync()
    {
        var today = VietnamToday;
        var tomorrow = today.AddDays(1);
        var live = _store.MatchIds;
        var matches = await Matches()
            .Where(m => (m.Date >= today && m.Date < tomorrow) || live.Contains(m.MatchId))
            .ToListAsync();

        // Trận đang đấu lên đầu, rồi tới trận sắp đấu, trận đã xong ở cuối.
        return matches.Select(ToViewModel).OfType<LiveMatchViewModel>()
            .OrderBy(m => m.Score switch { null => 1, { Finished: true } => 2, _ => 0 })
            .ThenBy(m => m.Date)
            .ToList();
    }

    public async Task<LiveMatchViewModel?> GetAsync(string matchId)
    {
        var match = await Matches().FirstOrDefaultAsync(m => m.MatchId == matchId);
        return match == null ? null : ToViewModel(match);
    }

    public async Task<string?> PublishAsync(LiveScoreUpdate update)
    {
        var match = await _context.match.AsNoTracking()
            .Where(m => m.MatchId == update.MatchId)
            .Select(m => new { m.MatchId, m.trangthai, m.Date })
            .FirstOrDefaultAsync();

        if (match == null)
            return "Không tìm thấy trận đấu.";
        if (match.trangthai == 1)
            return "Trận đấu đã có kết quả.";
        if (match.Date.Date > VietnamToday)
            return $"Trận đấu chỉ được chấm điểm từ ngày {match.Date:dd/MM/yyyy}.";

        var score = new LiveScoreSnapshot(
            match.MatchId,
            Math.Clamp(update.BlueScore, 0, 999), Math.Clamp(update.RedScore, 0, 999),
            Math.Clamp(update.BlueCautions, 0, 99), Math.Clamp(update.RedCautions, 0, 99),
            Math.Clamp(update.RemainingSeconds, 0, 3600), update.TimerRunning);
        _store.Set(score);
        await BroadcastAsync(score);
        return null;
    }

    public async Task FinishAsync(string matchId)
    {
        try
        {
            _store.Remove(matchId);
            if ((await GetAsync(matchId))?.Score is { Finished: true } score)
                await BroadcastAsync(score);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Cannot send the final score of match {MatchId} to viewers", matchId);
        }
    }

    private Task BroadcastAsync(LiveScoreSnapshot score) =>
        _hub.Clients.Groups(LiveScoreHub.MatchGroup(score.MatchId), LiveScoreHub.AllMatchesGroup)
            .SendAsync(LiveScoreHub.ScoreEvent, score);

    private IQueryable<Match> Matches() => _context.match.AsNoTracking()
        .Include(m => m.LoaiHinhThiDau)
        .Include(m => m.Tournament)
        .Include(m => m.Participants)
        .Include(m => m.Socre).ThenInclude(s => s.participant);

    /// <summary>Returns null for matches without a blue and a red corner.</summary>
    private LiveMatchViewModel? ToViewModel(Match match)
    {
        if (!string.Equals(match.LoaiHinhThiDau?.Name, "Đối Kháng", StringComparison.OrdinalIgnoreCase))
            return null;

        // Cùng thứ tự với trang chấm điểm (ScoringService.GetParticipantsAsync): Xanh trước, Đỏ sau.
        var corners = match.Socre
            .OrderBy(s => match.Participants.FirstOrDefault(p => p.ParticipantId == s.ParticipantId)?.Slot)
            .ThenBy(s => s.ScoreId)
            .ToList();
        if (corners.Count != 2)
            return null;

        var (blue, red) = (corners[0], corners[1]);
        // Kết quả đã lưu luôn được ưu tiên hơn điểm tạm trong bộ nhớ.
        var score = match.trangthai == 1
            ? new LiveScoreSnapshot(match.MatchId, blue.Diem ?? 0, red.Diem ?? 0,
                Cautions(blue), Cautions(red), 0, false, true,
                blue.Kq == 1 ? "blue" : red.Kq == 1 ? "red" : null)
            : _store.Get(match.MatchId);

        return new LiveMatchViewModel(match.MatchId, match.Tournament?.Name, match.Vongdau, match.SanDau,
            match.Hangcan, match.Date, blue.participant.FullName, blue.participant.Club,
            red.participant.FullName, red.participant.Club, score);
    }

    private static int Cautions(Socre score) => int.TryParse(score.Danhgia, out var count) ? count : 0;
}
