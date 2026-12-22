using System.Data;
using BaoCaoDACS.Controllers;
using BaoCaoDACS.Models;
using BaoCaoDACS.Reponsitory;
using Microsoft.EntityFrameworkCore;

namespace BaoCaoDACS.Services;

public sealed record ScoringResult(string? Error = null, bool IsFuture = false, int? ScoreId = null, bool IsInvalid = false);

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
            // Xanh trước, Đỏ sau theo vị trí trong nhánh; trận tạo tay không có vị trí thì theo thứ tự thêm.
            .OrderBy(s => _context.MatchParticipants
                .Where(p => p.MatchId == s.MatchId && p.ParticipantId == s.ParticipantId)
                .Select(p => (int?)p.Slot)
                .FirstOrDefault())
            .ThenBy(s => s.ScoreId)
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

        var (blueWins, winnerError) = ResolveWinner(blueScoreValue, redScoreValue, scoreData.Result, scoreData.Winner);
        if (winnerError != null)
            return new ScoringResult(Error: winnerError, IsInvalid: true);

        await using var transaction = await _context.Database
            .BeginTransactionAsync(IsolationLevel.Serializable);

        var scores = await _context.socre
            .Where(s => s.MatchId == scoreData.MatchId)
            .ToListAsync();
        var blue = scores.FirstOrDefault(s => s.ParticipantId == scoreData.BlueParticipantId);
        var red = scores.FirstOrDefault(s => s.ParticipantId == scoreData.RedParticipantId);

        if (blue == null || red == null || blue == red)
            return new ScoringResult(Error: "Không tìm thấy thông tin Kết quả");

        if (scores.Any(s => s.Kq == 1))
            return new ScoringResult(
                Error: "Trận đấu đã có kết quả. Quản trị viên có thể sửa tại trang quản lý kết quả.",
                IsInvalid: true);

        ApplyResult(blue, blueScoreValue, blueWins, scoreData.Result, scoreData.BlueCautions);
        ApplyResult(red, redScoreValue, !blueWins, scoreData.Result, scoreData.RedCautions);
        match.trangthai = 1;

        await _context.SaveChangesAsync();

        _logger.LogInformation(
            "Đã lưu kết quả trận đấu {MatchId}. Xanh: {BlueScore}, Đỏ: {RedScore}, thắng: {Winner}",
            scoreData.MatchId, blueScoreValue, redScoreValue, blueWins ? "Xanh" : "Đỏ");

        await _bracketProgressionService.AdvanceWinnerAsync(scoreData.MatchId);
        await _context.SaveChangesAsync();
        await _rankingService.UpdateAfterMatchAsync(scoreData.MatchId);
        await transaction.CommitAsync();

        return new ScoringResult();
    }

    // Điểm chỉ quyết định khi trận kết thúc bằng tính điểm và hai bên không bằng nhau.
    // Mọi trường hợp khác (hòa, KO, bỏ cuộc, truất quyền...) phải do trọng tài chỉ định.
    internal static (bool BlueWins, string? Error) ResolveWinner(
        float blueScore, float redScore, string? method, string? winner)
    {
        bool? chosen = winner?.Trim().ToLowerInvariant() switch
        {
            "blue" => true,
            "red" => false,
            _ => null
        };

        if (IsDecidedByScore(method) && blueScore != redScore)
        {
            var blueWins = blueScore > redScore;
            return chosen.HasValue && chosen != blueWins
                ? (false, "Người thắng được chọn không khớp với điểm số.")
                : (blueWins, null);
        }

        return chosen.HasValue
            ? (chosen.Value, null)
            : (false, "Vui lòng chọn người thắng khi điểm bằng nhau hoặc trận không kết thúc bằng tính điểm.");
    }

    private static bool IsDecidedByScore(string? method) =>
        string.IsNullOrWhiteSpace(method) || method.Equals("SCORING", StringComparison.OrdinalIgnoreCase);

    private static void ApplyResult(Socre score, float points, bool wins, string? method, int cautions)
    {
        var text = wins ? "Thắng" : "Thua";
        score.Diem = points;
        score.Kq = (byte)(wins ? 1 : 0);
        score.KietQua = IsDecidedByScore(method) ? text : $"{text} ({method})";
        score.Danhgia = cautions.ToString();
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
