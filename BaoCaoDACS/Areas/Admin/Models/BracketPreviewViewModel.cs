using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace BaoCaoDACS.Areas.Admin.Models;

public enum BracketFormat
{
    SingleElimination,
    RoundRobin
}

public class BracketPreviewRequest
{
    [Required(ErrorMessage = "Vui lòng chọn giải đấu.")]
    public int? TournamentId { get; set; }

    [Required]
    public BracketFormat Format { get; set; }

    [MinLength(2, ErrorMessage = "Vui lòng chọn ít nhất hai vận động viên.")]
    public List<string> ParticipantIds { get; set; } = [];

    public string Hangcan { get; set; } = string.Empty;

    [Required]
    public string SanDau { get; set; } = string.Empty;

    [Required]
    public string Trongtai { get; set; } = string.Empty;

    [Required]
    public DateTime? StartAt { get; set; }

    [Range(15, 720)]
    public int IntervalMinutes { get; set; } = 90;
}

public sealed record BracketMatchPreview(int Number, string Blue, string Red);

public sealed record BracketRoundPreview(string Name, IReadOnlyList<BracketMatchPreview> Matches);

public sealed record BracketParticipantOption(string Id, string FullName, float? Weight, bool Selected);

public class BracketPreviewViewModel
{
    public BracketPreviewRequest Request { get; set; } = new();
    public IReadOnlyList<SelectListItem> Tournaments { get; set; } = [];
    public IReadOnlyList<BracketParticipantOption> Participants { get; set; } = [];
    public IReadOnlyList<BracketRoundPreview> Rounds { get; set; } = [];
    public string? Error { get; set; }
}
