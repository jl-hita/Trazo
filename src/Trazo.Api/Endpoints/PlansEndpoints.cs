using System.Security.Claims;
using Trazo.Api.Security;
using Trazo.Application.Planning;
using Trazo.Domain.Planning;
using Trazo.Infrastructure.Planning;

namespace Trazo.Api.Endpoints;

/// <summary>
/// The signed-in user's training plan. Creating a generated plan needs an active subscription (or free trial); manual plans are free. Every route only ever touches the
/// caller's own plan; ids of other users' sessions answer 404. The API serves the macrocycle as a summary of phases and the
/// detail of the CURRENT week only: there is deliberately no route that returns future sessions or the whole plan.
/// </summary>
public static class PlansEndpoints
{
    public const string RateLimitPolicy = "plans";
    public const string ConcurrentModificationCode = "plan_modified_concurrently";

    public static IEndpointRouteBuilder MapPlansEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1/plans").WithTags("Plans")
            .RequireAuthorization()
            .RequireRateLimiting(RateLimitPolicy)

            .AddEndpointFilter(async (context, next) =>
            {
                // The app sends its IANA zone with each request (X-Time-Zone); an invalid value is ignored.
                context.HttpContext.RequestServices.GetRequiredService<IUserTimeZone>().RequestOverride =
                    context.HttpContext.Request.Headers["X-Time-Zone"].ToString();
                try
                {
                    return await next(context);
                }
                catch (Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException)
                {
                    // Safety net: a write that lost a race on a session and was not translated by the service. Nothing was stored (one transaction);
                    // the client gets the same conflict as everywhere else, never the exception or the database detail.
                    return Problem(StatusCodes.Status409Conflict, TrainingPlanService.ConcurrentModificationMessage, ConcurrentModificationCode);
                }
            });

