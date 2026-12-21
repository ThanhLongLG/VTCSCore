using System.Data;
using BaoCaoDACS.Controllers;
using BaoCaoDACS.Models;
using BaoCaoDACS.Reponsitory;
using Microsoft.EntityFrameworkCore;

namespace BaoCaoDACS.Services;

public sealed record ScoringResult(string? Error = null, bool IsFuture = false, int? ScoreId = null);

public interface IScoringService
{
    Task<(bool Found, string? Warning)> CheckDateAsync(string matchId);
    Task<object?> GetMatchAsync(string matchId);
    Task<List<object>> GetParticipantsAsync(string matchId);
    Task<ScoringResult> SubmitMatchAsync(Scoreupdate scoreData);
    Task<ScoringResult> SubmitPerformanceAsync(PerformanceScoreDto performanceData);
}

public sealed class ScoringService(
    AppDbContext _context,
    IRankingService _rankingService,
    IBracketProgressionService _bracketProgressionService,
    ILogger<HomeController> _logger) : IScoringService
{
    public async Task<(bool Found, string? Warning)> CheckDateAsync(string matchId)
    {
        var match = await _context.match
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.MatchId == matchId);

        if (match == null)
            return (false, null);

        if (match.Date.Date > GetVietnamToday())
            return (true, $"Trận {match.MatchId} chỉ được chấm điểm từ ngày {match.Date:dd/MM/yyyy}.");

        return (true, null);
    }

    public async Task<object?> GetMatchAsync(string matchId)
    {
        return await _context.match.AsNoTracking()
            .Where(m => m.MatchId == matchId)
            .Select(t => new
            {
                MatchId = t.MatchId,
                Vongdau = t.Vongdau,
                Date = t.Date.ToString("dd/MM/yyyy HH:mm"),
                SanDau = t.SanDau,
                Trongtai = t.Trongtai,
                Hangcan = t.Hangcan,
                LoaiHinhThiDau = t.LoaiHinhThiDau,
                Tournament = t.TournamentID,
                Scores = t.Socre.Select(s => new
                {
                    s.ParticipantId,
                    s.Diem,
                    s.Kq,
                    s.KietQua,
                    s.Danhgia,
                    ParticipantName = s.participant.FullName
                }).ToList()
            })
            .FirstOrDefaultAsync();
    }

    public async Task<List<object>> GetParticipantsAsync(string matchId)
    {
        var scores = await _context.socre.AsNoTracking()
            .Where(s => s.MatchId == matchId)
            .Include(s => s.participant)
            .Include(s => s.match)
            .ThenInclude(m => m.Tournament)
            .ToListAsync();

        var participants = new List<object>();
        foreach (var s in scores)
        {
            participants.Add(new
            {
                ParticipantId = s.participant.ParticipantID,
                Matchid = s.match.MatchId,
                trangthai = s.match.trangthai,
                HoTen = s.participant.FullName,
                Clb = s.participant.Club,
                Tuoi = s.participant.tuoi,
                CanNang = s.participant.CanNang,
                ChieuCao = s.participant.ChieuCao,
                Giadau = s.match.Tournament?.Name,
                SoTranThang = await CalculateWinsAsync(s.participant.ParticipantID),
                SoTranThua = await CalculateLossesAsync(s.participant.ParticipantID)
            });
        }
        return participants;
    }

    private async Task<int> CalculateWinsAsync(string participantId)
    {
        return await _context.socre
            .CountAsync(s => s.ParticipantId == participantId && s.Kq == 1);
    }

    private async Task<int> CalculateLossesAsync(string participantId)
    {
        return await _context.socre
            .CountAsync(s => s.ParticipantId == participantId && s.Kq == 0);
    }

    public async Task<ScoringResult> SubmitMatchAsync(Scoreupdate scoreData)
    {
        var match = await _context.match
            .FirstOrDefaultAsync(p => p.MatchId == scoreData.MatchId);

        if (match == null)
        {
            return new ScoringResult(Error: "Không tìm thấy thông tin Trận đấu");
        }

        if (match.Date.Date > GetVietnamToday())
        {
            return new ScoringResult(Error: $"Trận đấu chỉ được chấm điểm từ ngày {match.Date:dd/MM/yyyy}.", IsFuture: true);
        }

        float blueScoreValue = float.TryParse(scoreData.BlueScore, out float blueScore)
            ? blueScore
            : 0;
        float redScoreValue = float.TryParse(scoreData.RedScore, out float redScore)
            ? redScore
            : 0;

        string kietQua1 = DetermineResultText(blueScoreValue, redScoreValue);
        byte kq1 = DetermineResultByte(blueScoreValue, redScoreValue);
        string kietQua2 = DetermineResultText(redScoreValue, blueScoreValue);
        byte kq2 = DetermineResultByte(redScoreValue, blueScoreValue);

        await using var transaction = await _context.Database
            .BeginTransactionAsync(IsolationLevel.Serializable);

        var socre = await _context.socre
           .FirstOrDefaultAsync(p =>
               p.ParticipantId == scoreData.BlueParticipantId &&
               p.MatchId == scoreData.MatchId);

        if (socre == null)
        {
            return new ScoringResult(Error: "Không tìm thấy thông tin Kết quả");
        }
        else
        {
            socre.Diem = blueScoreValue;
            socre.Kq = kq1;
            socre.KietQua = kietQua1;
            socre.Danhgia = scoreData.BlueCautions.ToString();
        }

        var socre2 = await _context.socre
          .FirstOrDefaultAsync(p =>
              p.ParticipantId == scoreData.RedParticipantId &&
              p.MatchId == scoreData.MatchId);

        if (socre2 == null)
        {
            return new ScoringResult(Error: "Không tìm thấy thông tin Kết quả");
        }
        else
        {
            socre2.Diem = redScoreValue;
            socre2.Kq = kq2;
            socre2.KietQua = kietQua2;
            socre2.Danhgia = scoreData.BlueCautions.ToString();
        }
        match.trangthai = 1;

        await _context.SaveChangesAsync();

        _logger.LogInformation($"Đã lưu kết quả trận đấu {scoreData.MatchId}. " +
            $"Xanh: {blueScoreValue}, Đỏ: {redScoreValue}");

        await _bracketProgressionService.AdvanceWinnerAsync(scoreData.MatchId);
        await _context.SaveChangesAsync();
        await _rankingService.UpdateAfterMatchAsync(scoreData.MatchId);
        await transaction.CommitAsync();

        return new ScoringResult();
    }

    private string DetermineResultText(float blueScore, float redScore)
    {
        if (blueScore > redScore) return "Thắng";
        else return "Thua";
    }

    private byte DetermineResultByte(float blueScore, float redScore)
    {
        if (blueScore > redScore) return 1;
        return 0;
    }

    public async Task<ScoringResult> SubmitPerformanceAsync(PerformanceScoreDto performanceData)
    {
        var match = await _context.match
            .FirstOrDefaultAsync(p => p.MatchId == performanceData.MatchId);

        if (match == null)
        {
            return new ScoringResult(Error: "Không tìm thấy thông tin Trận đấu");
        }

        if (match.Date.Date > GetVietnamToday())
        {
            return new ScoringResult(Error: $"Trận đấu chỉ được chấm điểm từ ngày {match.Date:dd/MM/yyyy}.", IsFuture: true);
        }

        var socre = await _context.socre
            .FirstOrDefaultAsync(s =>
                s.ParticipantId == performanceData.ParticipantId &&
                s.MatchId == performanceData.MatchId);

        if (socre == null)
        {
            return new ScoringResult(Error: "Không tìm thấy thông tin vận động viên");
        }
        if (performanceData.loaitructiep != null)
        {
            socre.Diem = 0;
        }
        else
        {
            socre.Diem = performanceData.FinalScore;
        }

        socre.Danhgia = performanceData.Danhgia;

        socre.Kq = null;

        match.trangthai = 1;
        await _context.SaveChangesAsync();

        return new ScoringResult(ScoreId: socre.ScoreId);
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
