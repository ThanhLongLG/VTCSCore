using System.Net;
using System.Net.Http.Json;
using BaoCaoDACS.Areas.Admin.Models;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace BaoCaoDACS.Tests.Integration;

public class EndpointTests(AppFactory factory) : IClassFixture<AppFactory>
{
    private HttpClient CreateClient(string? role = null)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false
        });
        if (role != null)
            client.DefaultRequestHeaders.Add("X-Test-Roles", role);
        return client;
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/News")]
    public async Task Public_page_loads_anonymously(string path)
    {
        using var client = CreateClient();
        using var response = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Registration_does_not_offer_role_selection()
    {
        using var client = CreateClient();
        using var response = await client.GetAsync("/Identity/Account/Register");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.DoesNotContain("Input.Role", body);
        Assert.DoesNotContain("Vai trò", body);
    }

    [Fact]
    public async Task Customer_cannot_open_scoring()
    {
        using var client = CreateClient(SD.Role_Customer);
        using var response = await client.GetAsync("/ChamDiem/Index");
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Employee_can_open_scoring()
    {
        using var client = CreateClient(SD.Role_Employee);
        using var response = await client.GetAsync("/ChamDiem/Index");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Customer_cannot_submit_result()
    {
        using var client = CreateClient(SD.Role_Customer);
        using var response = await client.PostAsJsonAsync("/ChamDiem/SubmitMatchResult", new { });
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
}
