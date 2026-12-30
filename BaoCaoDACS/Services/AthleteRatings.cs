using BaoCaoDACS.Models;
using Microsoft.EntityFrameworkCore;

namespace BaoCaoDACS.Services;

public static class AthleteRatings
{
    public const float Default = 1000f;

    public static async Task<IReadOnlyDictionary<string, float>> LoadAsync(
        AppDbContext context, IEnumerable<string?> userIds, int? tournamentId, CancellationToken ct = default)
    {
        var ids = userIds.OfType<string>().Distinct(StringComparer.Ordinal).ToArray();
        var rows = await context.TournamentRankings.AsNoTracking()
            .Where(row => ids.Contains(row.UserId) && (row.MatchesPlayed != 0 || row.Rating != Default))
            .Select(row => new { row.UserId, row.TournamentId, row.UpdatedAt, row.Rating, row.Id })
            .ToListAsync(ct);

        return rows.GroupBy(row => row.UserId, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group
                .OrderByDescending(row => row.TournamentId == tournamentId)
                .ThenByDescending(row => row.UpdatedAt)
                .ThenByDescending(row => row.Id)
                .First().Rating, StringComparer.Ordinal);
    }

    public static async Task<IReadOnlyDictionary<string, float>> LoadStrengthAsync(
        AppDbContext context, IEnumerable<string?> userIds, int tournamentId, CancellationToken ct = default)
    {
        var ids = userIds.OfType<string>().Distinct(StringComparer.Ordinal).ToArray();
        if (ids.Length == 0)
            return new Dictionary<string, float>(StringComparer.Ordinal);

        var rows = await context.TournamentRankings.AsNoTracking()
            .Where(row => ids.Contains(row.UserId) && (row.MatchesPlayed != 0 || row.Rating != Default))
            .Select(row => new { row.UserId, row.TournamentId, row.UpdatedAt, row.Rating, row.Id })
            .ToListAsync(ct);

        return rows.GroupBy(row => row.UserId, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group =>
            {
                var prior = group
                    .Where(row => row.TournamentId != tournamentId)
                    .OrderByDescending(row => row.UpdatedAt)
                    .ThenByDescending(row => row.Id)
                    .FirstOrDefault()?.Rating ?? Default;
                var current = group
                    .Where(row => row.TournamentId == tournamentId)
                    .OrderByDescending(row => row.UpdatedAt)
                    .ThenByDescending(row => row.Id)
                    .FirstOrDefault()?.Rating ?? Default;
                return prior + (current - Default);
            }, StringComparer.Ordinal);
    }
}
