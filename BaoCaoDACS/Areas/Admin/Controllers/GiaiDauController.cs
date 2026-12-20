using BaoCaoDACS.Services;
using System.Drawing.Printing;
using BAO_CAO.Areas.Admin.Controllers;
using BaoCaoDACS.Areas.Admin.Models;
using BaoCaoDACS.Models;
using BaoCaoDACS.Reponsitory;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace BaoCaoDACS.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = SD.Role_Admin)]
    public class GiaiDauController : Controller
    {

        private readonly INguoidungreponsitory _nguoidungreponsitory;
        private readonly IGiaiDaureponsitory _igaiDaureponsitory;
        private readonly ILogger<NguoiDungController> _logger;
        private readonly AppDbContext _context;
        private readonly ILoaiHinhreponsitory _IloaiHinhreponsitory;
        private readonly IImageUploadService _images;
        private readonly IWebHostEnvironment _environment;

        public GiaiDauController(
            INguoidungreponsitory nguoidungreponsitory,
            ILogger<NguoiDungController> logger,
            IGiaiDaureponsitory giaiDaureponsitory,
            AppDbContext context,
            ILoaiHinhreponsitory iloaiHinhreponsitory,
            IWebHostEnvironment environment,
            IImageUploadService images)
        {
            _environment = environment;
            _images = images;
            _igaiDaureponsitory = giaiDaureponsitory;
            _nguoidungreponsitory = nguoidungreponsitory;
            _logger = logger;
            _context = context;
            _IloaiHinhreponsitory = iloaiHinhreponsitory;
        }

        public async Task<IActionResult> Index(string? searchValue, int page = 1)
        {
            var result = await _igaiDaureponsitory.Query(searchValue)
                .OrderBy(t => t.TournamentID)
                .ToPagedResultAsync(page, 10);
            var ids = result.Items.Select(t => t.TournamentID).ToList();
            var participantCounts = await _context.Participants.AsNoTracking()
               .Where(p => p.TournamentID.HasValue && ids.Contains(p.TournamentID.Value))
               .GroupBy(p => p.TournamentID)
               .ToDictionaryAsync(g => g.Key, g => g.Count());

            // Lưu vào ViewBag để sử dụng trong view
            ViewBag.ParticipantCounts = participantCounts;

            ViewBag.Pagination = result.Pagination(nameof(searchValue), searchValue);
            ViewBag.TotalCount = result.TotalCount;
            ViewBag.searchValue = searchValue;
            return View(result.Items);
        }
        public async Task<IActionResult> Add()
        {
            var loaiHinhThiDauList = (await _IloaiHinhreponsitory.GetAllAsync())
                .Select(l => new SelectListItem
                {
                    Value = l.LoaiHinhThiDauId.ToString(),
                    Text = $"{l.Name} - {l.MonVo}"
                })
                .ToList();
            ViewBag.LoaiHinhThiDauList = loaiHinhThiDauList;
            return View(new Tournament
            {
                StartDate = DateTime.Now,
                EndDate = DateTime.Now.AddDays(7),
                Status = "Upcoming"
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Add([Bind("Name,StartDate,EndDate,Location,DoiTuongThamGia,Status,QuyMoiaiDa,HinhThucThiDau,BanToChuc,LoaiHinhThiDauId,Phithamgia")] Tournament tournament, IFormFile mainImageFile, List<IFormFile> additionalImageFiles)
        {
            if (_images.Validate(mainImageFile, required: true) is string mainError)
                ModelState.AddModelError(nameof(mainImageFile), mainError);

            if (additionalImageFiles != null)
            {
                foreach (var file in additionalImageFiles)
                {
                    if (_images.Validate(file, required: false) is string error)
                        ModelState.AddModelError(nameof(additionalImageFiles), error);
                }
            }

            if (ModelState.IsValid)
            {
            
                try
                {
                   
                    var loaiHinhThiDau = await _context.loaiHinhThiDau.FindAsync(tournament.LoaiHinhThiDauId);
                    if (loaiHinhThiDau == null)
                    {
                        ModelState.AddModelError("LoaiHinhThiDauId", "Loại hình thi đấu không tồn tại");
                    }
                    else
                    {
                        if (mainImageFile != null)
                        {
                            tournament.ImageUrl = await _images.SaveAsync(mainImageFile, string.Empty);
                        }
                        if (additionalImageFiles != null)
                        {
                            tournament.ImageUrls = new List<string>();
                            foreach (var file in additionalImageFiles)
                            {
                                if (file is not { Length: > 0 })
                                    continue;

                                tournament.ImageUrls.Add(await _images.SaveAsync(file, string.Empty));
                            }
                        }
                        await _context.AddAsync(tournament);
                        await _context.SaveChangesAsync();
                        TempData["SuccessMessage"] = $"Đã thêm giải đấu {tournament.Name} thành công!";
                        return RedirectToAction("Index");
                    }
                }
                catch (Exception ex)
                {
                    while (ex.InnerException != null)
                    {
                        ex = ex.InnerException;
                    }
                    ModelState.AddModelError("", $"Có lỗi xảy ra: {ex.Message}");
                }
            }
            ViewBag.LoaiHinhThiDauList = await GetLoaiHinhThiDauSelectList(tournament.LoaiHinhThiDauId); // Thêm await ở đây
            return View(tournament);
        }
        private async Task<IEnumerable<SelectListItem>> GetLoaiHinhThiDauSelectList(int selectedId = 0)
        {
            return (await _IloaiHinhreponsitory.GetAllAsync())
                .Select(l => new SelectListItem
                {
                    Value = l.LoaiHinhThiDauId.ToString(),
                    Text = $"{l.Name} - {l.MonVo}",
                    Selected = l.LoaiHinhThiDauId == selectedId
                })
                .ToList();
        }
        public async Task<IActionResult> Display(int id)
        {
            var giadau = await _igaiDaureponsitory.GetByIdAsync(id);
            if (giadau == null)
            {
                return NotFound();
            }
            return View(giadau);
        }

        public async Task<IActionResult> Delete(int id)
        {
            var giadau = await _igaiDaureponsitory.GetByIdAsync(id);
            if (giadau == null)
            {
                return NotFound();
            }
            return View(giadau);
        }
        [HttpPost, ActionName("Delete")]
        public async Task<IActionResult> DeleteConfired(int id)
        {
            var tournament = await _igaiDaureponsitory.GetByIdAsync(id);
            if (tournament == null)
            {
                return NotFound();
            }
            try
            {
                await _igaiDaureponsitory.DeleteAsync(id);
                return RedirectToAction(nameof(Index));
            }
            catch (DbUpdateException ex)
            {
                ModelState.AddModelError("", "Không thể xóa vì còn dữ liệu liên quan.");
                ViewBag.ErrorMessage = "Không thể xóa vì còn dữ liệu liên quan.";
                return View(tournament); 
            }
        }



        [HttpGet]
        public async Task<IActionResult> Update(int id)
        {
            var giadau = await _igaiDaureponsitory.GetByIdAsync(id);
            if (giadau == null)
            {
                return NotFound();
            }
            var loaiHinhThiDauList = await _IloaiHinhreponsitory.GetAllAsync();
            if (loaiHinhThiDauList != null && loaiHinhThiDauList.Any())
            {
                var selectListItems = loaiHinhThiDauList.Select(x => new SelectListItem 
                { 
                    Value = x.LoaiHinhThiDauId.ToString(), 
                    Text = $"{x.Name} - {x.MonVo}",
                    Selected = x.LoaiHinhThiDauId == giadau.LoaiHinhThiDauId
                }).ToList();
                ViewBag.LoaiHinhThiDauList = selectListItems;
            }
            else
            {
                ViewBag.LoaiHinhThiDauList = new List<SelectListItem>();
            }
            return View(giadau);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Update(int id, [Bind("TournamentID,Name,StartDate,EndDate,Location,HinhThucThiDau,DoiTuongThamGia,QuyMoiaiDa,BanToChuc,Status,LoaiHinhThiDauId,ImageUrl,ImageUrls,Phithamgia")]  Tournament tournament, IFormFile? imageFile)
        {
            if (id != tournament.TournamentID)
            {
                return NotFound();
            }
            if (_images.Validate(imageFile, required: false) is string error)
                ModelState.AddModelError(nameof(imageFile), error);

            if (!ModelState.IsValid)
            {
                var loaiHinhThiDauList = (await _IloaiHinhreponsitory.GetAllAsync())
                    .Select(l => new SelectListItem
                    {
                        Value = l.LoaiHinhThiDauId.ToString(),
                        Text = $"{l.Name} - {l.MonVo}",
                        Selected = l.LoaiHinhThiDauId == tournament.LoaiHinhThiDauId
                    }).ToList();
                ViewBag.LoaiHinhThiDauList = loaiHinhThiDauList;
                return View(tournament);
            }
            try
            {
                var existingTournament = await _igaiDaureponsitory.GetByIdAsync(id);
                if (existingTournament == null)
                {
                    return NotFound();
                }
                if (imageFile != null && imageFile.Length > 0)
                {
                    var newImageUrl = await _images.SaveAsync(imageFile, string.Empty);
                    var oldName = Path.GetFileName(existingTournament.ImageUrl);
                    if (!string.IsNullOrEmpty(oldName) && oldName != "." && oldName != "..")
                    {
                        var folder = Path.GetFullPath(Path.Combine(_environment.WebRootPath, "images"));
                        var oldPath = Path.GetFullPath(Path.Combine(folder, oldName));
                        if (Path.GetRelativePath(folder, oldPath) == oldName && System.IO.File.Exists(oldPath))
                            System.IO.File.Delete(oldPath);
                    }

                    existingTournament.ImageUrl = newImageUrl;
                }
                // Cập nhật các thuộc tính
                existingTournament.Name = tournament.Name;
                existingTournament.StartDate = tournament.StartDate;
                existingTournament.EndDate = tournament.EndDate;
                existingTournament.Location = tournament.Location;
                existingTournament.HinhThucThiDau = tournament.HinhThucThiDau;
                existingTournament.DoiTuongThamGia = tournament.DoiTuongThamGia;
                existingTournament.QuyMoiaiDa = tournament.QuyMoiaiDa;
                existingTournament.BanToChuc = tournament.BanToChuc;
                existingTournament.Status = tournament.Status;
                existingTournament.Phithamgia = tournament.Phithamgia;
                existingTournament.LoaiHinhThiDauId = tournament.LoaiHinhThiDauId;

                _context.Entry(existingTournament).State = EntityState.Modified; 

                var loaiHinhThiDau = await _IloaiHinhreponsitory.GetByIdAsync(tournament.LoaiHinhThiDauId);
                if (loaiHinhThiDau == null)
                {
                    ModelState.AddModelError("LoaiHinhThiDauId", "Loại hình thi đấu không tồn tại");
                    var loaiHinhThiDauListItems = (await _IloaiHinhreponsitory.GetAllAsync())
                        .Select(l => new SelectListItem
                        {
                            Value = l.LoaiHinhThiDauId.ToString(),
                            Text = $"{l.Name} - {l.MonVo}",
                            Selected = l.LoaiHinhThiDauId == tournament.LoaiHinhThiDauId
                        }).ToList();
                    ViewBag.LoaiHinhThiDauList = loaiHinhThiDauListItems;
                    return View(tournament);
                }

                await _igaiDaureponsitory.UpdateAsync(existingTournament);
                await _context.SaveChangesAsync();
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                while (ex.InnerException != null)
                {
                    ex = ex.InnerException;
                }
                ModelState.AddModelError("", "Lỗi lưu dữ liệu: " + ex.Message);

                ModelState.AddModelError("", "Có lỗi xảy ra khi cập nhật giải đấu: " + ex.Message);
                var loaiHinhThiDauListItemsCatch = (await _IloaiHinhreponsitory.GetAllAsync())
                    .Select(l => new SelectListItem
                    {
                        Value = l.LoaiHinhThiDauId.ToString(),
                        Text = $"{l.Name} - {l.MonVo}",
                        Selected = l.LoaiHinhThiDauId == tournament.LoaiHinhThiDauId
                    }).ToList();
                ViewBag.LoaiHinhThiDauList = loaiHinhThiDauListItemsCatch;
                return View(tournament);
            }
        }

    }
}
