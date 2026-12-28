namespace Trazo.Application.Planning;

/// <summary>
/// A change of load the progression proposes for the next pending session of a plan the user wrote. Nothing changes until it is accepted.
/// <c>Id</c> names exactly this proposal over this data: it stops being valid as soon as any of it changes.
/// </summary>
/// <param name="Action"><c>increase</c> or <c>decrease</c> of the number. In an assisted exercise the number is the help.</param>
/// <param name="LimitKg">
/// While something holds progression back, the hardest value that may be saved: a maximum or, in an assisted exercise, a minimum
/// help. Null when nothing does.
/// </param>
public sealed record LoadRecommendationView(
    string Id, Guid SessionId, string SessionTitle, DateOnly? Date, string ExerciseId, string Name, string LoadMode,
    int MinRepetitions, int MaxRepetitions, decimal? TargetRir, decimal? CurrentTargetKg, decimal? LastUsedKg, decimal ProposedKg,
    string Action, string Explanation, DateOnly BasedOnDate, decimal? LimitKg = null, int? DumbbellCount = null);

/// <summary><c>Locked</c>: the account has no recommendations (Premium).</summary>
public sealed record LoadRecommendationsView(IReadOnlyList<LoadRecommendationView> Items, bool Locked = false);

/// <summary><c>ClientRequestId</c> makes a retry safe: the same one with the same content returns the first result.</summary>
public sealed record AcceptLoadRequest(Guid? ClientRequestId, Guid? SessionId, string? ExerciseId, decimal? LoadKg);

public sealed record DismissLoadRequest(Guid? SessionId, string? ExerciseId);

public sealed record LoadAcceptedView(SessionView Session, decimal? PreviousKg, decimal AppliedKg, int SessionsChanged, bool Replayed = false);
