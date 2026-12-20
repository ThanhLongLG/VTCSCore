using BaoCaoDACS.Reponsitory;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace BaoCaoDACS.Services;

public interface IScoreFormOptionsService
{
    Task<IEnumerable<SelectListItem>> GetTournamentSelectList(int? selectedId);
    Task<IEnumerable<SelectListItem>> GetParticipantByTournament(int? tournamentId);
    Task<IEnumerable<SelectListItem>> GetMatchSelectListByTournament(int? tournamentId);
    Task<IEnumerable<SelectListItem>> GetParticipantSelectList(string? selectedId);
    Task<IEnumerable<SelectListItem>> GetMatchSelectList(string? selectedId);
    Task<List<SelectListItem>> GetMatchOptions(int tournamentId);
}

public sealed class ScoreFormOptionsService(
    AppDbContext _context,
    INguoidungreponsitory participants,
    ITranDaureponsitory matches) : IScoreFormOptionsService
{
    public async Task<IEnumerable<SelectListItem>> GetTournamentSelectList(int? selectedId)
    {
        return (await _context.Tournaments.AsNoTracking().ToListAsync())
            .Select(t => new SelectListItem
            {
                Value = t.TournamentID.ToString(),
                Text = t.Name,
                Selected = t.TournamentID == selectedId
            })
            .ToList();
    }

    public async Task<IEnumerable<SelectListItem>> GetParticipantByTournament(int? tournamentId)
    {
        if (tournamentId == null)
            return new List<SelectListItem>();

        return await _context.Participants.AsNoTracking()
            .Where(p => p.TournamentID == tournamentId)
            .Select(p => new SelectListItem
            {
                Value = p.ParticipantID,
                Text = p.FullName
            })
            .ToListAsync();
    }

    public async Task<IEnumerable<SelectListItem>> GetMatchSelectListByTournament(int? tournamentId)
    {
        if (tournamentId == null)
            return new List<SelectListItem>();

        return await _context.match.AsNoTracking()
            .Where(m => m.TournamentID == tournamentId)
            .Select(m => new SelectListItem
            {
                Value = m.MatchId,
                Text = $"Trận {m.MatchId} - {m.Date} - {m.LoaiHinhThiDau.Name}"
            })
            .ToListAsync();
    }

    public async Task<IEnumerable<SelectListItem>> GetParticipantSelectList(string? selectedId)
    {
        return (await participants.GetAllAsync())
            .Select(p => new SelectListItem
            {
                Value = p.ParticipantID,
                Text = p.FullName,
                Selected = p.ParticipantID == selectedId
            })
            .ToList();
    }

    public async Task<IEnumerable<SelectListItem>> GetMatchSelectList(string? selectedId)
    {
        return (await matches.GetAllAsync())
            .Select(m => new SelectListItem
            {
                Value = m.MatchId,
                Text = $"Trận {m.Vongdau}-{m.Date}-{m.LoaiHinhThiDau?.Name}",
                Selected = m.MatchId == selectedId
            })
            .ToList();
    }

    public async Task<List<SelectListItem>> GetMatchOptions(int tournamentId)
    {
        var matches = await _context.match.AsNoTracking()
            .Where(m => m.TournamentID == tournamentId)
            .Include(m => m.LoaiHinhThiDau)
            .ToListAsync();

        return matches.Select(m => new SelectListItem
        {
            Value = m.MatchId,
            Text = $"Trận {m.MatchId} - {m.Date:dd/MM/yyyy} - {m.LoaiHinhThiDau?.Name}"
        }).ToList();
    }
}
