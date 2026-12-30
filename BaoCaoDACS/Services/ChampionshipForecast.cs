using BaoCaoDACS.Models;

namespace BaoCaoDACS.Services;

public static class ChampionshipForecast
{
    private static readonly IReadOnlyDictionary<string, double> Empty =
        new Dictionary<string, double>(StringComparer.Ordinal);

    public static IReadOnlyDictionary<string, double> Solve(
        IReadOnlyList<Match> matches, IReadOnlyDictionary<string, float> strengths)
    {
        if (matches.Count == 0)
            return Empty;

        var byId = new Dictionary<string, Match>(matches.Count, StringComparer.Ordinal);
        foreach (var match in matches)
        {
            if (string.IsNullOrEmpty(match.MatchId) || !byId.TryAdd(match.MatchId, match))
                return Empty;
        }

        var referenced = new HashSet<string>(StringComparer.Ordinal);
        foreach (var match in matches)
        {
            if (match.BlueSourceMatchId is { } blueSource)
            {
                if (!byId.ContainsKey(blueSource))
                    return Empty;
                referenced.Add(blueSource);
            }

            if (match.RedSourceMatchId is { } redSource)
            {
                if (!byId.ContainsKey(redSource))
                    return Empty;
                referenced.Add(redSource);
            }
        }

        Match? finalMatch = null;
        foreach (var match in matches)
        {
            if (referenced.Contains(match.MatchId))
                continue;
            if (finalMatch is not null)
                return Empty;
            finalMatch = match;
        }

        if (finalMatch is null)
            return Empty;

        // Detect any cycle in source links before evaluating match distributions.
        var state = new Dictionary<string, int>(matches.Count, StringComparer.Ordinal);
        bool HasCycle(string matchId)
        {
            if (state.TryGetValue(matchId, out var current))
                return current == 1;

            state[matchId] = 1;
            var currentMatch = byId[matchId];
            if (currentMatch.BlueSourceMatchId is { } blue && HasCycle(blue))
                return true;
            if (currentMatch.RedSourceMatchId is { } red && HasCycle(red))
                return true;

            state[matchId] = 2;
            return false;
        }

        foreach (var match in matches)
        {
            if (HasCycle(match.MatchId))
                return Empty;
        }

        var userIdsByParticipant = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var match in matches)
        {
            foreach (var assignment in match.Participants)
            {
                if (!string.IsNullOrEmpty(assignment.ParticipantId) &&
                    !string.IsNullOrEmpty(assignment.Participant?.UserId))
                {
                    userIdsByParticipant.TryAdd(assignment.ParticipantId, assignment.Participant.UserId);
                }
            }
        }

        double StrengthOf(string participantId)
        {
            if (strengths.TryGetValue(participantId, out var direct))
                return direct;
            if (userIdsByParticipant.TryGetValue(participantId, out var userId) &&
                strengths.TryGetValue(userId, out var byUser))
                return byUser;
            return AthleteRatings.Default;
        }

        double Beats(string athleteA, string athleteB)
        {
            var diff = (StrengthOf(athleteB) - StrengthOf(athleteA)) / 400.0;
            return 1.0 / (1.0 + Math.Pow(10.0, diff));
        }

        var memo = new Dictionary<string, IReadOnlyDictionary<string, double>>(matches.Count, StringComparer.Ordinal);

        IReadOnlyDictionary<string, double> Distribution(string matchId)
        {
            if (memo.TryGetValue(matchId, out var cached))
                return cached;

            var match = byId[matchId];
            var winners = match.Socre
                .Where(score => score.Kq == 1 && !string.IsNullOrEmpty(score.ParticipantId))
                .ToList();

            IReadOnlyDictionary<string, double> result;
            if (winners.Count == 1)
            {
                result = new Dictionary<string, double>(StringComparer.Ordinal) { [winners[0].ParticipantId] = 1.0 };
            }
            else
            {
                var blue = Side(match, match.BlueSourceMatchId, MatchParticipantSlot.Blue);
                var red = Side(match, match.RedSourceMatchId, MatchParticipantSlot.Red);

                if (blue.Count == 0)
                    result = red;
                else if (red.Count == 0)
                    result = blue;
                else
                {
                    var combined = new Dictionary<string, double>(blue.Count + red.Count, StringComparer.Ordinal);
                    foreach (var (a, pA) in blue)
                    {
                        double winProb = 0;
                        foreach (var (b, pB) in red)
                            winProb += pB * Beats(a, b);
                        var total = pA * winProb;
                        if (total > 0)
                            combined[a] = combined.GetValueOrDefault(a) + total;
                    }

                    foreach (var (b, pB) in red)
                    {
                        double winProb = 0;
                        foreach (var (a, pA) in blue)
                            winProb += pA * Beats(b, a);
                        var total = pB * winProb;
                        if (total > 0)
                            combined[b] = combined.GetValueOrDefault(b) + total;
                    }

                    result = combined;
                }
            }

            memo[matchId] = result;
            return result;
        }

        IReadOnlyDictionary<string, double> Side(Match match, string? sourceMatchId, MatchParticipantSlot slot)
        {
            if (sourceMatchId is not null)
                return Distribution(sourceMatchId);

            var participantId = match.Participants
                .FirstOrDefault(assignment => assignment.Slot == slot)?.ParticipantId;
            return string.IsNullOrEmpty(participantId)
                ? Empty
                : new Dictionary<string, double>(StringComparer.Ordinal) { [participantId] = 1.0 };
        }

        return Distribution(finalMatch.MatchId);
    }
}