        group.MapGet("/options", OptionsAsync).WithName("GetPlanOptions")
            .WithSummary("Allowed values for the plan profile: goals, levels, splits, limitations and equipment of the catalog.")
            .Produces<PlanOptions>();
        group.MapPost("", CreateAsync).WithName("CreatePlan")
            .WithSummary("Generates a personalized plan (macrocycle summary and the first block) from the profile.")
            .Produces<PlanView>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .RequireActiveSubscription();
        group.MapPost("/preview", PreviewAsync).WithName("PreviewPlan")
            .WithSummary("The first week the profile would give. Nothing is stored; send the returned seed when creating to get the same week.")
            .Produces<PlanPreview>().ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .RequireActiveSubscription();
        group.MapGet("/programs", ProgramsAsync).WithName("GetPrograms")
            .WithSummary("The prebuilt programs.")
            .Produces<IReadOnlyList<ProgramView>>();
        group.MapPost("/programs/{programId}/sheet", ProgramSheetAsync).WithName("GetProgramSheet")
            .WithSummary("A program for the equipment and limitations sent: equipment used, weekly sets per muscle and one sample session. Nothing is stored.")
            .Produces<ProgramSheetView>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        group.MapPost("/programs/{programId}", CreateProgramAsync).WithName("CreateProgramPlan")
            .WithSummary("Generates the plan of a prebuilt program. Level, days, time, equipment, limitations and start are the user's.")
            .Produces<PlanView>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .RequireActiveSubscription();
        group.MapPost("/manual", CreateManualAsync).WithName("CreateManualPlan")
            .WithSummary("Creates a plan written by the user (free): weekly routines repeated for every week. Premium adapts it as it is logged.")
            .Produces<PlanView>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict);
        group.MapPut("/current/manual", UpdateManualAsync).WithName("UpdateManualPlan")
            .WithSummary("Rewrites the routines of the user's own plan from today on (name, notes, days, exercises, supersets). Logged sessions are kept.")
            .Produces<PlanView>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status409Conflict);
        group.MapPut("/current/sessions/{sessionId:guid}/exercises", EditSessionAsync).WithName("EditPlanSession")
            .WithSummary("Rewrites a pending session of a generated plan (exercises, order, dose, techniques, supersets). Scope \"plan\" keeps it for later weeks and blocks. Premium.")
            .Produces<SessionView>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status409Conflict);
        group.MapPut("/current/session-minutes", UpdateSessionMinutesAsync).WithName("UpdatePlanSessionMinutes")
            .WithSummary("Changes the time per session of a generated plan, from the next block on; with applyToPendingWeeks, also in the weeks written that have not started. Premium.")
            .Produces<PlanView>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
        group.MapPost("/current/session-minutes/preview", PreviewSessionMinutesAsync).WithName("PreviewPlanSessionMinutes")
            .WithSummary("What a new time per session would change in the weeks written that have not started. Stores nothing. Premium.")
            .Produces<SessionMinutesPreview>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status402PaymentRequired)
            .ProducesProblem(StatusCodes.Status404NotFound);
        group.MapPost("/current/training-days/preview", PreviewTrainingDaysAsync).WithName("PreviewPlanTrainingDays")
            .WithSummary("What new training days (and split) would change in a generated calendar plan: the date they start, a typical week before and after, and what is replaced. Stores nothing. Premium.")
            .Produces<TrainingDaysPreview>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status402PaymentRequired)
            .ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        group.MapPut("/current/training-days", UpdateTrainingDaysAsync).WithName("UpdatePlanTrainingDays")
            .WithSummary("Changes the training days (and split) from next week on: the pending sessions from then are generated again; the week in progress and what was logged stay. Premium.")
            .Produces<PlanView>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status402PaymentRequired)
            .ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        group.MapDelete("/current/adjustments", ClearAdjustmentsAsync).WithName("ClearPlanAdjustments")
            .WithSummary("Forgets the user's lasting changes: blocks generated from now on are the engine's proposal.")
            .Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status404NotFound);
        group.MapGet("/current", GetCurrentAsync).WithName("GetCurrentPlan")
            .WithSummary("The active plan: profile and macrocycle phases, without any session detail.")
            .Produces<PlanView>().ProducesProblem(StatusCodes.Status404NotFound);
        group.MapGet("/current/week", GetWeekAsync).WithName("GetCurrentPlanWeek")
            .WithSummary("The sessions of the current week with sets, repetitions, RIR, rest and load targets.")
            .Produces<WeekView>().ProducesProblem(StatusCodes.Status404NotFound);
        group.MapGet("/current/block", GetBlockAsync).WithName("GetPlanBlock")
            .WithSummary("The whole current block (at most four weeks) with every session's prescription. Later blocks are never served.")
            .Produces<BlockView>().ProducesProblem(StatusCodes.Status404NotFound);
        group.MapGet("/sessions/{sessionId:guid}", GetSessionAsync).WithName("GetPlanSession")
            .WithSummary("Any session of the user by id, with its prescription and, if recorded, its log (sets, loads, repetitions, RIR, omissions, pain), even from an earlier block or an archived plan. Read-only.")
            .Produces<SessionView>().ProducesProblem(StatusCodes.Status404NotFound);
        group.MapGet("/current/next", GetNextAsync).WithName("GetNextPlanSession")
            .WithSummary("The session to do next (program order, whatever its date), its position, the late sessions and, with Premium, whether the muscles are recovered.")
            .Produces<NextSessionView>().ProducesProblem(StatusCodes.Status404NotFound);
        group.MapGet("/current/history", GetHistoryAsync).WithName("GetPlanHistory")
            .WithSummary("The sessions the user has logged, newest first.")
            .Produces<IReadOnlyList<HistoryItem>>().ProducesProblem(StatusCodes.Status404NotFound);
        group.MapGet("/current/adaptations", GetAdaptationsAsync).WithName("GetPlanAdaptations")
            .WithSummary("What the engine adjusted in the plan and why (sets, reserve, loads, deloads, absences, omissions), newest first, plus the sessions it reviewed and left as they were. scope=block (default): the block in progress; scope=plan: every block of the active plan.")
            .Produces<AdaptationHistoryView>().ProducesProblem(StatusCodes.Status404NotFound);
        group.MapGet("/current/volume-decisions", GetVolumeDecisionsAsync).WithName("GetPlanVolumeDecisions")
            .WithSummary("How the user's history changed the weekly sets of each muscle in the blocks of the active plan, with a plain-language reason per decision (newest block first).")
            .Produces<VolumeDecisionsView>().ProducesProblem(StatusCodes.Status404NotFound);
        group.MapGet("/current/frequency", GetFrequencyAsync).WithName("GetPlanFrequency")
            .WithSummary("The days the user really trains against the plan, the pending reorganisation proposal (created when the change is persistent, never for an irregular week) and the history of proposals.")
            .Produces<FrequencyOverviewView>().ProducesProblem(StatusCodes.Status404NotFound);
        group.MapPost("/current/frequency/proposals/{proposalId:guid}/accept", AcceptFrequencyAsync).WithName("AcceptFrequencyProposal")
            .WithSummary("Accepts a reorganisation proposal: the plan uses the new days from the next block. The block in progress, the sessions and the history are not touched.")
            .Produces<FrequencyOverviewView>().ProducesProblem(StatusCodes.Status402PaymentRequired)
            .ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status409Conflict);
        group.MapPost("/current/frequency/proposals/{proposalId:guid}/dismiss", DismissFrequencyAsync).WithName("DismissFrequencyProposal")
            .WithSummary("Declines a reorganisation proposal. The same days are not offered again for a while.")
            .Produces<FrequencyOverviewView>().ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status409Conflict);
        group.MapPost("/current/frequency/revert", RevertFrequencyAsync).WithName("RevertFrequency")
            .WithSummary("Goes back to the days before the last accepted reorganisation, from the next block. Nothing is deleted.")
            .Produces<FrequencyOverviewView>().ProducesProblem(StatusCodes.Status402PaymentRequired)
            .ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status409Conflict);
        group.MapGet("/current/load-recommendations", LoadRecommendationsAsync).WithName("GetLoadRecommendations")
            .WithSummary("Changes of load the progression proposes for the next pending sessions of a plan the user wrote. Nothing changes until one is accepted. Locked without Premium.")
            .Produces<LoadRecommendationsView>().ProducesProblem(StatusCodes.Status404NotFound);
        group.MapPost("/current/load-recommendations/{recommendationId}/accept", AcceptLoadAsync).WithName("AcceptLoadRecommendation")
            .WithSummary("Writes the accepted (or edited) load into that pending session only. 409 recommendation_outdated when the data changed. Repeating the same clientRequestId returns the first result (Premium).")
            .Produces<LoadAcceptedView>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status402PaymentRequired)
            .ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status409Conflict);
        group.MapPost("/current/load-recommendations/{recommendationId}/dismiss", DismissLoadAsync).WithName("DismissLoadRecommendation")
            .WithSummary("Not now: the recommendation is not offered again until the data behind it change (Premium).")
            .Produces(StatusCodes.Status204NoContent).ProducesValidationProblem().ProducesProblem(StatusCodes.Status402PaymentRequired)
            .ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status409Conflict);
        group.MapGet("/current/load", GetLoadAsync).WithName("GetPlanLoad")
            .WithSummary("Weekly volume (sets) of every week of the plan: planned (only for the blocks already generated) against completed (weeks already reached).")
            .Produces<PlanLoadView>().ProducesProblem(StatusCodes.Status404NotFound);
        group.MapGet("/current/blocks/summary", GetBlockSummariesAsync).WithName("GetPlanBlockSummaries")
            .WithSummary("Each block already begun: effective sets per muscle asked and done, sessions, and the change on the exercises shared with the previous training block. Read-only.")
            .Produces<BlockSummariesView>().ProducesProblem(StatusCodes.Status404NotFound);
        group.MapGet("/current/recommendations", GetRecommendationsAsync).WithName("GetPlanRecommendations")
            .WithSummary("Things worth reviewing (recurring pain, a stalled exercise, doing less than planned): what, why, suggestion and confidence. Nothing is applied. Premium.")
            .Produces<RecommendationsView>().ProducesProblem(StatusCodes.Status404NotFound);
        group.MapGet("/progress", GetProgressAsync).WithName("GetProgress")
            .WithSummary("Progress across all the user's plans: per exercise (load, estimated 1RM, records), weekly sets per muscle and streak. Read-only.")
            .Produces<ProgressView>();
        group.MapGet("/journal", GetJournalAsync).WithName("GetTrainingJournal")
            .WithSummary("Every logged workout, newest first and paged (cursor) or between two dates, and one from a year or six months ago. Read-only.")
            .Produces<JournalView>();
        group.MapGet("/journal/{workoutId:guid}", GetJournalWorkoutAsync).WithName("GetTrainingJournalWorkout")
            .WithSummary("One logged workout of the user: sets, records and each exercise beside the last time it was done. Read-only.")
            .Produces<JournalDetailView>().ProducesProblem(StatusCodes.Status404NotFound);
        group.MapGet("/statistics", GetPeriodStatsAsync).WithName("GetPeriodStatistics")
            .WithSummary("Totals, series, muscles, exercises and records of a period (30d, 90d, 6m, 12m, all, week, month, year) beside the one before. Read-only.")
            .Produces<PeriodStatsView>().ProducesValidationProblem();
        group.MapGet("/achievements", GetAchievementsAsync).WithName("GetAchievements")
            .WithSummary("The sporting profile: totals, favourite exercises and milestones with the day each was first reached. Read-only.")
            .Produces<AchievementsView>();
        group.MapPost("/current/reschedule", RescheduleAsync).WithName("ReschedulePlan")
            .WithSummary("Calendar plans: moves the pending program forward, by whole weeks, so its first pending week is the current one. Offered by /current/next when the program is at least a week behind.")
            .Produces<RescheduleResult>().ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status402PaymentRequired).ProducesProblem(StatusCodes.Status404NotFound);
        group.MapPut("/current/muscle-priorities", UpdateMusclePrioritiesAsync).WithName("UpdateMusclePriorities")
            .WithSummary("Replaces the muscle priorities (Emphasize, Grow, Maintain per muscle; an absent muscle is Grow) of a generated plan. They apply to the blocks generated from now on.")
            .Produces<PlanView>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status402PaymentRequired).ProducesProblem(StatusCodes.Status404NotFound);
        group.MapPut("/current/limitations", UpdateLimitationsAsync).WithName("UpdateLimitations")
            .WithSummary("Replaces the body areas the user cannot load (an injury outside a session; empty = recovered) of a generated plan. Pending sessions drop the exercises those areas rule out and later blocks avoid them (Premium).")
            .Produces<PlanView>().ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status402PaymentRequired).ProducesProblem(StatusCodes.Status404NotFound);
        group.MapPost("/current/sessions/{sessionId:guid}/skip", SkipAsync).WithName("SkipPlanSession")
            .WithSummary("Omits a pending session on purpose (reason: Time, Fatigue, Equipment, Motivation, Illness, Other). The plan goes on with the next one; it is not training, not an exposure and adapts nothing unless the reason is physical (Premium).")
            .Produces<SkipResult>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status402PaymentRequired)
            .ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status409Conflict);
        group.MapPost("/current/archive", ArchiveAsync).WithName("ArchivePlan")
            .WithSummary("Closes the active plan so a new one can be created. The history is kept. Optional body: planId (409 if another plan is active) and reason (PlanCompleted, WantNewPlan, NoTime, TooDemanding, TooEasy, Discomfort, GoalsChanged, NotConvinced, Other), stored only with the research consent.")
            .Produces(StatusCodes.Status204NoContent).ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
        group.MapPost("/current/sessions/{sessionId:guid}/log", LogAsync).WithName("LogPlanSession")
            .WithSummary("Records a session (sets, loads, repetitions, RIR, recovery, pain). With Premium it also adapts the upcoming sessions; generated plans need Premium.")
            .Produces<LogResult>().ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status402PaymentRequired)
            .ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status409Conflict);
        group.MapGet("/pain-holds", PainHoldsAsync).WithName("GetPainHolds")
            .WithSummary("What a pain report is holding back until the user confirms it is gone: no load, repetition or set goes up meanwhile. A hold without an exercise covers the whole plan.")
            .Produces<IReadOnlyList<PainHoldView>>();
        group.MapPost("/pain-holds/{holdId:guid}/resolve", ResolvePainHoldAsync).WithName("ResolvePainHold")
            .WithSummary("The user confirms that this pain is gone. It lifts that hold only; nothing else is ever lifted without this confirmation, and repeating it is harmless.")
            .Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status404NotFound);
        group.MapDelete("/current/sessions/{sessionId:guid}/log", UndoLogAsync).WithName("UndoPlanSessionLog")
            .WithSummary("Deletes the last registered workout so it can be recorded again, and takes back the changes it made to pending sessions. Only before another workout is registered or the next block is generated. Repeating the call is harmless.")
            .Produces<SessionView>()
            .ProducesProblem(StatusCodes.Status402PaymentRequired)
            .ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status409Conflict);
        group.MapGet("/current/sessions/{sessionId:guid}/exercises/{exerciseId}/alternatives", AlternativesAsync)
            .WithName("GetExerciseAlternatives")
            .WithSummary("Reviewed exercises that can replace one of the session, respecting level, goal, equipment and limitations.")
            .Produces<AlternativesResult>().ProducesProblem(StatusCodes.Status402PaymentRequired).ProducesProblem(StatusCodes.Status404NotFound);
        group.MapGet("/current/sessions/{sessionId:guid}/exercises/{exerciseId}/explanation", ExplanationAsync)
            .WithName("GetExerciseExplanation")
            .WithSummary("Why the exercise stands in the session, from the decisions stored for it: who decided, what it replaced, the volume it changed. Data only, no text. A lapsed Premium keeps reading what was already recorded; a manual plan has no explanations.")
            .Produces<ExplanationResult>().ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status400BadRequest);
        group.MapGet("/current/sessions/{sessionId:guid}/realization", RealizationAsync).WithName("GetSessionRealization")
            .WithSummary("What a logged session really was against its prescription: sets prescribed, sets done, the gap, by exercise. Sets only, never kilograms or muscle volume; a session without a log is 404.")
            .Produces<SessionRealization>().ProducesProblem(StatusCodes.Status404NotFound);
        group.MapPost("/current/sessions/{sessionId:guid}/exercises/{exerciseId}/swap", SwapAsync).WithName("SwapPlanExercise")
            .WithSummary("Replaces an exercise of a pending session (optionally in the rest of the block) with one of its alternatives.")
            .Produces<SessionView>().ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status402PaymentRequired).ProducesProblem(StatusCodes.Status404NotFound);
        group.MapPost("/current/sessions/{sessionId:guid}/exercises", AddExerciseAsync).WithName("AddPlanSessionExercise")
            .WithSummary("Adds an exercise to one pending session only. It is logged and counts for progress and load, but is never repeated in other sessions.")
            .Produces<SessionView>().ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status402PaymentRequired).ProducesProblem(StatusCodes.Status404NotFound);
        return endpoints;
    }

    private static Guid? UserId(ClaimsPrincipal principal) =>
        Guid.TryParse(principal.FindFirstValue("sub") ?? principal.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    private static async Task<IResult> OptionsAsync(ITrainingPlanService plans, CancellationToken ct) =>
        Results.Ok(await plans.GetOptionsAsync(ct));

    private static async Task<IResult> ProgramsAsync(ClaimsPrincipal principal, ITrainingPlanService plans, CancellationToken ct) =>
        UserId(principal) is { } userId ? Results.Ok(await plans.GetProgramsAsync(userId, ct)) : Results.Unauthorized();

    private static async Task<IResult> ProgramSheetAsync(
        string programId, PlanProfileInput request, ClaimsPrincipal principal, ITrainingPlanService plans, CancellationToken ct)
    {
        if (UserId(principal) is not { } userId) return Results.Unauthorized();
        var result = await plans.GetProgramSheetAsync(userId, programId, request, ct);
        if (result.Succeeded) return Results.Ok(result.Value);
        return result.Message == ProgramLibrary.NotFound ? Problem(StatusCodes.Status404NotFound, result.Message, "program_not_found") : Failure(result);
    }

    private static async Task<IResult> CreateProgramAsync(
        string programId, PlanProfileInput request, ClaimsPrincipal principal, ITrainingPlanService plans, IUserTimeZone zones,
        Trazo.Infrastructure.Accounts.IAccountService accounts, CancellationToken ct)
    {
        if (ProgramLibrary.Find(programId) is not { } recipe) return Problem(StatusCodes.Status404NotFound, ProgramLibrary.NotFound, "program_not_found");
        var (own, problem) = ProgramLibrary.Request(recipe, request);
        if (problem is { } refused)
            return Results.ValidationProblem(new Dictionary<string, string[]> { [refused.Field] = [refused.Message] });
        return await CreateFromAsync(own, recipe.Name, principal, plans, zones, accounts, ct, recipe.Strategy, ProgramLibrary.Seed);
    }

    private static Task<IResult> CreateAsync(
        PlanProfileInput request, ClaimsPrincipal principal, ITrainingPlanService plans, IUserTimeZone zones, Trazo.Infrastructure.Accounts.IAccountService accounts, CancellationToken ct) =>
        CreateFromAsync(request, null, principal, plans, zones, accounts, ct, seed: SeedOf(request));

    /// <summary>Only a seed the server itself could have drawn is taken.</summary>
    private static int? SeedOf(PlanProfileInput request) => request.Seed is >= 0 and < 1_000_000 ? request.Seed : null;

    private static async Task<IResult> PreviewAsync(
        PlanProfileInput request, ClaimsPrincipal principal, ITrainingPlanService plans, IUserTimeZone zones, CancellationToken ct)
    {
        if (UserId(principal) is not { } userId) return Results.Unauthorized();
        if (!string.IsNullOrWhiteSpace(request.TimeZone) && UserTimeZone.TryParse(request.TimeZone, out _)) zones.RequestOverride = request.TimeZone;
        var parsed = PlanProfileParser.Parse(request, await plans.TodayAsync(userId, ct));
        if (!parsed.Succeeded) return Results.ValidationProblem(parsed.Errors.ToDictionary(p => p.Key, p => p.Value));
        var result = await plans.PreviewAsync(userId, parsed.Profile!, SeedOf(request), ct);
        return result.Succeeded ? Results.Ok(result.Value) : Failure(result);
    }

    private static async Task<IResult> CreateFromAsync(
        PlanProfileInput request, string? name, ClaimsPrincipal principal, ITrainingPlanService plans, IUserTimeZone zones,
        Trazo.Infrastructure.Accounts.IAccountService accounts, CancellationToken ct,
        ProgramStrategy? strategy = null, int? seed = null)
    {
        if (UserId(principal) is not { } userId) return Results.Unauthorized();
        var sentZone = !string.IsNullOrWhiteSpace(request.TimeZone);
        if (sentZone && !UserTimeZone.TryParse(request.TimeZone, out _))
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["timeZone"] = ["Usa un identificador IANA válido, por ejemplo Europe/Madrid."] });
        if (sentZone) zones.RequestOverride = request.TimeZone;
        var parsed = PlanProfileParser.Parse(request, await plans.TodayAsync(userId, ct), strategy);
        if (!parsed.Succeeded) return Results.ValidationProblem(parsed.Errors.ToDictionary(p => p.Key, p => p.Value));
        var result = await plans.CreateAsync(userId, parsed.Profile!, seed, ct, name);
        if (result.Succeeded && sentZone) await accounts.SetTimeZoneAsync(userId, request.TimeZone!, ct);
        return result.Succeeded ? Results.Created("/api/v1/plans/current", result.Value) : Failure(result);
    }

    private static async Task<IResult> CreateManualAsync(
        ManualPlanInput request, ClaimsPrincipal principal, ITrainingPlanService plans, IUserTimeZone zones, Trazo.Infrastructure.Accounts.IAccountService accounts, CancellationToken ct)
    {
        if (UserId(principal) is not { } userId) return Results.Unauthorized();
        var sentZone = !string.IsNullOrWhiteSpace(request.TimeZone);
        if (sentZone && !UserTimeZone.TryParse(request.TimeZone, out _))
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["timeZone"] = ["Usa un identificador IANA válido, por ejemplo Europe/Madrid."] });
        if (sentZone) zones.RequestOverride = request.TimeZone;
        var parsed = ManualPlanParser.Parse(request, await plans.TodayAsync(userId, ct));
        if (!parsed.Succeeded) return Results.ValidationProblem(parsed.Errors.ToDictionary(p => p.Key, p => p.Value));
        var result = await plans.CreateManualAsync(userId, parsed.Plan!, ct);
        if (result.Succeeded && sentZone) await accounts.SetTimeZoneAsync(userId, request.TimeZone!, ct);
        return result.Succeeded ? Results.Created("/api/v1/plans/current", result.Value) : Failure(result);
    }

    private static async Task<IResult> UpdateManualAsync(
        ManualPlanInput request, ClaimsPrincipal principal, ITrainingPlanService plans, CancellationToken ct)
    {
        if (UserId(principal) is not { } userId) return Results.Unauthorized();
        // Length and start date belong to the plan and cannot be edited: the parser only needs values that pass its checks.
        var parsed = ManualPlanParser.Parse(request with { TotalWeeks = null, StartDate = null }, await plans.TodayAsync(userId, ct));
        if (!parsed.Succeeded) return Results.ValidationProblem(parsed.Errors.ToDictionary(p => p.Key, p => p.Value));
        var result = await plans.UpdateManualAsync(userId, parsed.Plan!, ct);
        return result.Succeeded ? Results.Ok(result.Value) : Failure(result);
    }

    private static async Task<IResult> EditSessionAsync(
        Guid sessionId, SessionEditRequest request, ClaimsPrincipal principal, ITrainingPlanService plans, CancellationToken ct)
    {
        if (UserId(principal) is not { } userId) return Results.Unauthorized();
        var scope = (request.Scope ?? "session").Trim().ToLowerInvariant();
        if (scope is not ("session" or "plan"))
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["scope"] = ["El alcance debe ser «session» o «plan»."] });
        var (day, errors) = ManualPlanParser.ParseSession(request.Exercises, request.Supersets, await plans.TodayAsync(userId, ct));
        if (day is null) return Results.ValidationProblem(errors.ToDictionary(p => p.Key, p => p.Value));
        var result = await plans.EditSessionAsync(userId, sessionId, day, scope == "plan", ct);
        return result.Succeeded ? Results.Ok(result.Value) : Failure(result);
    }

    private static async Task<IResult> UpdateSessionMinutesAsync(
        SessionMinutesRequest request, ClaimsPrincipal principal, ITrainingPlanService plans, CancellationToken ct)
    {
        if (UserId(principal) is not { } userId) return Results.Unauthorized();
        var result = await plans.UpdateSessionMinutesAsync(userId, request, ct);
        return result.Succeeded ? Results.Ok(result.Value) : Failure(result);
    }

    private static async Task<IResult> PreviewSessionMinutesAsync(
        SessionMinutesRequest request, ClaimsPrincipal principal, ITrainingPlanService plans, CancellationToken ct)
    {
        if (UserId(principal) is not { } userId) return Results.Unauthorized();
        var result = await plans.PreviewSessionMinutesAsync(userId, request, ct);
        return result.Succeeded ? Results.Ok(result.Value) : Failure(result);
    }

    private static async Task<IResult> PreviewTrainingDaysAsync(
        TrainingDaysRequest request, ClaimsPrincipal principal, ITrainingPlanService plans, CancellationToken ct)
    {
        if (UserId(principal) is not { } userId) return Results.Unauthorized();
        var result = await plans.PreviewTrainingDaysAsync(userId, request, ct);
        return result.Succeeded ? Results.Ok(result.Value) : Failure(result);
    }

    private static async Task<IResult> UpdateTrainingDaysAsync(
        TrainingDaysRequest request, ClaimsPrincipal principal, ITrainingPlanService plans, CancellationToken ct)
    {
        if (UserId(principal) is not { } userId) return Results.Unauthorized();
        var result = await plans.UpdateTrainingDaysAsync(userId, request, ct);
        return result.Succeeded ? Results.Ok(result.Value) : Failure(result);
    }

    private static async Task<IResult> ClearAdjustmentsAsync(ClaimsPrincipal principal, ITrainingPlanService plans, CancellationToken ct)
    {
        if (UserId(principal) is not { } userId) return Results.Unauthorized();
        var result = await plans.ClearAdjustmentsAsync(userId, ct);
        return result.Succeeded ? Results.NoContent() : Failure(result);
    }

    private static async Task<IResult> GetBlockSummariesAsync(ClaimsPrincipal principal, ITrainingPlanService plans, CancellationToken ct)
    {
        if (UserId(principal) is not { } userId) return Results.Unauthorized();
        return await plans.GetBlockSummariesAsync(userId, ct) is { } summaries ? Results.Ok(summaries) : NoPlan();
    }

    private static async Task<IResult> GetRecommendationsAsync(ClaimsPrincipal principal, ITrainingPlanService plans, CancellationToken ct)
    {
        if (UserId(principal) is not { } userId) return Results.Unauthorized();
        return await plans.GetRecommendationsAsync(userId, ct) is { } view ? Results.Ok(view) : NoPlan();
    }

    private static async Task<IResult> GetCurrentAsync(ClaimsPrincipal principal, ITrainingPlanService plans, CancellationToken ct)
    {
        if (UserId(principal) is not { } userId) return Results.Unauthorized();
        return await plans.GetCurrentAsync(userId, ct) is { } plan ? Results.Ok(plan) : NoPlan();
    }

    private static async Task<IResult> GetWeekAsync(ClaimsPrincipal principal, ITrainingPlanService plans, CancellationToken ct)
    {
        if (UserId(principal) is not { } userId) return Results.Unauthorized();
        return await plans.GetCurrentWeekAsync(userId, ct) is { } week ? Results.Ok(week) : NoPlan();
    }

    private static async Task<IResult> GetSessionAsync(Guid sessionId, ClaimsPrincipal principal, ITrainingPlanService plans, CancellationToken ct)
    {
        if (UserId(principal) is not { } userId) return Results.Unauthorized();
        var result = await plans.GetSessionAsync(userId, sessionId, ct);
        return result.Succeeded ? Results.Ok(result.Value) : Failure(result);
    }

    private static async Task<IResult> GetNextAsync(ClaimsPrincipal principal, ITrainingPlanService plans, CancellationToken ct)
    {
        if (UserId(principal) is not { } userId) return Results.Unauthorized();
        return await plans.GetNextAsync(userId, ct) is { } next ? Results.Ok(next) : NoPlan();
    }

    private static async Task<IResult> GetHistoryAsync(
        ClaimsPrincipal principal, ITrainingPlanService plans, CancellationToken ct, int take = 30)
    {
        if (UserId(principal) is not { } userId) return Results.Unauthorized();
        if (take is < 1 or > 100) return Results.ValidationProblem(new Dictionary<string, string[]> { ["take"] = ["Debe estar entre 1 y 100."] });
        return await plans.GetHistoryAsync(userId, take, ct) is { } items ? Results.Ok(items) : NoPlan();
    }

    private static async Task<IResult> GetAdaptationsAsync(
        ClaimsPrincipal principal, ITrainingPlanService plans, CancellationToken ct, int take = 30, string scope = "block")
    {
        if (UserId(principal) is not { } userId) return Results.Unauthorized();
        if (take is < 1 or > 100) return Results.ValidationProblem(new Dictionary<string, string[]> { ["take"] = ["Debe estar entre 1 y 100."] });
        if (!string.Equals(scope, "block", StringComparison.OrdinalIgnoreCase) && !string.Equals(scope, "plan", StringComparison.OrdinalIgnoreCase))
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["scope"] = ["Usa block o plan."] });
        return await plans.GetAdaptationsAsync(userId, take, string.Equals(scope, "plan", StringComparison.OrdinalIgnoreCase), ct) is { } history ? Results.Ok(history) : NoPlan();
    }

    private static async Task<IResult> GetVolumeDecisionsAsync(
        ClaimsPrincipal principal, ITrainingPlanService plans, CancellationToken ct, int take = 60)
    {
        if (UserId(principal) is not { } userId) return Results.Unauthorized();
        if (take is < 1 or > 200) return Results.ValidationProblem(new Dictionary<string, string[]> { ["take"] = ["Debe estar entre 1 y 200."] });
        return await plans.GetVolumeDecisionsAsync(userId, take, ct) is { } view ? Results.Ok(view) : NoPlan();
    }

    private static async Task<IResult> GetFrequencyAsync(ClaimsPrincipal principal, ITrainingPlanService plans, CancellationToken ct)
    {
        if (UserId(principal) is not { } userId) return Results.Unauthorized();
        return await plans.GetFrequencyAsync(userId, ct) is { } view ? Results.Ok(view) : NoPlan();
    }

    private static async Task<IResult> AcceptFrequencyAsync(Guid proposalId, ClaimsPrincipal principal, ITrainingPlanService plans, CancellationToken ct)
    {
        if (UserId(principal) is not { } userId) return Results.Unauthorized();
        var result = await plans.AcceptFrequencyProposalAsync(userId, proposalId, ct);
        return result.Succeeded ? Results.Ok(result.Value) : Failure(result);
    }

    private static async Task<IResult> DismissFrequencyAsync(Guid proposalId, ClaimsPrincipal principal, ITrainingPlanService plans, CancellationToken ct)
    {
        if (UserId(principal) is not { } userId) return Results.Unauthorized();
        var result = await plans.DismissFrequencyProposalAsync(userId, proposalId, ct);
        return result.Succeeded ? Results.Ok(result.Value) : Failure(result);
    }

    private static async Task<IResult> RevertFrequencyAsync(ClaimsPrincipal principal, ITrainingPlanService plans, CancellationToken ct)
    {
        if (UserId(principal) is not { } userId) return Results.Unauthorized();
        var result = await plans.RevertFrequencyAsync(userId, ct);
        return result.Succeeded ? Results.Ok(result.Value) : Failure(result);
    }

    private static async Task<IResult> GetLoadAsync(ClaimsPrincipal principal, ITrainingPlanService plans, CancellationToken ct)
    {
        if (UserId(principal) is not { } userId) return Results.Unauthorized();
        return await plans.GetLoadAsync(userId, ct) is { } load ? Results.Ok(load) : NoPlan();
    }

    private static async Task<IResult> GetBlockAsync(ClaimsPrincipal principal, ITrainingPlanService plans, CancellationToken ct)
    {
        if (UserId(principal) is not { } userId) return Results.Unauthorized();
        return await plans.GetCurrentBlockAsync(userId, ct) is { } block ? Results.Ok(block) : NoPlan();
    }

    private static async Task<IResult> GetProgressAsync(ClaimsPrincipal principal, ITrainingPlanService plans, CancellationToken ct)
    {
        if (UserId(principal) is not { } userId) return Results.Unauthorized();
        return Results.Ok(await plans.GetProgressAsync(userId, ct));
    }

    private static async Task<IResult> GetJournalAsync(
        ClaimsPrincipal principal, ITrainingPlanService plans, CancellationToken ct,
        int take = 20, string? cursor = null, DateOnly? from = null, DateOnly? to = null)
    {
        if (UserId(principal) is not { } userId) return Results.Unauthorized();
        return Results.Ok(await plans.GetJournalAsync(userId, take, cursor, from, to, ct));
    }

    private static async Task<IResult> GetJournalWorkoutAsync(Guid workoutId, ClaimsPrincipal principal, ITrainingPlanService plans, CancellationToken ct)
    {
        if (UserId(principal) is not { } userId) return Results.Unauthorized();
        // Someone else's workout is the same answer as one that does not exist.
        return await plans.GetJournalWorkoutAsync(userId, workoutId, ct) is { } workout ? Results.Ok(workout) : Results.NotFound();
    }

    private static async Task<IResult> GetPeriodStatsAsync(
        ClaimsPrincipal principal, ITrainingPlanService plans, CancellationToken ct, string period = "30d", DateOnly? anchor = null)
    {
        if (UserId(principal) is not { } userId) return Results.Unauthorized();
        return await plans.GetPeriodStatsAsync(userId, period, anchor, ct) is { } stats
            ? Results.Ok(stats)
            : Results.ValidationProblem(new Dictionary<string, string[]> { ["period"] = [$"Use one of: {string.Join(", ", PeriodWindow.Periods)}."] });
    }

    private static async Task<IResult> GetAchievementsAsync(ClaimsPrincipal principal, ITrainingPlanService plans, CancellationToken ct)
    {
        if (UserId(principal) is not { } userId) return Results.Unauthorized();
        return Results.Ok(await plans.GetAchievementsAsync(userId, ct));
    }

    private static async Task<IResult> RescheduleAsync(ClaimsPrincipal principal, ITrainingPlanService plans, CancellationToken ct)
    {
        if (UserId(principal) is not { } userId) return Results.Unauthorized();
        var result = await plans.RescheduleAsync(userId, ct);
        return result.Succeeded ? Results.Ok(result.Value) : Failure(result);
    }

    private static async Task<IResult> UpdateMusclePrioritiesAsync(
        UpdateMusclePrioritiesRequest request, ClaimsPrincipal principal, ITrainingPlanService plans, CancellationToken ct)
    {
        if (UserId(principal) is not { } userId) return Results.Unauthorized();
        var result = await plans.UpdateMusclePrioritiesAsync(userId, request.MusclePriorities, ct);
        return result.Succeeded ? Results.Ok(result.Value) : Failure(result);
    }

    private static async Task<IResult> UpdateLimitationsAsync(
        UpdateLimitationsRequest request, ClaimsPrincipal principal, ITrainingPlanService plans, CancellationToken ct)
    {
        if (UserId(principal) is not { } userId) return Results.Unauthorized();
        var result = await plans.UpdateLimitationsAsync(userId, request.Limitations, ct);
        return result.Succeeded ? Results.Ok(result.Value) : Failure(result);
    }

    private static async Task<IResult> SkipAsync(
        Guid sessionId, SkipSessionRequest request, ClaimsPrincipal principal, ITrainingPlanService plans, CancellationToken ct)
    {
        if (UserId(principal) is not { } userId) return Results.Unauthorized();
        var result = await plans.SkipSessionAsync(userId, sessionId, request.Reason, request.Notes, ct);
        return result.Succeeded ? Results.Ok(result.Value) : Failure(result);
    }

    private static async Task<IResult> ArchiveAsync(
        ArchivePlanRequest? request, ClaimsPrincipal principal, ITrainingPlanService plans, CancellationToken ct)
    {
        if (UserId(principal) is not { } userId) return Results.Unauthorized();
        PlanArchiveReason? reason = null;
        if (request?.Reason is { } code)
        {
            // Only the exact names: Enum.TryParse would also take numbers, other casings and comma-separated lists.
            if (!Enum.GetNames<PlanArchiveReason>().Contains(code, StringComparer.Ordinal))
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["reason"] = ["El motivo de archivado no es válido."] });
            reason = Enum.Parse<PlanArchiveReason>(code);
        }
        var result = await plans.ArchiveAsync(userId, reason, request?.PlanId, ct);
        return result.Succeeded ? Results.NoContent() : Failure(result);
    }

    private static async Task<IResult> LogAsync(
        Guid sessionId, LogSessionRequest request, ClaimsPrincipal principal, ITrainingPlanService plans, Trazo.Api.Support.IBackgroundWork background,
        Trazo.Infrastructure.Community.ICommunitySettings community, CancellationToken ct)
    {
        if (UserId(principal) is not { } userId) return Results.Unauthorized();
        var parsed = LogSessionValidator.Parse(request);
        if (!parsed.Succeeded) return Results.ValidationProblem(parsed.Errors.ToDictionary(p => p.Key, p => p.Value));
        var result = await plans.LogSessionAsync(userId, sessionId, parsed.Log!, ct);
        // Outside the training path: Community only looks, afterwards, at whether a group goal was reached.
        // With Community off nothing is queued, so logging a session starts no work beside the training path.
        if (result.Succeeded && !result.Value!.Replayed && (await community.GetAsync(ct)).Enabled)
            CommunityNotifier.AfterWorkout(background, userId);
        return result.Succeeded ? Results.Ok(result.Value) : Failure(result);
    }

    private static async Task<IResult> LoadRecommendationsAsync(ClaimsPrincipal principal, ITrainingPlanService plans, CancellationToken ct)
    {
        if (UserId(principal) is not { } userId) return Results.Unauthorized();
        return await plans.GetLoadRecommendationsAsync(userId, ct) is { } view
            ? Results.Ok(view)
            : Problem(StatusCodes.Status404NotFound, "No tienes un plan activo.", "no_active_plan");
    }

    private static async Task<IResult> AcceptLoadAsync(
        string recommendationId, AcceptLoadRequest request, ClaimsPrincipal principal, ITrainingPlanService plans, CancellationToken ct)
    {
        if (UserId(principal) is not { } userId) return Results.Unauthorized();
        var exercise = request.ExerciseId?.Trim().ToLowerInvariant();
        var errors = new Dictionary<string, string[]>();
        if (request.ClientRequestId is not { } key || key == Guid.Empty) errors["clientRequestId"] = ["Es obligatorio."];
        if (request.SessionId is null) errors["sessionId"] = ["Es obligatorio."];
        if (string.IsNullOrEmpty(exercise) || exercise.Length > 100) errors["exerciseId"] = ["Es obligatorio."];
        if (request.LoadKg is null) errors["loadKg"] = ["Es obligatorio."];
        if (recommendationId.Length > 64) errors["recommendationId"] = ["No es válido."];
        if (errors.Count > 0) return Results.ValidationProblem(errors);
        var result = await plans.AcceptLoadRecommendationAsync(
            userId, recommendationId, request.ClientRequestId!.Value, request.SessionId!.Value, exercise!, request.LoadKg!.Value, ct);
        return result.Succeeded ? Results.Ok(result.Value) : Failure(result);
    }

    private static async Task<IResult> DismissLoadAsync(
        string recommendationId, DismissLoadRequest request, ClaimsPrincipal principal, ITrainingPlanService plans, CancellationToken ct)
    {
        if (UserId(principal) is not { } userId) return Results.Unauthorized();
        var exercise = request.ExerciseId?.Trim().ToLowerInvariant();
        if (request.SessionId is not { } sessionId || string.IsNullOrEmpty(exercise) || exercise.Length > 100 || recommendationId.Length > 64)
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["sessionId"] = ["La sesión y el ejercicio son obligatorios."] });
        var result = await plans.DismissLoadRecommendationAsync(userId, recommendationId, sessionId, exercise, ct);
        return result.Succeeded ? Results.NoContent() : Failure(result);
    }

    private static async Task<IResult> UndoLogAsync(
        Guid sessionId, ClaimsPrincipal principal, ITrainingPlanService plans, CancellationToken ct)
    {
        if (UserId(principal) is not { } userId) return Results.Unauthorized();
        var result = await plans.UndoLogAsync(userId, sessionId, ct);
        return result.Succeeded ? Results.Ok(result.Value) : Failure(result);
    }

    private static async Task<IResult> PainHoldsAsync(ClaimsPrincipal principal, ITrainingPlanService plans, CancellationToken ct) =>
        UserId(principal) is { } userId ? Results.Ok(await plans.GetPainHoldsAsync(userId, ct)) : Results.Unauthorized();

    private static async Task<IResult> ResolvePainHoldAsync(
        Guid holdId, ClaimsPrincipal principal, ITrainingPlanService plans, CancellationToken ct)
    {
        if (UserId(principal) is not { } userId) return Results.Unauthorized();
        return await plans.ResolvePainHoldAsync(userId, holdId, ct) ? Results.NoContent() : Results.NotFound();
    }

    private static async Task<IResult> AlternativesAsync(
        Guid sessionId, string exerciseId, ClaimsPrincipal principal, ITrainingPlanService plans, CancellationToken ct, int limit = 5)
    {
        if (UserId(principal) is not { } userId) return Results.Unauthorized();
        if (limit is < 1 or > 10) return Results.ValidationProblem(new Dictionary<string, string[]> { ["limit"] = ["Debe estar entre 1 y 10."] });
        var result = await plans.GetAlternativesAsync(userId, sessionId, exerciseId.Trim().ToLowerInvariant(), limit, ct);
        return result.Succeeded ? Results.Ok(result.Value) : Failure(result);
    }

    private static async Task<IResult> ExplanationAsync(
        Guid sessionId, string exerciseId, ClaimsPrincipal principal, ITrainingPlanService plans, CancellationToken ct)
    {
        if (UserId(principal) is not { } userId) return Results.Unauthorized();
        var result = await plans.GetExplanationAsync(userId, sessionId, exerciseId.Trim().ToLowerInvariant(), ct);
        return result.Succeeded ? Results.Ok(result.Value) : Failure(result);
    }

    private static async Task<IResult> RealizationAsync(Guid sessionId, ClaimsPrincipal principal, ITrainingPlanService plans, CancellationToken ct)
    {
        if (UserId(principal) is not { } userId) return Results.Unauthorized();
        var result = await plans.GetRealizationAsync(userId, sessionId, ct);
        return result.Succeeded ? Results.Ok(result.Value) : Failure(result);
    }

    private static async Task<IResult> SwapAsync(
        Guid sessionId, string exerciseId, SwapRequest request, ClaimsPrincipal principal, ITrainingPlanService plans, CancellationToken ct)
    {
        if (UserId(principal) is not { } userId) return Results.Unauthorized();
        var replacement = request.ReplacementExerciseId?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(replacement) || replacement.Length > 100)
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["replacementExerciseId"] = ["El ejercicio de sustitución es obligatorio."] });
        var result = await plans.SwapExerciseAsync(userId, sessionId, exerciseId.Trim().ToLowerInvariant(), replacement,
            request.ApplyToRemainingBlock ?? false, ct);
        return result.Succeeded ? Results.Ok(result.Value) : Failure(result);
    }

    private static async Task<IResult> AddExerciseAsync(
        Guid sessionId, AddExerciseRequest request, ClaimsPrincipal principal, ITrainingPlanService plans, CancellationToken ct)
    {
        if (UserId(principal) is not { } userId) return Results.Unauthorized();
        var id = request.ExerciseId?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(id) || id.Length > 100)
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["exerciseId"] = ["El ejercicio es obligatorio."] });
        var result = await plans.AddExerciseAsync(userId, sessionId, request with { ExerciseId = id }, ct);
        return result.Succeeded ? Results.Ok(result.Value) : Failure(result);
    }

    private static IResult NoPlan() => Problem(StatusCodes.Status404NotFound, "No tienes un plan activo.", "no_active_plan");

    private static IResult Problem(int status, string detail, string code, IDictionary<string, string[]>? errors = null) =>
        Results.Problem(statusCode: status, title: code, detail: detail,
            extensions: errors is null ? null : new Dictionary<string, object?> { ["errors"] = errors });

    private static IResult Failure<T>(PlanResult<T> result)
    {
        var errors = result.Errors?.ToDictionary(p => p.Key, p => p.Value);
        return result.Failure switch
        {
            PlanFailure.NoActivePlan => Problem(StatusCodes.Status404NotFound, result.Message!, "no_active_plan"),
            PlanFailure.SessionNotFound => Problem(StatusCodes.Status404NotFound, result.Message!, "session_not_found"),
            PlanFailure.PremiumRequired => Problem(StatusCodes.Status402PaymentRequired, result.Message!, "premium_required"),
            PlanFailure.ActivePlanExists => Problem(StatusCodes.Status409Conflict, result.Message!, "active_plan_exists"),
            PlanFailure.AlreadyLogged => Problem(StatusCodes.Status409Conflict, result.Message!, "session_already_logged"),
            PlanFailure.RequestIdReused => Problem(StatusCodes.Status409Conflict, result.Message!, "request_id_reused"),
            PlanFailure.RecommendationOutdated => Problem(StatusCodes.Status409Conflict, result.Message!, "recommendation_outdated"),
            PlanFailure.UndoNotAllowed => Problem(StatusCodes.Status409Conflict, result.Message!, "log_not_undoable"),
            PlanFailure.SessionOutOfWindow => Problem(StatusCodes.Status409Conflict, result.Message!, "session_out_of_window"),
            PlanFailure.ConcurrentModification => Problem(StatusCodes.Status409Conflict, result.Message!, ConcurrentModificationCode),
            PlanFailure.AppUpdateRequired => Problem(StatusCodes.Status409Conflict, result.Message!, "app_update_required"),
            PlanFailure.HealthConsentRequired => Problem(StatusCodes.Status403Forbidden, result.Message!, "health_consent_required"),
            PlanFailure.GenerationFailed => Problem(StatusCodes.Status422UnprocessableEntity, result.Message!, "plan_generation_failed", errors),
            PlanFailure.ExerciseNotInSession when errors is not null => Problem(StatusCodes.Status400BadRequest, result.Message!, "invalid_log", errors),
            PlanFailure.ExerciseNotInSession => Problem(StatusCodes.Status404NotFound, result.Message!, "exercise_not_in_session"),
            PlanFailure.InvalidRequest => Problem(StatusCodes.Status400BadRequest, result.Message!, "invalid_request", errors),
            _ => Problem(StatusCodes.Status400BadRequest, result.Message ?? "No se pudo completar la operación.", "not_allowed", errors)
        };
    }
}
