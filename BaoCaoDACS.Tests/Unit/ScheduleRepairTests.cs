using BaoCaoDACS.Services;
using Xunit;

namespace BaoCaoDACS.Tests.Unit;

public class ScheduleRepairTests
{
    private static readonly DateTime Day = new(2026, 5, 1, 8, 0, 0);

    private static RepairMatch Match(
        string id,
        int offsetMinutes,
        string court = "Sàn A",
        string referee = "TT 1",
        int duration = 15,
        int rest = 10,
        params string[] sources) =>
        new(id, Day.AddMinutes(offsetMinutes), duration, rest, court, referee, sources);

    private static List<ScheduleJob> Tree(int size)
    {
        var jobs = new List<ScheduleJob>();
        for (int i = 0; i < size / 2; i++)
            jobs.Add(new($"T{i}", [$"P{2 * i}", $"P{2 * i + 1}"], []));
        for (int i = 0; i < size - 2; i += 2)
            jobs.Add(new($"T{jobs.Count}", [], [$"T{i}", $"T{i + 1}"]));
        return jobs;
    }

    [Fact]
    public void On_time_finish_moves_nothing()
    {
        var finished = Match("M1", 0);
        RepairMatch[] pending =
        [
            Match("M2", 15),
            Match("M3", 30, "Sàn B", "TT 2", sources: "M1")
        ];

        var shifts = ScheduleRepair.Shift(pending, finished, Day.AddMinutes(15));

        Assert.Empty(shifts);
    }

    [Fact]
    public void Overrun_of_25_minutes_moves_next_on_court_and_dependent_with_rest_kept()
    {
        var finished = Match("M1", 0, "Sàn A", "TT 1");
        RepairMatch[] pending =
        [
            Match("M2", 15, "Sàn A", "TT 2"),
            Match("M3", 30, "Sàn B", "TT 3", sources: "M1"),
            Match("M4", 55, "Sàn B", "TT 3", sources: "M3")
        ];

        // 15m planned + 25m overrun = 40m; also verify rounding up from 39m01s.
        var shifts = ScheduleRepair.Shift(pending, finished, Day.AddMinutes(39).AddSeconds(1));

        Assert.Equal(3, shifts.Count);
        Assert.Equal(Day.AddMinutes(40), shifts["M2"]);
        Assert.Equal(Day.AddMinutes(50), shifts["M3"]);
        Assert.Equal(Day.AddMinutes(75), shifts["M4"]);
    }

    [Fact]
    public void Running_match_on_another_court_is_not_moved()
    {
        var finished = Match("M1", 0, "Sàn A", "TT 1");
        RepairMatch[] pending =
        [
            Match("M2", 0, "Sàn B", "TT 2"),
            Match("M3", 15, "Sàn B", "TT 2")
        ];

        var shifts = ScheduleRepair.Shift(pending, finished, Day.AddMinutes(35));

        Assert.False(shifts.ContainsKey("M2"));
        Assert.Equal(Day.AddMinutes(35), Assert.Single(shifts).Value);
        Assert.True(shifts.ContainsKey("M3"));
    }

    [Fact]
    public void Referee_shared_by_two_courts_is_respected()
    {
        var finished = Match("M1", 0, "Sàn A", "TT 1");
        RepairMatch[] pending =
        [
            Match("M2", 15, "Sàn B", " tt 1 "),
            Match("M3", 30, "sàn b", "TT 2")
        ];

        var shifts = ScheduleRepair.Shift(pending, finished, Day.AddMinutes(30));

        Assert.Equal(2, shifts.Count);
        Assert.Equal(Day.AddMinutes(30), shifts["M2"]);
        Assert.Equal(Day.AddMinutes(45), shifts["M3"]);
    }

    [Fact]
    public void Matches_never_move_earlier()
    {
        var finished = Match("M1", 0);
        RepairMatch[] pending =
        [
            Match("M2", 15),
            Match("M3", 25, "Sàn B", "TT 2", sources: "M1")
        ];

        var shifts = ScheduleRepair.Shift(pending, finished, Day.AddMinutes(5));

        Assert.Empty(shifts);
    }

    [Fact]
    public void Crossing_midnight_returns_empty()
    {
        var lateDay = new DateTime(2026, 5, 1, 23, 20, 0);
        var finished = new RepairMatch("M1", lateDay, 15, 10, "Sàn A", "TT 1", []);
        RepairMatch[] pending =
        [
            new("M2", lateDay.AddMinutes(15), 15, 10, "Sàn A", "TT 1", []),
            new("M3", lateDay.AddMinutes(30), 15, 10, "Sàn A", "TT 1", [])
        ];

        var shifts = ScheduleRepair.Shift(pending, finished, lateDay.AddMinutes(30));

        Assert.Empty(shifts);
    }

