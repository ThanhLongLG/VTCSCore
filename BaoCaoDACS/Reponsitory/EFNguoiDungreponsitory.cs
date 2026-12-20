using System.Drawing.Printing;
using BaoCaoDACS.Models;
using BaoCaoDACS.Models;
using Microsoft.EntityFrameworkCore;

namespace BaoCaoDACS.Reponsitory
{
    public class EFNguoiDungreponsitory : INguoidungreponsitory
    {

        private readonly AppDbContext _context;

        public EFNguoiDungreponsitory(AppDbContext context)
        {
            _context = context;
        }
        public async Task<IEnumerable<Participant>> GetAllAsync(string? searchValue)
        {
            return await Query(searchValue).ToListAsync();
        }

        public IQueryable<Participant> Query(string? searchValue)
        {
            var query = _context.Participants.AsQueryable();

            if (!string.IsNullOrEmpty(searchValue))
            {
                query = query.Where(c => c.FullName.Contains(searchValue));
            }

            return query;
        }
        public async Task<IEnumerable<Participant>> GetAllAsync()
        {
            return await _context.Participants.ToListAsync();
        }

        public async Task<Participant?> GetByUserIdAsync(string userId)
        {
            return await _context.Participants.FirstOrDefaultAsync(kh => kh.ParticipantID == userId);
        }
        public async Task AddAsync(Participant participant)
        {
            _context.Participants.Add(participant);
            await _context.SaveChangesAsync();
        }
        public async Task DeleteAsync(string Makh)
        {
            var khachHang = await _context.Participants.FindAsync(Makh);
            _context.Participants.Remove(khachHang);
            await _context.SaveChangesAsync();
        }

        public async Task<Participant> GetByIdAsync(string Makh)
        {
            return await _context.Participants.FindAsync(Makh);
        }

        public async Task UpdateAsync(Participant participant)
        {
            _context.Participants.Update(participant );
            await _context.SaveChangesAsync();
        }
        public async Task<int> GetTotalCountAsync()
        {
            return await _context.Participants.CountAsync();
        }
    }
}
