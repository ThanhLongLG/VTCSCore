using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Security.Cryptography;
using System.Text.Json;
using BaoCaoDACS.Areas.Admin.Models;
using BaoCaoDACS.Models;
using Microsoft.EntityFrameworkCore;

namespace BaoCaoDACS.Services;

public interface ITournamentPlanService
{
    Task<TournamentPlanPreview> PreviewAsync(TournamentPlanRequest request, CancellationToken ct = default);
    Task<BracketGenerationResult> ConfirmAsync(TournamentPlanRequest request, CancellationToken ct = default);
}

public sealed class TournamentPlanService(AppDbContext db, IBracketProgressionService progression)
    : ITournamentPlanService
{
    private const string Bye = "Miễn đấu";

    public Task<TournamentPlanPreview> PreviewAsync(TournamentPlanRequest request, CancellationToken ct = default)
        => BuildAsync(request, [], ct);

    public async Task<BracketGenerationResult> ConfirmAsync(TournamentPlanRequest request, CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var matches = new List<Match>();
        var preview = await BuildAsync(request, matches, ct);
        if (string.IsNullOrWhiteSpace(request.Fingerprint) || request.Fingerprint != preview.Fingerprint)
            return BracketGenerationResult.Failure("Dữ liệu đã thay đổi, vui lòng xem trước lại.");

        await BracketMatches.SaveAsync(db, progression, matches, ct);
        await transaction.CommitAsync(ct);
        return BracketGenerationResult.Success(matches.Count);
    }

    private static string[] Split(string text) =>
        text.Split([',', '\r', '\n'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

    private async Task<TournamentPlanPreview> BuildAsync(TournamentPlanRequest request, List<Match> matches,
        CancellationToken ct)
    {
        var errors = new List<ValidationResult>();
        if (!Validator.TryValidateObject(request, new ValidationContext(request), errors, true))
            return new() { Error = errors[0].ErrorMessage };

        var tournament = await db.Tournaments.AsNoTracking().Include(t => t.LoaiHinhThiDau)
            .SingleOrDefaultAsync(t => t.TournamentID == request.TournamentId, ct);
        if (tournament is null) return new() { Error = "Không tìm thấy giải đấu." };
        if (!string.Equals(tournament.LoaiHinhThiDau?.Name, "Đối Kháng", StringComparison.OrdinalIgnoreCase))
            return new() { Error = "Chỉ có thể lập lịch tự động cho nội dung Đối Kháng." };
        if (string.Equals(tournament.Status, "Cancelled", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(tournament.Status, "Completed", StringComparison.OrdinalIgnoreCase))
            return new() { Error = "Không thể lập lịch cho giải đã hủy hoặc đã kết thúc." };

        var start = request.StartAt!.Value;
        if (start.Date < tournament.StartDate.Date || start.Date > tournament.EndDate.Date)
            return new() { Error = "Thời điểm bắt đầu nằm ngoài thời gian diễn ra giải." };

        var athletes = await db.Participants.AsNoTracking().Where(p => p.TournamentID == request.TournamentId)
            .OrderBy(p => p.ParticipantID).ToListAsync(ct);
        var assigned = await db.MatchParticipants.Where(a => a.Match.TournamentID == request.TournamentId)
            .Select(a => a.ParticipantId)
            .Union(db.socre.Where(s => s.match.TournamentID == request.TournamentId)
                .Select(s => s.ParticipantId))
            .ToListAsync(ct);
        var taken = assigned.ToHashSet(StringComparer.Ordinal);
        var excluded = athletes.Where(p => taken.Contains(p.ParticipantID))
            .Select(p => new PlanExcluded(p.FullName, "Đã có trận trong giải")).ToList();
        var (classes, invalid) = AthleteGrouping.GroupByClass(
            athletes.Where(p => !taken.Contains(p.ParticipantID)), request.WeightStep);
        excluded.AddRange(invalid.Select(e => new PlanExcluded(e.Athlete.FullName, e.Reason)));
        if (classes.Count == 0)
            return new() { Excluded = excluded, Error = "Không đủ vận động viên để lập lịch." };

        var ratings = await AthleteRatings.LoadAsync(db, athletes.Select(p => p.UserId), request.TournamentId, ct);
        var groups = new List<PlanGroup>();
        foreach (var group in classes)
        {
            var ranked = BracketSeeding.Rank(group.Athletes, ratings);
            groups.Add(new(group.Name, ranked.Select(p => new PlanAthlete(p.FullName, p.Club, p.CanNang!.Value,
                p.tuoi!.Value, p.UserId != null && ratings.TryGetValue(p.UserId, out var elo)
                    ? elo : AthleteRatings.Default)).ToList()));
            matches.AddRange(BracketMatches.Build(tournament, group.Name, Guid.NewGuid(), ranked));
        }

        var byes = matches.Where(m => m.Participants.Count == 1)
            .ToDictionary(m => m.MatchId, m => m.Participants.Single().ParticipantId);
        var jobs = new List<ScheduleJob>();
        foreach (var match in matches)
        {
            if (byes.ContainsKey(match.MatchId))
            {
                match.Date = start;
                match.SanDau = match.Trongtai = Bye;
                continue;
            }

            var players = match.Participants.Select(a => a.ParticipantId).ToList();
            var sources = new List<string>();
            foreach (var id in new[] { match.BlueSourceMatchId, match.RedSourceMatchId }.OfType<string>())
            {
                if (byes.TryGetValue(id, out var winner)) players.Add(winner);
                else sources.Add(id);
            }
            jobs.Add(new(match.MatchId, players, sources));
        }

        var settings = new ScheduleSettings(Split(request.Courts), Split(request.Referees), start,
            tournament.EndDate, request.DayStart!.Value, request.DayEnd!.Value, request.MatchMinutes, request.RestMinutes);
        var since = start.AddMinutes(-request.MatchMinutes);
        var until = tournament.EndDate.Date + settings.DayEnd;
        var existing = await db.match.AsNoTracking()
            .Where(m => m.trangthai != 1 && m.Date > since && m.Date < until)
            .Select(m => new { m.Date, m.SanDau, m.Trongtai, m.TournamentID, m.Tournament!.Location })
            .ToListAsync(ct);
        var busy = existing.Select(m => new ScheduleBusy(
            m.TournamentID == request.TournamentId || string.Equals(m.Location, tournament.Location,
                StringComparison.OrdinalIgnoreCase) ? m.SanDau : null,
            m.Trongtai, m.Date, m.Date.AddMinutes(request.MatchMinutes))).ToList();
        var result = ScheduleOptimizer.Solve(jobs, settings, busy, ct);
        if (!result.Succeeded) return new() { Groups = groups, Excluded = excluded, Error = result.Error };

        var slots = result.Jobs.ToDictionary(j => j.Id);
        foreach (var match in matches)
        {
            if (!slots.TryGetValue(match.MatchId, out var slot)) continue;
            match.Date = slot.Start;
            match.SanDau = slot.Court;
            match.Trongtai = slot.Referee;
            match.DurationMinutes = request.MatchMinutes;
            match.RestMinutes = request.RestMinutes;
        }

        var ordered = matches.OrderBy(m => m.Date).ToList();
        var numbers = ordered.Select((m, i) => (m.MatchId, Number: i + 1)).ToDictionary(x => x.MatchId, x => x.Number);
        var names = athletes.ToDictionary(p => p.ParticipantID, p => p.FullName);
        string Corner(Match match, MatchParticipantSlot slot, string? source)
        {
            if (source != null)
                return byes.TryGetValue(source, out var id) ? names[id] : $"Thắng trận {numbers[source]}";
            var player = match.Participants.SingleOrDefault(a => a.Slot == slot);
            return player == null ? Bye : names[player.ParticipantId];
        }

        var rows = ordered.Select(m => new PlanMatch(m.Hangcan!, m.Vongdau,
            Corner(m, MatchParticipantSlot.Blue, m.BlueSourceMatchId),
            Corner(m, MatchParticipantSlot.Red, m.RedSourceMatchId), m.Date, m.SanDau, m.Trongtai)).ToList();
        var data = JsonSerializer.SerializeToUtf8Bytes(ordered.Select((m, i) => new
        {
            Row = rows[i],
            Athletes = m.Participants.OrderBy(a => a.Slot).Select(a => a.ParticipantId)
        }));
        return new()
        {
            Groups = groups, Excluded = excluded, Matches = rows, End = result.End,
            LowerBoundEnd = result.LowerBoundEnd, Fingerprint = Convert.ToHexString(SHA256.HashData(data))
        };
    }
}
