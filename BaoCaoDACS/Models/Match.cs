using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BaoCaoDACS.Models
{
    public class Match
    {
        [Key]
        public string MatchId { get; set; } = "TD_" + DateTime.Now.ToString("yyyyMMdd") + "_" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant();
        [Required]
        public string Vongdau  { get; set; }
        [Required]
        public string SanDau { get; set; }
        [Required]
        public string? Hangcan { get; set; }
        [Required]
        public string Trongtai { get; set; }
        public int? trangthai { get; set; }
        public bool EloProcessed { get; set; }
        // Identifies matches created together from one bracket. Source match IDs let a winner
        // be placed into the correct slot of the following round automatically.
        public Guid? BracketId { get; set; }
        public string? BlueSourceMatchId { get; set; }
        public string? RedSourceMatchId { get; set; }
        // Set only for matches created by the tournament planner.
        public int? DurationMinutes { get; set; }
        public int? RestMinutes { get; set; }
        [Required]
        public DateTime Date { get; set; }

        [ForeignKey("LoaiHinhThiDauId")]
        public int LoaiHinhThiDauId { get; set; }
        public LoaiHinhThiDau? LoaiHinhThiDau { get; set; }

        [ForeignKey("TournamentID")]
        public int? TournamentID { get; set; }
        public Tournament? Tournament { get; set; }
        public ICollection<Socre> Socre { get; set; } = new List<Socre>();
        public ICollection<MatchParticipant> Participants { get; set; } = new List<MatchParticipant>();


    }

}
