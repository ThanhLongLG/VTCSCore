using System.Drawing.Printing;
using System.Text.Json;
using BaoCaoDACS.Areas.Admin.Models;
using BaoCaoDACS.Models;
using BaoCaoDACS.Reponsitory;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using BaoCaoDACS.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using static System.Formats.Asn1.AsnWriter;

namespace BAO_CAO.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = SD.Role_Admin)]
    public class KetQuaController : Controller
    {
        private readonly IScoreFormOptionsService _options;
        private readonly IKetquareponsitory _ketquareponsitory;
        private readonly ILoaiHinhreponsitory _loaihreponsitory;
        private readonly ILogger<KetQuaController> _logger;
        private readonly AppDbContext _context;
        private readonly IRankingService _rankingService;
        public KetQuaController(
            IScoreFormOptionsService options,
            ILogger<KetQuaController> logger,
            AppDbContext context,
            IKetquareponsitory ketquareponsitory,
            ILoaiHinhreponsitory loaihreponsitory,
            IRankingService rankingService)
        {
            _options = options;
            _ketquareponsitory = ketquareponsitory;
            _loaihreponsitory = loaihreponsitory;
            _logger = logger;
            _context = context;
            _rankingService = rankingService;
        }

        // Danh sách kết quả
        public async Task<IActionResult> Index(string? searchString, int page = 1)
        {
            try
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
                ViewBag.Pagination = result.Pagination(nameof(searchString), searchString);
                ViewBag.TotalCount = result.TotalCount;

                return View(new ResultAdminIndexViewModel
                {
                    SearchValue = keyword,
                    TotalResults = await query.CountAsync(),
                    TournamentGroups = result.Items
                });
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

            var results = await query
                .OrderBy(score => score.match.Date)
                .ThenBy(score => score.MatchId)
                .ThenBy(score => score.participant.FullName)
                .ThenBy(score => score.ScoreId)
                .ToListAsync();

            return PartialView("_TournamentResults", results);
        }

        // Chi tiết kết quả
        public async Task<IActionResult> Display(int id)
        {
            var ketQua = await _ketquareponsitory.GetByIdAsync(id);

            if (ketQua == null)
            {
                return NotFound();
            }

            return View(ketQua);
        }
        [HttpGet]
        public async Task<IActionResult> Update(int id)
        {
            try
            {
                // Lấy thông tin điểm số hiện tại
                var score = await _ketquareponsitory.GetByIdAsync(id);
                if (score == null)
                {
                    return NotFound();
                }

                // Chuẩn bị dropdown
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
          
            // Kiểm tra ID
            if (id != score.ScoreId)
            {
                return NotFound();
            }


            _logger.LogInformation($"Received values: ParticipantId={score.ParticipantId}, MatchId={score.MatchId}");

            if (!ModelState.IsValid)
            {
                // Log chi tiết lỗi
                var errors = ModelState
                    .Where(x => x.Value.Errors.Count > 0)
                    .Select(x => new { x.Key, Errors = x.Value.Errors.Select(e => e.ErrorMessage) });
                _logger.LogWarning($"Validation errors: {JsonSerializer.Serialize(errors)}");
            }


            try
            {
                // Lấy đối tượng hiện tại
                var existingScore = await _ketquareponsitory.GetByIdAsync(id);
                if (existingScore == null)
                {
                    return NotFound();
                }

                // Cập nhật từng thuộc tính
                existingScore.KietQua = score.KietQua;
                existingScore.Danhgia = score.Danhgia;
                existingScore.Diem = score.Diem;
                existingScore.Kq = score.Kq;
                existingScore.ParticipantId = score.ParticipantId;
                existingScore.MatchId = score.MatchId;


                // Lưu thay đổi
                await _ketquareponsitory.UpdateAsync(existingScore);

                // Thông báo thành công
                TempData["SuccessMessage"] = "Cập nhật điểm số thành công!";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                // Ghi log lỗi chi tiết
                _logger.LogError(ex, "Chi tiết lỗi cập nhật: {ErrorMessage}", ex.Message);

                // Thêm lỗi vào ModelState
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

        // Xóa kết quả
        [HttpGet]
        public async Task<IActionResult> Delete(int id)
        {
            var ketQua = await _ketquareponsitory.GetByIdAsync(id);

            if (ketQua == null)
            {
                return NotFound();
            }

            return View(ketQua);
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            try
            {
                var score = await _ketquareponsitory.GetByIdAsync(id);
                var match = await _context.match.AsNoTracking().FirstOrDefaultAsync(m => m.MatchId == score.MatchId);


                await _ketquareponsitory.DeleteAsync(id);
                //  reset Elo cho giải
                if (match?.TournamentID != null)
                {
                    await _rankingService.RebuildTournamentAsync(match.TournamentID.Value);
                }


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

            var match = await _context.match.AsNoTracking()
                .FirstOrDefaultAsync(m => m.MatchId == matchId);

            if (match == null || match.TournamentID == null)
                return NotFound(new { message = "Không tìm thấy trận hoặc trận không thuộc giải đấu" });

            var first = await _context.Participants.AsNoTracking()
                .FirstOrDefaultAsync(p => p.ParticipantID == firstParticipantId);

            if (first?.UserId == null)
                return NotFound(new { message = "Không tìm thấy User của VĐV #1" });

            // gợi ý theo Elo + cân nặng + chiều cao + tuổi (bạn đã implement)
            var suggestions = await _rankingService.SuggestOpponentsAsync(
                first.UserId,
                match.TournamentID.Value,
                matchId,
                take);

            // Loại bỏ trường hợp đã được thêm vào match (để không trùng)
            var existParticipantIds = await _context.socre.AsNoTracking()
                .Where(s => s.MatchId == matchId)
                .Select(s => s.ParticipantId)
                .ToListAsync();

            suggestions = suggestions
                .Where(x => !existParticipantIds.Contains(x.ParticipantId))
                .ToList();

            return Ok(suggestions);
        }

        [HttpGet]
        public async Task<IActionResult> Add(int? tournamentId = null, string matchId = null)
        {
            var model = new Socre();

            if (!string.IsNullOrEmpty(matchId))
            {
                var match = await _context.match.AsNoTracking().FirstOrDefaultAsync(m => m.MatchId == matchId);
                if (match == null)
                {
                    ModelState.AddModelError("", "Trận đấu không tồn tại");
                    return View(model);
                }

                tournamentId = match.TournamentID;
                model.MatchId = matchId;
            }

            await PrepareDropdownsForAdd(model);

            // PHẦN GỢI Ý VĐV THỨ 2 – BẠN ĐÃ ĐẶT ĐÚNG CHỖ
            if (!string.IsNullOrEmpty(matchId))
            {
                var existing = await _context.socre.AsNoTracking()
                    .Where(s => s.MatchId == matchId)
                    .OrderBy(s => s.ScoreId)
                    .Select(s => s.ParticipantId)
                    .ToListAsync();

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
            int? tournamentId = null;

            
            if (!string.IsNullOrEmpty(score.MatchId))
            {
                var match = await _context.match
                    .AsNoTracking()
                    .FirstOrDefaultAsync(m => m.MatchId == score.MatchId);

                tournamentId = match?.TournamentID;
            }

            ViewBag.Tournaments = await _options.GetTournamentSelectList(tournamentId);
            ViewBag.Matches = await _options.GetMatchSelectListByTournament(tournamentId);
            ViewBag.Participants = await _options.GetParticipantByTournament(tournamentId);
        }
        [HttpGet]
        public async Task<IActionResult> GetMatchesByTournament(int tournamentId)
        {
            var options = await _options.GetMatchOptions(tournamentId);

            // Trả về HTML <option> để dùng với .load()
            return PartialView("_Options", options);
        }

        [HttpGet]
        public async Task<IActionResult> GetParticipantsByTournament(int tournamentId)
        {
            var options = await _options.GetParticipantByTournament(tournamentId);
            return PartialView("_Options", options);
        }


        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Add(Socre score, string matchId = null)
        {
            try
            {
               
                if (!string.IsNullOrEmpty(matchId))
                {
                    score.MatchId = matchId;
                }

                ModelState.Remove("participant");
                ModelState.Remove("match");

                var existingScore = await _context.socre.AsNoTracking()
                    .FirstOrDefaultAsync(s =>
                        s.ParticipantId == score.ParticipantId &&
                        s.MatchId == score.MatchId);

                if (existingScore != null)
                {
                    ModelState.AddModelError("", "Vận động viên này đã có điểm số trong trận đấu này.");
                    await PrepareDropdownsForAdd(score);
                    ViewBag.MatchId = matchId;
                    return View(score);
                }

                var participant = await _context.Participants.AsNoTracking()
                    .FirstOrDefaultAsync(p => p.ParticipantID == score.ParticipantId);

                if (participant == null)
                {
                    ModelState.AddModelError("ParticipantId", "Vận động viên không tồn tại.");
                    await PrepareDropdownsForAdd(score);
                    ViewBag.MatchId = matchId;  
                    return View(score);
                }

                var match = await _context.match.AsNoTracking()
                    .Include(m => m.LoaiHinhThiDau)
                    .FirstOrDefaultAsync(m => m.MatchId == score.MatchId);

                if (match == null)
                {
                    ModelState.AddModelError("MatchId", "Trận đấu không tồn tại.");
                    await PrepareDropdownsForAdd(score);
                    ViewBag.MatchId = matchId;
                    return View(score);
                }

                if (match.TournamentID.HasValue && participant.TournamentID != match.TournamentID)
                {
                    ModelState.AddModelError("ParticipantId", "Vận động viên phải thuộc cùng giải đấu với trận đấu.");
                }

                var isDoiKhang = string.Equals(
                    match.LoaiHinhThiDau?.Name,
                    "Đối Kháng",
                    StringComparison.OrdinalIgnoreCase);

                var registeredParticipantCount = await _context.socre
                    .CountAsync(item => item.MatchId == score.MatchId);

                if (isDoiKhang && registeredParticipantCount >= 2)
                {
                    ModelState.AddModelError("MatchId", "Trận đối kháng đã đủ hai vận động viên.");
                }

                if (string.IsNullOrEmpty(score.ParticipantId))
                {
                    ModelState.AddModelError("ParticipantId", "Vui lòng chọn vận động viên");
                }

                if (string.IsNullOrEmpty(score.MatchId))
                {
                    ModelState.AddModelError("MatchId", "Vui lòng chọn trận đấu");
                }

                if (!ModelState.IsValid)
                {
                    await PrepareDropdownsForAdd(score);
                    ViewBag.MatchId = matchId;
                    return View(score);
                }

                // Thêm điểm số
                await _ketquareponsitory.AddAsync(score);


                int soLuongScore = await _context.socre.CountAsync(s => s.MatchId == score.MatchId);
                _logger.LogInformation($"Loại hình: {isDoiKhang}, Số kết quả hiện tại: {soLuongScore}");
                if (isDoiKhang && soLuongScore < 2)
                {
                    TempData["InfoMessage"] = "Hãy thêm kết quả cho vận động viên tiếp theo!";
                    return RedirectToAction("Add", new { matchId = matchId });
                }
                else
                {
                    TempData["SuccessMessage"] = "Đã thêm điểm số thành công!";
                    // Quay lại trang chi tiết trận đấu hoặc danh sách kết quả của trận đấu đó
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
}
