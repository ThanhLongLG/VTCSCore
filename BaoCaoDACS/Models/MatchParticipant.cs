using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BaoCaoDACS.Models;

public enum MatchParticipantSlot
{
    Solo = 0,
    Blue = 1,
    Red = 2
}

public class MatchParticipant
{
    [Key]
    public int Id { get; set; }

    [Required]
    public string MatchId { get; set; } = string.Empty;

    [ForeignKey(nameof(MatchId))]
    public Match Match { get; set; } = null!;

    [Required]
    public string ParticipantId { get; set; } = string.Empty;

    [ForeignKey(nameof(ParticipantId))]
    public Participant Participant { get; set; } = null!;

    [Required]
    public MatchParticipantSlot Slot { get; set; }

    public DateTime AssignedAt { get; set; } = DateTime.UtcNow;
}
