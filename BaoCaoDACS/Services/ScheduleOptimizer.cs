namespace BaoCaoDACS.Services;

public record ScheduleJob(string Id, IReadOnlyList<string> AthleteIds, IReadOnlyList<string> SourceIds,
    DateTime? EarliestStart = null);
public record ScheduleBusy(string? Court, string? Referee, DateTime Start, DateTime End);
public record ScheduleSettings(IReadOnlyList<string> Courts, IReadOnlyList<string> Referees,
    DateTime StartAt, DateTime LastDay, TimeSpan DayStart, TimeSpan DayEnd, int MatchMinutes, int RestMinutes);
public record ScheduledJob(string Id, DateTime Start, string Court, string Referee);
public record ScheduleResult(string? Error, IReadOnlyList<ScheduledJob> Jobs, DateTime? End,
    DateTime? GreedyEnd, DateTime? LowerBoundEnd)
{
    public bool Succeeded => Error is null;
}

public static class ScheduleOptimizer
{
    private static ScheduleResult Fail(string message) => new(message, [], null, null, null);
    private static DateTime Later(DateTime a, DateTime b) => a > b ? a : b;

    public static ScheduleResult Solve(IReadOnlyList<ScheduleJob> jobs, ScheduleSettings settings,
        IReadOnlyList<ScheduleBusy>? busy = null, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        int n = jobs.Count;
        if (n == 0) return new(null, [], null, null, null);
        if (n > 1000) return Fail("Không thể xếp lịch quá 1000 trận đấu.");
        var courts = settings.Courts.Select(x => x.Trim()).ToArray();
        var referees = settings.Referees.Select(x => x.Trim()).ToArray();
        int capacity = Math.Min(courts.Length, referees.Length);
        if (capacity == 0 || courts.Contains("") || referees.Contains(""))
            return Fail("Cần có sân đấu và trọng tài với tên hợp lệ.");
        if (courts.Distinct(StringComparer.OrdinalIgnoreCase).Count() != courts.Length ||
            referees.Distinct(StringComparer.OrdinalIgnoreCase).Count() != referees.Length)
            return Fail("Tên sân đấu hoặc tên trọng tài bị trùng.");
        if (settings.MatchMinutes <= 0 || settings.RestMinutes < 0)
            return Fail("Thời lượng trận đấu phải dương và thời gian nghỉ không được âm.");
        var duration = TimeSpan.FromMinutes(settings.MatchMinutes);
        var rest = TimeSpan.FromMinutes(settings.RestMinutes);
        if (settings.DayStart < TimeSpan.Zero || settings.DayEnd > TimeSpan.FromDays(1) ||
            settings.DayEnd - settings.DayStart < duration)
            return Fail("Khung giờ thi đấu trong ngày không đủ cho một trận.");

        var index = new Dictionary<string, int>();
        for (int i = 0; i < n; i++)
            if (!index.TryAdd(jobs[i].Id, i)) return Fail("Mã trận đấu bị trùng.");

        var children = Enumerable.Range(0, n).Select(_ => new List<int>()).ToArray();
        var degrees = jobs.Select(j => j.SourceIds.Count).ToArray();
        for (int i = 0; i < n; i++)
        foreach (var id in jobs[i].SourceIds)
        {
            if (!index.TryGetValue(id, out int parent)) return Fail("Không tìm thấy trận đấu nguồn.");
            children[parent].Add(i);
        }

        var remaining = (int[])degrees.Clone();
        var order = Enumerable.Range(0, n).Where(i => remaining[i] == 0).ToList();
        for (int k = 0; k < order.Count; k++)
            foreach (int child in children[order[k]])
                if (--remaining[child] == 0) order.Add(child);
        if (order.Count != n) return Fail("Quan hệ phụ thuộc giữa các trận đấu có chu trình.");

        var depth = new int[n];
        for (int k = n - 1; k >= 0; k--)
        {
            int i = order[k];
            foreach (int child in children[i]) depth[i] = Math.Max(depth[i], depth[child] + 1);
        }

        const string noTime = "Không đủ thời gian. Giải đấu cần thêm sân, trọng tài hoặc ngày thi đấu.";
        var deadline = settings.LastDay.Date + settings.DayEnd;
        DateTime InWindow(DateTime time)
        {
            var start = Later(time, time.Date + settings.DayStart);
            return start <= time.Date + (settings.DayEnd - duration)
                ? start : time.Date.AddDays(1) + settings.DayStart;
        }

        // Pack simultaneous waves ignoring all dependencies and busy periods.
        var bound = settings.StartAt;
        decimal minimumSum = 0;
        for (int i = 0; i < n; i += capacity)
        {
            var start = InWindow(bound);
            minimumSum += (decimal)start.Ticks * Math.Min(capacity, n - i);
            bound = start + duration;
        }

        // Earliest starts with unlimited resources, including source rests.
        var earliest = jobs.Select(j => Later(settings.StartAt, j.EarliestStart ?? settings.StartAt)).ToArray();
        foreach (int i in order)
        {
            if (earliest[i] >= deadline) return Fail(noTime);
            earliest[i] = InWindow(earliest[i]);
            var end = earliest[i] + duration;
            bound = Later(bound, end);
            if (bound > deadline) return Fail(noTime);
            foreach (int child in children[i]) earliest[child] = Later(earliest[child], end + rest);
        }

        var athletes = jobs.Select(j => j.AthleteIds.Distinct().ToArray()).ToArray();
        Calendar[] Resources(string[] names, Func<ScheduleBusy, string?> select) =>
            names.Select(name => new Calendar((busy ?? []).Where(b =>
                string.Equals(select(b)?.Trim(), name, StringComparison.OrdinalIgnoreCase)))).ToArray();

        // Allow trials to run past the deadline so a later priority order can rescue a late greedy plan.
        (ScheduledJob[] Jobs, DateTime End, decimal Sum) Place(int[] rank)
        {
            var courtTimes = Resources(courts, b => b.Court);
            var refereeTimes = Resources(referees, b => b.Referee);
            var playerTimes = new Dictionary<string, Calendar>();
            var ready = (DateTime[])earliest.Clone();
            degrees.CopyTo(remaining, 0);
            var queue = new PriorityQueue<int, int>();
            for (int i = 0; i < n; i++)
                if (remaining[i] == 0) queue.Enqueue(i, rank[i]);

            var result = new ScheduledJob[n];
            var finish = settings.StartAt;
            decimal sum = 0;
            int count = 0;
            while (queue.TryDequeue(out int i, out _))
            {
                ct.ThrowIfCancellationRequested();
                foreach (var id in athletes[i])
                    if (!playerTimes.ContainsKey(id)) playerTimes[id] = new Calendar([]);

                var time = ready[i];
                while (true)
                {
                    time = InWindow(time);
                    var end = time + duration;
                    var next = time;
                    foreach (var id in athletes[i])
                        next = Later(next, playerTimes[id].FreeAt(time, end + rest));
                    int c = FirstFree(courtTimes, time, end, ref next);
                    int r = FirstFree(refereeTimes, time, end, ref next);
                    if (next > time)
                    {
                        time = next;
                        continue;
                    }

                    result[count++] = new(jobs[i].Id, time, courts[c], referees[r]);
                    sum += time.Ticks;
                    finish = Later(finish, end);
                    courtTimes[c].Add(time, end);
                    refereeTimes[r].Add(time, end);
                    foreach (var id in athletes[i]) playerTimes[id].Add(time, end + rest);
                    foreach (int child in children[i])
                    {
                        ready[child] = Later(ready[child], end + rest);
                        if (--remaining[child] == 0) queue.Enqueue(child, rank[child]);
                    }
                    break;
                }
            }
            return (result, finish, sum);
        }

        var ranks = new int[n];
        int position = 0;
        foreach (int i in Enumerable.Range(0, n).OrderByDescending(i => depth[i])) ranks[i] = position++;
        var best = Place(ranks);
        var greedyEnd = best.End;
        var random = new Random(1);
        int budget = Math.Min(100, 3600 / n);
        for (int iteration = 0; iteration < budget; iteration++)
        {
            if (best.End == bound && best.Sum == minimumSum) break;
            var trial = (int[])ranks.Clone();
            for (int swap = 0; swap <= iteration % 4; swap++)
            {
                int a = random.Next(n), b = random.Next(n);
                (trial[a], trial[b]) = (trial[b], trial[a]);
            }
            var candidate = Place(trial);
            if (candidate.End < best.End || candidate.End == best.End && candidate.Sum < best.Sum)
            {
                best = candidate;
                ranks = trial;
            }
        }
        return best.End > deadline ? Fail(noTime) : new(null, best.Jobs, best.End, greedyEnd, bound);
    }

