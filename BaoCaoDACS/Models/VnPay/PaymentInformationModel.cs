namespace BaoCaoDACS.Models.VnPay
{
    public class PaymentResponseModel
    {
        public string OrderDescription { get; set; }
        public string TransactionId { get; set; }
        public string OrderId { get; set; }
        public string PaymentMethod { get; set; }
        public string PaymentId { get; set; }
        public bool Success { get; set; }
        public string Token { get; set; }
        public string VnPayResponseCode { get; set; }

        /// <summary>Số tiền theo VNĐ (đã chia 100).</summary>
        public long Amount { get; set; }
        public string? ParticipantId { get; set; }
        public string? BankCode { get; set; }
        public string? PayDate { get; set; }
        /// <summary>Chữ ký hợp lệ và VNPay báo cả hai mã đều thành công.</summary>
        public bool IsPaid { get; set; }


    }

}
