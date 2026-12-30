using BAO_CAO.Models;
using BaoCaoDACS.Areas.Admin.Models;
using BaoCaoDACS.Models;
using BaoCaoDACS.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace BAO_CAO.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = SD.Role_Admin)]
public class BracketController : Controller
{
    private readonly AppDbContext _context;
    private readonly IBracketPreviewService _bracketPreviewService;
    private readonly IBracketGenerationService _bracketGenerationService;

    public BracketController(
        AppDbContext context,
        IBracketPreviewService bracketPreviewService,
        IBracketGenerationService bracketGenerationService)
    {
        _context = context;
        _bracketPreviewService = bracketPreviewService;
        _bracketGenerationService = bracketGenerationService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(int? tournamentId)
    {
        var model = new BracketPreviewViewModel
        {
            Request = new BracketPreviewRequest
            {
                TournamentId = tournamentId,
                StartAt = DateTime.Today.AddDays(1).AddHours(8)
            }
        };
        await PopulateAsync(model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Preview(BracketPreviewViewModel model)
    {
        await PopulateAsync(model);
        if (!ModelState.IsValid)
        {
            return View("Index", model);
        }

        var (rounds, error) = await _bracketPreviewService.BuildAsync(model.Request);
        model.Rounds = rounds;
        model.Error = error;
        return View("Index", model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Confirm(BracketPreviewViewModel model)
    {
        await PopulateAsync(model);
        if (!ModelState.IsValid)
        {
            return View("Index", model);
        }

        var result = await _bracketGenerationService.GenerateAsync(model.Request);
        if (!result.Succeeded)
        {
            model.Error = result.Error;
            var (rounds, _) = await _bracketPreviewService.BuildAsync(model.Request);
            model.Rounds = rounds;
            return View("Index", model);
        }

        TempData["SuccessMessage"] = $"Đã tạo {result.MatchCount} trận đấu từ sơ đồ.";
        return RedirectToAction(nameof(Index), new { tournamentId = model.Request.TournamentId });
    }

    [HttpGet]
    public async Task<IActionResult> Plan(int? tournamentId)
    {
        var request = new TournamentPlanRequest { TournamentId = tournamentId };
        if (tournamentId.HasValue)
        {
            var start = await _context.Tournaments.Where(t => t.TournamentID == tournamentId)
                .Select(t => (DateTime?)t.StartDate)
                .SingleOrDefaultAsync(HttpContext.RequestAborted);
            request.StartAt = start?.Date + request.DayStart;
        }
        return await PlanViewAsync(request);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> PlanPreview(TournamentPlanRequest request,
        [FromServices] ITournamentPlanService service)
    {
        var preview = ModelState.IsValid ? await service.PreviewAsync(request, HttpContext.RequestAborted) : null;
        return await PlanViewAsync(request, preview);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> PlanConfirm(TournamentPlanRequest request,
        [FromServices] ITournamentPlanService service)
    {
        if (!ModelState.IsValid) return await PlanViewAsync(request);
        var result = await service.ConfirmAsync(request, HttpContext.RequestAborted);
        if (!result.Succeeded)
        {
            ModelState.AddModelError("", result.Error!);
            return await PlanViewAsync(request);
        }

        TempData["SuccessMessage"] = $"Đã lập lịch {result.MatchCount} trận đấu.";
        return RedirectToAction(nameof(Plan), new { tournamentId = request.TournamentId });
    }

    private async Task<IActionResult> PlanViewAsync(TournamentPlanRequest request, TournamentPlanPreview? preview = null)
    {
        var tournaments = await _context.Tournaments.AsNoTracking().OrderBy(t => t.StartDate)
            .Select(t => new SelectListItem { Value = t.TournamentID.ToString(), Text = t.Name })
            .ToListAsync(HttpContext.RequestAborted);
        return View("Plan", new TournamentPlanViewModel(request, tournaments, preview));
    }

    private async Task PopulateAsync(BracketPreviewViewModel model)
    {
        model.Tournaments = await _context.Tournaments
            .AsNoTracking()
            .OrderBy(tournament => tournament.StartDate)
            .Select(tournament => new SelectListItem
            {
                Value = tournament.TournamentID.ToString(),
                Text = tournament.Name,
                Selected = tournament.TournamentID == model.Request.TournamentId
            })
            .ToListAsync();

        model.Participants = model.Request.TournamentId is null
            ? []
            : await _context.Participants
                .AsNoTracking()
                .Where(participant => participant.TournamentID == model.Request.TournamentId)
                .OrderBy(participant => participant.FullName)
                .Select(participant => new BracketParticipantOption(
                    participant.ParticipantID,
                    participant.FullName,
                    participant.CanNang,
                    model.Request.ParticipantIds.Contains(participant.ParticipantID)))
                .ToListAsync();
    }
}