    private static int FirstFree(Calendar[] resources, DateTime start, DateTime end, ref DateTime next)
    {
        var first = DateTime.MaxValue;
        for (int i = 0; i < resources.Length; i++)
        {
            var free = resources[i].FreeAt(start, end);
            if (free == start) return i;
            if (free < first) first = free;
        }
        next = Later(next, first);
        return -1;
    }

    private sealed class Calendar
    {
        private readonly List<(DateTime Start, DateTime End)> intervals = [];

        public Calendar(IEnumerable<ScheduleBusy> busy)
        {
            foreach (var b in busy.Where(b => b.Start < b.End).OrderBy(b => b.Start))
            {
                if (intervals.Count > 0 && intervals[^1].End >= b.Start)
                    intervals[^1] = (intervals[^1].Start, Later(intervals[^1].End, b.End));
                else intervals.Add((b.Start, b.End));
            }
        }

        // Disjoint intervals sorted by start also have increasing ends.
        private int Before(DateTime time)
        {
            int low = 0, high = intervals.Count;
            while (low < high)
            {
                int mid = (low + high) / 2;
                if (intervals[mid].Start < time) low = mid + 1;
                else high = mid;
            }
            return low;
        }

        public DateTime FreeAt(DateTime start, DateTime end)
        {
            int count = Before(end);
            return count == 0 ? start : Later(start, intervals[count - 1].End);
        }

        public void Add(DateTime start, DateTime end) => intervals.Insert(Before(start), (start, end));
    }
}
