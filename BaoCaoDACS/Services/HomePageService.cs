using System.Globalization;
using BaoCaoDACS.Models;
using Microsoft.EntityFrameworkCore;

namespace BaoCaoDACS.Services;

public sealed record HomeTournamentItem(
    int Id,
    string Name,
    DateTime StartDate,
    DateTime EndDate,
    string Location,
    string CompetitionType,
    string Status,
    string ImageUrl,
    int ParticipantCount,
    string CapacityText,
    int Fee);

public sealed record HomeUpcomingMatchItem(
    string MatchId,
    DateTime Date,
    string Round,
    string Mat,
    string? WeightClass,
    string TournamentName,
    string BlueName,
    string BlueClub,
    string RedName,
    string RedClub,
    bool IsLive);

public sealed record HomeResultItem(
    string MatchId,
    DateTime Date,
    string TournamentName,
    string Round,
    string BlueName,
    string RedName,
    float? BlueScore,
    float? RedScore,
    string? WinnerSide,
    string? WinnerName);

public sealed record HomeTotals(
    int Tournaments,
    int Athletes,
    int Matches);

public sealed record HomePageViewModel(
    DateTime GeneratedAtVietnam,
    IReadOnlyList<HomeTournamentItem> Tournaments,
    IReadOnlyList<HomeUpcomingMatchItem> UpcomingMatches,
    IReadOnlyList<HomeResultItem> LatestResults,
    HomeTotals Totals);

public interface IHomePageService
{
    Task<HomePageViewModel> GetAsync(CancellationToken ct = default);
}

