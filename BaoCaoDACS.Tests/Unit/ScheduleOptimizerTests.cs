using BaoCaoDACS.Models;
using BaoCaoDACS.Services;
using Xunit;

namespace BaoCaoDACS.Tests.Unit;

public class ScheduleOptimizerTests
{
    private static readonly DateTime Start = new(2026, 5, 1, 8, 0, 0);
    private static readonly ScheduleSettings Settings = new(["A", "B", "C", "D"], ["1", "2", "3", "4"],
        Start, Start.AddDays(10), TimeSpan.FromHours(8), TimeSpan.FromHours(10), 15, 10);

    private static List<ScheduleJob> Tree(int size)
    {
        var jobs = new List<ScheduleJob>();
        for (int i = 0; i < size / 2; i++)
            jobs.Add(new($"T{i}", [$"P{2 * i}", $"P{2 * i + 1}"], []));
        for (int i = 0; i < size - 2; i += 2)
            jobs.Add(new($"T{jobs.Count}", [], [$"T{i}", $"T{i + 1}"]));
        return jobs;
    }

    private static void Check(IReadOnlyList<ScheduleJob> input, ScheduleSettings s,
        ScheduleBusy[] busy, ScheduleResult result)
    {
        Assert.True(result.Succeeded, result.Error);
        var jobs = result.Jobs.OrderBy(j => j.Start).ToArray();
        var specs = input.ToDictionary(j => j.Id);
        var byId = jobs.ToDictionary(j => j.Id);
        Assert.Equal(input.Count, byId.Count);
        Assert.True(result.End <= result.GreedyEnd);
        Assert.True(result.LowerBoundEnd <= result.End);
        Assert.Equal(jobs.Last().Start.AddMinutes(s.MatchMinutes), result.End);
        for (int i = 0; i < jobs.Length; i++)
        {
            var job = jobs[i];
            var spec = specs[job.Id];
            var end = job.Start.AddMinutes(s.MatchMinutes);
            Assert.Contains(job.Court, s.Courts);
            Assert.Contains(job.Referee, s.Referees);
            Assert.True(job.Start >= s.StartAt && job.Start >= (spec.EarliestStart ?? s.StartAt));
            Assert.True(job.Start.Date <= s.LastDay.Date && job.Start.TimeOfDay >= s.DayStart);
            Assert.True(end <= job.Start.Date + s.DayEnd);
            foreach (var source in spec.SourceIds)
                Assert.True(job.Start >= byId[source].Start.AddMinutes(s.MatchMinutes + s.RestMinutes));
            foreach (var block in busy)
                if (block.Court == job.Court || block.Referee == job.Referee)
                    Assert.True(end <= block.Start || job.Start >= block.End);
            foreach (var other in jobs.Skip(i + 1))
            {
                if (other.Court == job.Court || other.Referee == job.Referee)
                    Assert.True(end <= other.Start);
                if (spec.AthleteIds.Intersect(specs[other.Id].AthleteIds).Any())
                    Assert.True(end.AddMinutes(s.RestMinutes) <= other.Start);
            }
        }
    }

    [Fact]
    public void Mixed_tournaments_obey_constraints_and_repeat_exactly()
    {
        var random = new Random(42);
        for (int trial = 0; trial < 200; trial++)
        {
            int smaller = random.Next(1, 4);
            var s = Settings with
            {
                Courts = Settings.Courts.Take(trial % 2 == 0 ? smaller : 4).ToArray(),
                Referees = Settings.Referees.Take(trial % 2 == 0 ? 4 : smaller).ToArray(),
                StartAt = Start.AddMinutes(random.Next(60)),
                MatchMinutes = random.Next(10, 21),
                RestMinutes = random.Next(21)
            };
            var jobs = Tree(1 << random.Next(2, 5));
            int players = random.Next(4, 8);
            for (int i = 0; i < players; i++)
            for (int j = i + 1; j < players; j++)
                jobs.Add(new($"R{i}-{j}", [$"P{i}", $"P{j}"], [],
                    Start.AddDays(random.Next(3)).AddMinutes(random.Next(120))));
            var shuffled = jobs.OrderBy(_ => random.Next()).ToArray();
            var busy = Enumerable.Range(0, 9).Select(k =>
            {
                var time = Start.AddDays(random.Next(3)).AddMinutes(random.Next(100));
                return new ScheduleBusy(k % 3 == 0 ? null : s.Courts[random.Next(s.Courts.Count)],
                    k % 3 == 1 ? null : s.Referees[random.Next(s.Referees.Count)],
                    time, time.AddMinutes(random.Next(1, 61)));
            }).ToArray();
            var result = ScheduleOptimizer.Solve(shuffled, s, busy);
            Check(shuffled, s, busy, result);
            var repeat = ScheduleOptimizer.Solve(shuffled, s, busy);
            Assert.Equal(result.Jobs.ToArray(), repeat.Jobs.ToArray());
            Assert.Equal(result with { Jobs = repeat.Jobs }, repeat);
        }
    }

    [Fact]
    public void Eight_athletes_reach_critical_path_bound()
    {
        var jobs = Tree(8);
        var result = ScheduleOptimizer.Solve(jobs, Settings);
        Check(jobs, Settings, [], result);
        Assert.Equal(Start.AddMinutes(65), result.LowerBoundEnd);
        Assert.Equal(result.LowerBoundEnd, result.End);
    }

