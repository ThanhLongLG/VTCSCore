using BaoCaoDACS.Areas.Admin.Models;
using BaoCaoDACS.Models;
using Microsoft.EntityFrameworkCore;

namespace BaoCaoDACS.Services;

public interface IBracketPreviewService
{
    Task<(IReadOnlyList<BracketRoundPreview> Rounds, string? Error)> BuildAsync(
        BracketPreviewRequest request,
        CancellationToken cancellationToken = default);
}

public sealed class BracketPreviewService : IBracketPreviewService
{
    private readonly AppDbContext _context;

    public BracketPreviewService(AppDbContext context)
    {
        _context = context;
    }

    public async Task<(IReadOnlyList<BracketRoundPreview> Rounds, string? Error)> BuildAsync(
        BracketPreviewRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.TournamentId is null)
        {
            return ([], "Vui lòng chọn giải đấu.");
        }

        var selectedIds = request.ParticipantIds
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct(StringComparer.Ordinal)
            .ToList();

        var participants = await _context.Participants
            .AsNoTracking()
            .Where(participant => participant.TournamentID == request.TournamentId &&
                                  selectedIds.Contains(participant.ParticipantID))
            .OrderBy(participant => participant.FullName)
            .ToListAsync(cancellationToken);

        if (participants.Count != selectedIds.Count || participants.Count < 2)
        {
            return ([], "Danh sách phải có ít nhất hai vận động viên và tất cả phải thuộc giải đã chọn.");
        }

        var weight = BracketWeightFormatter.FromParticipants(participants);
        if (!weight.Succeeded)
        {
            return ([], weight.Error);
        }

        request.Hangcan = weight.Value!;

        return request.Format switch
        {
            BracketFormat.SingleElimination => (BuildSingleElimination(participants,
                await AthleteRatings.LoadAsync(_context, participants.Select(p => p.UserId), request.TournamentId, cancellationToken)), null),
            BracketFormat.RoundRobin => (BuildRoundRobin(participants), null),
            _ => ([], "Thể thức không hợp lệ.")
        };
    }

    private static IReadOnlyList<BracketRoundPreview> BuildSingleElimination(
        IReadOnlyList<Participant> participants, IReadOnlyDictionary<string, float> ratings)
    {
        var pairs = BracketSeeding.Pair(BracketSeeding.Rank(participants, ratings));
        var bracketSize = pairs.Count * 2;

        var rounds = new List<BracketRoundPreview>();
        var firstRound = new List<BracketMatchPreview>();
        for (var index = 0; index < bracketSize / 2; index++)
        {
            firstRound.Add(new BracketMatchPreview(
                index + 1,
                pairs[index].Blue.FullName,
                pairs[index].Red?.FullName ?? "BYE"));
        }

        rounds.Add(new BracketRoundPreview(GetRoundName(bracketSize), firstRound));

        var previousMatchCount = firstRound.Count;
        while (previousMatchCount > 1)
        {
            var nextRound = new List<BracketMatchPreview>();
            for (var index = 0; index < previousMatchCount / 2; index++)
            {
                nextRound.Add(new BracketMatchPreview(
                    index + 1,
                    $"Thắng trận {index * 2 + 1}",
                    $"Thắng trận {index * 2 + 2}"));
            }

            previousMatchCount = nextRound.Count;
            rounds.Add(new BracketRoundPreview(GetRoundName(previousMatchCount * 2), nextRound));
        }

        return rounds;
    }

    private static IReadOnlyList<BracketRoundPreview> BuildRoundRobin(
        IReadOnlyList<Participant> participants)
    {
        var rotation = participants.Select(participant => participant.FullName).ToList();
        if (rotation.Count % 2 != 0)
        {
            rotation.Add("BYE");
        }

        var rounds = new List<BracketRoundPreview>();
        var roundCount = rotation.Count - 1;
        for (var round = 0; round < roundCount; round++)
        {
            var matches = new List<BracketMatchPreview>();
            for (var pair = 0; pair < rotation.Count / 2; pair++)
            {
                var blue = rotation[pair];
                var red = rotation[rotation.Count - 1 - pair];
                if (blue != "BYE" && red != "BYE")
                {
                    matches.Add(new BracketMatchPreview(matches.Count + 1, blue, red));
                }
            }

            rounds.Add(new BracketRoundPreview($"Vòng {round + 1}", matches));
            var last = rotation[^1];
            rotation.RemoveAt(rotation.Count - 1);
            rotation.Insert(1, last);
        }

        return rounds;
    }

    private static string GetRoundName(int competitorCount) => competitorCount switch
    {
        2 => "Chung kết",
        4 => "Bán kết",
        8 => "Tứ kết",
        _ => $"Vòng {competitorCount}"
    };
}
