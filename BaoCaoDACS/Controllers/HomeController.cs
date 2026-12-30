using System.Diagnostics;
using BAO_CAO.Models;
using BaoCaoDACS.Areas.Admin.Models;
using BaoCaoDACS.Models;
using BaoCaoDACS.Reponsitory.Services;
using BaoCaoDACS.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BaoCaoDACS.Controllers;

public class HomeController(
    ILogger<HomeController> _logger,
    UserManager<ApplicationUser> _userManager,
    IParticipantProfileService profiles,
    IScheduleService schedule,
    IParticipantPaymentService payments,
    IVnPayService vnPay) : Controller
{
    public async Task<IActionResult> Index([FromServices] IHomePageService home, CancellationToken ct)
    {
        return View(await home.GetAsync(ct));
    }

    [IgnoreAntiforgeryToken]
    public async Task<IActionResult> ThanhToansucces()
    {
        if (!Request.Query.ContainsKey("vnp_ResponseCode"))
            return View();

        // Tham số trên URL ai cũng sửa được; chỉ tin khi chữ ký của VNPay khớp.
        var response = vnPay.PaymentExecute(Request.Query);
        if (!response.Success)
        {
            _logger.LogWarning("Rejected a VNPay return with an invalid signature");
            ViewBag.Message = "Không xác minh được giao dịch!";
            return View();
        }

        if (!response.IsPaid)
        {
            ViewBag.Message = "Thanh toán thất bại hoặc bị hủy!";
            return View();
        }

        if (response.ParticipantId == null
            || !await payments.MarkPaidAsync(response.ParticipantId, response.Amount))
        {
            _logger.LogError("VNPay payment {OrderId} of {Amount} does not match a registration",
                response.OrderId, response.Amount);
            ViewBag.Message = "Giao dịch không khớp với lệ phí. Vui lòng liên hệ ban tổ chức!";
            return View();
        }

        ViewBag.Message = "Thanh toán thành công!";
        ViewBag.Amount = response.Amount;
        ViewBag.OrderInfo = response.OrderDescription;
        ViewBag.BankCode = response.BankCode;
        ViewBag.PayDate = response.PayDate;
        ViewBag.TxnRef = response.TransactionId;
        return View();
    }

    [IgnoreAntiforgeryToken]
    public async Task<IActionResult> ThanhToan()
    {
        return View("ThanhToan", await payments.GetCheckoutAsync(_userManager.GetUserId(User)));
    }

    public IActionResult Privacy()
    {
        return View();
    }
    public async Task<IActionResult> LichThiDau()
    {
        var result = await schedule.GetScheduleAsync();
        ViewBag.VietnamToday = result.Today;
        ViewData["WinRateMap"] = result.WinRates;
        return View(result.Matches);
    }

    [Authorize]
    public async Task<IActionResult> Profile()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null)
            return NotFound();

        var participant = await profiles.GetProfileAsync(user.Id);
        if (participant == null)
            ViewBag.Message = "Bạn chưa tham gia giải đấu nào.";
        return View(participant);
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Profile(Participant model)
    {
        ModelState.Remove("ParticipantID");
        if (!ModelState.IsValid)
        {
            foreach (var modelState in ModelState.Values)
            {
                foreach (var error in modelState.Errors)
                {
                    _logger.LogError($"Model Validation Error: {error.ErrorMessage}");
                }
            }
            return View(model);
        }

        try
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return NotFound();
            }
            await profiles.SaveProfileAsync(user.Id, model);
            TempData["SuccessMessage"] = "Cập nhật hồ sơ thành công!";

            return RedirectToAction(nameof(Profile));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error when saving a profile");
            ModelState.AddModelError("", "Có lỗi xảy ra. Vui lòng thử lại.");
            return View("Profile", model);
        }
    }

    [HttpGet]
    public async Task<IActionResult> GetNumberOfParticipants(int id)
    {
        var count = await profiles.CountAsync(id);
        return count == null ? NotFound() : Json(new { count = count.Value });
    }

    [HttpPost]
    [Authorize]
    public async Task<IActionResult> PostParticipant([FromBody] Participant participant)
    {
        try
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
                return Unauthorized(new { Message = "Vui lòng đăng nhập để thực hiện hành động này." });

            var accountEmail = user.Email ?? user.UserName;
            if (string.IsNullOrWhiteSpace(accountEmail))
                return BadRequest(new { Message = "Tài khoản hiện tại chưa có địa chỉ email." });

            if (!ModelState.IsValid)
            {
                var errors = ModelState
                    .Where(kv => kv.Value.Errors.Count > 0)
                    .ToDictionary(kv => kv.Key, kv => kv.Value.Errors.Select(e => e.ErrorMessage).ToArray());
                return BadRequest(new { Message = "Dữ liệu không hợp lệ", Errors = errors });
            }

            var result = await profiles.RegisterAsync(user, participant);
            if (result.Participant == null)
                return BadRequest(new { Message = result.Error });

            return CreatedAtAction(nameof(GetParticipant), new { id = result.Participant.ParticipantID }, result.Participant);
        }
        catch (DbUpdateException dbEx)
        {
            _logger.LogError(dbEx, "Database error when creating participant");
            return StatusCode(500, new { Message = "Không thể lưu đăng ký. Vui lòng thử lại." });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error");
            return StatusCode(500, new { Message = "Có lỗi xảy ra. Vui lòng thử lại." });
        }
    }

    [HttpGet]
    [Authorize]
    public async Task<ActionResult<Participant>> GetParticipant(string id)
    {
        var participant = await profiles.GetParticipantAsync(id);
        var canView = participant != null
            && (participant.UserId == _userManager.GetUserId(User)
                || User.IsInRole(SD.Role_Admin) || User.IsInRole(SD.Role_Employee));

        // Trả về 404 cho cả hai trường hợp để không tiết lộ mã vận động viên có tồn tại hay không.
        return canView ? participant! : NotFound();
    }

    [HttpGet]
    public async Task<IActionResult> GetTournaments() => Json(await profiles.GetTournamentsAsync());

    [HttpGet]
    [Authorize]
    public async Task<IActionResult> KiemtraGiaDau(int tournamentId)
    {
        var result = await profiles.CheckRegistrationAsync(_userManager.GetUserId(User)!, tournamentId);
        return Json(new { result.canRegister, result.message });
    }

    [HttpGet]
    public async Task<IActionResult> GetMatches()
    {
        try
        {
            return Ok(await schedule.GetMatchesAsync());
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error when listing matches");
            return StatusCode(500, new { Error = "Lỗi hệ thống" });
        }
    }

    [HttpGet]
    public async Task<IActionResult> TopScores() => Json(await schedule.GetTopScoresAsync());

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
