using System.Net;
using BAO_CAO.Models;
using BaoCaoDACS.Areas.Admin.Models;
using BaoCaoDACS.Models;
using BaoCaoDACS.Reponsitory;
using BaoCaoDACS.Services;
using BaoCaoDACS.Tests.Unit;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BaoCaoDACS.Tests.Integration;

public class TournamentDetailsTests
{
    private static async Task<BracketViewModel> GenerateAsync(AppDbContext db, BracketFormat format, int count)
    {
        var result = await new BracketGenerationService(db, new BracketProgressionService(db)).GenerateAsync(new BracketPreviewRequest
        {
            TournamentId = 1, StartAt = CombatTestData.Start, Format = format, IntervalMinutes = 15,
            SanDau = "A", Trongtai = "Ref", ParticipantIds = Enumerable.Range(1, count).Select(i => $"P{i}").ToList()
        });
        Assert.True(result.Succeeded, result.Error);
        return await LoadAsync(db);
    }

    private static async Task<BracketViewModel> LoadAsync(AppDbContext db) =>
        Assert.Single((await new TournamentDetailsService(db, new EFRankingService(db)).GetAsync(1))!.Brackets);

    private static string[] Pairs(BracketRoundViewModel round) =>
        round.Matches.Select(match => $"{match.Blue.Name} - {match.Red.Name}").ToArray();

    [Fact]
    public async Task Elimination_shows_byes_advanced_winners_and_open_places()
    {
        using var db = CombatTestData.Create(5);

        var bracket = await GenerateAsync(db, BracketFormat.SingleElimination, 5);

        Assert.True(bracket.IsElimination);
        Assert.Equal(["Tứ kết", "Bán kết", "Chung kết"], bracket.Rounds.Select(round => round.Name));
        Assert.Equal(["Player 1 - Miễn đấu", "Player 2 - Miễn đấu", "Player 3 - Miễn đấu", "Player 4 - Player 5"], Pairs(bracket.Rounds[0]));
        Assert.Equal(["Player 1 - Player 2", "Player 3 - Thắng trận 4"], Pairs(bracket.Rounds[1]));
        Assert.Equal(["Thắng trận 5 - Thắng trận 6"], Pairs(bracket.Rounds[2]));
        Assert.True(bracket.Rounds[0].Matches[0].Blue.Won);
        Assert.False(bracket.Rounds[0].Matches[3].Finished);
    }

    [Fact]
    public async Task Rescheduling_a_match_keeps_its_place_in_the_tree()
    {
        using var db = CombatTestData.Create(4);
        var before = await GenerateAsync(db, BracketFormat.SingleElimination, 4);
        var first = db.match.Where(match => match.BlueSourceMatchId == null).OrderBy(match => match.Date).First();
        first.Date = first.Date.AddDays(1);
        db.SaveChanges();

        var after = await LoadAsync(db);

        Assert.Equal(before.Rounds.Select(round => round.Name), after.Rounds.Select(round => round.Name));
        Assert.Equal(before.Rounds.SelectMany(Pairs), after.Rounds.SelectMany(Pairs));
    }

    [Fact]
    public async Task Round_robin_shows_every_pair_once()
    {
        using var db = CombatTestData.Create(4);

        var bracket = await GenerateAsync(db, BracketFormat.RoundRobin, 4);

        Assert.False(bracket.IsElimination);
        Assert.Equal(["Vòng 1", "Vòng 2", "Vòng 3"], bracket.Rounds.Select(round => round.Name));
        Assert.Equal(6, bracket.Rounds.SelectMany(Pairs).Distinct().Count());
    }

    [Fact]
    public async Task Page_is_public_encodes_names_and_ranks_only_athletes_who_have_played()
    {
        await using var factory = new AppFactory();
        int id;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var type = new LoaiHinhThiDau { Name = "Đối Kháng", MonVo = "Test" };
            var tournament = new Tournament
            {
                Name = "<b>Open</b>", StartDate = CombatTestData.Start, EndDate = CombatTestData.Start, Location = "HCMC",
                HinhThucThiDau = "Open", DoiTuongThamGia = "Adults", QuyMoiaiDa = "8", BanToChuc = "Club", LoaiHinhThiDau = type
            };
            TournamentRanking Ranking(string userId, string name, float rating, int played, int wins) => new()
            {
                User = new ApplicationUser { Id = userId, Fullname = name }, Tournament = tournament,
                Rating = rating, Tier = 1, MatchesPlayed = played, Wins = wins, Losses = played - wins
            };
            db.TournamentRankings.AddRange(
                Ranking("secret-1", "Lower rated", 984, 1, 0),
                Ranking("secret-2", "Higher rated", 1016, 1, 1),
                Ranking("secret-3", "Not played yet", 1000, 0, 0));
            db.SaveChanges();
            id = tournament.TournamentID;
        }

        using var client = factory.CreateClient();
        var html = await client.GetStringAsync($"/Tournament/Details/{id}");

        Assert.Contains("&lt;b&gt;Open&lt;/b&gt;", html);
        Assert.DoesNotContain("<b>Open</b>", html);
        Assert.InRange(html.IndexOf("Higher rated", StringComparison.Ordinal), 1, html.IndexOf("Lower rated", StringComparison.Ordinal));
        Assert.DoesNotContain("Not played yet", html);
        Assert.DoesNotContain("secret-", html);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/Tournament/Details/999999")).StatusCode);
    }
}
