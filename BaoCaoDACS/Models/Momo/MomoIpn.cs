namespace BaoCaoDACS.Models;

public sealed record MomoIpn(
    long Amount,
    string ExtraData,
    string Message,
    string OrderId,
    string OrderInfo,
    string OrderType,
    string PartnerCode,
    string PayType,
    string RequestId,
    long ResponseTime,
    int ResultCode,
    long TransId,
    string Signature);
