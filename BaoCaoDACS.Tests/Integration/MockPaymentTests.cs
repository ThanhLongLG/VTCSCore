using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using BaoCaoDACS.Models;
using BaoCaoDACS.Models.VnPay;
using BaoCaoDACS.Reponsitory.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BaoCaoDACS.Tests.Integration;

public class MockPaymentTests : IDisposable
{
    private const string Secret = "vnpay-test-secret";
    private readonly AppFactory factory = new();

    public void Dispose() => factory.Dispose();

    private WebApplicationFactory<Program> CreateApp(bool mock = true, string secret = Secret)
    {
        var app = factory.WithWebHostBuilder(builder => builder
            .UseSetting("Payment:EnableMock", mock.ToString())
            .UseSetting("Vnpay:HashSecret", secret)
            .UseSetting("Vnpay:TmnCode", "TEST"));
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var today = DateTime.UtcNow.Date;
        db.Participants.AddRange(
            Registration("KH_OLD", "Giải cũ", 100000, today.AddYears(-1)),
            Registration("KH_NEW", "Giải mới", 50000, today.AddDays(10)));
        db.SaveChanges();
        return app;
    }

    private static Participant Registration(string id, string tournament, int fee, DateTime start) => new()
    {
        ParticipantID = id, UserId = "test-user", FullName = "Long", Club = "Club",
        Tournament = new Tournament
        {
            Name = tournament, Location = "HCM", HinhThucThiDau = "A", DoiTuongThamGia = "B",
            QuyMoiaiDa = "C", BanToChuc = "D", Phithamgia = fee, StartDate = start, EndDate = start.AddDays(2)
        }
    };

