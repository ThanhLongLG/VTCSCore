using BaoCaoDACS.Models;
using BaoCaoDACS.Reponsitory;
using Microsoft.EntityFrameworkCore;

namespace BaoCaoDACS.Services;

public interface IScheduleService
{
    Task<(DateTime Today, List<Match> Matches, Dictionary<string, float> WinRates)> GetScheduleAsync();
    Task<IReadOnlyList<object>> GetMatchesAsync();
    Task<IReadOnlyList<object>> GetTopScoresAsync();
}

public sealed class ScheduleService(
    AppDbContext _context,
    IMatchPredictionService _predictService) : IScheduleService
{
    public async Task<(DateTime Today, List<Match> Matches, Dictionary<string, float> WinRates)> GetScheduleAsync()
    {
        var today = GetVietnamToday();
        var recentCutoff = today.AddDays(-14);
        var matches = await _context.match.AsNoTracking()
            .AsSplitQuery()
            .Include(m => m.Participants).ThenInclude(p => p.Participant)
            .Include(m => m.Tournament)
            .Include(m => m.LoaiHinhThiDau)
            .Include(m => m.Socre).ThenInclude(s => s.participant)
            .Where(m => m.trangthai != 1 || m.Date >= recentCutoff)
            .Where(BracketMatches.IsContested)
            .OrderBy(m => m.Date)
            .ToListAsync();

        var predictable = new List<(Match Match, Participant A, Participant B)>();

        foreach (var match in matches)
        {
            if (match.trangthai == 1) continue;
            if (match.Socre == null || match.Socre.Count < 2) continue;

            var scores = match.Socre.OrderBy(s => s.ParticipantId).ToList();

            var pA = scores[0].participant;
            var pB = scores[1].participant;
            if (pA == null || pB == null) continue;

            predictable.Add((match, pA, pB));
        }

        var rankings = await _predictService.GetRankingsAsync(predictable.SelectMany(m => new[]
        {
            (m.A.UserId, m.Match.TournamentID),
            (m.B.UserId, m.Match.TournamentID)
        }));

        var result = new List<MatchScheduleVM>();
        foreach (var (match, pA, pB) in predictable)
        {
            var ratingA = RatingAtMatch(rankings, pA.UserId, match);
            var ratingB = RatingAtMatch(rankings, pB.UserId, match);

            var input = new MatchTrainingSample
            {
                FighterA_Weight = pA.CanNang ?? 0,
                FighterA_Height = pA.ChieuCao ?? 0,
                FighterA_Age = pA.tuoi ?? 0,

                FighterB_Weight = pB.CanNang ?? 0,
                FighterB_Height = pB.ChieuCao ?? 0,
                FighterB_Age = pB.tuoi ?? 0,

                FighterA_Rating = ratingA,
                FighterB_Rating = ratingB,
                RatingDiff = ratingA - ratingB,

                DiffWeight = (pA.CanNang ?? 0) - (pB.CanNang ?? 0),
                DiffHeight = (pA.ChieuCao ?? 0) - (pB.ChieuCao ?? 0),
                DiffAge = (pA.tuoi ?? 0) - (pB.tuoi ?? 0),

                LoaiHinhThiDauId = match.LoaiHinhThiDauId,
                HangCan = match.Hangcan ?? "",
                VongDau = match.Vongdau ?? ""
            };

            var winRateA = _predictService.PredictWinRate(input);

            result.Add(new MatchScheduleVM
            {
                MatchId = match.MatchId,
                FighterAWinPercent = winRateA
            });
        }
        return (today, matches, result.ToDictionary(x => x.MatchId, x => x.FighterAWinPercent));
    }

    private static float RatingAtMatch(
        IReadOnlyDictionary<(string UserId, int TournamentId), TournamentRanking> rankings,
        string? userId, Match match)
    {
        return !string.IsNullOrWhiteSpace(userId) && match.TournamentID is int tournamentId
            && rankings.TryGetValue((userId, tournamentId), out var ranking)
            && ranking.UpdatedAt <= match.Date
            ? ranking.Rating : 1000f;
    }

    public async Task<IReadOnlyList<object>> GetMatchesAsync()
    {
        var vietnamToday = GetVietnamToday();

        var matches = await _context.match
            .Include(m => m.LoaiHinhThiDau)
            .Include(m => m.Tournament)
            .Include(m => m.Socre)
            .Where(m => m.trangthai != 1 && m.Date.Date <= vietnamToday)
            .AsNoTracking()
            .Select(m => new
            {
                m.MatchId,
                m.Vongdau,
                m.SanDau,
                m.Hangcan,
                m.Trongtai,
                m.trangthai,
                Date = m.Date.ToString("HH:mm - dd/MM/yyyy"),
                LoaiHinhThiDau = m.LoaiHinhThiDau != null ? m.LoaiHinhThiDau.Name : "",
                TournamentName = m.Tournament != null ? m.Tournament.Name : "",
                Participants = m.Socre.Select(s => new {
                    s.ParticipantId,
                    s.Diem,
                    s.Kq,
                    s.KietQua
                }).ToList()
            })
            .ToListAsync();
        return matches;
    }

    public async Task<IReadOnlyList<object>> GetTopScoresAsync()
    {
        var topScores = await _context.socre.AsNoTracking()
            .Include(s => s.participant)
            .Include(s => s.match)
                .ThenInclude(m => m.Tournament)
            .Where(s => s.Diem != null)
            .OrderByDescending(s => s.match.Date)
            .ThenByDescending(s => s.Diem)
            .Take(4)
            .Select(s => new
            {
                Giai = s.match.Tournament != null ? s.match.Tournament.Name : "",
                VanDongVien = s.participant.FullName,
                LoaiHinhThiDau = s.match.LoaiHinhThiDau.Name,
                CLB = s.participant.Club,
                Diem = s.Diem,
                NgayDau = s.match.Date.ToString("dd/MM/yyyy")
            })
            .ToListAsync();
        return topScores;
    }

    private static DateTime GetVietnamToday()
    {
        foreach (var timeZoneId in new[] { "Asia/Ho_Chi_Minh", "SE Asia Standard Time" })
        {
            try
            {
                var timeZone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
                return TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, timeZone).Date;
            }
            catch (TimeZoneNotFoundException)
            {
            }
            catch (InvalidTimeZoneException)
            {
            }
        }

        return DateTime.UtcNow.AddHours(7).Date;
    }
}
