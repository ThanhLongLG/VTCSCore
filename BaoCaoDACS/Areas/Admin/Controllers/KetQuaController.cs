using BaoCaoDACS.Areas.Admin.Models;
using System.Text.Json;
using BaoCaoDACS.Models;
using BaoCaoDACS.Reponsitory;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using BaoCaoDACS.Services;

namespace BAO_CAO.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = SD.Role_Admin)]
public class KetQuaController(
    IScoreFormOptionsService _options,
    IKetquareponsitory _ketquareponsitory,
    ILogger<KetQuaController> _logger,
    IResultManagementService results) : Controller
{
    public async Task<IActionResult> Index(string? searchString, int page = 1)
    {
        try
        {
            var result = await results.GetIndexAsync(searchString, page);
            ViewBag.Pagination = result.Pagination;
            ViewBag.TotalCount = result.TotalCount;
            return View(result.Model);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi khi tải danh sách kết quả");
            return View("Error");
        }
    }

    [HttpGet]
    public async Task<IActionResult> TournamentResults(int? tournamentId, string? searchString)
    {
        return PartialView("_TournamentResults", await results.GetResultsAsync(tournamentId, searchString));
    }

    public async Task<IActionResult> Display(int id)
    {
        var ketQua = await _ketquareponsitory.GetByIdAsync(id);
        return ketQua == null ? NotFound() : View(ketQua);
    }

    [HttpGet]
    public async Task<IActionResult> Update(int id)
    {
        try
        {
            var score = await _ketquareponsitory.GetByIdAsync(id);
            if (score == null)
            {
                return NotFound();
            }

            await PrepareDropdownListsForScore(score);

            return View(score);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi khi tải trang cập nhật điểm số");
            return RedirectToAction("Index");
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Update(int id, Socre score)
    {
        if (id != score.ScoreId)
        {
            return NotFound();
        }

        _logger.LogInformation($"Received values: ParticipantId={score.ParticipantId}, MatchId={score.MatchId}");

        if (!ModelState.IsValid)
        {
            var errors = ModelState
                .Where(x => x.Value.Errors.Count > 0)
                .Select(x => new { x.Key, Errors = x.Value.Errors.Select(e => e.ErrorMessage) });
            _logger.LogWarning($"Validation errors: {JsonSerializer.Serialize(errors)}");
        }

        try
        {
            var (found, error) = await results.UpdateAsync(id, score);
            if (!found)
                return NotFound();
            if (error != null)
            {
                // Chỉ hiện lý do từ chối, không hiện lỗi bắt buộc của các thuộc tính điều hướng.
                ModelState.Clear();
                ModelState.AddModelError("", error);
                await PrepareDropdownListsForScore(score);
                return View(score);
            }

            TempData["SuccessMessage"] = "Cập nhật điểm số thành công!";
            return RedirectToAction(nameof(Index));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Chi tiết lỗi cập nhật: {ErrorMessage}", ex.Message);

            ModelState.AddModelError("", "Có lỗi xảy ra. Vui lòng thử lại.");
            await PrepareDropdownListsForScore(score);
            return View(score);
        }
    }

    private async Task PrepareDropdownListsForScore(Socre score)
    {
        ViewBag.Participants = await _options.GetParticipantSelectList(score.ParticipantId);
        ViewBag.Matches = await _options.GetMatchSelectList(score.MatchId);
    }

    [HttpGet]
    public async Task<IActionResult> Delete(int id)
    {
        var ketQua = await _ketquareponsitory.GetByIdAsync(id);
        return ketQua == null ? NotFound() : View(ketQua);
    }

    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        try
        {
            var error = await results.DeleteAsync(id);
            if (error != null)
                TempData["ErrorMessage"] = error;
            else
                TempData["SuccessMessage"] = "Xóa kết quả thành công!";
            return RedirectToAction(nameof(Index));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi khi xóa kết quả");
            TempData["ErrorMessage"] = "Không thể xóa kết quả này.";
            return RedirectToAction(nameof(Index));
        }
    }

    [HttpGet]
    public async Task<IActionResult> SuggestSecondParticipant(string matchId, string firstParticipantId, int take = 10)
    {
        if (string.IsNullOrWhiteSpace(matchId) || string.IsNullOrWhiteSpace(firstParticipantId))
            return BadRequest(new { message = "Thiếu matchId hoặc firstParticipantId" });

        var result = await results.SuggestAsync(matchId, firstParticipantId, take);
        if (result.Error != null)
            return NotFound(new { message = result.Error });

        return Ok(result.Suggestions);
    }

    [HttpGet]
    public async Task<IActionResult> Add(int? tournamentId = null, string matchId = null)
    {
        var model = new Socre();

        if (!string.IsNullOrEmpty(matchId))
        {
            var match = await results.FindMatchAsync(matchId);
            if (match == null)
            {
                ModelState.AddModelError("", "Trận đấu không tồn tại");
                return View(model);
            }

            model.MatchId = matchId;
        }

        await PrepareDropdownsForAdd(model);

        if (!string.IsNullOrEmpty(matchId))
        {
            var existing = await results.GetParticipantIdsAsync(matchId);

            if (existing.Count == 1)
            {
                ViewBag.FirstParticipantId = existing[0];
                ViewBag.MatchId = matchId;
            }
        }

        return View(model);
    }

    private async Task PrepareDropdownsForAdd(Socre score)
    {
        var tournamentId = string.IsNullOrEmpty(score.MatchId)
            ? null
            : (await results.FindMatchAsync(score.MatchId))?.TournamentID;

        ViewBag.Tournaments = await _options.GetTournamentSelectList(tournamentId);
        ViewBag.Matches = await _options.GetMatchSelectListByTournament(tournamentId);
        ViewBag.Participants = await _options.GetParticipantByTournament(tournamentId);
    }

    [HttpGet]
    public async Task<IActionResult> GetMatchesByTournament(int tournamentId)
    {
        return PartialView("_Options", await _options.GetMatchOptions(tournamentId));
    }

    [HttpGet]
    public async Task<IActionResult> GetParticipantsByTournament(int tournamentId)
    {
        return PartialView("_Options", await _options.GetParticipantByTournament(tournamentId));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Add(Socre score, string matchId = null)
    {
        try
        {
            if (!string.IsNullOrEmpty(matchId))
                score.MatchId = matchId;

            ModelState.Remove("participant");
            ModelState.Remove("match");

            var result = await results.AddAsync(score, ModelState.IsValid);
            foreach (var error in result.Errors)
                ModelState.AddModelError(error.Key, error.Message);

            if (!ModelState.IsValid)
            {
                await PrepareDropdownsForAdd(score);
                ViewBag.MatchId = matchId;
                return View(score);
            }

            if (result.NeedsOpponent)
            {
                TempData["InfoMessage"] = "Hãy thêm kết quả cho vận động viên tiếp theo!";
                return RedirectToAction("Add", new { matchId = matchId });
            }
            else
            {
                TempData["SuccessMessage"] = "Đã thêm điểm số thành công!";
                return RedirectToAction("Display", "TranDau", new { area = "Admin", id = matchId });
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi khi thêm điểm số");
            await PrepareDropdownsForAdd(score);
            ViewBag.MatchId = matchId;
            ModelState.AddModelError("", "Có lỗi xảy ra. Vui lòng thử lại.");
            return View(score);
        }
    }
}
