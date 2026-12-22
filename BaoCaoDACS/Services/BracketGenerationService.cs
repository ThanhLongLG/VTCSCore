using BaoCaoDACS.Areas.Admin.Models;
using BaoCaoDACS.Models;
using Microsoft.EntityFrameworkCore;

namespace BaoCaoDACS.Services;

public interface IBracketGenerationService
{
    Task<BracketGenerationResult> GenerateAsync(
        BracketPreviewRequest request,
        CancellationToken cancellationToken = default);
}

public sealed record BracketGenerationResult(bool Succeeded, int MatchCount, string? Error)
{
    public static BracketGenerationResult Success(int matchCount) => new(true, matchCount, null);
    public static BracketGenerationResult Failure(string error) => new(false, 0, error);
}

public sealed class BracketGenerationService : IBracketGenerationService
{
    private readonly AppDbContext _context;
    private readonly IBracketProgressionService _progressionService;

    public BracketGenerationService(AppDbContext context, IBracketProgressionService progressionService)
    {
        _context = context;
        _progressionService = progressionService;
    }

    public async Task<BracketGenerationResult> GenerateAsync(
        BracketPreviewRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.TournamentId is null || request.StartAt is null)
        {
            return BracketGenerationResult.Failure("Thiếu giải đấu hoặc thời gian bắt đầu.");
        }

        var participantIds = request.ParticipantIds
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct(StringComparer.Ordinal)
            .ToList();

        var tournament = await _context.Tournaments
            .Include(tournament => tournament.LoaiHinhThiDau)
            .SingleOrDefaultAsync(tournament => tournament.TournamentID == request.TournamentId, cancellationToken);

        if (tournament is null || participantIds.Count < 2)
        {
            return BracketGenerationResult.Failure("Giải đấu hoặc danh sách vận động viên không hợp lệ.");
        }

        if (!string.Equals(tournament.LoaiHinhThiDau?.Name, "Đối Kháng", StringComparison.OrdinalIgnoreCase))
        {
            return BracketGenerationResult.Failure("Tạo sơ đồ cặp đấu tự động hiện chỉ áp dụng cho nội dung Đối Kháng.");
        }

        if (string.Equals(tournament.Status, "Cancelled", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(tournament.Status, "Completed", StringComparison.OrdinalIgnoreCase))
        {
            return BracketGenerationResult.Failure("Không thể tạo sơ đồ cho giải đã hủy hoặc đã kết thúc.");
        }

        var participants = await _context.Participants
            .Where(participant => participant.TournamentID == tournament.TournamentID &&
                                  participantIds.Contains(participant.ParticipantID))
            .OrderBy(participant => participant.FullName)
            .ToListAsync(cancellationToken);

        if (participants.Count != participantIds.Count)
        {
            return BracketGenerationResult.Failure("Tất cả vận động viên phải thuộc đúng giải đấu đã chọn.");
        }

        var weight = BracketWeightFormatter.FromParticipants(participants);
        if (!weight.Succeeded)
        {
            return BracketGenerationResult.Failure(weight.Error!);
        }

        request.Hangcan = weight.Value!;

        var requestedMatchCount = request.Format == BracketFormat.SingleElimination
            ? GetBracketSize(participants.Count) - 1
            : GetRoundRobinMatchCount(participants.Count);
        var latestDate = request.StartAt.Value.AddMinutes((requestedMatchCount - 1) * request.IntervalMinutes);
        if (request.StartAt.Value.Date < tournament.StartDate.Date || latestDate.Date > tournament.EndDate.Date)
        {
            return BracketGenerationResult.Failure("Lịch dự kiến nằm ngoài thời gian diễn ra giải. Hãy đổi thời điểm bắt đầu hoặc khoảng cách trận.");
        }

        var scheduleStart = request.StartAt.Value.AddMinutes(-60);
        var scheduleEnd = latestDate.AddMinutes(60);
        var venueOrRefereeBusy = await _context.match.AnyAsync(match =>
            match.Date >= scheduleStart && match.Date <= scheduleEnd &&
            (match.SanDau == request.SanDau.Trim() || match.Trongtai == request.Trongtai.Trim()), cancellationToken);
        if (venueOrRefereeBusy)
        {
            return BracketGenerationResult.Failure("Sân đấu hoặc trọng tài đã có lịch trong khoảng thời gian tạo sơ đồ.");
        }

        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
        var bracketId = Guid.NewGuid();
        var matches = request.Format == BracketFormat.SingleElimination
            ? CreateSingleEliminationMatches(request, tournament, participants, bracketId)
            : CreateRoundRobinMatches(request, tournament, participants, bracketId);

        _context.match.AddRange(matches);
        var firstRoundMatches = matches.Where(match => match.Participants.Count > 0).ToList();
        foreach (var match in firstRoundMatches)
        {
            foreach (var assignment in match.Participants)
            {
                _context.socre.Add(new Socre
                {
                    MatchId = match.MatchId,
                    ParticipantId = assignment.ParticipantId
                });
            }
        }

        await _context.SaveChangesAsync(cancellationToken);

        // A BYE is a completed first-round match; its athlete is immediately placed in the next round.
        foreach (var byeMatch in firstRoundMatches.Where(match => match.Participants.Count == 1))
        {
            byeMatch.trangthai = 1;
            var score = await _context.socre.SingleAsync(item => item.MatchId == byeMatch.MatchId, cancellationToken);
            score.Kq = 1;
            score.KietQua = "Thắng do BYE";
            await _progressionService.AdvanceWinnerAsync(byeMatch.MatchId, cancellationToken);
        }

        await _context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return BracketGenerationResult.Success(matches.Count);
    }

