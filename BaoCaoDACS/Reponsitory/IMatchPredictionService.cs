
using BaoCaoDACS.Models;

namespace BaoCaoDACS.Reponsitory
{
    public interface IMatchPredictionService
    {
        float PredictWinRate(MatchTrainingSample input);

        Task<float> GetRatingBeforeMatchAsync(string? userId, int? tournamentId, DateTime matchDate);
    }

}
