using BaoCaoDACS.Models;
using BaoCaoDACS.Models.VnPay;
using Microsoft.EntityFrameworkCore;

namespace BaoCaoDACS.Services;

public interface IParticipantPaymentService
{
    /// <summary>Allows the built-in demo gateway, controlled by Payment:EnableMock.</summary>
    bool MockEnabled { get; }

    /// <summary>The registration the user should pay for, or null when there is none.</summary>
    Task<Participant?> GetCurrentAsync(string? userId);

    Task<PaymentMultiViewModel?> GetCheckoutAsync(string? userId);

    /// <summary>Records a payment once. Returns false when the amount does not match the tournament fee.</summary>
    Task<bool> MarkPaidAsync(string participantId, long amount, string status = PaymentStatus.Paid);
}

public sealed class ParticipantPaymentService(
    AppDbContext _context,
    IConfiguration _configuration) : IParticipantPaymentService
{
    public bool MockEnabled => _configuration.GetValue<bool>("Payment:EnableMock");

    public async Task<Participant?> GetCurrentAsync(string? userId)
    {
        if (string.IsNullOrEmpty(userId))
            return null;

        var today = DateTime.UtcNow.AddHours(7).Date;
        var registrations = await _context.Participants.AsNoTracking()
            .Include(p => p.Tournament)
            .Where(p => p.UserId == userId && p.Tournament != null)
            .ToListAsync();

        // Giải chưa kết thúc trước, rồi tới giải còn nợ phí, rồi tới giải diễn ra sớm nhất.
        return registrations
            .OrderBy(p => p.Tournament!.EndDate.Date < today)
            .ThenBy(p => !OwesFee(p))
            .ThenBy(p => p.Tournament!.StartDate)
            .FirstOrDefault();
    }

    public async Task<PaymentMultiViewModel?> GetCheckoutAsync(string? userId)
    {
        var participant = await GetCurrentAsync(userId);
        if (participant?.Tournament == null)
            return null;

        var tournament = participant.Tournament;
        var name = participant.FullName ?? "Người tham dự";
        var description = $"Thanh toán phí giải đấu {tournament.Name}";
        return new PaymentMultiViewModel
        {
            MomoInfo = new MomoInfoModel { FullName = name, Amount = tournament.Phithamgia, OrderInfo = description },
            VnpayInfo = new PaymentInformationModel
            {
                Name = name, Amount = tournament.Phithamgia, OrderDescription = description, OrderType = "other"
            },
            ParticipantId = participant.ParticipantID,
            Status = PaymentStatus.Label(participant.Thanhtoan, tournament.Phithamgia),
            CanPay = OwesFee(participant),
            MockEnabled = MockEnabled
        };
    }

    public async Task<bool> MarkPaidAsync(string participantId, long amount, string status = PaymentStatus.Paid)
    {
        var participant = await _context.Participants.Include(p => p.Tournament)
            .FirstOrDefaultAsync(p => p.ParticipantID == participantId);
        if (participant?.Tournament == null || amount <= 0 || participant.Tournament.Phithamgia != amount)
            return false;

        // Cổng thanh toán có thể gửi lại kết quả; tiền thật được phép thay trạng thái mô phỏng.
        if (!PaymentStatus.IsPaid(participant.Thanhtoan)
            || (participant.Thanhtoan == PaymentStatus.PaidMock && status == PaymentStatus.Paid))
        {
            participant.Thanhtoan = status;
            await _context.SaveChangesAsync();
        }

        return true;
    }

    private static bool OwesFee(Participant participant) =>
        participant.Tournament!.Phithamgia > 0 && !PaymentStatus.IsPaid(participant.Thanhtoan);
}
