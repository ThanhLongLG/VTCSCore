using System.Net;
using BaoCaoDACS.Models;
using BaoCaoDACS.Services;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BaoCaoDACS.Tests.Integration;

public class LiveScoreTests : IDisposable
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);
    private readonly AppFactory factory = new();

    public LiveScoreTests()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        // Lowercase, as the admin quick-data button creates it.
        var combat = new LoaiHinhThiDau { Name = "Đối kháng", MonVo = "Test" };
        var forms = new LoaiHinhThiDau { Name = "Quyền", MonVo = "Test" };
        Participant[] players =
        [
            new() { ParticipantID = "p-red", FullName = "Red Fighter", Club = "Red Club" },
            new() { ParticipantID = "p-blue", FullName = "Blue Fighter", Club = "Blue Club" }
        ];
        var now = DateTime.UtcNow.AddHours(7);
        db.match.AddRange(
            Match("today", combat, now, players),
            Match("older", combat, now.AddDays(-2), players),
            Match("later", combat, now.AddDays(2), players),
            Match("forms", forms, now, players));
        db.SaveChanges();
    }

    public void Dispose() => factory.Dispose();

    // Red is added first: the bracket slot decides the corner, not the insertion order.
    private static Match Match(string id, LoaiHinhThiDau type, DateTime date, Participant[] players) => new()
    {
        MatchId = id, Date = date, Vongdau = "Final", SanDau = "A", Hangcan = "60", Trongtai = "Ref",
        trangthai = 0, LoaiHinhThiDau = type,
        Socre = players.Select(p => new Socre { participant = p }).ToList(),
        Participants =
        [
            new MatchParticipant { Participant = players[0], Slot = MatchParticipantSlot.Red },
            new MatchParticipant { Participant = players[1], Slot = MatchParticipantSlot.Blue }
        ]
    };

    private async Task<HubConnection> ConnectAsync(string? role = null)
    {
        var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(factory.Server.BaseAddress, "/hubs/live-score"), options =>
            {
                options.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
                options.Transports = HttpTransportType.LongPolling;
                if (role != null)
                    options.Headers["X-Test-Roles"] = role;
            })
            .Build();
        await connection.StartAsync();
        return connection;
    }

    private static Task<LiveScoreSnapshot> NextScore(HubConnection connection)
    {
        var received = new TaskCompletionSource<LiveScoreSnapshot>(TaskCreationOptions.RunContinuationsAsynchronously);
        connection.On<LiveScoreSnapshot>("score", score => received.TrySetResult(score));
        return received.Task.WaitAsync(Timeout);
    }

    private static LiveScoreUpdate Update(string matchId, int blue = 3, int red = 1) =>
        new(matchId, blue, red, 1, 0, 90, false);

    [Fact]
    public async Task Anonymous_viewers_receive_scores_and_the_final_result()
    {
        await using var viewer = await ConnectAsync();
        await using var listViewer = await ConnectAsync();
        await using var referee = await ConnectAsync("Employee");
        Assert.Null(await viewer.InvokeAsync<LiveScoreSnapshot?>("Watch", "today"));
        Assert.Empty(await listViewer.InvokeAsync<LiveScoreSnapshot[]>("WatchAll"));

        var boardScore = NextScore(viewer);
        var listScore = NextScore(listViewer);
        await referee.InvokeAsync("Publish", Update("today"));

        var expected = new LiveScoreSnapshot("today", 3, 1, 1, 0, 90, false);
        Assert.Equal(expected, await boardScore);
        Assert.Equal(expected, await listScore);
        // Someone who opens the board later sees the current score immediately.
        await using var late = await ConnectAsync();
        Assert.Equal(expected, await late.InvokeAsync<LiveScoreSnapshot?>("Watch", "today"));

        viewer.Remove("score");
        var finalScore = NextScore(viewer);
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.match.Find("today")!.trangthai = 1;
            foreach (var score in db.socre.Where(s => s.MatchId == "today"))
                (score.Diem, score.Kq, score.Danhgia) = score.ParticipantId == "p-blue" ? (5f, (byte)1, "2") : (4f, (byte)0, "0");
            db.SaveChanges();
            await scope.ServiceProvider.GetRequiredService<ILiveScoreService>().FinishAsync("today");
        }

        Assert.Equal(new LiveScoreSnapshot("today", 5, 4, 2, 0, 0, false, true, "blue"), await finalScore);
        var error = await Assert.ThrowsAsync<HubException>(() => referee.InvokeAsync("Publish", Update("today")));
        Assert.Contains("đã có kết quả", error.Message);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Customer")]
    public async Task Only_referees_can_publish(string? role)
    {
        await using var connection = await ConnectAsync(role);

        await Assert.ThrowsAsync<HubException>(() => connection.InvokeAsync("Publish", Update("today")));

        Assert.Null(await connection.InvokeAsync<LiveScoreSnapshot?>("Watch", "today"));
    }

    [Theory]
    [InlineData("missing", "Không tìm thấy")]
    [InlineData("later", "chỉ được chấm điểm từ ngày")]
    public async Task Matches_that_cannot_be_scored_are_rejected(string matchId, string message)
    {
        await using var referee = await ConnectAsync("Admin");

        var error = await Assert.ThrowsAsync<HubException>(() => referee.InvokeAsync("Publish", Update(matchId)));

        Assert.Contains(message, error.Message);
    }

    [Fact]
    public async Task Pages_show_corners_from_the_bracket_and_only_current_combat_matches()
    {
        using var client = factory.CreateClient();
        var list = await client.GetStringAsync("/Live");
        Assert.Contains("data-live-match=\"today\"", list);
        foreach (var hidden in new[] { "older", "later", "forms" })
            Assert.DoesNotContain($"data-live-match=\"{hidden}\"", list);

        // An older match appears while it is being scored, with out-of-range values limited.
        await using (var referee = await ConnectAsync("Admin"))
            await referee.InvokeAsync("Publish", Update("older", blue: -5, red: 5000));
        Assert.Contains("data-live-match=\"older\"", await client.GetStringAsync("/Live"));

        var board = await client.GetStringAsync("/Live/Board/older");
        Assert.True(board.IndexOf("Blue Fighter", StringComparison.Ordinal) > 0);
        var body = board[board.IndexOf("<main>", StringComparison.Ordinal)..];
        Assert.True(body.IndexOf("Blue Fighter", StringComparison.Ordinal) < body.IndexOf("Red Fighter", StringComparison.Ordinal));
        Assert.Contains("data-live=\"blueScore\">0<", body);
        Assert.Contains("data-live=\"redScore\">999<", body);

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/Live/Board/forms")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/Live/Board/missing")).StatusCode);
    }

    [Theory]
    [InlineData(true, 30, 60, true)]
    [InlineData(true, 200, 0, false)]
    [InlineData(false, 30, 90, false)]
    public void Late_viewers_get_the_clock_with_elapsed_time_removed(bool running, int elapsed, int remaining, bool stillRunning)
    {
        var score = new LiveScoreSnapshot("m", 0, 0, 0, 0, 90, running).After(TimeSpan.FromSeconds(elapsed));

        Assert.Equal((remaining, stillRunning), (score.RemainingSeconds, score.TimerRunning));
    }
}
