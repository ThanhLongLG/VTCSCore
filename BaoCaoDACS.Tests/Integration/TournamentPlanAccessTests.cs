using System.Net;
using System.Text.RegularExpressions;
using BaoCaoDACS.Areas.Admin.Models;
using BaoCaoDACS.Models;
using BaoCaoDACS.Tests.Unit;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BaoCaoDACS.Tests.Integration;

public class TournamentPlanAccessTests(AppFactory factory) : IClassFixture<AppFactory>
{
    [Fact]
    public async Task Plan_prefills_day_start_only_for_a_known_tournament()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        using var sample = CombatTestData.Create(0);
        db.Tournaments.Add(sample.Tournaments.Single());
        await db.SaveChangesAsync();

        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-Roles", SD.Role_Admin);
        async Task<string> StartValue(string query)
        {
            var html = await client.GetStringAsync("/Admin/Bracket/Plan" + query);
            var input = Regex.Match(html, """<input\b[^>]*name="Request\.StartAt"[^>]*>""");
            Assert.True(input.Success);
            return Regex.Match(input.Value, "value=\"([^\"]*)\"").Groups[1].Value;
        }

        Assert.StartsWith("2026-06-01T08:00", await StartValue("?tournamentId=1"));
        Assert.Empty(await StartValue(""));
        Assert.Empty(await StartValue("?tournamentId=999999"));
    }

    [Theory]
    [InlineData("PlanPreview", SD.Role_Customer, HttpStatusCode.Forbidden)]
    [InlineData("PlanConfirm", SD.Role_Customer, HttpStatusCode.Forbidden)]
    [InlineData("PlanPreview", SD.Role_Admin, HttpStatusCode.BadRequest)]
    [InlineData("PlanConfirm", SD.Role_Admin, HttpStatusCode.BadRequest)]
    public async Task Plan_posts_require_admin_and_antiforgery_token(string action, string role, HttpStatusCode expected)
    {
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false
        });
        client.DefaultRequestHeaders.Add("X-Test-Roles", role);
        using var form = new FormUrlEncodedContent([]);
        using var response = await client.PostAsync($"/Admin/Bracket/{action}", form);
        Assert.Equal(expected, response.StatusCode);
    }

    [Theory]
    [InlineData(SD.Role_Customer, HttpStatusCode.Forbidden)]
    [InlineData(SD.Role_Admin, HttpStatusCode.OK)]
    public async Task Only_admin_can_open_plan(string role, HttpStatusCode expected)
    {
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false
        });
        client.DefaultRequestHeaders.Add("X-Test-Roles", role);
        using var response = await client.GetAsync("/Admin/Bracket/Plan");
        Assert.Equal(expected, response.StatusCode);
    }
}