    [Fact]
    public void Randomised_schedules_keep_constraints_and_court_order()
    {
        var random = new Random(2026);
        string[] allCourts = ["Sàn A", "Sàn B", "Sàn C", "Sàn D"];
        string[] allReferees = ["TT 1", "TT 2", "TT 3", "TT 4"];

        for (int trial = 0; trial < 200; trial++)
        {
            var courts = allCourts.Take(random.Next(1, 5)).ToArray();
            var referees = allReferees.Take(random.Next(1, 5)).ToArray();
            var matchMinutes = random.Next(10, 21);
            var restMinutes = random.Next(0, 16);
            var settings = new ScheduleSettings(
                courts, referees, Day, Day.Date,
                TimeSpan.FromHours(8), TimeSpan.FromHours(20),
                matchMinutes, restMinutes);

            var jobs = Tree(1 << random.Next(2, 5));
            var solved = ScheduleOptimizer.Solve(jobs, settings);
            Assert.True(solved.Succeeded, solved.Error);

            var sourcesById = jobs.ToDictionary(j => j.Id, j => j.SourceIds, StringComparer.Ordinal);
            var all = solved.Jobs
                .Select(j => new RepairMatch(j.Id, j.Start, matchMinutes, restMinutes, j.Court, j.Referee, sourcesById[j.Id]))
                .OrderBy(m => m.Start)
                .ThenBy(m => m.Id, StringComparer.Ordinal)
                .ToList();

            var finished = all[0];
            var pending = all.Skip(1).ToList();
            var delay = random.Next(0, 91);
            var now = finished.Start.AddMinutes(matchMinutes + delay);

            var shifts = ScheduleRepair.Shift(pending, finished, now);
            var finalStart = pending.ToDictionary(
                m => m.Id,
                m => shifts.TryGetValue(m.Id, out var moved) ? moved : m.Start,
                StringComparer.Ordinal);

            // Nothing earlier than before.
            foreach (var match in pending)
                Assert.True(finalStart[match.Id] >= match.Start);

            // No court or referee overlap among pending matches.
            for (int i = 0; i < pending.Count; i++)
            {
                var a = pending[i];
                var aStart = finalStart[a.Id];
                var aEnd = aStart.AddMinutes(a.DurationMinutes);
                for (int j = i + 1; j < pending.Count; j++)
                {
                    var b = pending[j];
                    var sameCourt = string.Equals(a.Court.Trim(), b.Court.Trim(), StringComparison.OrdinalIgnoreCase);
                    var sameRef = string.Equals(a.Referee.Trim(), b.Referee.Trim(), StringComparison.OrdinalIgnoreCase);
                    if (!sameCourt && !sameRef) continue;

                    var bStart = finalStart[b.Id];
                    var bEnd = bStart.AddMinutes(b.DurationMinutes);
                    Assert.True(aEnd <= bStart || bEnd <= aStart);
                }
            }

            // Rest after sources kept.
            var byId = pending.ToDictionary(m => m.Id, StringComparer.Ordinal);
            foreach (var match in pending)
            {
                var start = finalStart[match.Id];
                foreach (var sourceId in match.SourceIds)
                {
                    if (string.Equals(sourceId, finished.Id, StringComparison.Ordinal))
                    {
                        Assert.True(start >= now.AddMinutes(match.RestMinutes));
                    }
                    else if (byId.TryGetValue(sourceId, out var source))
                    {
                        var sourceEnd = finalStart[source.Id].AddMinutes(source.DurationMinutes);
                        Assert.True(start >= sourceEnd.AddMinutes(match.RestMinutes));
                    }
                }
            }

            // Order on each court unchanged.
            foreach (var group in pending.GroupBy(m => m.Court.Trim(), StringComparer.OrdinalIgnoreCase))
            {
                var before = group.OrderBy(m => m.Start).ThenBy(m => m.Id, StringComparer.Ordinal).Select(m => m.Id).ToArray();
                var after = group.OrderBy(m => finalStart[m.Id]).ThenBy(m => m.Id, StringComparer.Ordinal).Select(m => m.Id).ToArray();
                Assert.Equal(before, after);
            }
        }
    }
}
