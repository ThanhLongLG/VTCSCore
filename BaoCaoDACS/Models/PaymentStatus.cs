namespace BaoCaoDACS.Models;

/// <summary>Values stored in <see cref="Participant.Thanhtoan"/>.</summary>
public static class PaymentStatus
{
    public const string Paid = "Đã thanh toán";
    public const string PaidMock = "Đã thanh toán (mô phỏng)";

    public static bool IsPaid(string? status) =>
        status?.StartsWith(Paid, StringComparison.OrdinalIgnoreCase) == true;

    public static string Label(string? status, int? fee) =>
        IsPaid(status) ? status! : fee is null or <= 0 ? "Miễn phí" : "Chưa thanh toán";
}
