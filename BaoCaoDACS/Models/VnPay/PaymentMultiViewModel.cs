namespace BaoCaoDACS.Models.VnPay
{

    public class PaymentMultiViewModel
    {
        public MomoInfoModel MomoInfo { get; set; }
        public PaymentInformationModel VnpayInfo { get; set; }

        public string? ParticipantId { get; set; }
        public string? Status { get; set; }
        public bool CanPay { get; set; }
        public bool MockEnabled { get; set; }
    }
}