public sealed class HomePageService(
    AppDbContext _context,
    LiveScoreStore? _liveStore = null) : IHomePageService
{
    public const string DefaultTournamentImage = "/images/giai-dau-vo-thuat-viet-nam-5.jpg";

    public async Task<HomePageViewModel> GetAsync(CancellationToken ct = default)
    {
        var now = GetVietnamNow();
        var today = now.Date;
        var cutoff = now.AddMonths(-1);

        var tournaments = await LoadTournamentsAsync(cutoff, ct);
        var upcomingMatches = await LoadUpcomingMatchesAsync(today, ct);
        var latestResults = await LoadLatestResultsAsync(ct);

        var totalTournaments = await _context.Tournaments.AsNoTracking().CountAsync(ct);
        var totalAthletes = await _context.Participants.AsNoTracking().CountAsync(ct);
        var totalMatches = await _context.match.AsNoTracking().CountAsync(ct);

        return new HomePageViewModel(
            now,
            tournaments,
            upcomingMatches,
            latestResults,
            new HomeTotals(totalTournaments, totalAthletes, totalMatches));
    }

    public static DateTime? GetCountdownTarget(string status, DateTime startDate, DateTime endDate)
    {
        if (string.Equals(status, "Upcoming", StringComparison.OrdinalIgnoreCase))
            return startDate;

        if (string.Equals(status, "Ongoing", StringComparison.OrdinalIgnoreCase))
            return endDate.TimeOfDay == TimeSpan.Zero
                ? endDate.Date.AddDays(1).AddSeconds(-1)
                : endDate;

        return null;
    }

    public static string? FormatCountdownIso(string status, DateTime startDate, DateTime endDate)
    {
        var target = GetCountdownTarget(status, startDate, endDate);
        return target?.ToString("yyyy-MM-ddTHH:mm:ss+07:00", CultureInfo.InvariantCulture);
    }

    public static string? FormatCountdownText(string status, DateTime startDate, DateTime endDate, DateTime nowVietnam)
    {
        var target = GetCountdownTarget(status, startDate, endDate);
        if (target == null)
            return null;

        var diff = target.Value - nowVietnam;
        var isUpcoming = string.Equals(status, "Upcoming", StringComparison.OrdinalIgnoreCase);

        if (diff <= TimeSpan.Zero)
            return isUpcoming ? "Sắp bắt đầu" : "Sắp kết thúc";

        var totalMinutes = (int)Math.Floor(diff.TotalMinutes);
        var days = totalMinutes / 1440;
        var hours = (totalMinutes % 1440) / 60;
        var minutes = totalMinutes % 60;
        var prefix = isUpcoming ? "Còn" : "Kết thúc sau";

        if (days >= 1)
            return hours > 0 ? $"{prefix} {days} ngày {hours} giờ" : $"{prefix} {days} ngày";

        if (hours >= 1)
            return minutes > 0 ? $"{prefix} {hours} giờ {minutes} phút" : $"{prefix} {hours} giờ";

        return $"{prefix} {Math.Max(1, minutes)} phút";
    }

    private async Task<IReadOnlyList<HomeTournamentItem>> LoadTournamentsAsync(DateTime cutoff, CancellationToken ct)
    {
        var rawTournaments = await _context.Tournaments
            .AsNoTracking()
            .Where(t => t.EndDate >= cutoff)
            .OrderBy(t => t.Status == "Ongoing" ? 0
                : t.Status == "Upcoming" ? 1
                : t.Status == "Completed" ? 2
                : 3)
            .ThenBy(t => t.StartDate)
            .ThenBy(t => t.TournamentID)
            .Take(6)
            .Select(t => new
            {
                t.TournamentID,
                t.Name,
                t.StartDate,
                t.EndDate,
                t.Location,
                CompetitionType = t.LoaiHinhThiDau != null ? t.LoaiHinhThiDau.Name : t.HinhThucThiDau,
                t.Status,
                t.ImageUrl,
                t.QuyMoiaiDa,
                t.Phithamgia
            })
            .ToListAsync(ct);

        if (rawTournaments.Count == 0)
            return [];

        var tournamentIds = rawTournaments.Select(t => t.TournamentID).ToList();

        var countRows = await _context.Participants
            .AsNoTracking()
            .Where(p => p.TournamentID.HasValue && tournamentIds.Contains(p.TournamentID.Value))
            .GroupBy(p => p.TournamentID)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToListAsync(ct);

        var participantCounts = countRows
            .Where(x => x.Key.HasValue)
            .ToDictionary(x => x.Key!.Value, x => x.Count);

        return rawTournaments
            .Select(t => new HomeTournamentItem(
                t.TournamentID,
                t.Name ?? string.Empty,
                t.StartDate,
                t.EndDate,
                t.Location ?? string.Empty,
                t.CompetitionType ?? string.Empty,
                t.Status ?? "Upcoming",
                string.IsNullOrWhiteSpace(t.ImageUrl) ? DefaultTournamentImage : t.ImageUrl,
                participantCounts.GetValueOrDefault(t.TournamentID, 0),
                t.QuyMoiaiDa ?? string.Empty,
                t.Phithamgia))
            .ToList();
    }

    private async Task<IReadOnlyList<HomeUpcomingMatchItem>> LoadUpcomingMatchesAsync(DateTime today, CancellationToken ct)
    {
        var matches = await _context.match
            .AsNoTracking()
            .Where(m => (m.trangthai == null || m.trangthai != 1)
                && m.Date >= today
                && m.Participants.Any(p => p.Slot == MatchParticipantSlot.Blue)
                && m.Participants.Any(p => p.Slot == MatchParticipantSlot.Red))
            .OrderBy(m => m.Date)
            .ThenBy(m => m.MatchId)
            .Take(5)
            .Select(m => new
            {
                m.MatchId,
                m.Date,
                m.Vongdau,
                m.SanDau,
                m.Hangcan,
                TournamentName = m.Tournament != null ? m.Tournament.Name : ""
            })
            .ToListAsync(ct);

        if (matches.Count == 0)
            return [];

        var matchIds = matches.Select(m => m.MatchId).ToList();
        var corners = await _context.MatchParticipants
            .AsNoTracking()
            .Where(mp => matchIds.Contains(mp.MatchId)
                && (mp.Slot == MatchParticipantSlot.Blue || mp.Slot == MatchParticipantSlot.Red))
            .Select(mp => new
            {
                mp.MatchId,
                mp.Slot,
                FullName = mp.Participant != null ? mp.Participant.FullName : "",
                Club = mp.Participant != null ? mp.Participant.Club : ""
            })
            .ToListAsync(ct);

        var cornersByMatch = corners.ToLookup(c => c.MatchId);

        var items = new List<HomeUpcomingMatchItem>(matches.Count);
        foreach (var match in matches)
        {
            var matchCorners = cornersByMatch[match.MatchId];
            var blue = matchCorners.FirstOrDefault(c => c.Slot == MatchParticipantSlot.Blue);
            var red = matchCorners.FirstOrDefault(c => c.Slot == MatchParticipantSlot.Red);
            if (blue == null || red == null)
                continue;

            var isLive = _liveStore?.Get(match.MatchId) is { Finished: false };

            items.Add(new HomeUpcomingMatchItem(
                match.MatchId,
                match.Date,
                match.Vongdau ?? string.Empty,
                match.SanDau ?? string.Empty,
                match.Hangcan,
                match.TournamentName ?? string.Empty,
                blue.FullName ?? string.Empty,
                blue.Club ?? string.Empty,
                red.FullName ?? string.Empty,
                red.Club ?? string.Empty,
                isLive));
        }

        return items;
    }

    private async Task<IReadOnlyList<HomeResultItem>> LoadLatestResultsAsync(CancellationToken ct)
    {
        var finishedMatches = await _context.match
            .AsNoTracking()
            .Where(m => m.trangthai == 1 && m.Socre.Count() == 2)
            .OrderByDescending(m => m.Date)
            .ThenByDescending(m => m.MatchId)
            .Take(4)
            .Select(m => new
            {
                m.MatchId,
                m.Date,
                m.Vongdau,
                TournamentName = m.Tournament != null ? m.Tournament.Name : ""
            })
            .ToListAsync(ct);

        if (finishedMatches.Count == 0)
            return [];

        var matchIds = finishedMatches.Select(m => m.MatchId).ToList();

        var scoreRows = await _context.socre
            .AsNoTracking()
            .Where(s => matchIds.Contains(s.MatchId))
            .Select(s => new
            {
                s.MatchId,
                s.ScoreId,
                s.ParticipantId,
                FullName = s.participant != null ? s.participant.FullName : "",
                s.Diem,
                s.Kq
            })
            .ToListAsync(ct);

        var slotRows = await _context.MatchParticipants
            .AsNoTracking()
            .Where(mp => matchIds.Contains(mp.MatchId))
            .Select(mp => new { mp.MatchId, mp.ParticipantId, mp.Slot })
            .ToListAsync(ct);

        var scoresByMatch = scoreRows.ToLookup(s => s.MatchId);
        var slotLookup = slotRows
            .GroupBy(x => (x.MatchId, x.ParticipantId))
            .ToDictionary(g => g.Key, g => g.First().Slot);

        var results = new List<HomeResultItem>(finishedMatches.Count);
        foreach (var match in finishedMatches)
        {
            var ordered = scoresByMatch[match.MatchId]
                .OrderBy(s => slotLookup.TryGetValue((match.MatchId, s.ParticipantId), out var slot)
                    ? (int)slot
                    : int.MaxValue)
                .ThenBy(s => s.ScoreId)
                .ToList();

            if (ordered.Count < 2)
                continue;

            var blue = ordered[0];
            var red = ordered[1];
            string? winnerSide = blue.Kq == 1 ? "blue" : red.Kq == 1 ? "red" : null;
            string? winnerName = winnerSide == "blue"
                ? blue.FullName
                : winnerSide == "red"
                    ? red.FullName
                    : null;

            results.Add(new HomeResultItem(
                match.MatchId,
                match.Date,
                match.TournamentName ?? string.Empty,
                match.Vongdau ?? string.Empty,
                blue.FullName ?? string.Empty,
                red.FullName ?? string.Empty,
                blue.Diem,
                red.Diem,
                winnerSide,
                winnerName));
        }

        return results;
    }

    private static DateTime GetVietnamNow()
    {
        foreach (var timeZoneId in new[] { "Asia/Ho_Chi_Minh", "SE Asia Standard Time" })
        {
            try
            {
                var timeZone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
                return TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, timeZone);
            }
            catch (TimeZoneNotFoundException)
            {
            }
            catch (InvalidTimeZoneException)
            {
            }
        }

        return DateTime.UtcNow.AddHours(7);
    }
}
