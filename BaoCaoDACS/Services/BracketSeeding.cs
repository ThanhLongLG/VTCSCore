using BaoCaoDACS.Models;

namespace BaoCaoDACS.Services;

public static class BracketSeeding
{
    public static IReadOnlyList<Participant> Rank(
        IEnumerable<Participant> participants, IReadOnlyDictionary<string, float> ratings) =>
        participants.OrderByDescending(p => p.UserId is not null && ratings.TryGetValue(p.UserId, out var rating)
                ? rating : AthleteRatings.Default)
            .ThenBy(p => p.FullName, StringComparer.Ordinal)
            .ThenBy(p => p.ParticipantID, StringComparer.Ordinal)
            .ToList();

    public static IReadOnlyList<(Participant Blue, Participant? Red)> Pair(IReadOnlyList<Participant> ranked)
    {
        if (ranked.Count < 2) return [];

        // Mirror each seed into its complementary matchup at each doubling.
        int[] positions = [1, 2];
        while (positions.Length < ranked.Count)
        {
            var sum = positions.Length * 2 + 1;
            positions = positions.SelectMany(seed => new[] { seed, sum - seed }).ToArray();
        }

        var pairs = positions.Chunk(2)
            .Select(slot => (Blue: ranked[slot[0] - 1], Red: ranked.ElementAtOrDefault(slot[1] - 1)))
            .ToArray();
        var redSeeds = positions.Where((_, index) => index % 2 == 1).ToArray();

        for (var i = 0; i < pairs.Length; i++)
        {
            var (blue, red) = pairs[i];
            if (red is null || !SameClub(blue, red)) continue;

            var closest = -1;
            var distance = int.MaxValue;
            for (var j = 0; j < pairs.Length; j++)
            {
                var (otherBlue, otherRed) = pairs[j];
                var gap = Math.Abs(redSeeds[i] - redSeeds[j]);
                if (otherRed is null || gap >= distance || SameClub(blue, otherRed) || SameClub(otherBlue, red))
                    continue;

                closest = j;
                distance = gap;
            }

            // Both resulting pairs are conflict-free, so no earlier pair needs revisiting.
            if (closest >= 0)
            {
                (pairs[i].Red, pairs[closest].Red) = (pairs[closest].Red, pairs[i].Red);
                (redSeeds[i], redSeeds[closest]) = (redSeeds[closest], redSeeds[i]);
            }
        }
        return pairs;
    }

    private static bool SameClub(Participant a, Participant b) =>
        !string.IsNullOrWhiteSpace(a.Club) &&
        string.Equals(a.Club.Trim(), b.Club?.Trim(), StringComparison.OrdinalIgnoreCase);
}