    private static HttpClient CreateClient(WebApplicationFactory<Program> app, bool signedIn = true)
    {
        var client = app.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false
        });
        if (signedIn)
            client.DefaultRequestHeaders.Add("X-Test-Roles", "Customer");
        return client;
    }

    private static string? Status(WebApplicationFactory<Program> app, string id)
    {
        using var scope = app.Services.CreateScope();
        return scope.ServiceProvider.GetRequiredService<AppDbContext>().Participants.Find(id)!.Thanhtoan;
    }

    private static async Task<string> TextAsync(HttpClient client, string path) =>
        WebUtility.HtmlDecode(await client.GetStringAsync(path));

    private static async Task<HttpResponseMessage> PostMockAsync(HttpClient client, string id, bool success)
    {
        var page = await client.GetStringAsync("/Home/ThanhToan");
        var token = Regex.Match(page, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)").Groups[1].Value;
        return await client.PostAsync("/Payment/Mock", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token, ["participantId"] = id, ["success"] = success.ToString()
        }));
    }

    [Fact]
    public async Task Mock_success_marks_only_the_current_registration_as_simulated()
    {
        using var app = CreateApp();
        using var client = CreateClient(app);
        var checkout = await TextAsync(client, "/Home/ThanhToan");
        Assert.Contains("Giải mới", checkout);
        Assert.Contains("Thanh toán mô phỏng", checkout);
        Assert.Contains("Không có giao dịch thật", await TextAsync(client, "/Payment/Mock"));

        using var response = await PostMockAsync(client, "KH_NEW", success: true);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(PaymentStatus.PaidMock, Status(app, "KH_NEW"));
        Assert.Null(Status(app, "KH_OLD"));
        var paid = await TextAsync(client, "/Home/ThanhToan");
        Assert.Contains(PaymentStatus.PaidMock, paid);
        Assert.DoesNotContain("Chọn cách thanh toán", paid);
    }

    [Theory]
    [InlineData("KH_NEW", false)]
    [InlineData("KH_OLD", true)]
    public async Task Mock_failure_or_another_registration_changes_nothing(string id, bool success)
    {
        using var app = CreateApp();
        using var client = CreateClient(app);

        using var response = await PostMockAsync(client, id, success);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Null(Status(app, "KH_NEW"));
        Assert.Null(Status(app, "KH_OLD"));
    }

    [Fact]
    public async Task Mock_gateway_is_missing_when_disabled()
    {
        using var app = CreateApp(mock: false);
        using var client = CreateClient(app);

        Assert.DoesNotContain("Thanh toán mô phỏng", await TextAsync(client, "/Home/ThanhToan"));
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/Payment/Mock")).StatusCode);
        using var response = await PostMockAsync(client, "KH_NEW", success: true);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Null(Status(app, "KH_NEW"));
    }

    [Fact]
    public async Task Mock_gateway_requires_sign_in()
    {
        using var app = CreateApp();
        using var client = CreateClient(app, signedIn: false);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/Payment/Mock")).StatusCode);
    }

    // Builds the URL VNPay would redirect to, reusing the order code from a real checkout URL.
    private static string ReturnUrl(WebApplicationFactory<Program> app, string amount, string secret, string code = "00")
    {
        using var scope = app.Services.CreateScope();
        var checkoutUrl = scope.ServiceProvider.GetRequiredService<IVnPayService>().CreatePaymentUrl(
            new PaymentInformationModel { Amount = 50000, OrderType = "other" }, "KH_NEW", new DefaultHttpContext());
        var sent = QueryHelpers.ParseQuery(new Uri(checkoutUrl).Query);
        Assert.Equal("5000000", sent["vnp_Amount"]);
        Assert.Matches("^[A-Za-z0-9]{1,100}$", sent["vnp_TxnRef"].ToString());

        var data = string.Join("&", new SortedDictionary<string, string>(StringComparer.Ordinal)
        {
            ["vnp_Amount"] = amount, ["vnp_BankCode"] = "NCB", ["vnp_OrderInfo"] = "Le phi",
            ["vnp_PayDate"] = "20261222090000", ["vnp_ResponseCode"] = code, ["vnp_TransactionNo"] = "123",
            ["vnp_TransactionStatus"] = code, ["vnp_TxnRef"] = sent["vnp_TxnRef"].ToString()
        }.Select(item => $"{item.Key}={WebUtility.UrlEncode(item.Value)}"));
        var hash = Convert.ToHexString(HMACSHA512.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(data)));
        return $"/Home/ThanhToansucces?{data}&vnp_SecureHash={hash}";
    }

    [Fact]
    public async Task Signed_vnpay_return_records_the_payment()
    {
        using var app = CreateApp();
        using var client = CreateClient(app);
        var url = ReturnUrl(app, "5000000", Secret);

        for (var visit = 0; visit < 2; visit++)
        {
            var page = await TextAsync(client, url);
            Assert.Contains("Thanh toán thành công!", page);
            Assert.Contains($"{50000:N0} VNĐ", page);
        }

        Assert.Equal(PaymentStatus.Paid, Status(app, "KH_NEW"));
    }

    [Theory]
    [InlineData("5000000", "wrong-secret", "00")]
    [InlineData("100", Secret, "00")]
    [InlineData("5000000", Secret, "24")]
    public async Task Forged_underpaid_or_cancelled_vnpay_return_is_not_a_payment(string amount, string secret, string code)
    {
        using var app = CreateApp();
        using var client = CreateClient(app);

        Assert.DoesNotContain("Thanh toán thành công!", await TextAsync(client, ReturnUrl(app, amount, secret, code)));
        Assert.Null(Status(app, "KH_NEW"));
    }

    [Fact]
    public async Task Vnpay_return_is_rejected_when_no_secret_is_configured()
    {
        using var app = CreateApp(secret: "");
        using var client = CreateClient(app);
        var signed = "vnp_Amount=5000000&vnp_ResponseCode=00&vnp_TransactionStatus=00";
        var hash = Convert.ToHexString(HMACSHA512.HashData(Array.Empty<byte>(), Encoding.UTF8.GetBytes(signed)));

        Assert.DoesNotContain("Thanh toán thành công!",
            await TextAsync(client, $"/Home/ThanhToansucces?{signed}&vnp_SecureHash={hash}"));
    }
}
