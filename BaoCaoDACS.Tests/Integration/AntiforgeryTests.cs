using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using BaoCaoDACS.Areas.Admin.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BaoCaoDACS.Tests.Integration;

public class AntiforgeryTests(AppFactory factory) : IClassFixture<AppFactory>
{
    private HttpClient CreateClient(string role)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false
        });
        client.DefaultRequestHeaders.Add("X-Test-Roles", role);
        return client;
    }

    [Fact]
    public void All_controller_actions_validate_unsafe_requests_except_gateway_callbacks()
    {
        var actions = factory.Services.GetRequiredService<IActionDescriptorCollectionProvider>()
            .ActionDescriptors.Items.OfType<ControllerActionDescriptor>().ToList();
        Assert.NotEmpty(actions);
        var exemptions = new List<string>();
        foreach (var action in actions)
        {
            var filters = action.FilterDescriptors.Select(d => d.Filter);
            Assert.Contains(filters, f => f is AutoValidateAntiforgeryTokenAttribute);
            if (filters.Any(f => f is IgnoreAntiforgeryTokenAttribute))
                exemptions.Add($"{action.ControllerName}.{action.ActionName}");
        }

        Assert.Equal(new[] { "Home.ThanhToan", "Home.ThanhToansucces", "Payment.MomoNotify", "Payment.PaymentCallbackVnpay" },
            exemptions.Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("SubmitMatchResult")]
    [InlineData("SubmitPerformanceScore")]
    public async Task Scoring_page_token_and_cookie_allow_json_match_lookup(string action)
    {
        using var client = CreateClient(SD.Role_Employee);
        var html = await client.GetStringAsync("/ChamDiem/Index");
        var token = Regex.Match(html, """<input\b[^>]*name="__RequestVerificationToken"[^>]*value="([^"]+)""");
        Assert.True(token.Success, "Missing scoring page antiforgery token");
        client.DefaultRequestHeaders.Add("RequestVerificationToken", token.Groups[1].Value);

        using var response = await client.PostAsJsonAsync($"/ChamDiem/{action}", new
        {
            MatchId = "missing-match",
            BlueParticipantId = "blue",
            RedParticipantId = "red",
            ParticipantId = "blue"
        });

        // The empty test database should produce the controller's JSON error.
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Performance_score_rejects_an_invalid_header_even_with_a_cookie()
    {
        using var client = CreateClient(SD.Role_Employee);
        await client.GetStringAsync("/ChamDiem/Index");
        client.DefaultRequestHeaders.Add("RequestVerificationToken", "invalid");
        using var response = await client.PostAsJsonAsync("/ChamDiem/SubmitPerformanceScore",
            new { MatchId = "missing-match", ParticipantId = "blue" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Admin_cannot_delete_tournament_without_token()
    {
        using var client = CreateClient(SD.Role_Admin);
        using var response = await client.PostAsync("/Admin/GiaiDau/Delete/1", null);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Employee_cannot_submit_match_result_without_token()
    {
        using var client = CreateClient(SD.Role_Employee);
        using var response = await client.PostAsJsonAsync("/ChamDiem/SubmitMatchResult", new
        {
            MatchId = "test-match",
            BlueParticipantId = "blue",
            RedParticipantId = "red"
        });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
