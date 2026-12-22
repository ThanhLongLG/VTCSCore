using BaoCaoDACS.Services;
using Microsoft.AspNetCore.Mvc;

namespace BaoCaoDACS.Controllers;

public class LiveController(ILiveScoreService live) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index() => View(await live.ListAsync());

    /// <summary>Full-screen scoreboard for the arena display.</summary>
    [HttpGet]
    public async Task<IActionResult> Board(string id) =>
        await live.GetAsync(id) is { } match ? View(match) : NotFound();
}