    [Fact]
    public void One_court_allows_adjacent_matches()
    {
        ScheduleJob[] jobs = [new("a", [], []), new("b", [], [])];
        var s = Settings with { Courts = ["A"] };
        var result = ScheduleOptimizer.Solve(jobs, s);
        Check(jobs, s, [], result);
        Assert.Equal(Start.AddMinutes(30), result.End);
    }

    [Fact]
    public void Empty_input_succeeds()
    {
        var result = ScheduleOptimizer.Solve([], Settings);
        Assert.True(result.Succeeded);
        Assert.Empty(result.Jobs);
    }

    [Fact]
    public void Invalid_inputs_return_errors()
    {
        var a = new ScheduleJob("a", [], []);
        static void Reject(ScheduleJob[] jobs, ScheduleSettings s)
        {
            var result = ScheduleOptimizer.Solve(jobs, s);
            Assert.False(result.Succeeded);
            Assert.False(string.IsNullOrWhiteSpace(result.Error));
            Assert.Empty(result.Jobs);
        }

        Reject([a], Settings with { Courts = [] });
        Reject([a], Settings with { Referees = [] });
        Reject([a], Settings with { Courts = ["A", " a "] });
        Reject([a], Settings with { Referees = ["B", " b "] });
        Reject([a], Settings with { MatchMinutes = 0 });
        Reject([a], Settings with { RestMinutes = -1 });
        Reject([a], Settings with { MatchMinutes = 121 });
        Reject([a, a], Settings);
        Reject([a with { SourceIds = ["missing"] }], Settings);
        Reject([new("a", [], ["b"]), new("b", [], ["a"])], Settings);
        Reject(Enumerable.Range(0, 1001).Select(i => a with { Id = i.ToString() }).ToArray(), Settings);
        Reject(Tree(8).ToArray(), Settings with { LastDay = Start, Courts = ["A"], MatchMinutes = 20 });
    }

    [Fact]
    public void Three_hundred_matches_on_four_courts()
    {
        var jobs = Enumerable.Range(0, 300).Select(i =>
            new ScheduleJob(i.ToString(), [$"P{i % 30}", $"Q{i % 13}"], [])).ToArray();
        Check(jobs, Settings, [], ScheduleOptimizer.Solve(jobs, Settings));
    }

    [Fact]
    public void Match_ids_have_twelve_hex_digits_and_are_distinct()
    {
        var ids = Enumerable.Range(0, 5000).Select(_ => new Match().MatchId).ToArray();
        Assert.All(ids, id => Assert.Matches(@"^TD_\d{8}_[A-F0-9]{12}$", id));
        Assert.Equal(ids.Length, ids.Distinct().Count());
    }
}

public class ScheduleOptimizerPlacementTests
{
    private static readonly DateTime Start = new(2026, 5, 1, 8, 0, 0);
    private static readonly ScheduleSettings Settings = new(["Z", "B", "A"], ["3", "2", "1"],
        Start, Start.AddDays(1), Start.TimeOfDay, TimeSpan.FromHours(10), 15, 10);

    [Fact]
    public void Search_fits_an_independent_match_into_the_athletes_rest()
    {
        ScheduleJob[] jobs = [new("free", [], []), new("first", ["P"], []), new("second", ["P"], [])];
        var result = ScheduleOptimizer.Solve(jobs, Settings with { Courts = ["Z"] });

        Assert.True(result.Succeeded, result.Error);
        Assert.Equal(Start.AddMinutes(55), result.GreedyEnd);
        Assert.Equal(Start.AddMinutes(45), result.End);
        Assert.Equal(Start.AddMinutes(15), result.Jobs.Single(j => j.Id == "free").Start);
    }

    [Fact]
    public void Capacity_bound_counts_only_complete_slots_across_days()
    {
        var settings = Settings with { Referees = ["3", "2"], StartAt = Start.AddMinutes(100) };
        var jobs = Enumerable.Range(1, 5).Select(i => new ScheduleJob(i.ToString(), [], [])).ToArray();
        var result = ScheduleOptimizer.Solve(jobs, settings);

        Assert.True(result.Succeeded, result.Error);
        // Two matches fit before closing. The other three need two waves tomorrow.
        Assert.Equal(Start.AddDays(1).AddMinutes(30), result.LowerBoundEnd);
        Assert.Equal(result.LowerBoundEnd, result.End);
    }

    [Fact]
    public void First_free_resources_follow_input_order_at_busy_boundaries()
    {
        ScheduleBusy[] busy =
        [
            new("Z", null, Start, Start.AddMinutes(30)),
            new(null, "3", Start, Start.AddMinutes(30)),
            new("B", null, Start.AddMinutes(15), Start.AddMinutes(30)),
            new(null, "2", Start.AddMinutes(-15), Start)
        ];
        var result = ScheduleOptimizer.Solve([new("match", [], [])], Settings, busy);

        Assert.True(result.Succeeded, result.Error);
        Assert.Equal(new ScheduledJob("match", Start, "B", "2"), Assert.Single(result.Jobs));
    }
}
