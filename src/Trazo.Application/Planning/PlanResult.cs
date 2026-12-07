namespace Trazo.Application.Planning;

public enum PlanFailure
{
    None,
    NoActivePlan,
    ActivePlanExists,
    SessionNotFound,
    /// <summary>Only the current week (and the one before, to log a late session) can be used.</summary>
    SessionOutOfWindow,
    AlreadyLogged,
    /// <summary>The identifier of the request was already used for a log with different content: the server does not guess which one is meant.</summary>
    RequestIdReused,
    InvalidRequest,
    GenerationFailed,
    ExerciseNotInSession,
    NotAllowed,
    /// <summary>The load recommendation answered is no longer the one the data give: nothing was changed.</summary>
    RecommendationOutdated,
    /// <summary>The plan was generated automatically and the account has no Premium access.</summary>
    PremiumRequired,
    /// <summary>A session was changed by another request after this one read it; nothing of this request was stored.</summary>
    ConcurrentModification,
    /// <summary>The app that asks cannot show something the plan has, and saving from it would lose it.</summary>
    AppUpdateRequired,
    /// <summary>The request notes down health data and the account has not consented to it.</summary>
    HealthConsentRequired,
    /// <summary>Something the plan did later rests on this workout, so it cannot be undone.</summary>
    UndoNotAllowed
}

public sealed record PlanResult<T>(
    T? Value, PlanFailure Failure = PlanFailure.None, string? Message = null,
    IReadOnlyDictionary<string, string[]>? Errors = null)
{
    public bool Succeeded => Failure == PlanFailure.None;
    public static PlanResult<T> Ok(T value) => new(value);
    public static PlanResult<T> Fail(PlanFailure failure, string message, IReadOnlyDictionary<string, string[]>? errors = null) =>
        new(default, failure, message, errors);
}
