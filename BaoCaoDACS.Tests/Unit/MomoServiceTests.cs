using BaoCaoDACS.Models;
using BaoCaoDACS.Reponsitory.Services;
using Microsoft.Extensions.Options;
using Xunit;

namespace BaoCaoDACS.Tests.Unit;

public class MomoServiceTests
{
    internal static void Configure(MomoOptionModel options)
    {
        options.AccessKey = "test-access";
        options.SecretKey = "test-secret";
        options.PartnerCode = "test";
    }

    internal static readonly MomoIpn Success = new(
        50000, "cDE=", "OK", "o1", "fee", "momo_wallet", "test", "qr", "r1",
        1700000000000, 0, 12345678901,
        "afa02f942d4606bcc634c38432ccfe5b6bca041dd6f6a62dadf2066fb0574e03");

    [Fact]
    public void Signature_rejects_substitution_of_another_participant()
    {
        var options = new MomoOptionModel();
        Configure(options);
        var service = new MomoService(Options.Create(options));
        var otherParticipant = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("p2"));
        Assert.False(service.ValidateIpnSignature(Success with { ExtraData = otherParticipant }));
    }

    [Fact]
    public void Signature_covers_the_payment_amount()
    {
        var options = new MomoOptionModel();
        Configure(options);
        var service = new MomoService(Options.Create(options));
        Assert.True(service.ValidateIpnSignature(Success));
        Assert.False(service.ValidateIpnSignature(Success with { Amount = 1 }));
    }
}
