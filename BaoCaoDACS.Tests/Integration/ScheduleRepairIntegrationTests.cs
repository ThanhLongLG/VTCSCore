using BaoCaoDACS.Models;
using BaoCaoDACS.Services;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BaoCaoDACS.Tests.Integration;

public class ScheduleRepairIntegrationTests : IDisposable
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);
    private readonly AppFactory factory = new();

    private sealed record TournamentUpdate(int TournamentId, int Moved);

    public void Dispose() => factory.Dispose();

    private async Task<HubConnection> ConnectAsync()
    {
        var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(factory.Server.BaseAddress, "/hubs/live-score"), options =>
            {
                options.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
                options.Transports = HttpTransportType.LongPolling;
            })
            .Build();
        await connection.StartAsync();
        return connection;
    }

    private static Task<TournamentUpdate> NextTournamentEvent(HubConnection connection)
    {
        var received = new TaskCompletionSource<TournamentUpdate>(TaskCreationOptions.RunContinuationsAsynchronously);
        connection.On<TournamentUpdate>("tournament", payload => received.TrySetResult(payload));
        return received.Task.WaitAsync(Timeout);
    }

    [Fact]
    public async Task AfterResultAsync_saves_shifted_dates_leaves_other_matches_untouched_and_notifies_group()
    {
        var today = DateTime.UtcNow.AddHours(7).Date;
        var start = today.AddHours(8);
        int tournamentId;

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var combat = new LoaiHinhThiDau { Name = "Đối Kháng", MonVo = "Test" };
            var tournament = new Tournament
            {
                Name = "Giải Kiểm Thử",
                StartDate = today,
                EndDate = today.AddDays(1),
                Location = "HCMC",
                HinhThucThiDau = "Đối kháng",
                DoiTuongThamGia = "Tất cả",
                QuyMoiaiDa = "8",
                BanToChuc = "CLB",
                LoaiHinhThiDau = combat
            };

            Match Make(string id, DateTime date, int trangthai, int? duration, int? rest,
                string court = "Sàn A", string referee = "TT 1", string? blueSource = null) => new()
            {
                MatchId = id,
                Vongdau = "Tứ kết",
                SanDau = court,
                Hangcan = "60kg",
                Trongtai = referee,
                trangthai = trangthai,
                Date = date,
                DurationMinutes = duration,
                RestMinutes = rest,
                BlueSourceMatchId = blueSource,
                LoaiHinhThiDau = combat,
                Tournament = tournament
            };

            db.match.AddRange(
                Make("m-finished", start, 1, 15, 10),
                Make("m-next", start.AddMinutes(15), 0, 15, 10),
                Make("m-dep", start.AddMinutes(30), 0, 15, 10, "Sàn B", "TT 2", "m-finished"),
                Make("m-done", start.AddMinutes(15), 1, 15, 10),
                Make("m-unplanned", start.AddMinutes(15), 0, null, null),
                Make("m-tomorrow", start.AddDays(1).AddMinutes(15), 0, 15, 10),
                Make("m-unplanned-done", start, 1, null, null));
            db.SaveChanges();
            tournamentId = tournament.TournamentID;
        }

        await using var viewer = await ConnectAsync();
        await viewer.InvokeAsync("WatchTournament", tournamentId);
        var nextEvent = NextTournamentEvent(viewer);

        int moved;
        using (var scope = factory.Services.CreateScope())
        {
            var repair = scope.ServiceProvider.GetRequiredService<IScheduleRepairService>();
            moved = await repair.AfterResultAsync("m-finished", start.AddMinutes(40));
        }

        Assert.Equal(2, moved);
        Assert.Equal(new TournamentUpdate(tournamentId, 2), await nextEvent);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.Equal(start.AddMinutes(40), db.match.Find("m-next")!.Date);
            Assert.Equal(start.AddMinutes(50), db.match.Find("m-dep")!.Date);
            Assert.Equal(start, db.match.Find("m-finished")!.Date);
            Assert.Equal(start.AddMinutes(15), db.match.Find("m-done")!.Date);
            Assert.Equal(start.AddMinutes(15), db.match.Find("m-unplanned")!.Date);
            Assert.Equal(start.AddDays(1).AddMinutes(15), db.match.Find("m-tomorrow")!.Date);
        }

        // Unplanned finished match still notifies the tournament group with moved = 0.
        viewer.Remove("tournament");
        var unplannedEvent = NextTournamentEvent(viewer);
        using (var scope = factory.Services.CreateScope())
        {
            var repair = scope.ServiceProvider.GetRequiredService<IScheduleRepairService>();
            Assert.Equal(0, await repair.AfterResultAsync("m-unplanned-done", start.AddMinutes(40)));
        }
        Assert.Equal(new TournamentUpdate(tournamentId, 0), await unplannedEvent);
    }
}
