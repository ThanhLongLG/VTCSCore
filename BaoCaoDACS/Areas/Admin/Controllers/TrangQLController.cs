using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using BaoCaoDACS.Models;

using BaoCaoDACS.Areas.Admin.Models;
using BaoCaoDACS.Reponsitory;
using BaoCaoDACS.Services;

namespace BAO_CAO.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = SD.Role_Admin)]
    public class TrangQLController : Controller
    {
        private readonly INguoidungreponsitory _nguoidungreponsitory;
        private readonly ITranDaureponsitory _tranDaureponsitory;
        private readonly IGiaiDaureponsitory _giaiDaureponsitory;
        private readonly IKetquareponsitory _ketquareponsitory;
        private readonly ILoaiHinhreponsitory _loaihreponsitory;
        private readonly ILogger<NguoiDungController> _logger;
        private readonly AppDbContext _context;

        public TrangQLController(
            INguoidungreponsitory nguoidungreponsitory,
            ILogger<NguoiDungController> logger,
            AppDbContext context,
            IGiaiDaureponsitory giaiDaureponsitory,
            ITranDaureponsitory tranDaureponsitory,
            IKetquareponsitory ketquareponsitory,
            ILoaiHinhreponsitory loaihreponsitory
            )

        {
            _giaiDaureponsitory = giaiDaureponsitory;
            _tranDaureponsitory = tranDaureponsitory;
            _ketquareponsitory = ketquareponsitory;
            _loaihreponsitory = loaihreponsitory;
            _nguoidungreponsitory = nguoidungreponsitory;
            _logger = logger;
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            var participantCount = await _nguoidungreponsitory.GetTotalCountAsync();
            var matchCount = await _tranDaureponsitory.GetTotalCountAsync();
            var tournamentCount = await _giaiDaureponsitory.GetTotalCountAsync();

            ViewBag.khachhangcount = participantCount;
            ViewBag.trandaucount = matchCount;
            ViewBag.Giadaucount = tournamentCount;

            // Vietnam time (UTC+7)
            var vietnamNow = DateTime.UtcNow.AddHours(7);
            var todayStart = vietnamNow.Date;
            var tomorrowStart = todayStart.AddDays(1);

            var todayMatches = await _context.match
                .AsNoTracking()
                .Where(m => m.Date >= todayStart && m.Date < tomorrowStart)
                .Where(BracketMatches.IsContested)
                .Include(m => m.Tournament)
                .Include(m => m.Participants)
                    .ThenInclude(p => p.Participant)
                .OrderBy(m => m.Date)
                .ThenBy(m => m.MatchId)
                .Take(8)
                .ToListAsync();

            var pendingResultsCount = await _context.match
                .AsNoTracking()
                .CountAsync(m => m.Date < vietnamNow && (m.trangthai == null || m.trangthai != 1));

            var ongoingTournaments = await _context.Tournaments
                .AsNoTracking()
                .Where(t => t.Status == "Ongoing")
                .OrderBy(t => t.EndDate)
                .ThenBy(t => t.TournamentID)
                .Select(t => new OngoingTournamentSummary
                {
                    TournamentID = t.TournamentID,
                    Name = t.Name,
                    StartDate = t.StartDate,
                    EndDate = t.EndDate,
                    Location = t.Location,
                    ParticipantCount = t.participant.Count()
                })
                .Take(5)
                .ToListAsync();

            var viewModel = new AdminDashboardViewModel
            {
                ParticipantCount = participantCount,
                TournamentCount = tournamentCount,
                MatchCount = matchCount,
                PendingResultsCount = pendingResultsCount,
                VietnamNow = vietnamNow,
                TodayMatches = todayMatches,
                OngoingTournaments = ongoingTournaments
            };

            return View(viewModel);
        }
    }

    public class AdminDashboardViewModel
    {
        public int ParticipantCount { get; set; }
        public int TournamentCount { get; set; }
        public int MatchCount { get; set; }
        public int PendingResultsCount { get; set; }
        public DateTime VietnamNow { get; set; }
        public IReadOnlyList<Match> TodayMatches { get; set; } = Array.Empty<Match>();
        public IReadOnlyList<OngoingTournamentSummary> OngoingTournaments { get; set; } = Array.Empty<OngoingTournamentSummary>();
    }

    public class OngoingTournamentSummary
    {
        public int TournamentID { get; set; }
        public string Name { get; set; } = string.Empty;
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public string Location { get; set; } = string.Empty;
        public int ParticipantCount { get; set; }
    }
}
