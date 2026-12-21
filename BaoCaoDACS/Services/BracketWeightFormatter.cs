using BaoCaoDACS.Models;
using System.Globalization;

namespace BaoCaoDACS.Services;

public sealed record BracketWeightResult(bool Succeeded, string? Value, string? Error)
{
    public static BracketWeightResult Success(string value) => new(true, value, null);
    public static BracketWeightResult Failure(string error) => new(false, null, error);
}

public static class BracketWeightFormatter
{
    public static BracketWeightResult FromParticipants(IEnumerable<Participant> participants)
    {
        var values = participants.Select(participant => participant.CanNang).ToList();
        if (values.Count == 0)
        {
            return BracketWeightResult.Failure("Chưa có vận động viên nào được chọn để lập sơ đồ.");
        }

        if (values.Any(weight => weight is null || weight <= 0))
        {
            return BracketWeightResult.Failure("Tất cả vận động viên được chọn phải có cân nặng hợp lệ trước khi lập sơ đồ.");
        }

        var minimum = values.Min()!.Value;
        var maximum = values.Max()!.Value;
        var range = Math.Abs(maximum - minimum) < 0.01f
            ? $"{Format(minimum)} kg"
            : $"{Format(minimum)}–{Format(maximum)} kg";
        return BracketWeightResult.Success(range);
    }

    private static string Format(float value) => value.ToString("0.#", CultureInfo.InvariantCulture);
}
