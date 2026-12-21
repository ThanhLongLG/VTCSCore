using System.Text;
using Microsoft.AspNetCore.Authorization;
using BAO_CAO.Models;
using BaoCaoDACS.Models;
using BaoCaoDACS.Models.VnPay;
using BaoCaoDACS.Reponsitory;
using BaoCaoDACS.Reponsitory.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BaoCaoDACS.Controllers
{

    public class PaymentController : Controller
    {
        private IMomoService _momoService;
        private readonly IVnPayService _vnPayService;
        private readonly ILogger<PaymentController> _logger;

        private readonly AppDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public PaymentController(IMomoService momoService, IVnPayService vnPayService, ILogger<PaymentController> logger,
            AppDbContext context, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
            _momoService = momoService;
            _vnPayService = vnPayService;
            _logger = logger;

        }
        private async Task<Participant?> CurrentParticipantAsync()
        {
            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userId))
                return null;

            return await _context.Participants.AsNoTracking()
                .Include(p => p.Tournament)
                .FirstOrDefaultAsync(p => p.UserId == userId);
        }

        [Authorize]
        [HttpPost]
        [Route("CreatePaymentUrl")]
        public async Task<IActionResult> CreatePaymentUrl(PaymentMultiViewModel vm)
        {
            var participant = await CurrentParticipantAsync();
            if (participant?.Tournament == null)
                return BadRequest("Không tìm thấy người tham dự hoặc giải đấu.");

            var model = vm.MomoInfo;
            if (model == null)
                return BadRequest("Thông tin thanh toán không hợp lệ");

            model.Amount = participant.Tournament.Phithamgia;
            var response = await _momoService.CreatePaymentAsync(model, participant.ParticipantID);
            if (response == null || string.IsNullOrEmpty(response.PayUrl))
                return BadRequest("Không tạo được URL thanh toán.");
            return Redirect(response.PayUrl);
        }

        [Authorize]
        [HttpPost]
        [Route("CreateVnpayPaymentUrl")]
        public async Task<IActionResult> CreateVnpayPaymentUrl(PaymentMultiViewModel vm)
        {
            try
            {
                _logger.LogInformation("Received VNPay payment request");
                
                var model = vm?.VnpayInfo;
                
                // Kiểm tra model validation
                if (model == null)
                {
                    _logger.LogWarning("VNPay model is null");
                    return BadRequest("Dữ liệu gửi sang không đúng định dạng");
                }
                
                var participant = await CurrentParticipantAsync();
                if (participant?.Tournament == null)
                    return BadRequest("Không tìm thấy người tham dự hoặc giải đấu.");

                model.Amount = participant.Tournament.Phithamgia;
                if (string.IsNullOrEmpty(model.Name) || model.Amount <= 0)
                {
                    _logger.LogWarning("Invalid VNPay payment data: Name={Name}, Amount={Amount}", 
                        model.Name, model.Amount);
                    return BadRequest("Thông tin thanh toán không hợp lệ");
                }

                _logger.LogInformation("Creating VNPay URL for: {Name}, Amount: {Amount}", 
                    model.Name, model.Amount);

                var url = _vnPayService.CreatePaymentUrl(model, HttpContext);

                return Redirect(url);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating VNPay payment URL");
                return BadRequest("Có lỗi xảy ra khi tạo URL thanh toán");
            }
        }

        [HttpPost]
        [Route("Payment/MomoNotify")]
        [IgnoreAntiforgeryToken]
        [AllowAnonymous]
        public async Task<IActionResult> MomoNotify([FromBody] MomoIpn? ipn)
        {
            if (ipn == null || !_momoService.ValidateIpnSignature(ipn))
                return BadRequest();

            if (ipn.ResultCode != 0 || string.IsNullOrEmpty(ipn.ExtraData))
                return NoContent();

            string participantId;
            try
            {
                participantId = Encoding.UTF8.GetString(Convert.FromBase64String(ipn.ExtraData));
            }
            catch (FormatException)
            {
                return NoContent();
            }

            var participant = await _context.Participants.Include(p => p.Tournament)
                .FirstOrDefaultAsync(p => p.ParticipantID == participantId);
            const string paid = "Đã thanh toán";
            if (participant?.Tournament != null && participant.Tournament.Phithamgia == ipn.Amount
                && participant.Thanhtoan != paid)
            {
                participant.Thanhtoan = paid;
                await _context.SaveChangesAsync();
            }

            return NoContent();
        }

        [HttpGet]
        // VNPay redirects the browser here without an application antiforgery token.
        [IgnoreAntiforgeryToken]
        public IActionResult PaymentCallbackVnpay()
        {
            var response = _vnPayService.PaymentExecute(Request.Query);

            return Json(response);
        }

    }
}
