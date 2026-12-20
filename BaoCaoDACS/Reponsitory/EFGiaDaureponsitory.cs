using System.Drawing.Printing;
using BaoCaoDACS.Models;
using Microsoft.EntityFrameworkCore;

namespace BaoCaoDACS.Reponsitory
{
    public class MOMOService : IGiaiDaureponsitory
    {

        private readonly AppDbContext _context;

        public MOMOService(AppDbContext context)
        {
            _context = context;
        }
        public async Task<IEnumerable<Tournament>> GetAllAsync(string? searchValue)
        {
            return await Query(searchValue).ToListAsync();
        }

        public IQueryable<Tournament> Query(string? searchValue)
        {
            var query = _context.Tournaments
                .Include(t => t.LoaiHinhThiDau)
                .AsQueryable();
            if (!string.IsNullOrEmpty(searchValue))
            {
                query = query.Where(c => c.Name.Contains(searchValue));
            }
            return query;
        }
        public async Task<IEnumerable<Tournament>> GetAllAsync()
        {
            return await _context.Tournaments.ToListAsync();
        }

       
        public async Task AddAsync(Tournament tournament)
        {
            _context.Tournaments.Add(tournament);
            await _context.SaveChangesAsync();
        }
        public async Task DeleteAsync(int tournamentId)
        {
            var Giadau = await _context.Tournaments.FindAsync(tournamentId);
            _context.Tournaments.Remove(Giadau);
            await _context.SaveChangesAsync();
        }

        public async Task<Tournament> GetByIdAsync(int tournamentId)
        {
            return await _context.Tournaments
                .Include(t => t.participant)
                .FirstOrDefaultAsync(t => t.TournamentID == tournamentId);
        }

        public async Task UpdateAsync(Tournament tournament)
        {
            _context.Tournaments.Update(tournament);
            await _context.SaveChangesAsync();
        }
        public async Task<int> GetTotalCountAsync()
        {
            return await _context.Tournaments.CountAsync();
        }
        public async Task SaveChangeAsync()
        {
            await _context.SaveChangesAsync();
        }
    }
}
