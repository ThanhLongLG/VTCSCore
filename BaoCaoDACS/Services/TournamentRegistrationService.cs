using BAO_CAO.Models;
using BaoCaoDACS.Models;
using BaoCaoDACS.Reponsitory;
using Microsoft.EntityFrameworkCore;

namespace BaoCaoDACS.Services;

public interface ITournamentRegistrationService
{
    Task<RegistrationResult> RegisterAsync(ApplicationUser user, Participant input, DateTime nowVietnam);
}

public record RegistrationResult(bool Success, string? ErrorMessage, Participant? Participant);

public static class RegistrationRules
{
    public static string? CanRegister(bool hasCurrent, DateTime? currentEnd, DateTime? targetStart)
    {
        if (!hasCurrent)
            return null;
        if (currentEnd == null)
            return "Bạn đang tham gia một giải đang diễn ra. Vui lòng đợi giải đó kết thúc trước khi đăng ký giải khác.";
        if (targetStart == null)
            return "Giải đăng ký chưa có ngày bắt đầu. Không thể đăng ký tại thời điểm này.";
        if (targetStart <= currentEnd)
            return "Bạn đang tham gia một giải đấu khác và chưa kết thúc. Chỉ có thể đăng ký giải có thời gian bắt đầu sau khi giải hiện tại kết thúc.";

        return null;
    }
}

public sealed class TournamentRegistrationService(AppDbContext _context, IRankingService rankingService)
    : ITournamentRegistrationService
{
    public async Task<RegistrationResult> RegisterAsync(ApplicationUser user, Participant input, DateTime nowVietnam)
    {
        // Lấy tournament đích (tournament mà user muốn đăng ký)
        if (input.TournamentID == null)
            return new RegistrationResult(false, "Vui lòng chọn giải đấu muốn đăng ký.", null);

        var tournamentTarget = await _context.Tournaments.AsNoTracking()
            .FirstOrDefaultAsync(t => t.TournamentID == input.TournamentID);

        if (tournamentTarget == null)
            return new RegistrationResult(false, "Giải đấu không tồn tại.", null);

        // Kiểm tra: user đã đăng ký chính xác giải này chưa?
        var alreadyRegisteredSameTournament = await _context.Participants
            .AnyAsync(p => p.UserId == user.Id && p.TournamentID == input.TournamentID);
        if (alreadyRegisteredSameTournament)
            return new RegistrationResult(false, "Bạn đã đăng ký tham gia giải này.", null);

        // Tìm participant của user mà đang thuộc giải 'đang hoạt động' (active)
        // Active tournament = EndDate == null || EndDate >= nowVietnam
        var activeParticipant = await _context.Participants.AsNoTracking()
            .Include(p => p.Tournament)
            .Where(p => p.UserId == user.Id && p.Tournament != null
                        && (p.Tournament.EndDate == null || p.Tournament.EndDate >= nowVietnam))
            .FirstOrDefaultAsync();

        var error = RegistrationRules.CanRegister(
            activeParticipant != null, activeParticipant?.Tournament?.EndDate, tournamentTarget.StartDate);
        if (error != null)
            return new RegistrationResult(false, error, null);

        var newParticipant = new Participant
        {
            ParticipantID = "KH_" + Guid.NewGuid().ToString("N").Substring(0, 10).ToUpper(),
            FullName = input.FullName ?? "Chưa tên",
            Club = string.IsNullOrWhiteSpace(input.Club) ? "Không có" : input.Club,
            sdt = input.sdt,
            // Luôn dùng email của tài khoản đăng nhập, không nhận email tùy chỉnh từ client.
            email = (user.Email ?? user.UserName)!.Trim(),
            CanNang = input.CanNang,
            ChieuCao = input.ChieuCao,
            tuoi = input.tuoi,
            Diachi = input.Diachi,
            TournamentID = input.TournamentID,
            UserId = user.Id
        };

        _context.Participants.Add(newParticipant);
        await _context.SaveChangesAsync();

        await rankingService.GetOrCreateAsync(user.Id, newParticipant.TournamentID.Value);
        return new RegistrationResult(true, null, newParticipant);
    }
}
