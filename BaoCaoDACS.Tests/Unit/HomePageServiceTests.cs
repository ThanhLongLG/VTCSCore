using BaoCaoDACS.Models;
using BaoCaoDACS.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BaoCaoDACS.Tests.Unit;

public class HomePageServiceTests : IDisposable
{
    private readonly AppDbContext db = new(new DbContextOptionsBuilder<AppDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private static DateTime VietnamToday => DateTime.UtcNow.AddHours(7).Date;

    public void Dispose() => db.Dispose();

    private LoaiHinhThiDau AddCombatType()
    {
        var type = new LoaiHinhThiDau { Name = "Đối Kháng", MonVo = "Võ cổ truyền" };
        db.loaiHinhThiDau.Add(type);
        return type;
    }

    private Tournament AddTournament(
        string name,
        string status,
        DateTime startDate,
        DateTime endDate,
        LoaiHinhThiDau type,
        string? imageUrl = null)
    {
        var tournament = new Tournament
        {
            Name = name,
            Status = status,
            StartDate = startDate,
            EndDate = endDate,
            Location = "TP. Hồ Chí Minh",
            HinhThucThiDau = "Loại trực tiếp",
            DoiTuongThamGia = "Vận động viên",
            QuyMoiaiDa = "64",
            BanToChuc = "Liên đoàn Võ cổ truyền",
            Phithamgia = 200000,
            ImageUrl = imageUrl,
            LoaiHinhThiDau = type
        };
        db.Tournaments.Add(tournament);
        return tournament;
    }

    private Participant AddParticipant(string id, string fullName, string club, Tournament? tournament = null)
    {
        var participant = new Participant
        {
            ParticipantID = id,
            UserId = $"user-{id}",
            FullName = fullName,
            Club = club,
            Tournament = tournament
        };
        db.Participants.Add(participant);
        return participant;
    }

    private Match AddMatch(string id, DateTime date, int? status, LoaiHinhThiDau type, Tournament? tournament = null)
    {
        var match = new Match
        {
            MatchId = id,
            Date = date,
            trangthai = status,
            Vongdau = "Tứ kết",
            SanDau = "A",
            Hangcan = "60kg",
            Trongtai = "Trọng tài 1",
            LoaiHinhThiDau = type,
            Tournament = tournament
        };
        db.match.Add(match);
        return match;
    }

    [Fact]
    public async Task Upcoming_matches_exclude_finished_past_and_single_corner_matches()
    {
        var today = VietnamToday;
        var type = AddCombatType();
        var tournament = AddTournament("Giải Mùa Xuân", "Ongoing", today.AddDays(-1), today.AddDays(5), type);

        var blue = AddParticipant("P1", "Nguyễn Văn An", "CLB Bình Định", tournament);
        var red = AddParticipant("P2", "Trần Quốc Bình", "CLB TP.HCM", tournament);

        var finished = AddMatch("M_DONE", today.AddDays(1), 1, type, tournament);
        var past = AddMatch("M_PAST", today.AddDays(-2), 0, type, tournament);
        var incomplete = AddMatch("M_ONE_SIDE", today.AddDays(1), 0, type, tournament);
        var later = AddMatch("M_LATER", today.AddDays(3), 0, type, tournament);
        var sooner = AddMatch("M_SOONER", today.AddDays(1).AddHours(9), null, type, tournament);

        db.MatchParticipants.AddRange(
            new MatchParticipant { Match = finished, Participant = blue, Slot = MatchParticipantSlot.Blue },
            new MatchParticipant { Match = finished, Participant = red, Slot = MatchParticipantSlot.Red },
            new MatchParticipant { Match = past, Participant = blue, Slot = MatchParticipantSlot.Blue },
            new MatchParticipant { Match = past, Participant = red, Slot = MatchParticipantSlot.Red },
            new MatchParticipant { Match = incomplete, Participant = blue, Slot = MatchParticipantSlot.Blue },
            new MatchParticipant { Match = later, Participant = blue, Slot = MatchParticipantSlot.Blue },
            new MatchParticipant { Match = later, Participant = red, Slot = MatchParticipantSlot.Red },
            new MatchParticipant { Match = sooner, Participant = blue, Slot = MatchParticipantSlot.Blue },
            new MatchParticipant { Match = sooner, Participant = red, Slot = MatchParticipantSlot.Red });

        await db.SaveChangesAsync();

        var service = new HomePageService(db);
        var vm = await service.GetAsync();

        Assert.Collection(
            vm.UpcomingMatches,
            first =>
            {
                Assert.Equal("M_SOONER", first.MatchId);
                Assert.Equal("Nguyễn Văn An", first.BlueName);
                Assert.Equal("CLB Bình Định", first.BlueClub);
                Assert.Equal("Trần Quốc Bình", first.RedName);
                Assert.Equal("CLB TP.HCM", first.RedClub);
            },
            second => Assert.Equal("M_LATER", second.MatchId));
    }

    [Fact]
    public async Task Tournaments_are_ordered_ongoing_upcoming_by_start_date_then_finished()
    {
        var today = VietnamToday;
        var type = AddCombatType();

        AddTournament("Giải Cũ Quá Hạn", "Completed", today.AddMonths(-3), today.AddMonths(-2), type);
        AddTournament("Giải Vừa Kết Thúc", "Completed", today.AddDays(-10), today.AddDays(-5), type);
        AddTournament("Giải Sắp Tới Muộn", "Upcoming", today.AddDays(15), today.AddDays(20), type);
        AddTournament("Giải Đang Diễn Ra", "Ongoing", today.AddDays(-1), today.AddDays(4), type);
        AddTournament("Giải Sắp Tới Sớm", "Upcoming", today.AddDays(4), today.AddDays(8), type);

        await db.SaveChangesAsync();

        var service = new HomePageService(db);
        var vm = await service.GetAsync();

        Assert.Equal(
            new[] { "Giải Đang Diễn Ra", "Giải Sắp Tới Sớm", "Giải Sắp Tới Muộn", "Giải Vừa Kết Thúc" },
            vm.Tournaments.Select(t => t.Name).ToArray());

        Assert.All(vm.Tournaments, t => Assert.Equal(HomePageService.DefaultTournamentImage, t.ImageUrl));
    }

    [Fact]
    public async Task Participant_counts_and_totals_are_grouped_accurately()
    {
        var today = VietnamToday;
        var type = AddCombatType();
        var t1 = AddTournament("Giải A", "Ongoing", today.AddDays(-1), today.AddDays(3), type);
        var t2 = AddTournament("Giải B", "Upcoming", today.AddDays(5), today.AddDays(9), type);

        AddParticipant("A1", "VĐV 1", "CLB 1", t1);
        AddParticipant("A2", "VĐV 2", "CLB 1", t1);
        AddParticipant("A3", "VĐV 3", "CLB 2", t1);
        AddParticipant("A4", "VĐV Tự Do", "CLB 3", null);

        AddMatch("M1", today.AddDays(1), 0, type, t1);
        AddMatch("M2", today.AddDays(2), 1, type, t1);

        await db.SaveChangesAsync();

        var service = new HomePageService(db);
        var vm = await service.GetAsync();

        Assert.Equal(3, Assert.Single(vm.Tournaments, t => t.Id == t1.TournamentID).ParticipantCount);
        Assert.Equal(0, Assert.Single(vm.Tournaments, t => t.Id == t2.TournamentID).ParticipantCount);
        Assert.Equal(new HomeTotals(Tournaments: 2, Athletes: 4, Matches: 2), vm.Totals);
    }

    [Fact]
    public async Task Latest_results_pick_winner_by_kq_and_limit_to_four_finished_combat_matches()
    {
        var today = VietnamToday;
        var type = AddCombatType();
        var tournament = AddTournament("Giải Toàn Quốc", "Ongoing", today.AddDays(-5), today.AddDays(5), type);

        var pBlue = AddParticipant("B1", "Lê Minh Xanh", "CLB Xanh", tournament);
        var pRed = AddParticipant("R1", "Phạm Hoàng Đỏ", "CLB Đỏ", tournament);

        // Five finished combat matches (should keep only the 4 most recent)
        for (var i = 1; i <= 5; i++)
        {
            var match = AddMatch($"RES_{i}", today.AddDays(-6 + i), 1, type, tournament);
            db.MatchParticipants.AddRange(
                new MatchParticipant { Match = match, Participant = pBlue, Slot = MatchParticipantSlot.Blue },
                new MatchParticipant { Match = match, Participant = pRed, Slot = MatchParticipantSlot.Red });

            var redWins = i == 5;
            db.socre.AddRange(
                new Socre { match = match, participant = pBlue, Diem = redWins ? 10 : 15, Kq = (byte)(redWins ? 0 : 1) },
                new Socre { match = match, participant = pRed, Diem = redWins ? 14 : 9, Kq = (byte)(redWins ? 1 : 0) });
        }

        // Finished solo match (1 score row) and unfinished combat match should both be excluded
        var solo = AddMatch("RES_SOLO", today.AddDays(1), 1, type, tournament);
        db.socre.Add(new Socre { match = solo, participant = pBlue, Diem = 9.5f, Kq = null });

        var unfinished = AddMatch("RES_OPEN", today.AddDays(2), 0, type, tournament);
        db.socre.AddRange(
            new Socre { match = unfinished, participant = pBlue, Diem = 5, Kq = 0 },
            new Socre { match = unfinished, participant = pRed, Diem = 6, Kq = 0 });

        await db.SaveChangesAsync();

        var service = new HomePageService(db);
        var vm = await service.GetAsync();

        Assert.Equal(4, vm.LatestResults.Count);
        Assert.Equal(
            new[] { "RES_5", "RES_4", "RES_3", "RES_2" },
            vm.LatestResults.Select(r => r.MatchId).ToArray());

        var latest = vm.LatestResults[0];
        Assert.Equal("Lê Minh Xanh", latest.BlueName);
        Assert.Equal("Phạm Hoàng Đỏ", latest.RedName);
        Assert.Equal(10f, latest.BlueScore);
        Assert.Equal(14f, latest.RedScore);
        Assert.Equal("red", latest.WinnerSide);
        Assert.Equal("Phạm Hoàng Đỏ", latest.WinnerName);
        Assert.Equal("Giải Toàn Quốc", latest.TournamentName);
    }
}