    private static List<Match> CreateSingleEliminationMatches(
        BracketPreviewRequest request,
        Tournament tournament,
        IReadOnlyList<Participant> participants,
        Guid bracketId)
    {
        var bracketSize = GetBracketSize(participants.Count);
        var seeds = participants.Cast<Participant?>()
            .Concat(Enumerable.Repeat<Participant?>(null, bracketSize - participants.Count))
            .ToList();
        var allRounds = new List<List<Match>>();
        var matchNumber = 0;
        var scheduledAt = request.StartAt!.Value;
        var currentSize = bracketSize;

        while (currentSize >= 2)
        {
            var round = new List<Match>();
            for (var index = 0; index < currentSize / 2; index++)
            {
                var match = CreateMatch(request, tournament, bracketId, GetRoundName(currentSize), scheduledAt, matchNumber++);
                scheduledAt = scheduledAt.AddMinutes(request.IntervalMinutes);
                if (allRounds.Count == 0)
                {
                    AddParticipant(match, seeds[index], MatchParticipantSlot.Blue);
                    AddParticipant(match, seeds[bracketSize - 1 - index], MatchParticipantSlot.Red);
                }
                else
                {
                    match.BlueSourceMatchId = allRounds[^1][index * 2].MatchId;
                    match.RedSourceMatchId = allRounds[^1][index * 2 + 1].MatchId;
                }

                round.Add(match);
            }

            allRounds.Add(round);
            currentSize /= 2;
        }

        return allRounds.SelectMany(round => round).ToList();
    }

    private static List<Match> CreateRoundRobinMatches(
        BracketPreviewRequest request,
        Tournament tournament,
        IReadOnlyList<Participant> participants,
        Guid bracketId)
    {
        var rotation = participants.Cast<Participant?>().ToList();
        if (rotation.Count % 2 != 0)
        {
            rotation.Add(null);
        }

        var matches = new List<Match>();
        var scheduledAt = request.StartAt!.Value;
        var matchNumber = 0;
        for (var round = 0; round < rotation.Count - 1; round++)
        {
            for (var pair = 0; pair < rotation.Count / 2; pair++)
            {
                var blue = rotation[pair];
                var red = rotation[rotation.Count - 1 - pair];
                if (blue is null || red is null)
                {
                    continue;
                }

                var match = CreateMatch(request, tournament, bracketId, $"Vòng {round + 1}", scheduledAt, matchNumber++);
                scheduledAt = scheduledAt.AddMinutes(request.IntervalMinutes);
                AddParticipant(match, blue, MatchParticipantSlot.Blue);
                AddParticipant(match, red, MatchParticipantSlot.Red);
                matches.Add(match);
            }

            var last = rotation[^1];
            rotation.RemoveAt(rotation.Count - 1);
            rotation.Insert(1, last);
        }

        return matches;
    }

