using BaoCaoDACS.Areas.Admin.Models;
using BaoCaoDACS.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BaoCaoDACS.Controllers;

[Authorize]
public class ChamDiemController(
    ILogger<HomeController> _logger,
    IScoringService scoring,
    ILiveScoreService live,
    IScheduleRepairService repair) : Controller
{
    [Authorize(Roles = SD.Role_Admin + "," + SD.Role_Employee)]
    public async Task<IActionResult> Index(string? matchId)
    {
        if (!string.IsNullOrWhiteSpace(matchId))
        {
            var check = await scoring.CheckDateAsync(matchId);
            if (!check.Found)
                return NotFound();

            if (check.Warning != null)
            {
                TempData["ScoringWarning"] = check.Warning;
                return RedirectToAction("LichThiDau", "Home");
            }
        }

        return View();
    }

    [HttpGet]
    public async Task<IActionResult> GetMatch(string matchId)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(matchId))
            {
                return BadRequest(new { Message = "Thiếu tham số MatchId" });
            }

            var match = await scoring.GetMatchAsync(matchId);
            if (match == null)
            {
                return NotFound(new { Message = "Không tìm thấy trận đấu" });
            }

            return Json(match);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi API GetMatch");
            return StatusCode(500, new { Error = "Lỗi máy chủ" });
        }
    }
    public async Task<IActionResult> GetMatchParticipants(string matchId)
    {
        try
        {
            var participants = await scoring.GetParticipantsAsync(matchId);
            if (participants.Count == 0)
                return NotFound(new { message = "Không tìm thấy thông tin trận đấu" });

            if (participants.Count == 1)
                return Ok(new { VanDongVien1 = participants[0] });

            return Ok(new { VanDongVien1 = participants[0], VanDongVien2 = participants[1] });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi khi lấy thông tin người tham gia");
            return StatusCode(500, new { message = "Có lỗi xảy ra khi xử lý yêu cầu" });
        }
    }

    [HttpPost]
    [Authorize(Roles = SD.Role_Admin + "," + SD.Role_Employee)]
    public async Task<IActionResult> SubmitMatchResult([FromBody] Scoreupdate scoreData)
    {
        try
        {
            if (string.IsNullOrEmpty(scoreData.MatchId) ||
                string.IsNullOrEmpty(scoreData.BlueParticipantId) ||
                string.IsNullOrEmpty(scoreData.RedParticipantId))
            {
                return BadRequest(new { message = "Thông tin trận đấu không đầy đủ" });
            }

            var result = await scoring.SubmitMatchAsync(scoreData);
            if (result.Error != null)
            {
                var error = new { message = result.Error };
                if (result.IsInvalid)
                    return BadRequest(error);
                return result.IsFuture ? Conflict(error) : NotFound(error);
            }

            await live.FinishAsync(scoreData.MatchId);
            await repair.AfterResultAsync(scoreData.MatchId);
            return Ok(new
            {
                message = "Đã lưu kết quả thành công",
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi khi lưu kết quả trận đấu");
            return StatusCode(500, new { message = "Có lỗi xảy ra khi lưu kết quả" });
        }
    }

    [HttpPost]
    [Authorize(Roles = SD.Role_Admin + "," + SD.Role_Employee)]
    public async Task<IActionResult> SubmitPerformanceScore([FromBody] PerformanceScoreDto performanceData)
    {
        try
        {
            var result = await scoring.SubmitPerformanceAsync(performanceData);
            if (result.Error != null)
            {
                var error = new { message = result.Error };
                return result.IsFuture ? Conflict(error) : NotFound(error);
            }

            return Ok(new
            {
                message = "Chấm điểm biểu diễn thành công",
                scoreId = result.ScoreId
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi khi lưu điểm biểu diễn");
            return StatusCode(500, new { message = "Có lỗi xảy ra khi chấm điểm" });
        }
    }
}

public class PerformanceScoreDto
{
    public float FinalScore { get; set; }
    public string Danhgia { get; set; }
    public string ParticipantId { get; set; }
    public string MatchId { get; set; }
    public string? loaitructiep { get; set; }
}

public class Scoreupdate
{
    public string MatchId { get; set; }
    public string BlueParticipantId { get; set; }
    public string RedParticipantId { get; set; }
    public string BlueScore { get; set; }
    public string RedScore { get; set; }
    public int BlueCautions { get; set; }
    public int RedCautions { get; set; }
    // Cách kết thúc trận: SCORING, WO, KO, DISQ, Advance, RSC.
    public string? Result { get; set; }
    // "blue" hoặc "red"; bắt buộc khi điểm không quyết định được người thắng.
    public string? Winner { get; set; }
}
