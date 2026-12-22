using BaoCaoDACS.Services;
using Microsoft.AspNetCore.Mvc;

namespace BaoCaoDACS.Controllers;

public class TournamentController(ITournamentDetailsService tournaments) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken) =>
        await tournaments.GetAsync(id, cancellationToken) is { } model ? View(model) : NotFound();
}
