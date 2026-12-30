using BaoCaoDACS.Models;

namespace BaoCaoDACS.Services;

public static class AthleteGrouping
{
    public record Group(string Name, IReadOnlyList<Participant> Athletes);
    public record Exclusion(Participant Athlete, string Reason);

    private static readonly string[] Bands = ["Dưới 12", "12–14", "15–17", "18–40", "Trên 40"];

    public static (List<Group> Groups, List<Exclusion> Excluded) GroupByClass(
        IEnumerable<Participant> athletes, int step)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(step);
        var groups = new List<Group>();
        var excluded = new List<Exclusion>();
        var bins = new SortedDictionary<(int Age, int Weight), List<Participant>>();
        int Lower(Participant p) => (int)Math.Floor((double)p.CanNang!.Value / step) * step;

        foreach (var p in athletes.OrderBy(p => p.ParticipantID, StringComparer.Ordinal))
        {
            if (p.tuoi is not > 0)
                excluded.Add(new(p, "Thiếu tuổi hoặc tuổi không hợp lệ"));
            else if (p.CanNang is not > 0 || !float.IsFinite(p.CanNang.Value))
                excluded.Add(new(p, "Thiếu cân nặng hoặc cân nặng không hợp lệ"));
            else
            {
                var age = p.tuoi switch { < 12 => 0, < 15 => 1, < 18 => 2, <= 40 => 3, _ => 4 };
                var key = (age, Lower(p));
                if (!bins.TryGetValue(key, out var bin)) bins[key] = bin = [];
                bin.Add(p);
            }
        }

        // Process lighter bins first, preferring the lighter neighbour on ties.
        foreach (var (key, bin) in bins.Where(b => b.Value.Count == 1).ToList())
        {
            if (bin.Count != 1) continue;
            var athlete = bin[0];
            bins.Remove(key);
            var weight = athlete.CanNang!.Value;
            var nearest = bins.Where(b => b.Key.Age == key.Age)
                .Select(b => new
                {
                    Bin = b.Value,
                    Gap = b.Value.Min(p => Math.Abs(p.CanNang!.Value - weight)),
                    Span = Math.Max(weight, b.Value.Max(p => p.CanNang!.Value))
                        - Math.Min(weight, b.Value.Min(p => p.CanNang!.Value))
                })
                .Where(b => b.Gap <= step && b.Span <= 2 * step)
                .MinBy(b => b.Gap);
            if (nearest != null) nearest.Bin.Add(athlete);
            else excluded.Add(new(athlete, "Không có đối thủ phù hợp cùng nhóm tuổi và hạng cân"));
        }

        foreach (var (key, bin) in bins)
        {
            var name = FormattableString.Invariant($"{Bands[key.Age]} tuổi · {bin.Min(Lower)}–{bin.Max(Lower) + step} kg");
            groups.Add(new(name, bin));
        }
        return (groups, excluded);
    }
}
