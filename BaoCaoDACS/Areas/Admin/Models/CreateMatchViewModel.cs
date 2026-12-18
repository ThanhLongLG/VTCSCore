using System.ComponentModel.DataAnnotations;

namespace BaoCaoDACS.Areas.Admin.Models;

public class CreateMatchViewModel
{
    [Required(ErrorMessage = "Vui lòng chọn vòng đấu.")]
    public string Vongdau { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập hạng cân.")]
    public string Hangcan { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập trọng tài.")]
    public string Trongtai { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập sân đấu.")]
    public string SanDau { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng chọn thời gian thi đấu.")]
    public DateTime Date { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Vui lòng chọn loại hình thi đấu.")]
    public int LoaiHinhThiDauId { get; set; }

    [Required(ErrorMessage = "Mỗi trận phải thuộc một giải đấu.")]
    public int? TournamentID { get; set; }

    [Required(ErrorMessage = "Vui lòng chọn vận động viên xanh.")]
    public string BlueParticipantId { get; set; } = string.Empty;

    public string? RedParticipantId { get; set; }
}
