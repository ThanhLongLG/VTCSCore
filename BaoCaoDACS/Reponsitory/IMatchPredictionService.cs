
using BaoCaoDACS.Models;

namespace BaoCaoDACS.Reponsitory
{
    public interface IMatchPredictionService
    {
        float PredictWinRate(MatchTrainingSample input);

        Task<IReadOnlyDictionary<(string UserId, int TournamentId), TournamentRanking>> GetRankingsAsync(
            IEnumerable<(string? UserId, int? TournamentId)> keys);
    }

}
