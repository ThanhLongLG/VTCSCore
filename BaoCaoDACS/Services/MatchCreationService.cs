using BaoCaoDACS.Areas.Admin.Models;
using BaoCaoDACS.Models;
using Microsoft.EntityFrameworkCore;

namespace BaoCaoDACS.Services;

public interface IMatchCreationService
{
    Task<MatchCreationResult> CreateAsync(CreateMatchViewModel request, CancellationToken cancellationToken = default);
}

public sealed record MatchCreationResult(bool Succeeded, Match? Match, string? Error)
{
    public static MatchCreationResult Success(Match match) => new(true, match, null);
    public static MatchCreationResult Failure(string error) => new(false, null, error);
}

public sealed class MatchCreationService : IMatchCreationService
{
    private static readonly TimeSpan ScheduleConflictWindow = TimeSpan.FromMinutes(60);
    private readonly AppDbContext _context;

    public MatchCreationService(AppDbContext context)
    {
        _context = context;
    }

    public async Task<MatchCreationResult> CreateAsync(
        CreateMatchViewModel request,
        CancellationToken cancellationToken = default)
    {
        if (request.TournamentID is null)
        {
            return MatchCreationResult.Failure("Mỗi trận phải thuộc một giải đấu.");
        }

        var tournament = await _context.Tournaments
            .Include(t => t.LoaiHinhThiDau)
            .SingleOrDefaultAsync(t => t.TournamentID == request.TournamentID, cancellationToken);

        if (tournament is null)
        {
            return MatchCreationResult.Failure("Giải đấu không tồn tại.");
        }

        if (string.Equals(tournament.Status, "Cancelled", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(tournament.Status, "Completed", StringComparison.OrdinalIgnoreCase))
        {
            return MatchCreationResult.Failure("Không thể tạo trận cho giải đã hủy hoặc đã kết thúc.");
        }

        if (request.Date.Date < tournament.StartDate.Date || request.Date.Date > tournament.EndDate.Date)
        {
            return MatchCreationResult.Failure("Thời gian trận đấu phải nằm trong thời gian diễn ra giải.");
        }

        var competitionType = await _context.loaiHinhThiDau
            .SingleOrDefaultAsync(type => type.LoaiHinhThiDauId == request.LoaiHinhThiDauId, cancellationToken);

        if (competitionType is null)
        {
            return MatchCreationResult.Failure("Loại hình thi đấu không tồn tại.");
        }

        var isCombat = string.Equals(competitionType.Name, "Đối Kháng", StringComparison.OrdinalIgnoreCase);
        var participantIds = new[] { request.BlueParticipantId, request.RedParticipantId }
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Select(id => id!.Trim())
            .ToList();

        if (isCombat && string.IsNullOrWhiteSpace(request.RedParticipantId))
        {
            return MatchCreationResult.Failure("Trận đối kháng phải có đủ hai vận động viên.");
        }

        if (participantIds.Count != participantIds.Distinct(StringComparer.Ordinal).Count())
        {
            return MatchCreationResult.Failure("Hai vị trí trong trận phải là hai vận động viên khác nhau.");
        }

        var participants = await _context.Participants
            .Where(participant => participantIds.Contains(participant.ParticipantID) &&
                                  participant.TournamentID == request.TournamentID)
            .ToListAsync(cancellationToken);

        if (participants.Count != participantIds.Count)
        {
            return MatchCreationResult.Failure("Mỗi vận động viên phải tồn tại và thuộc đúng giải đấu.");
        }

        var scheduleStart = request.Date.Subtract(ScheduleConflictWindow);
        var scheduleEnd = request.Date.Add(ScheduleConflictWindow);
        var venue = request.SanDau.Trim();
        var referee = request.Trongtai.Trim();

        var venueOrRefereeConflict = await _context.match.AnyAsync(match =>
            match.TournamentID == request.TournamentID &&
            match.Date >= scheduleStart &&
            match.Date <= scheduleEnd &&
            (match.SanDau == venue || match.Trongtai == referee), cancellationToken);

        if (venueOrRefereeConflict)
        {
            return MatchCreationResult.Failure("Sân đấu hoặc trọng tài đã có trận trong khoảng thời gian này.");
        }

        var assignedParticipantConflict = await _context.MatchParticipants.AnyAsync(assignment =>
            participantIds.Contains(assignment.ParticipantId) &&
            assignment.Match.Date >= scheduleStart &&
            assignment.Match.Date <= scheduleEnd, cancellationToken);

        var legacyParticipantConflict = await _context.socre.AnyAsync(score =>
            participantIds.Contains(score.ParticipantId) &&
            score.match.Date >= scheduleStart &&
            score.match.Date <= scheduleEnd, cancellationToken);

        if (assignedParticipantConflict || legacyParticipantConflict)
        {
            return MatchCreationResult.Failure("Một vận động viên đã có trận trong khoảng thời gian này.");
        }

        var match = new Match
        {
            Vongdau = request.Vongdau.Trim(),
            Hangcan = request.Hangcan.Trim(),
            Trongtai = referee,
            SanDau = venue,
            Date = request.Date,
            LoaiHinhThiDauId = request.LoaiHinhThiDauId,
            TournamentID = request.TournamentID,
            trangthai = 0
        };

        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
        _context.match.Add(match);
        await _context.SaveChangesAsync(cancellationToken);

        var assignments = new List<MatchParticipant>
        {
            new()
            {
                MatchId = match.MatchId,
                ParticipantId = request.BlueParticipantId.Trim(),
                Slot = isCombat ? MatchParticipantSlot.Blue : MatchParticipantSlot.Solo
            }
        };

        if (!string.IsNullOrWhiteSpace(request.RedParticipantId))
        {
            assignments.Add(new MatchParticipant
            {
                MatchId = match.MatchId,
                ParticipantId = request.RedParticipantId.Trim(),
                Slot = MatchParticipantSlot.Red
            });
        }

        _context.MatchParticipants.AddRange(assignments);

        // Keep existing scoring and Elo screens working while MatchParticipant becomes the source of pairing.
        _context.socre.AddRange(assignments.Select(assignment => new Socre
        {
            MatchId = assignment.MatchId,
            ParticipantId = assignment.ParticipantId
        }));

        await _context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return MatchCreationResult.Success(match);
    }
}
