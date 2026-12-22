using System.Drawing.Printing;
using BaoCaoDACS.Areas.Admin.Models;
using BaoCaoDACS.Models;
using BaoCaoDACS.Reponsitory;
using BaoCaoDACS.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace BAO_CAO.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = SD.Role_Admin)]
    public class TranDauController : Controller
    {

        private readonly INguoidungreponsitory _nguoidungreponsitory;
        private readonly ITranDaureponsitory _tranDaureponsitory;
        private readonly IKetquareponsitory _ketquareponsitory;
        private readonly ILoaiHinhreponsitory _loaihreponsitory;
        private readonly ILogger<NguoiDungController> _logger;
        private readonly AppDbContext _context;
        private readonly IRankingService _rankingService;
        private readonly IMatchCreationService _matchCreationService;
        public TranDauController(
            INguoidungreponsitory nguoidungreponsitory, 
            ILogger<NguoiDungController> logger,
            AppDbContext context,
            ITranDaureponsitory tranDaureponsitory,
            IKetquareponsitory ketquareponsitory,
            ILoaiHinhreponsitory loaihreponsitory,
            IRankingService rankingService,
            IMatchCreationService matchCreationService
            )
           
        {
            _tranDaureponsitory = tranDaureponsitory;
            _ketquareponsitory = ketquareponsitory;
            _loaihreponsitory = loaihreponsitory;
            _nguoidungreponsitory= nguoidungreponsitory;
                 _logger = logger;
            _context = context;
            _rankingService= rankingService ;
            _matchCreationService = matchCreationService;
        }

        public async Task<IActionResult> Index(string? searchValue, int page = 1)
        {
            var keyword = searchValue?.Trim();
            var query = _context.match.AsNoTracking();

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                query = query.Where(match =>
                    match.MatchId.Contains(keyword) ||
                    match.Vongdau.Contains(keyword) ||
                    (match.Tournament != null && match.Tournament.Name.Contains(keyword)));
            }

            var result = await query
                .GroupBy(match => new
                {
                    match.TournamentID,
                    TournamentName = match.Tournament != null
                        ? match.Tournament.Name
                        : "Chưa gắn giải đấu"
                })
                .Select(group => new MatchTournamentGroupViewModel
                {
                    TournamentId = group.Key.TournamentID,
                    TournamentName = group.Key.TournamentName,
                    MatchCount = group.Count()
                })
                .OrderBy(group => group.TournamentId == null)
                .ThenBy(group => group.TournamentName)
                .ThenBy(group => group.TournamentId)
                .ToPagedResultAsync(page, 10);
            ViewBag.Pagination = result.Pagination(nameof(searchValue), searchValue);
            ViewBag.TotalCount = result.TotalCount;

            return View(new MatchAdminIndexViewModel
            {
                SearchValue = keyword,
                TotalMatches = await query.CountAsync(),
                TournamentGroups = result.Items
            });
        }

        [HttpGet]
        public async Task<IActionResult> TournamentMatches(int? tournamentId, string? searchValue)
        {
            var keyword = searchValue?.Trim();
            var query = _context.match
                .AsNoTracking()
                .AsSplitQuery()
                .Include(match => match.LoaiHinhThiDau)
                .Include(match => match.Participants).ThenInclude(assignment => assignment.Participant)
                .Include(match => match.Socre).ThenInclude(score => score.participant)
                .Where(match => match.TournamentID == tournamentId);

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                query = query.Where(match =>
                    match.MatchId.Contains(keyword) ||
                    match.Vongdau.Contains(keyword) ||
                    (match.Tournament != null && match.Tournament.Name.Contains(keyword)));
            }

            var matches = await query
                .OrderBy(match => match.Date)
                .ThenBy(match => match.MatchId)
                .ToListAsync();

            return PartialView("_TournamentMatches", matches);
        }

        [HttpGet]
        public async Task<IActionResult> Add()
        {
            var model = new CreateMatchViewModel
            {
                Date = DateTime.Now.AddHours(1)
            };

            await PrepareCreateFormAsync(model);
            return View(model);
        }

        [HttpGet]
        public async Task<IActionResult> ParticipantsForTournament(int tournamentId)
        {
            var participants = await _context.Participants
                .AsNoTracking()
                .Where(participant => participant.TournamentID == tournamentId)
                .OrderBy(participant => participant.FullName)
                .Select(participant => new
                {
                    id = participant.ParticipantID,
                    text = participant.FullName
                })
                .ToListAsync();

            return Json(participants);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Add(CreateMatchViewModel model)
        {
            if (!ModelState.IsValid)
            {
                await PrepareCreateFormAsync(model);
                return View(model);
            }

            try
            {
                var result = await _matchCreationService.CreateAsync(model);
                if (!result.Succeeded)
                {
                    ModelState.AddModelError(string.Empty, result.Error!);
                    await PrepareCreateFormAsync(model);
                    return View(model);
                }

                TempData["SuccessMessage"] = "Đã tạo trận đấu và gán vận động viên thành công!";
                return RedirectToAction(nameof(Display), new { id = result.Match!.MatchId });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi tạo trận đấu");
                ModelState.AddModelError(string.Empty, "Có lỗi xảy ra. Vui lòng thử lại.");
                await PrepareCreateFormAsync(model);
                return View(model);
            }
        }

        private async Task PrepareCreateFormAsync(CreateMatchViewModel model)
        {
            ViewBag.LoaiHinhThiDauList = await GetLoaiHinhThiDauSelectList(model.LoaiHinhThiDauId);
            ViewBag.Tournaments = await _context.Tournaments
                .AsNoTracking()
                .OrderBy(tournament => tournament.StartDate)
                .Select(tournament => new SelectListItem
                {
                    Value = tournament.TournamentID.ToString(),
                    Text = tournament.Name,
                    Selected = tournament.TournamentID == model.TournamentID
                })
                .ToListAsync();

            ViewBag.Participants = model.TournamentID is null
                ? new List<SelectListItem>()
                : await _context.Participants
                    .AsNoTracking()
                    .Where(participant => participant.TournamentID == model.TournamentID)
                    .OrderBy(participant => participant.FullName)
                    .Select(participant => new SelectListItem
                    {
                        Value = participant.ParticipantID,
                        Text = participant.FullName
                    })
                    .ToListAsync();
        }
            private async Task<IEnumerable<SelectListItem>> GetLoaiHinhThiDauSelectList(int selectedId = 0)
            {
                return (await _loaihreponsitory.GetAllAsync())
                    .Select(l => new SelectListItem
                    {
                        Value = l.LoaiHinhThiDauId.ToString(),
                        Text = $"{l.Name} - {l.MonVo}",
                        Selected = l.LoaiHinhThiDauId == selectedId
                    })
                    .ToList();
            }

            // Phương thức helper để chuẩn bị dropdown giải đấu, sử dụng int? thay vì string
            private async Task PrepareToumamentDropdownAsync(int? selectedTournamentId = null)
            {
                var tournaments = await _context.Tournaments.AsNoTracking()
                    .Select(t => new SelectListItem
                    {
                        Value = t.TournamentID.ToString(),
                        Text = t.Name,
                        Selected = t.TournamentID == selectedTournamentId
                    })
                    .ToListAsync();

                // Thêm tùy chọn "Không tham gia giải đấu"
                tournaments.Insert(0, new SelectListItem
                {
                    Value = "",
                    Text = "-- Không tham gia giải đấu --",
                    Selected = selectedTournamentId == null
                });

                ViewBag.Tournaments = tournaments;
            }
        public async Task<IActionResult> Display(string id)
        {
            var match = await _tranDaureponsitory.GetByIdAsync(id);
            if (match == null)
            {
                return NotFound();
            }
            return View(match);
        }

        [HttpGet]
        public async Task<IActionResult> Delete(string id)
        {
            var match = await _tranDaureponsitory.GetByIdAsync(id);
            if (match == null)
            {
                return NotFound();
            }
            return View(match); // Hiển thị trang xác nhận xóa
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            await _tranDaureponsitory.DeleteAsync(id);
            return RedirectToAction(nameof(Index)); // Hoặc trang khác sau khi xóa
        }





        public async Task<IActionResult> Update(string id)
        {
            var match = await _tranDaureponsitory.GetByIdAsync(id);
            if (match == null)
            {
                return NotFound();
            }
            var loaiHinhThiDauList = (await _loaihreponsitory.GetAllAsync())
                .Select(l => new SelectListItem
                {
                    Value = l.LoaiHinhThiDauId.ToString(),
                    Text = $"{l.Name} - {l.MonVo}"
                })
                .ToList();
            ViewBag.LoaiHinhThiDauList = loaiHinhThiDauList;

            var tournaments = await _context.Tournaments.AsNoTracking().ToListAsync();
            ViewBag.Tournaments = new SelectList(tournaments, "TournamentID", "Name", match.TournamentID);

            return View(match);
        }
        [HttpPost]
        public async Task<IActionResult> Update(string id, Match match)
        {
            if (id != match.MatchId.ToString())
            {
                return NotFound();
            }
           
            if (ModelState.IsValid)
            {
                try
                {
                    // Tìm khách hàng cũ để cập nhật

                    var existingCustomer = await _tranDaureponsitory.GetByIdAsync(id);
                    if (existingCustomer == null)
                    {
                        return NotFound();
                    }

                    // Cập nhật tất cả các thuộc tính
                    
                    existingCustomer.Hangcan = match.Hangcan;
                    existingCustomer.SanDau = match.SanDau;
                    existingCustomer.Date = match.Date;
                    existingCustomer.Vongdau = match.Vongdau;
                    existingCustomer.Trongtai = match.Trongtai;
                    existingCustomer.trangthai = match.trangthai;
                    existingCustomer.TournamentID = match.TournamentID;
                    existingCustomer.LoaiHinhThiDauId = match.LoaiHinhThiDauId;

                    var loaiHinhThiDau = await _loaihreponsitory.GetByIdAsync(match.LoaiHinhThiDauId);
                    if (loaiHinhThiDau == null)
                    {
                        ModelState.AddModelError("LoaiHinhThiDauId", "Loại hình thi đấu không tồn tại");
                        var loaiHinhThiDauListItems = (await _loaihreponsitory.GetAllAsync())
                            .Select(l => new SelectListItem
                            {
                                Value = l.LoaiHinhThiDauId.ToString(),
                                Text = $"{l.Name} - {l.MonVo}",
                                Selected = l.LoaiHinhThiDauId == match.LoaiHinhThiDauId
                            }).ToList();
                        ViewBag.LoaiHinhThiDauList = loaiHinhThiDauListItems;
                        return View(match);
                    }
                    // Lưu thay đổi vào cơ sở dữ liệu
                    await _tranDaureponsitory.UpdateAsync(existingCustomer);

                    return RedirectToAction(nameof(Index));
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Lỗi khi cập nhật trận đấu");
                    ModelState.AddModelError("", "Có lỗi xảy ra khi cập nhật trận đấu. Vui lòng thử lại.");
                }
            }
            var tournaments = await _context.Tournaments.AsNoTracking().ToListAsync();
            ViewBag.Tournaments = new SelectList(tournaments, "TournamentID", "Name", match.TournamentID);
            return View(match);
        }
    }   
}