    private static Match CreateMatch(BracketPreviewRequest request, Tournament tournament, Guid bracketId, string round, DateTime scheduledAt, int matchNumber) => new()
    {
        Vongdau = round,
        Hangcan = request.Hangcan.Trim(),
        SanDau = request.SanDau.Trim(),
        Trongtai = request.Trongtai.Trim(),
        Date = scheduledAt,
        LoaiHinhThiDauId = tournament.LoaiHinhThiDauId,
        TournamentID = tournament.TournamentID,
        BracketId = bracketId,
        trangthai = 0
    };

    private static void AddParticipant(Match match, Participant? participant, MatchParticipantSlot slot)
    {
        if (participant is not null)
        {
            match.Participants.Add(new MatchParticipant { ParticipantId = participant.ParticipantID, Slot = slot });
        }
    }

    private static int GetBracketSize(int participantCount)
    {
        var size = 1;
        while (size < participantCount) size *= 2;
        return size;
    }

    private static int GetRoundRobinMatchCount(int participantCount) => participantCount * (participantCount - 1) / 2;

    private static string GetRoundName(int competitorCount) => competitorCount switch
    {
        2 => "Chung kết",
        4 => "Bán kết",
        8 => "Tứ kết",
        _ => $"Vòng {competitorCount}"
    };
}

public interface IBracketProgressionService
{
    /// <summary>Puts the current winner into the next match, replacing whoever held that slot.</summary>
    Task AdvanceWinnerAsync(string sourceMatchId, CancellationToken cancellationToken = default);

    /// <summary>True when the match fed by this one already has a result, so its winner is final.</summary>
    Task<bool> IsNextMatchDecidedAsync(string sourceMatchId, CancellationToken cancellationToken = default);
}

public sealed class BracketProgressionService : IBracketProgressionService
{
    private readonly AppDbContext _context;

    public BracketProgressionService(AppDbContext context)
    {
        _context = context;
    }

    public async Task<bool> IsNextMatchDecidedAsync(string sourceMatchId, CancellationToken cancellationToken = default) =>
        await _context.match.AnyAsync(match =>
            (match.BlueSourceMatchId == sourceMatchId || match.RedSourceMatchId == sourceMatchId) &&
            (match.trangthai == 1 || match.Socre.Any(score => score.Kq != null)), cancellationToken);

    public async Task AdvanceWinnerAsync(string sourceMatchId, CancellationToken cancellationToken = default)
    {
        var source = await _context.match
            .Include(match => match.Socre)
            .SingleOrDefaultAsync(match => match.MatchId == sourceMatchId, cancellationToken);
        if (source?.BracketId is null)
        {
            return;
        }

        var target = await _context.match.SingleOrDefaultAsync(match =>
            match.BlueSourceMatchId == sourceMatchId || match.RedSourceMatchId == sourceMatchId, cancellationToken);
        if (target is null)
        {
            return;
        }

        var winner = source.Socre.SingleOrDefault(score => score.Kq == 1)?.ParticipantId;
        var slot = target.BlueSourceMatchId == sourceMatchId ? MatchParticipantSlot.Blue : MatchParticipantSlot.Red;
        var current = await _context.MatchParticipants.SingleOrDefaultAsync(assignment =>
            assignment.MatchId == target.MatchId && assignment.Slot == slot, cancellationToken);
        if (current?.ParticipantId == winner)
        {
            return;
        }

        if (current is not null)
        {
            if (await IsNextMatchDecidedAsync(sourceMatchId, cancellationToken))
            {
                throw new InvalidOperationException(
                    $"Trận {target.MatchId} đã có kết quả nên không thể thay người đi tiếp.");
            }

            _context.MatchParticipants.Remove(current);
            _context.socre.RemoveRange(await _context.socre
                .Where(score => score.MatchId == target.MatchId && score.ParticipantId == current.ParticipantId)
                .ToListAsync(cancellationToken));
            // Free the unique (match, slot) index before the new winner takes it.
            await _context.SaveChangesAsync(cancellationToken);
        }

        if (winner is null)
        {
            return;
        }

        _context.MatchParticipants.Add(new MatchParticipant
        {
            MatchId = target.MatchId,
            ParticipantId = winner,
            Slot = slot
        });
        _context.socre.Add(new Socre { MatchId = target.MatchId, ParticipantId = winner });
    }
}
