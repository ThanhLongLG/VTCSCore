using System.Text;
using BAO_CAO.Models;
using BaoCaoDACS.Models;
using BaoCaoDACS.Models.VnPay;
using BaoCaoDACS.Reponsitory.Services;
using BaoCaoDACS.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace BaoCaoDACS.Controllers
{
    public class PaymentController(
        IMomoService _momoService,
        IVnPayService _vnPayService,
        IParticipantPaymentService _payments,
        UserManager<ApplicationUser> _userManager,
        ILogger<PaymentController> _logger) : Controller
    {
        private Task<PaymentMultiViewModel?> CheckoutAsync() =>
            _payments.GetCheckoutAsync(_userManager.GetUserId(User));

        private IActionResult BackToCheckout(string error)
        {
            TempData["ErrorMessage"] = error;
            return RedirectToAction("ThanhToan", "Home");
        }

        private IActionResult NothingToPay() => BackToCheckout("Bạn không có khoản phí nào cần thanh toán.");

        // Tên, số tiền và giải đấu đều lấy từ lượt đăng ký, không nhận từ biểu mẫu.
        [Authorize]
        [HttpPost]
        [Route("CreatePaymentUrl")]
        public async Task<IActionResult> CreatePaymentUrl()
        {
            var checkout = await CheckoutAsync();
            if (checkout is not { CanPay: true })
                return NothingToPay();

            try
            {
                var response = await _momoService.CreatePaymentAsync(checkout.MomoInfo, checkout.ParticipantId!);
                if (!string.IsNullOrEmpty(response?.PayUrl))
                    return Redirect(response.PayUrl);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating MoMo payment");
            }

            return BackToCheckout("Không tạo được giao dịch MoMo. Vui lòng chọn phương thức khác.");
        }

        [Authorize]
        [HttpPost]
        [Route("CreateVnpayPaymentUrl")]
        public async Task<IActionResult> CreateVnpayPaymentUrl()
        {
            var checkout = await CheckoutAsync();
            if (checkout is not { CanPay: true })
                return NothingToPay();

            try
            {
                return Redirect(_vnPayService.CreatePaymentUrl(checkout.VnpayInfo, checkout.ParticipantId!, HttpContext));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating VNPay payment URL");
                return BackToCheckout("Không tạo được giao dịch VNPay. Vui lòng chọn phương thức khác.");
            }
        }

        // Cổng mô phỏng để demo; trả về 404 khi Payment:EnableMock tắt.
        [Authorize]
        [HttpGet]
        public async Task<IActionResult> Mock()
        {
            if (!_payments.MockEnabled)
                return NotFound();

            var checkout = await CheckoutAsync();
            return checkout is { CanPay: true } ? View(checkout) : NothingToPay();
        }

        [Authorize]
        [HttpPost]
        public async Task<IActionResult> Mock(string participantId, bool success)
        {
            if (!_payments.MockEnabled)
                return NotFound();

            var checkout = await CheckoutAsync();
            if (checkout is not { CanPay: true } || checkout.ParticipantId != participantId)
                return NothingToPay();

            if (!success)
                return BackToCheckout("Thanh toán mô phỏng thất bại. Bạn có thể thử lại.");

            await _payments.MarkPaidAsync(participantId, (long)checkout.MomoInfo.Amount, PaymentStatus.PaidMock);
            _logger.LogInformation("Recorded a mock payment for {ParticipantId}", participantId);
            TempData["SuccessMessage"] = "Thanh toán mô phỏng thành công!";
            return RedirectToAction("ThanhToan", "Home");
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

            await _payments.MarkPaidAsync(participantId, ipn.Amount);
            return NoContent();
        }
    }
}
