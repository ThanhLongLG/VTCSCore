using System.Linq.Expressions;
using BaoCaoDACS.Models;
using Microsoft.EntityFrameworkCore;

namespace BaoCaoDACS.Services;

internal static class BracketMatches
{
    /// <summary>False for byes: finished bracket matches with a single athlete, which nobody can watch.</summary>
    internal static readonly Expression<Func<Match, bool>> IsContested = match =>
        match.BracketId == null || match.trangthai != 1 || match.Participants.Count != 1;

    internal static List<Match> Build(Tournament tournament, string group, Guid bracketId,
        IReadOnlyList<Participant> ranked)
    {
        var pairs = BracketSeeding.Pair(ranked);
        var allRounds = new List<List<Match>>();
        var currentSize = pairs.Count * 2;

        while (currentSize >= 2)
        {
            var round = new List<Match>();
            for (var index = 0; index < currentSize / 2; index++)
            {
                var match = new Match
                {
                    Vongdau = GetRoundName(currentSize),
                    Hangcan = group,
                    LoaiHinhThiDauId = tournament.LoaiHinhThiDauId,
                    TournamentID = tournament.TournamentID,
                    BracketId = bracketId,
                    trangthai = 0
                };
                if (allRounds.Count == 0)
                {
                    AddParticipant(match, pairs[index].Blue, MatchParticipantSlot.Blue);
                    AddParticipant(match, pairs[index].Red, MatchParticipantSlot.Red);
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

    internal static void AddParticipant(Match match, Participant? participant, MatchParticipantSlot slot)
    {
        if (participant is not null)
        {
            match.Participants.Add(new MatchParticipant { ParticipantId = participant.ParticipantID, Slot = slot });
        }
    }

    private static string GetRoundName(int competitorCount) => competitorCount switch
    {
        2 => "Chung kết",
        4 => "Bán kết",
        8 => "Tứ kết",
        _ => $"Vòng {competitorCount}"
    };

    internal static async Task SaveAsync(AppDbContext context, IBracketProgressionService progression,
        List<Match> matches, CancellationToken cancellationToken)
    {
        context.match.AddRange(matches);
        var firstRoundMatches = matches.Where(match => match.Participants.Count > 0).ToList();
        foreach (var match in firstRoundMatches)
        {
            foreach (var assignment in match.Participants)
            {
                context.socre.Add(new Socre
                {
                    MatchId = match.MatchId,
                    ParticipantId = assignment.ParticipantId
                });
            }
        }

        await context.SaveChangesAsync(cancellationToken);

        // A BYE is a completed first-round match; its athlete is immediately placed in the next round.
        foreach (var byeMatch in firstRoundMatches.Where(match => match.Participants.Count == 1))
        {
            byeMatch.trangthai = 1;
            var score = await context.socre.SingleAsync(item => item.MatchId == byeMatch.MatchId, cancellationToken);
            score.Kq = 1;
            score.KietQua = "Thắng do BYE";
            await progression.AdvanceWinnerAsync(byeMatch.MatchId, cancellationToken);
        }

        await context.SaveChangesAsync(cancellationToken);
    }
}
