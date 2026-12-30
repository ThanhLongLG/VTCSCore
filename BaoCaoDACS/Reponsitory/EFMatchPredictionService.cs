using System.Drawing.Printing;
using BaoCaoDACS.Models;
using Microsoft.EntityFrameworkCore;
using BaoCaoDACS.Services;
using Microsoft.Extensions.ML;

namespace BaoCaoDACS.Reponsitory
{
    public class EFMatchPredictionService : IMatchPredictionService
    {
        private readonly PredictionEnginePool<MatchTrainingSample, MatchPredictionOutput> _pool;
        private readonly AppDbContext _context;
        public EFMatchPredictionService(
            AppDbContext context,
            PredictionEnginePool<MatchTrainingSample, MatchPredictionOutput> pool)
        {
            _context = context;
            _pool = pool;
        }

        public float PredictWinRate(MatchTrainingSample input)
        {
            var result = _pool.Predict(modelName: MlModelNames.ModelName, example: input);
            return result.Probability * 100f;
        }

        public async Task<IReadOnlyDictionary<(string UserId, int TournamentId), TournamentRanking>> GetRankingsAsync(
            IEnumerable<(string? UserId, int? TournamentId)> keys)
        {
            var requested = keys
                .Where(k => !string.IsNullOrWhiteSpace(k.UserId) && k.TournamentId.HasValue)
                .Select(k => (UserId: k.UserId!, TournamentId: k.TournamentId!.Value))
                .ToHashSet();
            if (requested.Count == 0)
                return new Dictionary<(string, int), TournamentRanking>();

            var userIds = requested.Select(k => k.UserId).Distinct().ToArray();
            var tournamentIds = requested.Select(k => k.TournamentId).Distinct().ToArray();
            var rows = await _context.TournamentRankings.AsNoTracking()
                .Where(r => userIds.Contains(r.UserId) && tournamentIds.Contains(r.TournamentId))
                .ToListAsync();

            return rows.Where(r => requested.Contains((r.UserId, r.TournamentId)))
                .ToDictionary(r => (r.UserId, r.TournamentId));
        }
    }

}
