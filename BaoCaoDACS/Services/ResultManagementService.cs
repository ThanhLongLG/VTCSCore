using BaoCaoDACS.Areas.Admin.Models;
using BAO_CAO.Areas.Admin.Controllers;
using BaoCaoDACS.Models;
using BaoCaoDACS.Reponsitory;
using Microsoft.EntityFrameworkCore;

namespace BaoCaoDACS.Services;

public interface IResultManagementService
{
    Task<(ResultAdminIndexViewModel Model, PaginationModel Pagination, int TotalCount)> GetIndexAsync(string? searchString, int page);
    Task<List<Socre>> GetResultsAsync(int? tournamentId, string? searchString);
    Task<(bool Found, string? Error)> UpdateAsync(int id, Socre score);
    Task<string?> DeleteAsync(int id);
    Task<(List<OpponentSuggestionDto>? Suggestions, string? Error)> SuggestAsync(string matchId, string firstParticipantId, int take);
    Task<Match?> FindMatchAsync(string matchId);
    Task<List<string>> GetParticipantIdsAsync(string matchId);
    Task<(List<(string Key, string Message)> Errors, bool NeedsOpponent)> AddAsync(Socre score, bool valid);
}

public sealed class ResultManagementService(
    AppDbContext _context,
    IKetquareponsitory _ketquareponsitory,
    IRankingService _rankingService,
    IBracketProgressionService _progression,
    ILogger<KetQuaController> _logger) : IResultManagementService
{
    public async Task<(ResultAdminIndexViewModel Model, PaginationModel Pagination, int TotalCount)> GetIndexAsync(string? searchString, int page)
    {
        var keyword = searchString?.Trim();
        var query = _context.socre.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            query = query.Where(score =>
                score.participant.FullName.Contains(keyword) ||
                score.MatchId.Contains(keyword) ||
                (score.match.Tournament != null &&
                 score.match.Tournament.Name.Contains(keyword)));
        }

        var result = await query
            .GroupBy(score => new
            {
                score.match.TournamentID,
                TournamentName = score.match.Tournament != null
                    ? score.match.Tournament.Name
                    : "Chưa gắn giải đấu"
            })
            .Select(group => new ResultTournamentGroupViewModel
            {
                TournamentId = group.Key.TournamentID,
                TournamentName = group.Key.TournamentName,
                ResultCount = group.Count()
            })
            .OrderBy(group => group.TournamentId == null)
            .ThenBy(group => group.TournamentName)
            .ThenBy(group => group.TournamentId)
            .ToPagedResultAsync(page, 10);
        var model = new ResultAdminIndexViewModel
        {
            SearchValue = keyword,
            TotalResults = await query.CountAsync(),
            TournamentGroups = result.Items
        };
        return (model, result.Pagination(nameof(searchString), searchString), result.TotalCount);
    }

    public async Task<List<Socre>> GetResultsAsync(int? tournamentId, string? searchString)
    {
        var keyword = searchString?.Trim();
        var query = _context.socre
            .AsNoTracking()
            .Include(score => score.participant)
            .Include(score => score.match)
                .ThenInclude(match => match.LoaiHinhThiDau)
            .Where(score => score.match.TournamentID == tournamentId);

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            query = query.Where(score =>
                score.participant.FullName.Contains(keyword) ||
                score.MatchId.Contains(keyword) ||
                (score.match.Tournament != null &&
                 score.match.Tournament.Name.Contains(keyword)));
        }

        return await query
            .OrderBy(score => score.match.Date)
            .ThenBy(score => score.MatchId)
            .ThenBy(score => score.participant.FullName)
            .ThenBy(score => score.ScoreId)
            .ToListAsync();
    }

    public async Task<(bool Found, string? Error)> UpdateAsync(int id, Socre score)
    {
        var existingScore = await _ketquareponsitory.GetByIdAsync(id);
        if (existingScore == null)
            return (false, null);

        if (score.Kq is not (null or 0 or 1))
            return (true, "Kết quả chỉ nhận 1 (thắng), 0 (thua) hoặc để trống.");

        var match = existingScore.match;
        var moved = existingScore.ParticipantId != score.ParticipantId || existingScore.MatchId != score.MatchId;
        if (moved && match.BracketId != null)
            return (true, "Không thể đổi vận động viên hoặc trận đấu của kết quả thuộc sơ đồ nhánh.");

        var resultChanged = existingScore.Kq != score.Kq;
        if (resultChanged && await _progression.IsNextMatchDecidedAsync(match.MatchId))
            return (true, NextMatchDecided);

        await using var transaction = await _context.Database.BeginTransactionAsync();

        // Người nhập thường chỉ sửa ô thắng/thua, nên giữ phần chữ khớp với kết quả mới.
        existingScore.KietQua = resultChanged && score.KietQua == existingScore.KietQua
            ? ResultText(score.Kq)
            : score.KietQua;
        existingScore.Danhgia = score.Danhgia;
        existingScore.Diem = score.Diem;
        existingScore.Kq = score.Kq;
        existingScore.ParticipantId = score.ParticipantId;
        existingScore.MatchId = score.MatchId;

        if (resultChanged && !moved)
        {
            var others = await _context.socre
                .Where(item => item.MatchId == score.MatchId && item.ScoreId != id)
                .ToListAsync();
            if (others.Count == 1)
            {
                // Trận hai người luôn có đúng một thắng, một thua; xóa kết quả thì mở lại trận để chấm.
                others[0].Kq = score.Kq == null ? null : (byte)(1 - score.Kq.Value);
                others[0].KietQua = ResultText(others[0].Kq);
                match.trangthai = score.Kq == null ? 0 : 1;
            }
        }

        await _ketquareponsitory.UpdateAsync(existingScore);

        if (resultChanged || moved)
        {
            await _progression.AdvanceWinnerAsync(score.MatchId);
            await _context.SaveChangesAsync();
            await RebuildRankingAsync(match.MatchId, score.MatchId);
        }

        await transaction.CommitAsync();
        return (true, null);
    }

    public async Task<string?> DeleteAsync(int id)
    {
        var score = await _ketquareponsitory.GetByIdAsync(id);
        if (score == null)
            return "Không tìm thấy kết quả.";
        if (await _progression.IsNextMatchDecidedAsync(score.MatchId))
            return NextMatchDecided;

        await using var transaction = await _context.Database.BeginTransactionAsync();
        await _ketquareponsitory.DeleteAsync(id);
        await _progression.AdvanceWinnerAsync(score.MatchId);
        await _context.SaveChangesAsync();
        await RebuildRankingAsync(score.MatchId);
        await transaction.CommitAsync();
        return null;
    }

    private const string NextMatchDecided =
        "Trận kế tiếp trong nhánh đã có kết quả. Hãy đặt trận đó về \"Chưa có kết quả\" trước khi sửa trận này.";

    private static string? ResultText(byte? result) => result switch
    {
        1 => "Thắng",
        0 => "Thua",
        _ => null
    };

    private async Task RebuildRankingAsync(params string[] matchIds)
    {
        var tournamentIds = await _context.match
            .Where(match => matchIds.Contains(match.MatchId) && match.TournamentID != null)
            .Select(match => match.TournamentID!.Value)
            .Distinct()
            .ToListAsync();
        foreach (var tournamentId in tournamentIds)
            await _rankingService.RebuildTournamentAsync(tournamentId);
    }

    public async Task<(List<OpponentSuggestionDto>? Suggestions, string? Error)> SuggestAsync(string matchId, string firstParticipantId, int take)
    {
        var match = await _context.match.AsNoTracking()
            .FirstOrDefaultAsync(m => m.MatchId == matchId);

        if (match == null || match.TournamentID == null)
            return (null, "Không tìm thấy trận hoặc trận không thuộc giải đấu");

        var first = await _context.Participants.AsNoTracking()
            .FirstOrDefaultAsync(p => p.ParticipantID == firstParticipantId);

        if (first?.UserId == null)
            return (null, "Không tìm thấy User của VĐV #1");

        var suggestions = await _rankingService.SuggestOpponentsAsync(
            first.UserId,
            match.TournamentID.Value,
            matchId,
            take);

        var existParticipantIds = await _context.socre.AsNoTracking()
            .Where(s => s.MatchId == matchId)
            .Select(s => s.ParticipantId)
            .ToListAsync();

        suggestions = suggestions
            .Where(x => !existParticipantIds.Contains(x.ParticipantId))
            .ToList();
        return (suggestions, null);
    }

    public async Task<Match?> FindMatchAsync(string matchId)
    {
        return await _context.match.AsNoTracking().FirstOrDefaultAsync(m => m.MatchId == matchId);
    }

    public async Task<List<string>> GetParticipantIdsAsync(string matchId)
    {
        return await _context.socre.AsNoTracking()
            .Where(s => s.MatchId == matchId)
            .OrderBy(s => s.ScoreId)
            .Select(s => s.ParticipantId)
            .ToListAsync();
    }

    public async Task<(List<(string Key, string Message)> Errors, bool NeedsOpponent)> AddAsync(Socre score, bool valid)
    {
        var errors = new List<(string Key, string Message)>();
        var existingScore = await _context.socre.AsNoTracking()
            .FirstOrDefaultAsync(s =>
                s.ParticipantId == score.ParticipantId &&
                s.MatchId == score.MatchId);

        if (existingScore != null)
        {
            errors.Add(("", "Vận động viên này đã có điểm số trong trận đấu này."));
            return (errors, false);
        }

        var participant = await _context.Participants.AsNoTracking()
            .FirstOrDefaultAsync(p => p.ParticipantID == score.ParticipantId);

        if (participant == null)
        {
            errors.Add(("ParticipantId", "Vận động viên không tồn tại."));
            return (errors, false);
        }

        var match = await _context.match.AsNoTracking()
            .Include(m => m.LoaiHinhThiDau)
            .FirstOrDefaultAsync(m => m.MatchId == score.MatchId);

        if (match == null)
        {
            errors.Add(("MatchId", "Trận đấu không tồn tại."));
            return (errors, false);
        }

        if (match.TournamentID.HasValue && participant.TournamentID != match.TournamentID)
        {
            errors.Add(("ParticipantId", "Vận động viên phải thuộc cùng giải đấu với trận đấu."));
        }

        var isDoiKhang = string.Equals(
            match.LoaiHinhThiDau?.Name,
            "Đối Kháng",
            StringComparison.OrdinalIgnoreCase);

        var registeredParticipantCount = await _context.socre
            .CountAsync(item => item.MatchId == score.MatchId);

        if (isDoiKhang && registeredParticipantCount >= 2)
        {
            errors.Add(("MatchId", "Trận đối kháng đã đủ hai vận động viên."));
        }

        if (string.IsNullOrEmpty(score.ParticipantId))
        {
            errors.Add(("ParticipantId", "Vui lòng chọn vận động viên"));
        }

        if (string.IsNullOrEmpty(score.MatchId))
        {
            errors.Add(("MatchId", "Vui lòng chọn trận đấu"));
        }

        if (!valid || errors.Count > 0)
            return (errors, false);

        await _ketquareponsitory.AddAsync(score);
        if (score.Kq != null)
        {
            await _progression.AdvanceWinnerAsync(score.MatchId);
            await _context.SaveChangesAsync();
            await RebuildRankingAsync(score.MatchId);
        }

        int soLuongScore = await _context.socre.CountAsync(s => s.MatchId == score.MatchId);
        _logger.LogInformation($"Loại hình: {isDoiKhang}, Số kết quả hiện tại: {soLuongScore}");
        return (errors, isDoiKhang && soLuongScore < 2);
    }
}
