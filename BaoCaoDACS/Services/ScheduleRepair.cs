namespace BaoCaoDACS.Services;

public record RepairMatch(
    string Id,
    DateTime Start,
    int DurationMinutes,
    int RestMinutes,
    string Court,
    string Referee,
    IReadOnlyList<string> SourceIds);

public static class ScheduleRepair
{
    public static IReadOnlyDictionary<string, DateTime> Shift(
        IReadOnlyList<RepairMatch> pending,
        RepairMatch finished,
        DateTime now)
    {
        var moved = new Dictionary<string, DateTime>(StringComparer.Ordinal);
        if (pending.Count == 0)
            return moved;

        now = RoundUpToMinute(now);

        var ordered = pending
            .OrderBy(m => m.Start)
            .ThenBy(m => m.Id, StringComparer.Ordinal)
            .ToList();

        var pendingIds = new HashSet<string>(StringComparer.Ordinal);
        var firstOnCourt = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var firstOnReferee = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var match in ordered)
        {
            pendingIds.Add(match.Id);
            firstOnCourt.TryAdd(Key(match.Court), match.Id);
            firstOnReferee.TryAdd(Key(match.Referee), match.Id);
        }

        var finishedCourt = Key(finished.Court);
        var finishedReferee = Key(finished.Referee);

        var courtEnd = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        var refereeEnd = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        var matchEnd = new Dictionary<string, DateTime>(StringComparer.Ordinal);
        var runningIds = new HashSet<string>(StringComparer.Ordinal);

        foreach (var match in ordered)
        {
            var court = Key(match.Court);
            var referee = Key(match.Referee);
            if (match.Start <= now
                && firstOnCourt[court] == match.Id
                && firstOnReferee[referee] == match.Id
                && !string.Equals(court, finishedCourt, StringComparison.OrdinalIgnoreCase)
                && !string.Equals(referee, finishedReferee, StringComparison.OrdinalIgnoreCase)
                && !HasUnresolvedSource(match, finished.Id, pendingIds))
            {
                runningIds.Add(match.Id);
                var end = Later(match.Start.AddMinutes(match.DurationMinutes), now);
                courtEnd[court] = end;
                refereeEnd[referee] = end;
                matchEnd[match.Id] = end;
            }
        }

        foreach (var match in ordered)
        {
            if (runningIds.Contains(match.Id))
                continue;

            var court = Key(match.Court);
            var referee = Key(match.Referee);
            var newStart = Later(match.Start, now);

            if (courtEnd.TryGetValue(court, out var prevCourtEnd))
                newStart = Later(newStart, prevCourtEnd);
            if (refereeEnd.TryGetValue(referee, out var prevRefereeEnd))
                newStart = Later(newStart, prevRefereeEnd);

            foreach (var sourceId in match.SourceIds)
            {
                if (string.Equals(sourceId, finished.Id, StringComparison.Ordinal))
                    newStart = Later(newStart, now.AddMinutes(match.RestMinutes));
                else if (matchEnd.TryGetValue(sourceId, out var sourceEnd))
                    newStart = Later(newStart, sourceEnd.AddMinutes(match.RestMinutes));
            }

            if (newStart.Date > match.Start.Date)
                return new Dictionary<string, DateTime>(StringComparer.Ordinal);

            var end = newStart.AddMinutes(match.DurationMinutes);
            courtEnd[court] = end;
            refereeEnd[referee] = end;
            matchEnd[match.Id] = end;

            if (newStart != match.Start)
                moved[match.Id] = newStart;
        }

        return moved;
    }

    private static bool HasUnresolvedSource(RepairMatch match, string finishedId, HashSet<string> pendingIds)
    {
        foreach (var sourceId in match.SourceIds)
        {
            if (string.Equals(sourceId, finishedId, StringComparison.Ordinal) || pendingIds.Contains(sourceId))
                return true;
        }
        return false;
    }

    private static DateTime RoundUpToMinute(DateTime time)
    {
        var remainder = time.Ticks % TimeSpan.TicksPerMinute;
        return remainder == 0
            ? time
            : new DateTime(time.Ticks + (TimeSpan.TicksPerMinute - remainder), time.Kind);
    }

    private static DateTime Later(DateTime a, DateTime b) => a > b ? a : b;

    private static string Key(string? value) => (value ?? string.Empty).Trim();
}
