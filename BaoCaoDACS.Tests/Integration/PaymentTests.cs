using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using BaoCaoDACS.Models;
using BaoCaoDACS.Models.VnPay;
using BaoCaoDACS.Reponsitory.Services;
using BaoCaoDACS.Tests.Unit;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace BaoCaoDACS.Tests.Integration;

public class PaymentTests : IDisposable
{
    private readonly AppFactory factory = new();

    public void Dispose() => factory.Dispose();

    private static HttpClient CreateClient(WebApplicationFactory<Program> app) =>
        app.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false
        });

    private static void Seed(IServiceProvider provider)
    {
        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Participants.Add(new Participant
        {
            ParticipantID = "p1", UserId = "test-user", FullName = "Long", Club = "Club",
            Tournament = new Tournament
            {
                Name = "Open", Location = "HCM", HinhThucThiDau = "A", DoiTuongThamGia = "B",
                QuyMoiaiDa = "C", BanToChuc = "D", Phithamgia = 50000
            }
        });
        db.SaveChanges();
    }

    [Fact]
    public async Task Notify_rejects_bad_signature_and_records_signed_success_idempotently()
    {
        using var app = factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            services.PostConfigure<MomoOptionModel>(MomoServiceTests.Configure)));
        using var client = CreateClient(app);
        Seed(app.Services);
        const string path = "/Payment/MomoNotify";
        var success = MomoServiceTests.Success;
        using var bad = await client.PostAsJsonAsync(path, success with { Signature = new string('0', 64) });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        Assert.Null(GetStatus());

        for (int i = 0; i < 2; i++)
        {
            using var response = await client.PostAsJsonAsync(path, success);
            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
            Assert.Equal("Đã thanh toán", GetStatus());
        }

        string? GetStatus()
        {
            using var scope = app.Services.CreateScope();
            return scope.ServiceProvider.GetRequiredService<AppDbContext>().Participants.Find("p1")!.Thanhtoan;
        }
    }

    [Fact]
    public async Task Checkout_uses_tournament_fee_instead_of_posted_amount()
    {
        var gateway = new FakeMomo();
        using var app = factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            services.AddSingleton<IMomoService>(gateway)));
        using var client = CreateClient(app);
        Seed(app.Services);
        client.DefaultRequestHeaders.Add("X-Test-Roles", "Customer");
        var page = await client.GetStringAsync("/Home/ThanhToan");
        var token = Regex.Match(page, """name="__RequestVerificationToken"[^>]*value="([^"]+)""");
        Assert.True(token.Success);
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token.Groups[1].Value,
            ["MomoInfo.Amount"] = "1",
            ["MomoInfo.FullName"] = "Long",
            ["MomoInfo.OrderInfo"] = "fee"
        });
        using var response = await client.PostAsync("/CreatePaymentUrl", form);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(50000m, gateway.Amount);
    }

    [Theory]
    [InlineData(1, 0, "ab9b8909c8d514db70a4f77dad1c2a640702e59a4f678ac5db70c74101d763ec")]
    [InlineData(50000, 1006, "6bc7ffbd3343c44a89b10095aa5b5878caa7bc084014d662c56f20442036a00a")]
    public async Task Configured_callback_acknowledges_signed_underpayment_or_failure_without_marking_paid(
        long amount, int resultCode, string signature)
    {
        using var app = factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            services.PostConfigure<MomoOptionModel>(MomoServiceTests.Configure)));
        using var client = CreateClient(app);
        Seed(app.Services);
        var url = app.Services.GetRequiredService<IOptions<MomoOptionModel>>().Value.NotifyUrl;
        var ipn = MomoServiceTests.Success with { Amount = amount, ResultCode = resultCode, Signature = signature };
        using var response = await client.PostAsJsonAsync(url, ipn);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Null(db.Participants.Find("p1")!.Thanhtoan);
    }

    [Theory]
    [InlineData("/CreatePaymentUrl")]
    [InlineData("/CreateVnpayPaymentUrl")]
    public async Task Anonymous_checkout_requires_authentication(string path)
    {
        using var client = CreateClient(factory);
        using var response = await client.PostAsync(path, null);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Vnpay_uses_tournament_fee_instead_of_posted_amount()
    {
        var gateway = new FakeVnpay();
        using var app = factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            services.AddSingleton<IVnPayService>(gateway)));
        using var client = CreateClient(app);
        Seed(app.Services);
        client.DefaultRequestHeaders.Add("X-Test-Roles", "Customer");
        var page = await client.GetStringAsync("/Home/ThanhToan");
        var token = Regex.Match(page, """name="__RequestVerificationToken"[^>]*value="([^"]+)""");
        Assert.True(token.Success);
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token.Groups[1].Value,
            ["VnpayInfo.Amount"] = "1",
            ["VnpayInfo.Name"] = "Long",
            ["VnpayInfo.OrderType"] = "other",
            ["VnpayInfo.OrderDescription"] = "fee"
        });
        using var response = await client.PostAsync("/CreateVnpayPaymentUrl", form);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(50000d, gateway.Amount);
    }

    private sealed class FakeVnpay : IVnPayService
    {
        public double Amount { get; private set; }

        public string CreatePaymentUrl(PaymentInformationModel model, string participantId, HttpContext context)
        {
            Amount = model.Amount;
            return "https://example.test";
        }

        public PaymentResponseModel PaymentExecute(IQueryCollection collections) => throw new NotSupportedException();
    }

    private sealed class FakeMomo : IMomoService
    {
        public decimal Amount { get; private set; }

        public Task<MomoCreatePaymentResponseModel> CreatePaymentAsync(MomoInfoModel model, string participantId)
        {
            Amount = model.Amount;
            Assert.Equal("p1", participantId);
            return Task.FromResult(new MomoCreatePaymentResponseModel { PayUrl = "https://example.test" });
        }

        public bool ValidateIpnSignature(MomoIpn ipn) => throw new NotSupportedException();
        public MomoExecuteResponseModel PaymentExecuteAsync(IQueryCollection collection) => throw new NotSupportedException();
    }
}
