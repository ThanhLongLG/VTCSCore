using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace BaoCaoDACS.Areas.Admin.Models;

public sealed class TournamentPlanRequest
{
    [Required(ErrorMessage = "Vui lòng chọn giải đấu.")]
    public int? TournamentId { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập sân đấu.")]
    public string Courts { get; set; } = "";

    [Required(ErrorMessage = "Vui lòng nhập trọng tài.")]
    public string Referees { get; set; } = "";

    [Required(ErrorMessage = "Vui lòng chọn thời điểm bắt đầu.")]
    public DateTime? StartAt { get; set; }

    [Required(ErrorMessage = "Vui lòng chọn giờ bắt đầu mỗi ngày.")]
    public TimeSpan? DayStart { get; set; } = TimeSpan.FromHours(8);

    [Required(ErrorMessage = "Vui lòng chọn giờ kết thúc mỗi ngày.")]
    public TimeSpan? DayEnd { get; set; } = TimeSpan.FromHours(17);

    [Range(5, 180, ErrorMessage = "Thời lượng trận phải từ 5 đến 180 phút.")]
    public int MatchMinutes { get; set; } = 20;

    [Range(0, 240, ErrorMessage = "Thời gian nghỉ phải từ 0 đến 240 phút.")]
    public int RestMinutes { get; set; } = 30;

    [Range(1, 20, ErrorMessage = "Bước cân phải từ 1 đến 20 kg.")]
    public int WeightStep { get; set; } = 5;

    public string? Fingerprint { get; set; }
}

public record PlanAthlete(string Name, string? Club, float Weight, int Age, float Elo);
public record PlanGroup(string Name, IReadOnlyList<PlanAthlete> Athletes);
public record PlanExcluded(string Name, string Reason);
public record PlanMatch(string Group, string Round, string Blue, string Red, DateTime Start, string Court, string Referee);

public record TournamentPlanPreview
{
    public IReadOnlyList<PlanGroup> Groups { get; init; } = [];
    public IReadOnlyList<PlanExcluded> Excluded { get; init; } = [];
    public IReadOnlyList<PlanMatch> Matches { get; init; } = [];
    public int MatchCount => Matches.Count;
    public DateTime? End { get; init; }
    public DateTime? LowerBoundEnd { get; init; }
    public string? Fingerprint { get; init; }
    public string? Error { get; init; }
}

public record TournamentPlanViewModel(TournamentPlanRequest Request, IReadOnlyList<SelectListItem> Tournaments,
    TournamentPlanPreview? Preview);
