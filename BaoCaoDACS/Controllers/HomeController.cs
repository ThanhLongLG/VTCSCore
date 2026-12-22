using System.Diagnostics;
using BAO_CAO.Models;
using BaoCaoDACS.Areas.Admin.Models;
using BaoCaoDACS.Models;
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
    IScheduleService schedule) : Controller
{
    public IActionResult Index()
    {
        return View();
    }

    [IgnoreAntiforgeryToken]
    public IActionResult ThanhToansucces()
    {
        var responseCode = Request.Query["vnp_ResponseCode"].ToString();
        var transactionStatus = Request.Query["vnp_TransactionStatus"];
        var amount = Request.Query["vnp_Amount"];
        var orderInfo = Request.Query["vnp_OrderInfo"];
        var bankCode = Request.Query["vnp_BankCode"];
        var payDate = Request.Query["vnp_PayDate"];
        var txnRef = Request.Query["vnp_TxnRef"];

        if (responseCode == "00" && transactionStatus == "00")
        {
            ViewBag.Message = "Thanh toán thành công!";
            ViewBag.Amount = amount.ToString();
            ViewBag.OrderInfo = orderInfo.ToString();
            ViewBag.BankCode = bankCode.ToString();
            ViewBag.PayDate = payDate.ToString();
            ViewBag.TxnRef = txnRef.ToString();
        }
        else if (!string.IsNullOrEmpty(responseCode))
        {
            ViewBag.Message = "Thanh toán thất bại hoặc bị hủy!";
        }
        else
        {
            ViewBag.Message = null;
        }

        return View();
    }

    [IgnoreAntiforgeryToken]
    public async Task<IActionResult> ThanhToan()
    {
        var vm = await profiles.GetPaymentAsync(_userManager.GetUserId(User));
        return vm == null ? View("ThanhToan", null) : View(vm);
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
