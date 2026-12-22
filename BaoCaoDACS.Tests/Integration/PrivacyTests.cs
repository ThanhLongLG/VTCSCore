using System.Net;
using System.Text.RegularExpressions;
using BAO_CAO.Models;
using BaoCaoDACS.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BaoCaoDACS.Tests.Integration;

public class PrivacyTests : IDisposable
{
    private readonly AppFactory factory = new();

    public PrivacyTests()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Participants.AddRange(
            new Participant { ParticipantID = "mine", UserId = "test-user", FullName = "An", Club = "A", sdt = "0900000001" },
            new Participant { ParticipantID = "other", UserId = "someone-else", FullName = "Binh", Club = "B", sdt = "0900000002" });
        db.SaveChanges();
    }

    public void Dispose() => factory.Dispose();

    private HttpClient CreateClient(string? roles = null)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false
        });
        if (roles != null)
            client.DefaultRequestHeaders.Add("X-Test-Roles", roles);
        return client;
    }

    [Theory]
    [InlineData("/other", HttpStatusCode.NotFound)]
    [InlineData("/Home/GetParticipant/other", HttpStatusCode.Unauthorized)]
    [InlineData("/Home/KiemtraGiaDau?tournamentId=1", HttpStatusCode.Unauthorized)]
    [InlineData("/Home/Profile", HttpStatusCode.Unauthorized)]
    public async Task Anonymous_visitor_cannot_read_participant_data(string path, HttpStatusCode expected)
    {
        var response = await CreateClient().GetAsync(path);

        Assert.Equal(expected, response.StatusCode);
        Assert.DoesNotContain("0900000002", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("Customer", "mine", HttpStatusCode.OK)]
    [InlineData("Customer", "other", HttpStatusCode.NotFound)]
    [InlineData("Employee", "other", HttpStatusCode.OK)]
    [InlineData("Admin", "other", HttpStatusCode.OK)]
    public async Task Participant_is_visible_to_owner_and_staff_only(string role, string id, HttpStatusCode expected)
    {
        var response = await CreateClient(role).GetAsync($"/Home/GetParticipant/{id}");

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task Repeated_wrong_passwords_lock_the_account()
    {
        const string email = "lock@example.test";
        using (var scope = factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var created = await users.CreateAsync(
                new ApplicationUser { UserName = email, Email = email, Fullname = "Lock" }, "Correct#123");
            Assert.True(created.Succeeded);
        }

        var client = CreateClient();
        HttpResponseMessage? response = null;
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var page = await client.GetStringAsync("/Identity/Account/Login");
            var token = Regex.Match(page, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
            response = await client.PostAsync("/Identity/Account/Login", new FormUrlEncodedContent(
                new Dictionary<string, string>
                {
                    ["Input.Email"] = email,
                    ["Input.Password"] = "Wrong#123",
                    ["__RequestVerificationToken"] = token
                }));
        }

        Assert.Equal(HttpStatusCode.Redirect, response!.StatusCode);
        Assert.EndsWith("/Identity/Account/Lockout", response.Headers.Location!.ToString());
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/Identity/Account/Lockout")).StatusCode);
    }
}
