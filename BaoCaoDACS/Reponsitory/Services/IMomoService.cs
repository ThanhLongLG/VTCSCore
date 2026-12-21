using System.Threading.Tasks;
using BaoCaoDACS.Models;

namespace BaoCaoDACS.Reponsitory.Services
{
    public interface IMomoService
    {
        Task<MomoCreatePaymentResponseModel> CreatePaymentAsync(MomoInfoModel momoInfo, string participantId);
        bool ValidateIpnSignature(MomoIpn ipn);
        MomoExecuteResponseModel PaymentExecuteAsync(IQueryCollection collection);
     
    }
}
