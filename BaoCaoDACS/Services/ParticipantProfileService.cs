using BAO_CAO.Models;
using BaoCaoDACS.Models.NewFolder;
using BaoCaoDACS.Models.VnPay;
using BaoCaoDACS.Controllers;
using BaoCaoDACS.Models;
using Microsoft.EntityFrameworkCore;

namespace BaoCaoDACS.Services;

public interface IParticipantProfileService
{
    Task<PaymentMultiViewModel?> GetPaymentAsync(string? userId);
    Task<Participant?> GetProfileAsync(string userId);
    Task SaveProfileAsync(string userId, Participant model);
    Task<int?> CountAsync(int id);
    Task<(ParticipantDto? Participant, string? Error)> RegisterAsync(ApplicationUser user, Participant participant);
    Task<Participant?> GetParticipantAsync(string id);
    Task<IReadOnlyList<object>> GetTournamentsAsync();
    Task<(bool canRegister, string message)> CheckRegistrationAsync(string userId, int tournamentId);
}

public sealed class ParticipantProfileService(
    AppDbContext _context,
    ITournamentRegistrationService registration,
    ILogger<HomeController> logger) : IParticipantProfileService
{
    public async Task<PaymentMultiViewModel?> GetPaymentAsync(string? userId)
    {
        var participant = await _context.Participants.AsNoTracking()
           .FirstOrDefaultAsync(p => p.UserId == userId);
        if (participant == null)
        {
            return null;
        }
        var tournament = await _context.Tournaments.AsNoTracking()
            .FirstOrDefaultAsync(t => t.TournamentID == participant.TournamentID);

        if (tournament == null)
        {
            return null;
        }

        var paymentViewModel = new MomoInfoModel
        {
            FullName = participant?.FullName ?? "Người tham dự",
            Amount = tournament.Phithamgia,
            OrderInfo = $"Thanh toán phí giải đấu {tournament.Name}"
        };
        var vnpay = new PaymentInformationModel
        {
            Name = participant?.FullName ?? "Người tham dự",
            Amount = tournament.Phithamgia,
            OrderDescription = $"Thanh toán phí giải đấu {tournament.Name}",
            OrderType = "other"
        };
        var vm = new PaymentMultiViewModel
        {
            MomoInfo = paymentViewModel,
            VnpayInfo = vnpay
        };
        return vm;
    }

    public async Task<Participant?> GetProfileAsync(string userId)
    {
        var now = VietnamNow();
        var activeParticipant = await _context.Participants.AsNoTracking()
            .Include(p => p.Tournament)
            .Where(p => p.UserId == userId &&
                        p.Tournament != null &&
                        p.Tournament.StartDate <= now &&
                        (p.Tournament.EndDate == null || p.Tournament.EndDate >= now))
            .FirstOrDefaultAsync();

        if (activeParticipant != null)
            return activeParticipant;

        var nextParticipant = await _context.Participants.AsNoTracking()
            .Include(p => p.Tournament)
            .Where(p => p.UserId == userId &&
                        p.Tournament != null &&
                        p.Tournament.StartDate > now)
            .OrderBy(p => p.Tournament.StartDate)
            .FirstOrDefaultAsync();
        return nextParticipant;
    }

    public async Task SaveProfileAsync(string userId, Participant model)
    {
        var participant = await _context.Participants
            .FirstOrDefaultAsync(p => p.UserId == userId);

        logger.LogInformation($"FullName: {model.FullName}");

        if (participant == null)
        {
            participant = new Participant { UserId = userId };
            _context.Participants.Add(participant);
        }

        participant.Club = model.Club;
        participant.FullName = model.FullName;
        participant.email = model.email;
        participant.sdt = model.sdt;
        participant.tuoi = model.tuoi;
        participant.Diachi = model.Diachi;
        participant.ChieuCao = model.ChieuCao;
        participant.CanNang = model.CanNang;

        await _context.SaveChangesAsync();
    }

    public async Task<int?> CountAsync(int id)
    {
        var tournament = await _context.Tournaments.AsNoTracking()
            .Include(t => t.participant)
            .FirstOrDefaultAsync(t => t.TournamentID == id);
        return tournament?.participant.Count;
    }

    public async Task<(ParticipantDto? Participant, string? Error)> RegisterAsync(ApplicationUser user, Participant participant)
    {
        var result = await registration.RegisterAsync(user, participant, VietnamNow());
        if (!result.Success)
            return (null, result.ErrorMessage);

        var newParticipant = result.Participant!;
        var dto = new ParticipantDto
        {
            ParticipantID = newParticipant.ParticipantID,
            FullName = newParticipant.FullName,
            Club = newParticipant.Club,
            sdt = newParticipant.sdt,
            email = newParticipant.email,
            CanNang = newParticipant.CanNang,
            ChieuCao = newParticipant.ChieuCao,
            tuoi = newParticipant.tuoi,
            Diachi = newParticipant.Diachi,
            TournamentID = newParticipant.TournamentID
        };
        return (dto, null);
    }

    public async Task<Participant?> GetParticipantAsync(string id)
    {
        return await _context.Participants.AsNoTracking().FirstOrDefaultAsync(p => p.ParticipantID == id);
    }

    public async Task<IReadOnlyList<object>> GetTournamentsAsync()
    {
        DateTime now;
        now = DateTime.UtcNow.AddHours(7);
        DateTime cutoff = now.AddMonths(-1);
        var tournaments = await _context.Tournaments
        .AsNoTracking()
        .Where(t => t.EndDate == null || t.EndDate >= cutoff)
        .Select(t => new
        {
        TournamentID = t.TournamentID,
        Name = t.Name,
        StartDate = t.StartDate,
        EndDate = t.EndDate,
        Location = t.Location,
        HinhThucThiDau = t.HinhThucThiDau,
        DoiTuongThamGia = t.DoiTuongThamGia,
        QuyMoiaiDa = t.QuyMoiaiDa,
        BanToChuc = t.BanToChuc,
        Status = t.Status,
        ImageUrl = t.ImageUrl ?? "/images/anime3.png",
        })
        .ToListAsync();
        return tournaments;
    }

    public async Task<(bool canRegister, string message)> CheckRegistrationAsync(string userId, int tournamentId)
    {
        var participant = await _context.Participants.AsNoTracking()
            .FirstOrDefaultAsync(p => p.UserId == userId);

        if (participant == null)
        {
            return (true, "Bạn có thể đăng ký giải đấu.");
        }
        var newTournament = await _context.Tournaments.AsNoTracking().FirstOrDefaultAsync(t => t.TournamentID == tournamentId);
        if (newTournament == null)
        {
            return (false, "Giải đấu không tồn tại.");
        }

        var registeredTournaments = await _context.Tournaments.AsNoTracking()
            .Where(t => t.participant.Any(p => p.ParticipantID == participant.ParticipantID))
            .ToListAsync();

        bool isOverlap = registeredTournaments.Any(t =>
            (newTournament.StartDate <= t.EndDate && newTournament.EndDate >= t.StartDate)
        );

        if (isOverlap)
        {
            return (false, "Bạn đã đăng ký một giải đấu khác trùng thời gian!");
        }
        else
        {
            return (true, "Bạn có thể đăng ký giải đấu này.");
        }
    }

    private static DateTime VietnamNow()
    {
        try
        {
            return TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh"));
        }
        catch
        {
            return DateTime.UtcNow.AddHours(7);
        }
    }
}
