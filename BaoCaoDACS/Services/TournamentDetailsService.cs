using BaoCaoDACS.Models;
using BaoCaoDACS.Reponsitory;
using Microsoft.EntityFrameworkCore;

namespace BaoCaoDACS.Services;

public sealed record BracketCornerViewModel(string Name, string? Club, float? Score, bool Won, bool IsDecided);

public sealed record BracketMatchViewModel(
    int Number, DateTime Date, string Venue, bool Finished, BracketCornerViewModel Blue, BracketCornerViewModel Red);

public sealed record BracketRoundViewModel(string Name, IReadOnlyList<BracketMatchViewModel> Matches);

public sealed record BracketForecastViewModel(string Name, string? Club, double Probability);

public sealed record BracketViewModel(
    string? WeightClass,
    bool IsElimination,
    IReadOnlyList<BracketRoundViewModel> Rounds,
    IReadOnlyList<BracketForecastViewModel> Forecast)
{
    public BracketViewModel(string? WeightClass, bool IsElimination, IReadOnlyList<BracketRoundViewModel> Rounds)
        : this(WeightClass, IsElimination, Rounds, Array.Empty<BracketForecastViewModel>()) { }
}

public sealed record TournamentDetailsViewModel(
    Tournament Tournament, IReadOnlyList<BracketViewModel> Brackets, IReadOnlyList<LeaderboardRowDto> Leaderboard);

public interface ITournamentDetailsService
{
    Task<TournamentDetailsViewModel?> GetAsync(int tournamentId, CancellationToken cancellationToken = default);
}

public sealed class TournamentDetailsService(AppDbContext context, IRankingService rankings) : ITournamentDetailsService
{
    private static readonly IReadOnlyDictionary<string, float> EmptyStrengths =
        new Dictionary<string, float>(StringComparer.Ordinal);

    public async Task<TournamentDetailsViewModel?> GetAsync(int tournamentId, CancellationToken cancellationToken = default)
    {
        var tournament = await context.Tournaments.AsNoTracking()
            .Include(item => item.LoaiHinhThiDau)
            .SingleOrDefaultAsync(item => item.TournamentID == tournamentId, cancellationToken);
        if (tournament is null)
            return null;

        var matches = await context.match.AsNoTracking().AsSplitQuery()
            .Include(match => match.Socre)
            .Include(match => match.Participants).ThenInclude(assignment => assignment.Participant)
            .Where(match => match.TournamentID == tournamentId && match.BracketId != null)
            .ToListAsync(cancellationToken);

        var userIds = matches
            .SelectMany(match => match.Participants)
            .Select(assignment => assignment.Participant?.UserId);
        var strengths = await AthleteRatings.LoadStrengthAsync(context, userIds, tournamentId, cancellationToken);

        var brackets = matches.GroupBy(match => match.BracketId)
            .OrderBy(bracket => bracket.Min(match => match.Date))
            .Select(bracket => BuildBracket(bracket.ToList(), strengths))
            .ToList();
        return new TournamentDetailsViewModel(tournament, brackets, await rankings.GetLeaderboardAsync(tournamentId));
    }

    internal static BracketViewModel BuildBracket(
        IReadOnlyList<Match> matches, IReadOnlyDictionary<string, float>? strengths = null)
    {
        var byId = matches.ToDictionary(match => match.MatchId);
        var next = matches
            .SelectMany(match => new (string? Source, Match Target, int Side)[] { (match.BlueSourceMatchId, match, 0), (match.RedSourceMatchId, match, 1) })
            .Where(link => link.Source != null)
            .ToDictionary(link => link.Source!, link => (link.Target, link.Side));

        // Rounds and positions follow the links between matches, so a rescheduled match keeps its place.
        int Depth(Match match) => new[] { match.BlueSourceMatchId, match.RedSourceMatchId }
            .Max(id => id != null && byId.TryGetValue(id, out var source) ? Depth(source) + 1 : 0);
        int Position(Match match) =>
            next.TryGetValue(match.MatchId, out var link) ? Position(link.Target) * 2 + link.Side : 0;

        var rounds = matches
            .GroupBy(match => (Depth: Depth(match), match.Vongdau))
            .OrderBy(round => round.Key.Depth).ThenBy(round => round.Min(match => match.Date))
            .Select(round => (Name: round.Key.Vongdau, Matches: round.OrderBy(Position).ThenBy(match => match.Date).ToList()))
            .ToList();
        var numbers = rounds.SelectMany(round => round.Matches)
            .Select((match, index) => (match.MatchId, Number: index + 1))
            .ToDictionary(item => item.MatchId, item => item.Number);

        BracketCornerViewModel Corner(Match match, MatchParticipantSlot slot, string? sourceId)
        {
            var athlete = match.Participants.FirstOrDefault(assignment => assignment.Slot == slot)?.Participant;
            if (athlete is null)
            {
                var placeholder = sourceId is null ? "Miễn đấu"
                    : numbers.TryGetValue(sourceId, out var number) ? $"Thắng trận {number}" : "Chưa xác định";
                return new BracketCornerViewModel(placeholder, null, null, false, false);
            }

            var score = match.Socre.FirstOrDefault(item => item.ParticipantId == athlete.ParticipantID);
            return new BracketCornerViewModel(athlete.FullName ?? "Chưa có tên", athlete.Club, score?.Diem, score?.Kq == 1, true);
        }

        var isElimination = next.Count > 0 || matches.Count == 1;
        var roundModels = rounds.Select(round => new BracketRoundViewModel(round.Name, round.Matches.Select(match => new BracketMatchViewModel(
            numbers[match.MatchId], match.Date, match.SanDau, match.Socre.Any(score => score.Kq != null),
            Corner(match, MatchParticipantSlot.Blue, match.BlueSourceMatchId),
            Corner(match, MatchParticipantSlot.Red, match.RedSourceMatchId))).ToList())).ToList();

        IReadOnlyList<BracketForecastViewModel> forecast = Array.Empty<BracketForecastViewModel>();
        var isFinished = roundModels.Count > 0 && roundModels[^1].Matches.All(match => match.Finished);
        if (isElimination && !isFinished)
        {
            var participants = matches
                .SelectMany(match => match.Participants)
                .Where(assignment => assignment.Participant != null)
                .GroupBy(assignment => assignment.ParticipantId, StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.First().Participant, StringComparer.Ordinal);

            forecast = ChampionshipForecast.Solve(matches, strengths ?? EmptyStrengths)
                .Where(entry => entry.Value > 0)
                .Select(entry =>
                {
                    participants.TryGetValue(entry.Key, out var athlete);
                    var name = string.IsNullOrWhiteSpace(athlete?.FullName) ? "Chưa có tên" : athlete.FullName;
                    return new BracketForecastViewModel(name, athlete?.Club, entry.Value);
                })
                .OrderByDescending(item => item.Probability)
                .ThenBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
                .Take(8)
                .ToList();
        }

        return new BracketViewModel(matches[0].Hangcan, isElimination, roundModels, forecast);
    }
}
