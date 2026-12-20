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
        const float DEFAULT_RATING = 1000f;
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

        public async Task<float> GetRatingBeforeMatchAsync(string? userId, int? tournamentId, DateTime matchDate)
        {
            try
            {
                    const float DEFAULT_RATING = 1000f;
                if (string.IsNullOrWhiteSpace(userId) || tournamentId is null) return DEFAULT_RATING;

                var rating = await _context.TournamentRankings.AsNoTracking()
                    .Where(r => r.UserId == userId
                             && r.TournamentId == tournamentId.Value
                             && r.UpdatedAt <= matchDate)
                    .OrderByDescending(r => r.UpdatedAt)
                    .Select(r => (float?)r.Rating)
                    .FirstOrDefaultAsync();

                return rating ?? DEFAULT_RATING;

            }
            catch (Exception ex)
            {
                // Log lỗi và trả default
                Console.WriteLine($"Error in GetRatingBeforeMatch: {ex.Message}");
                return DEFAULT_RATING;
            }
        }
    }

}
