using System.Security.Cryptography;
using System.Text.Json.Nodes;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Trazo.Application.Localization;
using Trazo.Application.Planning;
using Trazo.Application.Planning.Longitudinal;
using Trazo.Application.Planning.Frequency;
using Trazo.Domain.Planning;
using Trazo.Infrastructure.Persistence;
using Trazo.Infrastructure.Billing;
using Trazo.Training;

namespace Trazo.Infrastructure.Planning;

public interface ITrainingPlanService
{
    Task<PlanOptions> GetOptionsAsync(CancellationToken ct);
    /// <summary>The current date in the time zone of the user (request header, profile or Europe/Madrid).</summary>
    Task<DateOnly> TodayAsync(Guid userId, CancellationToken ct);
    /// <param name="name">The name the plan takes instead of the generic one (a prebuilt program); a text of the catalog.</param>
    Task<PlanResult<PlanView>> CreateAsync(Guid userId, PlanProfile profile, int? seed, CancellationToken ct, string? name = null);
    Task<IReadOnlyList<ProgramView>> GetProgramsAsync(Guid userId, CancellationToken ct);
    /// <summary>A program as it would look for the equipment and limitations given: nothing is stored.</summary>
    Task<PlanResult<ProgramSheetView>> GetProgramSheetAsync(Guid userId, string programId, PlanProfileInput own, CancellationToken ct);
    /// <summary>Creates a plan written by the user (free): their routines repeated every week, no engine involved.</summary>
    Task<PlanResult<PlanView>> CreateManualAsync(Guid userId, ManualPlan manual, CancellationToken ct);
    Task<PlanResult<PlanView>> UpdateManualAsync(Guid userId, ManualPlan manual, CancellationToken ct);
    Task<PlanView?> GetCurrentAsync(Guid userId, CancellationToken ct);
    Task<WeekView?> GetCurrentWeekAsync(Guid userId, CancellationToken ct);
    /// <summary>Deletes the last registered workout and takes back what it changed in the pending sessions.</summary>
    Task<PlanResult<SessionView>> UndoLogAsync(Guid userId, Guid sessionId, CancellationToken ct);
    /// <summary>What pain is holding back now.</summary>
    Task<IReadOnlyList<PainHoldView>> GetPainHoldsAsync(Guid userId, CancellationToken ct);
    /// <summary>The person confirms that one pain is gone; false when the hold is not theirs.</summary>
    Task<bool> ResolvePainHoldAsync(Guid userId, Guid holdId, CancellationToken ct);
    Task<PlanResult<LogResult>> LogSessionAsync(Guid userId, Guid sessionId, ParsedLog log, CancellationToken ct);
    /// <summary>What the progression proposes to change in the loads of a plan the user wrote (Premium). Null without an active plan.</summary>
    Task<LoadRecommendationsView?> GetLoadRecommendationsAsync(Guid userId, CancellationToken ct);
    /// <summary>Writes the accepted load into the next pending session of the exercise, if the recommendation still holds.</summary>
    Task<PlanResult<LoadAcceptedView>> AcceptLoadRecommendationAsync(
        Guid userId, string recommendationId, Guid clientRequestId, Guid sessionId, string exerciseId, decimal loadKg, CancellationToken ct);
    /// <summary>Not now: that recommendation is not offered again until the data behind it change.</summary>
    Task<PlanResult<bool>> DismissLoadRecommendationAsync(Guid userId, string recommendationId, Guid sessionId, string exerciseId, CancellationToken ct);
    Task<PlanResult<AlternativesResult>> GetAlternativesAsync(Guid userId, Guid sessionId, string exerciseId, int limit, CancellationToken ct);
    /// <summary>Why the exercise stands in the session, from the decisions stored for it (Premium; a lapsed Premium keeps reading what was recorded; a manual plan has none).</summary>
    Task<PlanResult<ExplanationResult>> GetExplanationAsync(Guid userId, Guid sessionId, string exerciseId, CancellationToken ct);
    /// <summary>What a logged session really was against its prescription: sets prescribed, sets done, gap. Sets only; not muscle volume, not tonnage. A session without a log has none.</summary>
    Task<PlanResult<SessionRealization>> GetRealizationAsync(Guid userId, Guid sessionId, CancellationToken ct);
    Task<PlanResult<SessionView>> AddExerciseAsync(Guid userId, Guid sessionId, AddExerciseRequest request, CancellationToken ct);
    Task<PlanResult<SessionView>> SwapExerciseAsync(Guid userId, Guid sessionId, string exerciseId, string replacementId, bool applyToRemainingBlock, CancellationToken ct);
    Task<BlockView?> GetCurrentBlockAsync(Guid userId, CancellationToken ct);
    /// <summary>Any session of the user, from the active plan or an archived one, with its log. Read-only.</summary>
    Task<PlanResult<SessionView>> GetSessionAsync(Guid userId, Guid sessionId, CancellationToken ct);
    /// <summary>The session to do next (by program order, whatever the date), with where it sits and whether the muscles are recovered.</summary>
    Task<NextSessionView?> GetNextAsync(Guid userId, CancellationToken ct);
    /// <summary>Moves the pending program of a calendar plan forward, by whole weeks, so its first pending week is the current one.</summary>
    Task<PlanResult<RescheduleResult>> RescheduleAsync(Guid userId, CancellationToken ct);
    /// <summary>Replaces the muscle priorities of the generated plan. They shape the blocks generated from now on; a block that already exists is not rewritten.</summary>
    Task<PlanResult<PlanView>> UpdateMusclePrioritiesAsync(Guid userId, IReadOnlyDictionary<string, string>? priorities, CancellationToken ct);
    /// <summary>Replaces the body areas the user cannot load (an injury outside a session, or its recovery) and swaps what they rule out from the pending sessions (Premium).</summary>
    Task<PlanResult<PlanView>> UpdateLimitationsAsync(Guid userId, IReadOnlyList<string>? limitations, CancellationToken ct);
    /// <summary>Omits a pending session on purpose: resolved without being training, no progression, no volume adaptation unless the reason is physical (Premium).</summary>
    Task<PlanResult<SkipResult>> SkipSessionAsync(Guid userId, Guid sessionId, string? reason, string? notes, CancellationToken ct);
    Task<IReadOnlyList<HistoryItem>?> GetHistoryAsync(Guid userId, int take, CancellationToken ct);
    /// <summary>The active plan's adjustment history, newest first; by default only the block in progress, or every block when <paramref name="wholePlan"/> is true.</summary>
    Task<AdaptationHistoryView?> GetAdaptationsAsync(Guid userId, int take, bool wholePlan, CancellationToken ct);
    /// <summary>The volume decisions longitudinal learning made for the blocks of the active plan, newest block first, with the reason of each.</summary>
    Task<VolumeDecisionsView?> GetVolumeDecisionsAsync(Guid userId, int take, CancellationToken ct);
    /// <summary>The user's real pace against the plan, the pending reorganisation proposal (created here when the change is persistent) and the history.</summary>
    Task<FrequencyOverviewView?> GetFrequencyAsync(Guid userId, CancellationToken ct);
    /// <summary>Keeps the pending frequency proposal in line with the user's real pace. A write: it runs when a workout is registered and never from a read.</summary>
    Task RefreshFrequencyProposalAsync(Guid userId, CancellationToken ct);
    Task<PlanResult<FrequencyOverviewView>> AcceptFrequencyProposalAsync(Guid userId, Guid proposalId, CancellationToken ct);
    Task<PlanResult<FrequencyOverviewView>> DismissFrequencyProposalAsync(Guid userId, Guid proposalId, CancellationToken ct);
    /// <summary>Goes back to the days before the last accepted reorganisation. Kept as a record; nothing is deleted.</summary>
    Task<PlanResult<FrequencyOverviewView>> RevertFrequencyAsync(Guid userId, CancellationToken ct);
    Task<PlanLoadView?> GetLoadAsync(Guid userId, CancellationToken ct);
    Task<ProgressView> GetProgressAsync(Guid userId, CancellationToken ct);
    Task<JournalView> GetJournalAsync(Guid userId, int take, string? cursor, DateOnly? from, DateOnly? to, CancellationToken ct);
    Task<JournalDetailView?> GetJournalWorkoutAsync(Guid userId, Guid workoutId, CancellationToken ct);
    Task<AchievementsView> GetAchievementsAsync(Guid userId, CancellationToken ct);
    /// <returns>Null for an unknown period.</returns>
    Task<PeriodStatsView?> GetPeriodStatsAsync(Guid userId, string period, DateOnly? anchor, CancellationToken ct);
    /// <summary>What is worth reviewing in the active plan, with its reason and confidence; nothing is applied (Premium).</summary>
    Task<RecommendationsView?> GetRecommendationsAsync(Guid userId, CancellationToken ct);
    /// <summary>Each block of the active plan already begun: prescribed against done, and the exercises it shares with the previous one.</summary>
    Task<BlockSummariesView?> GetBlockSummariesAsync(Guid userId, CancellationToken ct);
    /// <summary>
    /// Closes the active plan. With <paramref name="planId"/> it closes only that one, and answers a conflict when another is active.
    /// <paramref name="reason"/> is stored only if the user has the research consent in force.
    /// </summary>
    Task<PlanResult<Guid>> ArchiveAsync(Guid userId, PlanArchiveReason? reason, Guid? planId, CancellationToken ct);
    /// <summary>Rewrites a pending session of a generated plan with the user's choice; <paramref name="fromNowOn"/> keeps it for later weeks and blocks (Premium).</summary>
    Task<PlanResult<SessionView>> EditSessionAsync(Guid userId, Guid sessionId, ManualDay wanted, bool fromNowOn, CancellationToken ct);
    /// <summary>Changes the time per session of a generated plan, from the next block on (Premium).</summary>
    Task<PlanResult<PlanView>> UpdateSessionMinutesAsync(Guid userId, SessionMinutesRequest request, CancellationToken ct);
    Task<PlanResult<SessionMinutesPreview>> PreviewSessionMinutesAsync(Guid userId, SessionMinutesRequest request, CancellationToken ct);
    /// <summary>What changing the training days (and split) of a generated calendar plan would do. Nothing is stored (Premium).</summary>
    Task<PlanResult<TrainingDaysPreview>> PreviewTrainingDaysAsync(Guid userId, TrainingDaysRequest request, CancellationToken ct);
    /// <summary>Changes the training days (and split) from next week on: the pending sessions from then are generated again (Premium).</summary>
    Task<PlanResult<PlanView>> UpdateTrainingDaysAsync(Guid userId, TrainingDaysRequest request, CancellationToken ct);
    /// <summary>The first week a profile would give, without storing anything. Creating with the returned seed gives that same week.</summary>
    Task<PlanResult<PlanPreview>> PreviewAsync(Guid userId, PlanProfile profile, int? seed, CancellationToken ct);
    /// <summary>Forgets the user's lasting changes: later blocks are the engine's proposal again.</summary>
    Task<PlanResult<bool>> ClearAdjustmentsAsync(Guid userId, CancellationToken ct);
}

/// <summary>
/// Orchestrates the planning engine against the database. A plan stores its profile and macrocycle phases; sessions are
/// generated one block at a time, when that block's first period is needed. This lets each future block use the user's real
/// training history without pre-generating the whole macrocycle. A period is a calendar week in calendar mode and a group
/// of consecutive sessions in sequence mode. Every method is scoped to the supplied user and their active plan.
/// </summary>
public sealed partial class TrainingPlanService(TrazoDbContext db, TimeProvider clock, IUserTimeZone zones, ISubscriptionService subscriptions, RequestLanguage language, ClientCapabilities client, ILoadAvailabilitySource loadSource, Trazo.Infrastructure.EngineConfig.EngineConfigService engineConfig, ILogger<TrainingPlanService>? logger = null) : ITrainingPlanService
{
    public const string LockedMessage = "Este plan se generó automáticamente: para usarlo necesitas Premium.";
    /// <summary>
    /// What a person without Premium is told about the help she does not have. No plan the user wrote is changed by the engine, so it
    /// says what Premium adds (advanced recommendations) and that they are only applied when accepted. The app shows the same words.
    /// </summary>
    public const string AdaptationLockedMessage =
        "Tu plan manual sigue bajo tu control. Premium ofrece recomendaciones avanzadas, que solo se aplican si tú las aceptas.";

    public const string Disclaimer =
        "Plan generado automáticamente a partir de tu perfil. No es consejo médico ni sustituye a un profesional: " +
        "si notas dolor, detén el ejercicio y consulta a un especialista.";

    public const string ManualDisclaimer =
        "Plan creado por ti. TRAZO no modifica este plan por su cuenta: tú decides las cargas, las series y los descansos. " +
        "No es consejo médico: si notas dolor, detén el ejercicio y consulta a un especialista.";

    private const int FutureToleranceMinutes = 5;
    private const int RecentLogsForHistory = 60;
    private const int LoadReferenceLogs = 40;
    /// <summary><c>suggestionBasis</c> of an exercise last done too long ago to propose a load (see <see cref="StaleHistory"/>).</summary>
    private const string RecalibrateBasis = "recalibrate";
    private const string EmptySessionMessage =
        "Esta sesión se ha quedado sin ejercicios. Añade alguno o sáltala.";
    // A repetition range last trained longer than this before the last session of the exercise keeps no pending load change.
    private const int EarnedLoadRangeAgeDays = 14;
    // After a break longer than this a pending load change is dropped: the new block estimates from the last load lifted.
    private const int EarnedLoadMaximumAgeDays = 28;
    /// <summary>Exposures of an exercise whose pain blocks increases (the window <see cref="AdaptationPlanner"/> uses).</summary>
    private const int PainExposureWindow = IncreaseGuard.ExerciseWindow;
    /// <summary>Sessions in which a pain report blocks every automatic increase (the window of <c>TrainingAdaptationPolicy.Evaluate</c>).</summary>
    private const int PainSessionWindow = IncreaseGuard.SessionPainWindow;
    private const int MaximumFutureSessionsToAdapt = TrainingAutoAdaptationPolicy.MaximumFutureSessions;

    // "Today" follows the user's time zone, not the server's. It is resolved once per request by the methods that take a
    // user id (UseUserClockAsync); a service that has not resolved it yet falls back to UTC.
    private DateOnly? _today;
    private DateOnly Today => _today ?? DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);

    private async Task UseUserClockAsync(Guid userId, CancellationToken ct)
    {
        var zone = await zones.ResolveAsync(userId, ct);
        _today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), zone).DateTime);
        // Exercise names are stored in Spanish in the prescription; in any other language they are read from the catalog, once per request.
        if (Lang != AppLanguage.Es && _names is null) _names = await ExerciseNamesAsync(ct);
        await EnsureLoadModesAsync(ct);
    }

    private Dictionary<string, string>? _loadModes;
    private Dictionary<string, int?>? _dumbbellCounts;
    private HashSet<string>? _oneSided;

    /// <summary>What the weight of a set means, once per request: the prescription does not store it, the catalog does.</summary>
    private async Task EnsureLoadModesAsync(CancellationToken ct)
    {
        if (_loadModes is not null && _dumbbellCounts is not null && _oneSided is not null) return;
        var rows = await db.ExerciseCatalog.AsNoTracking().Select(e => new { e.Id, e.LoadMode, e.DumbbellCount, e.IsUnilateral }).ToListAsync(ct);
        _oneSided = rows.Where(e => e.IsUnilateral).Select(e => e.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        _loadModes = rows.ToDictionary(e => e.Id, e => e.LoadMode, StringComparer.OrdinalIgnoreCase);
        _dumbbellCounts = rows.ToDictionary(e => e.Id, e => e.DumbbellCount, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Whether the exercise is done one side at a time: the app then asks for the repetitions of ONE side (docs/dumbbell-load-convention.md).</summary>
    private bool IsOneSided(string exerciseId) => _oneSided is not null && _oneSided.Contains(exerciseId);

    /// <summary>The dumbbells that carry one set of an exercise (docs/dumbbell-load-convention.md); null when it is not a dumbbell exercise or is not classified.</summary>
    private int? DumbbellCountOf(string exerciseId) =>
        _dumbbellCounts is not null && _dumbbellCounts.TryGetValue(exerciseId, out var count) ? count : null;

    /// <summary>The load mode of an exercise (External when the catalog does not know it, as for a custom one).</summary>
    private string LoadModeOf(string exerciseId) =>
        _loadModes is not null && _loadModes.TryGetValue(exerciseId, out var mode) ? mode : nameof(TrainingLoadMode.External);

    /// <summary>The names of the catalog in the request's language, in English where there is no translation.</summary>
    private async Task<Dictionary<string, string>> ExerciseNamesAsync(CancellationToken ct)
    {
        var names = (await db.ExerciseCatalog.AsNoTracking().Select(e => new { e.Id, e.NameEn }).ToListAsync(ct))
            .Where(e => !string.IsNullOrWhiteSpace(e.NameEn)).ToDictionary(e => e.Id, e => e.NameEn, StringComparer.OrdinalIgnoreCase);
        if (Lang == AppLanguage.En) return names;
        var code = Lang.Code();
        var translated = await db.ExerciseCatalogTranslations.AsNoTracking()
            .Where(t => t.LanguageCode == code && t.Status == "published" && t.Name != null)
            .Select(t => new { t.ExerciseId, t.Name }).ToListAsync(ct);
        foreach (var t in translated) names[t.ExerciseId] = t.Name!;
        return names;
    }

    // ---------------------------------------------------------------- language

    private AppLanguage Lang => language.Current;
    private Dictionary<string, string>? _names;
    /// <summary>Titles, phases and objectives of a GENERATED plan are the engine's texts; in a manual plan they are the user's own words.</summary>
    private bool _generatedPlan = true;

    private string T(string text) => Localizer.Translate(text, Lang) ?? text;
    private string? Tn(string? text) => Localizer.Translate(text, Lang);
    private string TitleOf(string title) => _generatedPlan ? T(title) : title;
    private string NameOf(string exerciseId, string fallback) =>
        _names is not null && _names.TryGetValue(exerciseId, out var name) ? name : fallback;

    /// <summary>Said instead of an identifier when nothing knows the name of an exercise any more.</summary>
    private const string UnknownExerciseName = "Un ejercicio que ya no está en el catálogo";

    /// <summary>The names of the exercises the notes are about: the engine writes them as "identifier: text".</summary>
    private async Task<Dictionary<string, string>> NoteNamesAsync(
        IEnumerable<string> notes, IEnumerable<TrainingExercisePrescription> prescribed, CancellationToken ct)
    {
        var ids = notes.Select(n => ExerciseNote().Match(n)).Where(m => m.Success).Select(m => m.Groups["id"].Value).Distinct().ToList();
        if (ids.Count == 0) return [];
        var catalog = await db.ExerciseCatalog.AsNoTracking().Where(e => ids.Contains(e.Id))
            .ToDictionaryAsync(e => e.Id, e => e.NameEs, StringComparer.OrdinalIgnoreCase, ct);
        return ids.ToDictionary(id => id, id => NameOf(id,
            prescribed.FirstOrDefault(e => string.Equals(e.ExerciseId, id, StringComparison.OrdinalIgnoreCase))?.ExerciseNameSnapshot
                is { Length: > 0 } written ? written
            : catalog.TryGetValue(id, out var name) && !string.IsNullOrWhiteSpace(name) ? name : T(UnknownExerciseName)), StringComparer.Ordinal);
    }

    private string Note(string note, IReadOnlyDictionary<string, string> names) =>
        ExerciseNote().Match(note) is { Success: true } m && names.TryGetValue(m.Groups["id"].Value, out var name)
            ? $"{name}: {T(m.Groups["text"].Value)}"
            : T(note);

    // An exercise identifier starts in lower case; a muscle ("Chest: ...") or any other word before a colon is not one.
    [System.Text.RegularExpressions.GeneratedRegex(@"^(?<id>[a-z0-9][^\s:]*): (?<text>.+)$", System.Text.RegularExpressions.RegexOptions.Singleline)]
    internal static partial System.Text.RegularExpressions.Regex ExerciseNote();

    private AdaptationReport Localized(AdaptationReport r, IReadOnlyDictionary<string, string> noteNames) => Lang == AppLanguage.Es
        ? r with { Notes = r.Notes.Select(n => Note(n, noteNames)).ToList() }
        : r with
    {
        Exercises = r.Exercises.Select(e => e with { Explanation = T(e.Explanation) }).ToList(),
        SessionExplanation = T(r.SessionExplanation),
        Applied = r.Applied.Select(a => a with { Explanation = T(a.Explanation) }).ToList(),
        Notes = r.Notes.Select(n => Note(n, noteNames)).ToList()
    };

    public async Task<DateOnly> TodayAsync(Guid userId, CancellationToken ct)
    {
        await UseUserClockAsync(userId, ct);
        return Today;
    }

    // ---------------------------------------------------------------- options

    /// <summary>Weeks start on Monday (ISO 8601), the convention for the Spanish audience. The ids never change.</summary>
    private static readonly IReadOnlyList<DayOption> WeekDays =
    [
        new("Monday", 1, "Lunes", "L"), new("Tuesday", 2, "Martes", "M"), new("Wednesday", 3, "Miércoles", "X"),
        new("Thursday", 4, "Jueves", "J"), new("Friday", 5, "Viernes", "V"), new("Saturday", 6, "Sábado", "S"),
        new("Sunday", 7, "Domingo", "D")
    ];

    private static readonly IReadOnlyList<DayOption> WeekDaysEn =
    [
        new("Monday", 1, "Monday", "M"), new("Tuesday", 2, "Tuesday", "T"), new("Wednesday", 3, "Wednesday", "W"),
        new("Thursday", 4, "Thursday", "T"), new("Friday", 5, "Friday", "F"), new("Saturday", 6, "Saturday", "S"),
        new("Sunday", 7, "Sunday", "S")
    ];

    private static IReadOnlyList<DayOption> WeekDaysIn(AppLanguage language) => language switch
    {
        AppLanguage.Es => WeekDays,
        AppLanguage.En => WeekDaysEn,
        _ => WeekDaysEn.Select((day, i) =>
        {
            var name = Localizer.Translate(WeekDays[i].Label.ToLowerInvariant(), language)!;
            name = char.ToUpperInvariant(name[0]) + name[1..];
            return day with { Label = name, ShortLabel = ServerTranslations.For(language).GetValueOrDefault("@short:" + day.Id) ?? name[..1] };
        }).ToList()
    };

    /// <summary>
    /// The splits offered to choose from. The hybrid one comes with its prebuilt program: an app published before it would
    /// show it as an unnamed option.
    /// </summary>
    private static readonly TrainingProgramSplit[] OfferedSplits =
        Enum.GetValues<TrainingProgramSplit>().Where(s => s != TrainingProgramSplit.Hybrid).ToArray();

    public async Task<PlanOptions> GetOptionsAsync(CancellationToken ct)
    {
        // RequiredEquipment is the single source of truth for the generator selector.
        // The legacy Equipment field is descriptive metadata and must never expose generic or stale options.
        var equipment = (await db.ExerciseCatalog.AsNoTracking().Where(e => e.IsActive).Select(e => e.RequiredEquipment).ToListAsync(ct))
            .SelectMany(list => list).Select(PlanProfileParser.NormalizeToken).Where(token => token.Length > 0)
            .Where(token => !string.Equals(token, "machine", StringComparison.OrdinalIgnoreCase))
            .Distinct().OrderBy(token => token, StringComparer.Ordinal).ToArray();
        return new PlanOptions(
            Names<TrainingGoal>(), Names<TrainingExperience>(), OfferedSplits.Select(s => s.ToString()).ToArray(),
            WeekDays.Select(d => d.Id).ToArray(), LimitationRules.Areas, equipment,
            2, 6, 35, 180, PlanProfileParser.MinimumTotalWeeks, PlanProfileParser.MaximumTotalWeeks, PlanProfileParser.DefaultTotalWeeks,
            WeekDaysIn(Lang), nameof(DayOfWeek.Monday), UserTimeZone.DefaultId, Names<PlanSchedulingMode>(),
            PlanProfileParser.MinimumSessionsPerPeriod, PlanProfileParser.MaximumSessionsPerPeriod,
            OfferedSplits.Select(split => new SplitSupportOption(
                split.ToString(),
                Enumerable.Range(2, 5).Where(days => TrainingSessionRotation.IsSupportedWeekly(split, days)).ToArray(),
                Enumerable.Range(TrainingSessionRotation.MinimumSessionsPerPeriod, TrainingSessionRotation.MaximumSessionsPerPeriod)
                    .Where(sessions => TrainingSessionRotation.IsSupportedSequence(split, sessions)).ToArray())).ToArray(),
            new PreparationOptions(
                Names<TrainingReadiness>(), PreparationPhase.MinimumWeeks, PreparationPhase.MaximumWeeks, PreparationPhase.NewWeeks,
                PreparationPhase.ReturningShortBreakWeeks, PreparationPhase.ReturningLongBreakWeeks, PreparationPhase.LongBreakMonths,
                PreparationPhase.MinimumWeeksAfter),
            new PriorityLiftOptions(
                TrainingLiftPriorities.Eligible.Select(f => f.ToString()).ToArray(), TrainingLiftPriorities.MaximumFamilies,
                Enum.GetValues<TrainingGoal>().Where(TrainingLiftPriorities.Allows).Select(g => g.ToString()).ToArray()));
    }

    private static string[] Names<T>() where T : struct, Enum => Enum.GetNames<T>();

    // ---------------------------------------------------------------- create

    private const string HealthConsentMessage = "Para anotar lesiones o enfermedades necesitas dar tu consentimiento para datos de salud. Actualiza la app si no te lo pide.";
    private const string HealthWithheldMessage = "El entrenamiento se ha guardado sin el dolor ni la enfermedad porque falta tu consentimiento para datos de salud, y no se ha ajustado nada con él.";

    private Task<bool> HasHealthConsentAsync(Guid userId, CancellationToken ct) =>
        db.Users.AsNoTracking().AnyAsync(u => u.Id == userId && u.HealthConsentAt != null, ct);

    public async Task<PlanResult<PlanView>> CreateAsync(Guid userId, PlanProfile profile, int? seed, CancellationToken ct, string? name = null)
    {
        var built = await BuildAsync(userId, profile, seed, ct, name);
        if (built.Plan is not { } plan) return built.Refused!;
        // The engine's own reasons for the first block are saved with it, in the same save: both exist or neither does.
        db.PlanEngineFacts.AddRange(built.Facts!);
        db.TrainingPlans.Add(plan);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
            // The partial unique index stopped a concurrent creation; any other failure is a real error.
            if (!await db.TrainingPlans.AsNoTracking().AnyAsync(p => p.UserId == userId && p.Status == TrainingPlanStatus.Active, ct)) throw;
            return PlanResult<PlanView>.Fail(PlanFailure.ActivePlanExists, "Ya tienes un plan activo. Archívalo antes de crear otro.");
        }
        var calendar = profile.SchedulingMode == PlanSchedulingMode.Calendar;
        return PlanResult<PlanView>.Ok(ToView(plan, calendar ? PlanSchedule.Position(plan.StartDate, plan.TotalWeeks, Today) : new PlanPosition(PlanTimeline.InProgress, 1))
            with { Notices = await NoticesAsync(plan, ct) });
    }

    public async Task<PlanResult<PlanPreview>> PreviewAsync(Guid userId, PlanProfile profile, int? seed, CancellationToken ct)
    {
        var built = await BuildAsync(userId, profile, seed, ct, null);
        if (built.Plan is not { } plan)
            return PlanResult<PlanPreview>.Fail(built.Refused!.Failure, built.Refused.Message!, built.Refused.Errors);
        var sessions = plan.Mesocycles.SelectMany(m => m.Sessions).Where(s => s.WeekNumber == 1).OrderBy(s => s.SequenceIndex)
            .Select(s => ToSessionView(s, null))
            .Select(s => new PreviewSession(s.Title, s.Date, s.Day, s.EstimatedDurationMinutes,
                s.Exercises.Select(e => new PreviewExercise(e.ExerciseId, e.Name, e.Sets, e.MinRepetitions, e.MaxRepetitions)).ToList()))
            .ToList();
        return PlanResult<PlanPreview>.Ok(new PlanPreview(plan.Seed, sessions, await NoticesAsync(plan, ct)));
    }

    private sealed record BuiltPlan(TrainingPlan? Plan, IReadOnlyList<PlanEngineFact>? Facts, PlanResult<PlanView>? Refused);

    private static BuiltPlan Refuse(PlanResult<PlanView> result) => new(null, null, result);

    /// <summary>The plan a profile and a seed give, without storing anything: what creating saves and the preview shows.</summary>
    private async Task<BuiltPlan> BuildAsync(Guid userId, PlanProfile profile, int? seed, CancellationToken ct, string? name)
    {
        await UseUserClockAsync(userId, ct);
        if (profile.Limitations.Count > 0 && !await HasHealthConsentAsync(userId, ct))
            return Refuse(PlanResult<PlanView>.Fail(PlanFailure.HealthConsentRequired, HealthConsentMessage));
        if (await db.TrainingPlans.AnyAsync(p => p.UserId == userId && p.Status == TrainingPlanStatus.Active, ct))
            return Refuse(PlanResult<PlanView>.Fail(PlanFailure.ActivePlanExists,
                "Ya tienes un plan activo. Archívalo antes de crear otro."));

        profile = await WithinWhatCanBeTrainedAsync(profile, ct);

        var macrocycle = MacrocyclePlanner.Build(profile);
        if (macrocycle.Draft is null)
            return Refuse(PlanResult<PlanView>.Fail(PlanFailure.InvalidRequest, "No se pudo planificar el macrociclo.",
                new Dictionary<string, string[]> { ["plan"] = macrocycle.Errors.ToArray() }));

        var now = clock.GetUtcNow();
        var planSeed = seed ?? RandomNumberGenerator.GetInt32(0, 1_000_000);
        var plan = new TrainingPlan
        {
            Id = Guid.NewGuid(), UserId = userId, Status = TrainingPlanStatus.Active,
            Goal = profile.Goal.ToString(), Experience = profile.Experience.ToString(), Split = profile.Split.ToString(),
            ObjectiveDeclaration = ObjectiveDeclaration.Declared,
            StartDate = profile.StartDate, TotalWeeks = profile.TotalWeeks,
            SchedulingMode = profile.SchedulingMode, SessionsPerPeriod = profile.SessionsPerPeriod,
            // A sequence plan has no days of the week: its sessions are a continuous rotation identified by their order.
            TrainingDays = profile.SchedulingMode == PlanSchedulingMode.Sequence ? [] : profile.TrainingDays.Select(d => d.ToString()).ToArray(),
            MaxSessionMinutes = profile.MaxSessionMinutes, AvailableEquipment = profile.AvailableEquipment.ToArray(),
            ExcludedExerciseIds = profile.ExcludedExerciseIds.ToArray(), Limitations = profile.Limitations.ToArray(),
            MusclePriorities = EncodePriorities(profile.MusclePriorities),
            PriorityLifts = TrainingLiftPriorities.Normalise(profile.Goal, profile.PriorityLifts).Select(f => f.ToString()).ToArray(),
            IncludeDeloadPhases = profile.IncludeDeloadPhases, DeloadEveryTrainingWeeks = profile.DeloadEveryTrainingWeeks,
            Readiness = profile.Readiness.ToString(), PreparationWeeks = profile.PreparationWeeks, LongBreak = profile.LongBreak,
            Seed = planSeed, GenerationStrategyJson = profile.Strategy?.ToJson(), EngineVersion = string.Empty, MacrocycleName = name ?? macrocycle.Draft.Name,
            MacrocycleNotes = macrocycle.Draft.Notes, CreatedAt = now, UpdatedAt = now
        };
        var calendar = profile.SchedulingMode == PlanSchedulingMode.Calendar;
        foreach (var phase in macrocycle.Draft.Phases)
            plan.Phases.Add(new TrainingPlanPhase
            {
                Id = Guid.NewGuid(), PlanId = plan.Id, SequenceNumber = phase.SequenceNumber, Name = phase.Name,
                PhaseType = phase.PhaseType, Objective = phase.Objective,
                StartPeriod = (phase.StartDate.DayNumber - profile.StartDate.DayNumber) / 7 + 1,
                EndPeriod = (phase.EndDate.DayNumber - profile.StartDate.DayNumber) / 7 + 1,
                // The structure is the same in both modes (periods); the dates only make sense on a calendar.
                StartDate = calendar ? phase.StartDate : null, EndDate = calendar ? phase.EndDate : null
            });

        // Generate the first block now: if the profile cannot be satisfied (no exercise for a movement pattern, for
        // example) the user hears it immediately and nothing is stored.
        var candidates = await LoadCandidatesAsync(ct);
        var poorlyTolerated = await PoorlyToleratedAsync(userId, ct);
        candidates = candidates with { Candidates = ExerciseTolerance.Deprioritise(candidates.Candidates, poorlyTolerated) };
        var firstSlot = SlotsOf(plan).First(slot => slot.Contains(1));
        var loads = await LoadReferencesAsync(userId, ct);
        // A new plan always starts from its own baseline: nothing decided in another plan reaches its first block.
        var techniques = TechniquesFor(loads);
        var density = DensityFor(loads);
        var generation = MesocycleGenerator.Generate(
            profile, planSeed, firstSlot, candidates.Candidates, null, false, loads.References, techniques: techniques, density: density,
            observer: (await ObjectiveSteeringAsync(profile, planSeed, candidates.Candidates, null, userId, poorlyTolerated, ct))(),
            recorder: new DecisionRecorder());
        if (!generation.Succeeded)
            return Refuse(PlanResult<PlanView>.Fail(PlanFailure.GenerationFailed,
                "No se pudo generar un plan con ese perfil.", new Dictionary<string, string[]> { ["plan"] = generation.Errors.ToArray() }));
        plan.EngineVersion = generation.EngineVersion;
        var firstBlock = AddMesocycle(plan, firstSlot, generation, now, 1, MesocycleGenerationTrace.Capture(
            profile, planSeed, firstSlot, candidates.Candidates, generation, rotationPosition: 0, continuesPreviousBlock: false,
            previousBlockExerciseIds: null, loadReferences: loads, learnedTargets: null, now, techniques, density: density,
            engineConfig: await CurrentEngineStampAsync(ct)));
        return new BuiltPlan(plan, EngineFactsFor(plan.Id, generation, firstBlock.Sessions, "initial", null, now).ToList(), null);
    }

    public async Task<PlanResult<PlanView>> CreateManualAsync(Guid userId, ManualPlan manual, CancellationToken ct)
    {
        await UseUserClockAsync(userId, ct);
        if (await db.TrainingPlans.AnyAsync(p => p.UserId == userId && p.Status == TrainingPlanStatus.Active, ct))
            return PlanResult<PlanView>.Fail(PlanFailure.ActivePlanExists, "Ya tienes un plan activo. Archívalo antes de crear otro.");
        if (!client.Techniques && HasTechniques(manual))
            return PlanResult<PlanView>.Fail(PlanFailure.AppUpdateRequired, UpdateAppMessage);

        var catalog = (await LoadCandidatesAsync(ct)).Candidates.ToDictionary(c => c.ExerciseId, StringComparer.OrdinalIgnoreCase);
        if (CatalogProblems(manual, catalog) is { } refused) return refused;

        var now = clock.GetUtcNow();
        var calendar = manual.SchedulingMode == PlanSchedulingMode.Calendar;
        var end = manual.StartDate.AddDays(manual.TotalWeeks * 7 - 1);
        var plan = new TrainingPlan
        {
            Id = Guid.NewGuid(), UserId = userId, Status = TrainingPlanStatus.Active, Origin = TrainingPlanOrigin.Manual,
            Goal = manual.Goal?.ToString(), Experience = manual.Experience?.ToString(), Split = TrainingProgramSplit.Automatic.ToString(),
            ObjectiveDeclaration = DeclarationOf(manual.Goal, manual.Experience),
            StartDate = manual.StartDate, TotalWeeks = manual.TotalWeeks, SchedulingMode = manual.SchedulingMode,
            SessionsPerPeriod = manual.Days.Count,
            TrainingDays = calendar ? manual.Days.Select(d => $"{d.Day}").ToArray() : [],
            MaxSessionMinutes = 180, IncludeDeloadPhases = false, DeloadEveryTrainingWeeks = 4, Seed = 0, EngineVersion = "manual",
            MacrocycleName = manual.Name, MacrocycleNotes = manual.Notes, CreatedAt = now, UpdatedAt = now
        };
        plan.Phases.Add(new TrainingPlanPhase
        {
            Id = Guid.NewGuid(), PlanId = plan.Id, SequenceNumber = 1, Name = manual.Name, PhaseType = "accumulation",
            StartPeriod = 1, EndPeriod = manual.TotalWeeks, StartDate = calendar ? manual.StartDate : null, EndDate = calendar ? end : null,
            Objective = manual.Notes.Length > 0 ? manual.Notes : "Plan manual"
        });

        var slots = SlotsOf(plan);
        var nextIndex = 1;
        foreach (var slot in slots)
        {
            var mesocycle = new TrainingMesocycle
            {
                Id = Guid.NewGuid(), PlanId = plan.Id, Sequence = slot.Sequence, PhaseSequenceNumber = slot.PhaseSequenceNumber,
                PhaseType = slot.PhaseType, IsDeload = false, StartWeek = slot.StartWeek, Weeks = slot.Weeks, CreatedAt = now
            };
            for (var week = slot.StartWeek; week <= slot.EndWeek; week++)
                foreach (var day in manual.Days)
                {
                    mesocycle.Sessions.Add(BuildManualSession(plan, mesocycle.Id, week, day, catalog, now));
                }
            nextIndex = NumberSessions(mesocycle, nextIndex);
            plan.Mesocycles.Add(mesocycle);
        }

        db.TrainingPlans.Add(plan);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
            if (!await db.TrainingPlans.AsNoTracking().AnyAsync(p => p.UserId == userId && p.Status == TrainingPlanStatus.Active, ct)) throw;
            return PlanResult<PlanView>.Fail(PlanFailure.ActivePlanExists, "Ya tienes un plan activo. Archívalo antes de crear otro.");
        }
        return PlanResult<PlanView>.Ok(ToView(plan, calendar ? PlanSchedule.Position(plan.StartDate, plan.TotalWeeks, Today) : new PlanPosition(PlanTimeline.InProgress, 1)) with { Notices = await NoticesAsync(plan, ct) });
    }

    private const string UpdateAppMessage = "Actualiza la app para editar un plan con técnicas avanzadas.";

    private static bool HasTechniques(ManualPlan manual) =>
        manual.Days.Any(d => d.Supersets is { Count: > 0 } || d.Exercises.Any(e => e.Technique is not null));

    /// <summary>What the catalog refuses in a manual plan: unknown exercises and techniques an exercise does not admit.</summary>
    private static PlanResult<PlanView>? CatalogProblems(ManualPlan manual, IReadOnlyDictionary<string, TrainingExerciseCandidate> catalog)
    {
        var errors = new Dictionary<string, string[]>();
        var unknown = false;
        for (var d = 0; d < manual.Days.Count; d++)
            for (var e = 0; e < manual.Days[d].Exercises.Count; e++)
            {
                var exercise = manual.Days[d].Exercises[e];
                var field = $"days.{d + 1}.exercises.{e + 1}";
                if (!catalog.TryGetValue(exercise.ExerciseId, out var candidate))
                {
                    errors[field] = ["El ejercicio no existe en el catálogo."];
                    unknown = true;
                }
                else if (exercise.Technique is { } technique && !(candidate.AllowedTechniques?.Contains(technique.Type) ?? false))
                    errors[field] = [TechniqueRules.NotAdmitted];
            }
        if (errors.Count == 0) return null;
        return PlanResult<PlanView>.Fail(PlanFailure.InvalidRequest,
            unknown ? "Algún ejercicio no existe en el catálogo." : TechniqueRules.NotAdmitted, errors);
    }

    private static PlannedSession BuildManualSession(
        TrainingPlan plan, Guid mesocycleId, int week, ManualDay day, IReadOnlyDictionary<string, TrainingExerciseCandidate> catalog, DateTimeOffset now)
    {
        var prescription = day.Exercises.Select((exercise, index) =>
        {
            var candidate = catalog[exercise.ExerciseId];
            return new TrainingExercisePrescription(
                candidate.ExerciseId, candidate.CatalogVersion, candidate.Name, index + 1, exercise.Sets,
                exercise.MinRepetitions, exercise.MaxRepetitions, exercise.TargetRir, exercise.RestSeconds,
                TrainingProgressionRule.DoubleProgression, "Elegido por el usuario.",
                candidate.PrimaryMuscleGroups, candidate.SecondaryMuscleGroups,
                    EffectiveSecondaryMuscleGroups: candidate.EffectiveSecondaryMuscleGroups ?? [], Technique: exercise.Technique,
                    MuscleContributions: candidate.MuscleContributions, ParticipatingWithoutMagnitude: candidate.ParticipatingWithoutMagnitude, ParticipationUnknown: candidate.ParticipationUnknown);
        }).ToList();
        var json = PrescriptionJson.Serialize(prescription,
            day.Exercises.Where(e => e.SupersetGroup is not null).ToDictionary(e => e.ExerciseId, e => e.SupersetGroup!),
            day.Supersets ?? []);
        return new PlannedSession
        {
            Id = Guid.NewGuid(), PlanId = plan.Id, MesocycleId = mesocycleId, WeekNumber = week,
            // A sequence plan has no calendar: its sessions carry no date and follow the order of the routine.
            Date = IsSequence(plan) ? null : PlanSchedule.DateFor(plan.StartDate, week, day.Day!.Value), Title = day.Title,
            EstimatedDurationMinutes = SessionClosure.Minutes(json, SessionModel.Manual),
            PrescriptionJson = json,
            // The user wrote this prescription: it is not an engine snapshot, so no original is stored for it.
            PrescriptionSource = PrescriptionSources.User, Status = PlannedSessionStatus.Planned, UpdatedAt = now
        };
    }

    // ---------------------------------------------------------------- prescription traceability

    /// <summary>
    /// The one closure of a pending session (see <see cref="SessionClosure"/>): whatever changed its prescription, the approach sets follow
    /// the rule and the minutes follow the model of this plan. Every operation that rewrites a pending session ends here.
    /// </summary>
    private static ClosedSession Closed(TrainingPlan plan, string prescriptionJson, ExerciseFacts facts) =>
        SessionClosure.Close(prescriptionJson, SessionClosure.ModelOf(plan), facts);

    /// <summary>What the catalog says of the exercises that a stored prescription does not carry (demanding lifts, one-sided exercises).</summary>
    private async Task<ExerciseFacts> FactsAsync(CancellationToken ct) =>
        ExerciseFacts.From((await LoadCandidatesAsync(ct)).Candidates);

    private static void Store(PlannedSession session, ClosedSession closed)
    {
        session.PrescriptionJson = closed.Json;
        session.EstimatedDurationMinutes = closed.Minutes;
    }

    private static SessionChange Modified(PlannedSession session, string before, string after) =>
        new(PrescriptionChangeTrace.Modified, session.Id, session.MesocycleId, session.WeekNumber, session.SequenceIndex, before, after);

    /// <summary>
    /// Stamps an adaptation row with who made the change and which sessions it touched (exact prescription before and after). It is saved in the
    /// same <c>SaveChanges</c> as the prescription it describes, so one cannot be committed without the other.
    /// </summary>
    private static PlanAdaptation Traced(
        PlanAdaptation row, string source, IReadOnlyCollection<SessionChange> changes, string? scope = null, DecisionRecord? decision = null)
    {
        row.Source = source;
        if (source == PrescriptionSources.Engine) row.EngineVersion = TrainingProgramGenerator.EngineVersion;
        if (changes.Count > 0)
        {
            row.SchemaVersion = PrescriptionChangeTrace.SchemaVersion;
            row.ChangesJson = PrescriptionChangeTrace.Serialize(changes, scope);
            // Every operation that changed prescriptions records its decision; the swap and the addition bring their own, with more detail.
            decision ??= DecisionKinds.FromAdaptationKind(row.Kind, source) is { } kind
                ? DecisionAuthorship.ForOperation(kind, source, scope, row.AppliedAt, changes, row.WorkoutLogId) : null;
            if (decision is not null) row.ChangesJson = DecisionAuthorship.Attach(row.ChangesJson, decision);
        }
        return row;
    }

    /// <summary>The adaptation rows the user reads: the ones recording the user's own prescription edits are history for the analysis, not engine decisions.</summary>
    private static IQueryable<PlanAdaptation> EngineVisible(IQueryable<PlanAdaptation> rows) =>
        rows.Where(a => a.Source == null || a.Source != PrescriptionSources.User);

    /// <summary>
    /// Rewrites the routines of the user's own plan from today on. Sessions already logged and past days stay as they are;
    /// every pending session from today onwards is replaced by the new routines (loads set by the adaptation are lost, the
    /// user's edit wins). The plan's length and start date do not change.
    /// </summary>
    private async Task<PlanResult<PlanView>> UpdateManualUnderLockAsync(Guid userId, ManualPlan manual, CancellationToken ct)
    {
        await UseUserClockAsync(userId, ct);
        var plan = await ActivePlanAsync(userId, ct);
        if (plan is null) return PlanResult<PlanView>.Fail(PlanFailure.NoActivePlan, "No tienes un plan activo.");
        if (plan.Origin != TrainingPlanOrigin.Manual)
            return PlanResult<PlanView>.Fail(PlanFailure.NotAllowed, "Solo se pueden editar los planes que has creado tú.");

        var catalog = (await LoadCandidatesAsync(ct)).Candidates.ToDictionary(c => c.ExerciseId, StringComparer.OrdinalIgnoreCase);
        if (CatalogProblems(manual, catalog) is { } refused) return refused;

        // The plan keeps its way of scheduling: a calendar plan needs a weekday on every day, a sequence plan ignores them.
        var sequence = IsSequence(plan);
        if (!sequence && manual.Days.Any(d => d.Day is null))
            return PlanResult<PlanView>.Fail(PlanFailure.InvalidRequest, "Cada día de un plan con calendario necesita su día de la semana.",
                new Dictionary<string, string[]> { ["days"] = ["Indica el día de la semana de cada rutina."] });

        // An app that cannot show techniques would save the plan without them: it is asked to update instead.
        if (!client.Techniques && (HasTechniques(manual)
                || (await db.PlannedSessions.AsNoTracking().Where(s => s.PlanId == plan.Id).Select(s => s.PrescriptionJson).ToListAsync(ct))
                    .Any(PrescriptionJson.HasTechniques)))
            return PlanResult<PlanView>.Fail(PlanFailure.AppUpdateRequired, UpdateAppMessage);

        var now = clock.GetUtcNow();
        var logged = (await db.WorkoutLogs.Where(l => l.PlanId == plan.Id).Select(l => l.PlannedSessionId).ToListAsync(ct)).ToHashSet();
        var sessions = await db.PlannedSessions.Where(s => s.PlanId == plan.Id).ToListAsync(ct);
        // Sequence plans: the routine position (0-based, in program order within its period) of every logged session, so the
        // new routines fill only the positions that are still free in that period.
        var positionOf = sequence
            ? sessions.GroupBy(s => s.WeekNumber).SelectMany(g => g.OrderBy(s => s.SequenceIndex).Select((s, i) => (s, i)))
                .Where(p => logged.Contains(p.s.Id)).ToDictionary(p => p.s.Id, p => p.i)
            : [];
        var loggedPositions = sessions.Where(s => positionOf.ContainsKey(s.Id)).Select(s => (s.WeekNumber, positionOf[s.Id])).ToHashSet();
        var loggedDates = sessions.Where(s => logged.Contains(s.Id)).Select(s => s.Date).ToHashSet();
        // The place of every session before the edit, to tell which new one takes it.
        var slotOf = SlotsInPlan(sessions, sequence);
        // Calendar: pending sessions from today on are replaced. Sequence: there is no "today", every pending session is.
        var removed = sessions.Where(s => !logged.Contains(s.Id) && (sequence || s.Date >= Today)).ToList();
        db.PlannedSessions.RemoveRange(removed);

        plan.MacrocycleName = manual.Name;
        plan.MacrocycleNotes = manual.Notes;
        Declare(plan, manual);
        plan.TrainingDays = sequence ? [] : manual.Days.Select(d => $"{d.Day}").ToArray();
        if (sequence) plan.SessionsPerPeriod = manual.Days.Count;
        plan.UpdatedAt = now;
        foreach (var phase in plan.Phases)
        {
            phase.Name = manual.Name;
            phase.Objective = manual.Notes.Length > 0 ? manual.Notes : "Plan manual";
        }
        // Kept sessions (logged, or past and unlogged in a calendar plan) plus the new ones, keyed to be numbered in program order.
        var ordered = new List<(int Mesocycle, int Week, int Position, PlannedSession Session)>();
        var addedSessions = new List<PlannedSession>();
        foreach (var kept in sessions.Where(s => logged.Contains(s.Id) || (!sequence && s.Date < Today)))
            ordered.Add((plan.Mesocycles.First(m => m.Id == kept.MesocycleId).Sequence, kept.WeekNumber, positionOf.GetValueOrDefault(kept.Id), kept));
        foreach (var mesocycle in plan.Mesocycles)
            for (var week = mesocycle.StartWeek; week < mesocycle.StartWeek + mesocycle.Weeks; week++)
                for (var position = 0; position < manual.Days.Count; position++)
                {
                    var day = manual.Days[position];
                    if (sequence ? loggedPositions.Contains((week, position))
                                 : PlanSchedule.DateFor(plan.StartDate, week, day.Day!.Value) is var date && (date < Today || loggedDates.Contains(date)))
                        continue;
                    var created = BuildManualSession(plan, mesocycle.Id, week, day, catalog, now);
                    KeepAcceptedLoads(removed, slotOf, (week, sequence ? position : (int)created.Date!.Value.DayOfWeek), created);
                    db.PlannedSessions.Add(created);
                    addedSessions.Add(created);
                    ordered.Add((mesocycle.Sequence, week, position, created));
                }
        // Program order: block, period, then the position in the routine (sequence) or the date (calendar).
        var index = 1;
        foreach (var item in ordered
                     .OrderBy(o => o.Mesocycle).ThenBy(o => o.Week).ThenBy(o => sequence ? o.Position : 0)
                     .ThenBy(o => o.Session.Date).ThenBy(o => o.Session.Title, StringComparer.Ordinal))
            item.Session.SequenceIndex = index++;
        // Every pending session that was replaced and every one that took its place, with the exact prescription. A retry that rewrites the same
        // routines changes no prescription at all: it is not recorded as a change.
        var edits = removed.Select(r => new SessionChange(PrescriptionChangeTrace.Removed, r.Id, r.MesocycleId, r.WeekNumber, r.SequenceIndex, r.PrescriptionJson, null))
            .Concat(addedSessions.Select(a => new SessionChange(PrescriptionChangeTrace.Added, a.Id, a.MesocycleId, a.WeekNumber, a.SequenceIndex, null, a.PrescriptionJson)))
            .ToList();
        if (!SameRoutines(removed, addedSessions))
            db.PlanAdaptations.Add(Traced(new PlanAdaptation
            {
                Id = Guid.NewGuid(), PlanId = plan.Id, Kind = ManualEditKind,
                ExerciseIds = removed.Concat(addedSessions).SelectMany(x => PrescriptionJson.Read(x.PrescriptionJson).Select(e => e.ExerciseId))
                    .Distinct(StringComparer.Ordinal).OrderBy(id => id, StringComparer.Ordinal).ToArray(),
                SessionsChanged = addedSessions.Count, AppliedAt = now,
                Explanation = "El usuario editó las rutinas de su plan manual: las sesiones pendientes se sustituyeron por las nuevas."
            }, PrescriptionSources.User, edits));
        if (!await SaveUnlessConflictAsync(ct, plan.Id, sessions))
            return PlanResult<PlanView>.Fail(PlanFailure.ConcurrentModification, ConcurrentModificationMessage);
        return PlanResult<PlanView>.Ok(ToView(plan, await PositionAsync(plan, ct)) with { Notices = await NoticesAsync(plan, ct) });
    }

    /// <summary>True when the sessions replaced and the ones that took their place have the same weeks, dates, titles and prescriptions.</summary>
    private static bool SameRoutines(IEnumerable<PlannedSession> before, IEnumerable<PlannedSession> after)
    {
        // The texts are compared as JSON: a session that kept an accepted load holds the same fields written in another order.
        static List<(int Week, DateOnly? Date, string Title, string Prescription)> Key(IEnumerable<PlannedSession> sessions) =>
            sessions.Select(x => (x.WeekNumber, x.Date, x.Title, Canonical(JsonNode.Parse(x.PrescriptionJson))))
                .OrderBy(x => x.WeekNumber).ThenBy(x => x.Date).ThenBy(x => x.Title, StringComparer.Ordinal).ThenBy(x => x.Item4, StringComparer.Ordinal).ToList();
        return Key(before).SequenceEqual(Key(after));
    }

    private static string Canonical(JsonNode? node) => node switch
    {
        JsonObject map => "{" + string.Join(",", map.Where(p => p.Value is not null).OrderBy(p => p.Key, StringComparer.Ordinal)
            .Select(p => $"{p.Key}:{Canonical(p.Value)}")) + "}",
        JsonArray list => "[" + string.Join(",", list.Select(Canonical)) + "]",
        _ => node?.ToJsonString() ?? "null"
    };

    /// <summary>Where each session sits: its week and its weekday in a calendar plan, or its position in the rotation.</summary>
    private static Dictionary<Guid, (int Week, int Place)> SlotsInPlan(IEnumerable<PlannedSession> sessions, bool sequence) =>
        sessions.GroupBy(s => s.WeekNumber).SelectMany(g => g.OrderBy(s => s.SequenceIndex)
                .Select((s, i) => (s.Id, Slot: (s.WeekNumber, sequence || s.Date is null ? i : (int)s.Date.Value.DayOfWeek))))
            .ToDictionary(x => x.Id, x => x.Slot);

    /// <summary>
    /// A load the user accepted goes on with the session that takes the same place, for the same exercise and repetition range.
    /// With another exercise or another range it no longer says anything, and it is left behind.
    /// </summary>
    private static void KeepAcceptedLoads(
        IEnumerable<PlannedSession> removed, IReadOnlyDictionary<Guid, (int Week, int Place)> slotOf, (int Week, int Place) slot, PlannedSession created)
    {
        foreach (var old in removed.Where(r => slotOf[r.Id] == slot))
            foreach (var before in PrescriptionJson.Read(old.PrescriptionJson))
                if (AcceptedLoad.Read(old.PrescriptionJson, before.ExerciseId) is { } mark
                    && PrescriptionJson.Read(created.PrescriptionJson).Any(e => string.Equals(e.ExerciseId, before.ExerciseId, StringComparison.OrdinalIgnoreCase)
                        && e.MinRepetitions == before.MinRepetitions && e.MaxRepetitions == before.MaxRepetitions)
                    && AcceptedLoad.Write(created.PrescriptionJson, mark) is { } kept)
                    created.PrescriptionJson = kept;
    }

    // ---------------------------------------------------------------- read

    public async Task<PlanView?> GetCurrentAsync(Guid userId, CancellationToken ct)
    {
        await UseUserClockAsync(userId, ct);
        var plan = await ActivePlanAsync(userId, ct);
        if (plan is null) return null;
        var position = await PositionAsync(plan, ct);
        return ToView(plan, position) with
        {
            PriorityDelivery = await PriorityDeliveryAsync(plan, position, ct),
            PriorityLiftDelivery = await PriorityLiftDeliveryAsync(plan, position, ct),
            Notices = await NoticesAsync(plan, ct)
        };
    }

    /// <summary>
    /// A new plan of someone with nothing to pull with holds at most three days: more would only repeat the same few exercises.
    /// The split is left to the engine, which builds such a week its own way.
    /// </summary>
    private async Task<PlanProfile> WithinWhatCanBeTrainedAsync(PlanProfile profile, CancellationToken ct)
    {
        const int most = TrainingSessionRotation.MaximumDaysWithoutPulling;
        var sequence = profile.SchedulingMode == PlanSchedulingMode.Sequence;
        if ((sequence ? profile.SessionsPerPeriod : profile.TrainingDays.Count) <= most ||
            !await NothingToPullWithAsync(profile.AvailableEquipment, profile.Experience, ct))
            return profile;
        var days = TrainingSessionRotation.Spread(profile.TrainingDays.OrderBy(d => ((int)d + 6) % 7).ToList(), most);
        return profile with
        {
            TrainingDays = sequence ? profile.TrainingDays : days.ToList(),
            SessionsPerPeriod = profile.SessionsPerPeriod > most ? most : profile.SessionsPerPeriod,
            Split = TrainingProgramSplit.Automatic
        };
    }

    private async Task<bool> NothingToPullWithAsync(IReadOnlyList<string> equipment, TrainingExperience experience, CancellationToken ct) =>
        equipment.Count > 0 && TrainingProgramGenerator.NoPullingNotice((await LoadCandidatesAsync(ct)).Candidates, equipment, experience) is not null;

    private async Task<IReadOnlyList<string>?> NoticesAsync(TrainingPlan plan, CancellationToken ct)
    {
        if (plan.Origin != TrainingPlanOrigin.Generated) return null;
        var notices = new List<string>();
        if (plan.AvailableEquipment.Length > 0 && ExperienceOf(plan) is { } experience &&
            TrainingProgramGenerator.NoPullingNotice((await LoadCandidatesAsync(ct)).Candidates, plan.AvailableEquipment, experience) is { } noPulling)
            notices.Add(noPulling);
        notices.AddRange(RecordedNoticesOf(plan).Select(TrainingPlanNotices.Text).OfType<string>());
        return notices.Count > 0 ? notices.Select(n => T(n)).ToList() : null;
    }

    /// <summary>The notices recorded by the last generation of the latest block that has a record.</summary>
    private static IReadOnlyList<string> RecordedNoticesOf(TrainingPlan plan)
    {
        var block = plan.Mesocycles.Where(m => m.GenerationSnapshotJson is not null).MaxBy(m => m.Sequence);
        if (block is null) return [];
        try
        {
            using var regenerations = block.RegenerationsJson is null ? null : JsonDocument.Parse(block.RegenerationsJson);
            using var first = JsonDocument.Parse(block.GenerationSnapshotJson!);
            var snapshot = regenerations?.RootElement.EnumerateArray().LastOrDefault() is { ValueKind: JsonValueKind.Object } last
                ? last.GetProperty("snapshot")
                : first.RootElement;
            return snapshot.TryGetProperty("notices", out var notices) && notices.ValueKind == JsonValueKind.Array
                ? notices.EnumerateArray().Select(x => x.GetString()!).ToArray()
                : [];
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            return [];
        }
    }

    /// <summary>
    /// What the muscle priorities asked for against what the block in progress really holds, so the app never promises volume that was not
    /// programmed. Null when there is nothing to compare: no priority, a deload week, or priorities changed after the block was generated
    /// (a change applies from the next block). A shortfall is explained, never fixed: the limits are not relaxed for a priority.
    /// </summary>
    private async Task<IReadOnlyList<PriorityDeliveryView>?> PriorityDeliveryAsync(TrainingPlan plan, PlanPosition position, CancellationToken ct)
    {
        if (plan.Origin != TrainingPlanOrigin.Generated || DecodePriorities(plan.MusclePriorities).Count == 0) return null;
        var mesocycle = plan.Mesocycles.FirstOrDefault(m => !m.IsDeload && position.Week >= m.StartWeek && position.Week < m.StartWeek + m.Weeks);
        if (mesocycle is null) return null;
        if (await db.PlanAdaptations.AsNoTracking().AnyAsync(a => a.PlanId == plan.Id && a.Kind == "muscle_priorities" && a.AppliedAt >= mesocycle.CreatedAt, ct))
            return null;
        var stored = await StoredStimulusAsync(ct);
        var sessions = (await db.PlannedSessions.AsNoTracking().Where(s => s.MesocycleId == mesocycle.Id && s.WeekNumber == position.Week)
            .Select(s => s.PrescriptionJson).ToListAsync(ct))
            .Select(json => PrescriptionJson.Read(PrescriptionJson.CompleteStimulus(json, stored))).ToList();
        if (sessions.Count == 0) return null;
        var targets = (await db.LongitudinalDecisions.AsNoTracking().Where(d => d.PlanId == plan.Id && d.MesocycleSequence == mesocycle.Sequence).ToListAsync(ct))
            .Where(d => Enum.TryParse<TrainingMuscleGroup>(d.Muscle, out _))
            .ToDictionary(d => Enum.Parse<TrainingMuscleGroup>(d.Muscle), d => d.ProposedSets);
        var items = PriorityDelivery.Build(MesocycleGenerator.Baselines(ProfileOf(plan)), targets, PriorityDelivery.WeeklySets(sessions));
        return items.Select(i =>
        {
            var name = Lang == AppLanguage.En ? i.Muscle.ToString() : T(Trazo.Application.Planning.Longitudinal.MuscleNames.Es(i.Muscle.ToString()));
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            string? note = i.Status switch
            {
                PriorityDeliveryStatus.Below => string.Format(T("Objetivo de {0} series semanales de {1}; este bloque programa {2}. El tiempo de sesión y los límites de volumen no permiten más sin alargar las sesiones ni superar los topes de seguridad, y esos límites no se relajan por una prioridad."),
                    i.TargetSets.ToString("0", inv), name, i.AssignedSets.ToString("0", inv)),
                PriorityDeliveryStatus.Above => string.Format(T("Se mantiene {1} en unas {0} series semanales y este bloque programa {2}: otros ejercicios lo trabajan de forma indirecta."),
                    i.TargetSets.ToString("0", inv), name, i.AssignedSets.ToString("0", inv)),
                _ => null
            };
            return new PriorityDeliveryView(i.Muscle.ToString(), i.Priority.ToString(), i.TargetSets, i.AssignedSets, i.Status.ToString(), note);
        }).ToList();
    }

    /// <summary>
    /// Which lift leads sessions for each declared family, read from the first week of the block in progress, so the plan says what was
    /// done with what was asked, including that nothing could be.
    /// </summary>
    private async Task<IReadOnlyList<PriorityLiftDeliveryView>?> PriorityLiftDeliveryAsync(TrainingPlan plan, PlanPosition position, CancellationToken ct)
    {
        if (plan.Origin != TrainingPlanOrigin.Generated || plan.PriorityLifts.Length == 0) return null;
        var blocks = plan.Mesocycles.Where(m => !m.IsDeload).OrderBy(m => m.StartWeek).ToList();
        var block = blocks.LastOrDefault(m => m.StartWeek <= position.Week) ?? blocks.FirstOrDefault();
        if (block is null) return null;
        // The last week of the block, not its first: a change of training days never rewrites the week in progress, so the weeks
        // already behind can still be laid out the old way for as long as the block lasts.
        var planned = await db.PlannedSessions.AsNoTracking().Where(s => s.MesocycleId == block.Id)
            .OrderBy(s => s.SequenceIndex).Select(s => new { s.WeekNumber, s.PrescriptionJson }).ToListAsync(ct);
        if (planned.Count == 0) return null;
        var lastWeek = planned.Max(s => s.WeekNumber);
        var sessions = planned.Where(s => s.WeekNumber == lastWeek).Select(s => s.PrescriptionJson).ToList();
        var leads = sessions.SelectMany(json => PrescriptionJson.Read(json).Where(e => e.Role == ExerciseRole.PrimaryLift)).ToList();
        var ids = leads.Select(l => l.ExerciseId).Distinct().ToList();
        var engine = await CurrentEngineContextAsync(ct);
        var catalog = (await db.ExerciseCatalog.AsNoTracking().Where(e => ids.Contains(e.Id))
            .Select(e => new { e.Id, e.MovementPattern, e.LiftSpecificity }).ToListAsync(ct))
            .Where(e => engine.Priorities.Covers(e.Id))
            .ToDictionary(e => e.Id, e => new { e.MovementPattern, LiftSpecificity = engine.Priorities.LiftSpecificity(e.Id, e.LiftSpecificity) });
        return plan.PriorityLifts.Select(family =>
        {
            var found = leads.Where(l => catalog.TryGetValue(l.ExerciseId, out var item) && item.LiftSpecificity.Length > 0
                && string.Equals(item.MovementPattern, family, StringComparison.OrdinalIgnoreCase)).ToList();
            var status = found.Count == 0 ? "NotApplied"
                : found.Any(l => catalog[l.ExerciseId].LiftSpecificity == nameof(LiftSpecificity.Reference)) ? "Lift" : "Variation";
            return new PriorityLiftDeliveryView(family, status,
                found.Select(l => NameOf(l.ExerciseId, l.ExerciseNameSnapshot)).Distinct().ToList(), found.Count);
        }).ToList();
    }

    public Task<WeekView?> GetCurrentWeekAsync(Guid userId, CancellationToken ct) => CurrentWeekAsync(userId, describe: true, ct);

    /// <param name="userId">Whose week.</param>
    /// <param name="describe">False when only the state of the plan is wanted: the block is still generated, the sessions are left out.</param>
    /// <param name="ct">Cancellation.</param>
    private async Task<WeekView?> CurrentWeekAsync(Guid userId, bool describe, CancellationToken ct)
    {
        await UseUserClockAsync(userId, ct);
        var plan = await ActivePlanAsync(userId, ct);
        if (plan is null) return null;
        var position = await PositionAsync(plan, ct);
        if (position.State == PlanTimeline.Finished)
        {
            plan.Status = TrainingPlanStatus.Completed;
            plan.UpdatedAt = clock.GetUtcNow();
            await db.SaveChangesAsync(ct);
            return new WeekView(plan.Id, position.Week, WeekStartOf(plan, position.Week), WeekEndOf(plan, position.Week),
                nameof(PlanTimeline.Finished), null, [], await IsLockedAsync(plan, ct));
        }
        return await BuildWeekAsync(plan, position, ct, describe);
    }

    // ---------------------------------------------------------------- where the plan is, in either mode

    private static bool IsSequence(TrainingPlan plan) => plan.SchedulingMode == PlanSchedulingMode.Sequence;

    private static IPlanTimeline TimelineOf(TrainingPlan plan) => IsSequence(plan) ? new SequenceTimeline() : new CalendarTimeline();

    private static DateOnly? WeekStartOf(TrainingPlan plan, int week) => IsSequence(plan) ? null : PlanSchedule.WeekStart(plan.StartDate, week);

    private static DateOnly? WeekEndOf(TrainingPlan plan, int week) => WeekStartOf(plan, week)?.AddDays(6);

    private static IReadOnlyList<MesocycleSlot> SlotsOf(TrainingPlan plan) =>
        PlanSchedule.Slots(plan.Phases.Select(p => new PeriodSpan(p.SequenceNumber, p.PhaseType, p.StartPeriod, p.EndPeriod)));

    /// <summary>
    /// Where the plan is. A calendar plan follows the clock. A sequence plan follows its sessions: the current period is the one of
    /// the first pending session, and the plan is finished only when every period has been generated and resolved. No amount of
    /// elapsed time moves it.
    /// </summary>
    private async Task<PlanPosition> PositionAsync(TrainingPlan plan, CancellationToken ct)
    {
        if (!IsSequence(plan)) return PlanSchedule.Position(plan.StartDate, plan.TotalWeeks, Today);
        var firstPending = await db.PlannedSessions.AsNoTracking()
            .Where(s => s.PlanId == plan.Id && s.Status == PlannedSessionStatus.Planned).OrderBy(s => s.SequenceIndex)
            .Select(s => (int?)s.WeekNumber).FirstOrDefaultAsync(ct);
        if (firstPending is { } week) return new PlanPosition(PlanTimeline.InProgress, week);
        var generated = plan.Mesocycles.Count == 0 ? 0 : plan.Mesocycles.Max(m => m.StartWeek + m.Weeks - 1);
        return generated >= plan.TotalWeeks
            ? new PlanPosition(PlanTimeline.Finished, plan.TotalWeeks)
            : new PlanPosition(PlanTimeline.InProgress, generated + 1);
    }

    public async Task<BlockView?> GetCurrentBlockAsync(Guid userId, CancellationToken ct)
    {
        // The current week generates the block when it is first needed, so the block always exists once this returns.
        var current = await GetCurrentWeekAsync(userId, ct);
        if (current is null) return null;
        if (current.Mesocycle is not { } meso) return new BlockView(current.PlanId, null, [], current.Locked);
        var plan = (await ActivePlanAsync(userId, ct))!;
        var last = meso.StartWeek + meso.Weeks - 1;
        var sessions = await db.PlannedSessions.AsNoTracking()
            .Where(s => s.PlanId == plan.Id && s.WeekNumber >= meso.StartWeek && s.WeekNumber <= last)
            .OrderBy(s => s.SequenceIndex).ToListAsync(ct);
        var ids = sessions.Select(s => s.Id).ToList();
        var logs = await db.WorkoutLogs.AsNoTracking().Include(l => l.Sets).Where(l => ids.Contains(l.PlannedSessionId)).ToListAsync(ct);
        var guidance = await GuidanceAsync(userId, sessions, await subscriptions.HasPremiumAsync(userId, ct), ct);
        guidance.ShowLast = false;
        var weeks = Enumerable.Range(meso.StartWeek, meso.Weeks).Select(week =>
        {
            var start = WeekStartOf(plan, week);
            return new BlockWeekView(week, start, start?.AddDays(6), week == current.WeekNumber,
                sessions.Where(s => s.WeekNumber == week).Select(s => ToSessionView(s, logs.FirstOrDefault(l => l.PlannedSessionId == s.Id), guidance)).ToList());
        }).ToList();
        return new BlockView(plan.Id, meso, weeks, current.Locked);
    }

    private const int RecoveryLookbackDays = 6;
    private const int LoadEstimationSessions = 3;


    /// <summary>
    /// Resolves the next actionable session through the plan's timeline abstraction, not by asking which date is today.
    /// Calendar plans may therefore return an overdue session; sequence plans simply return the next unresolved item in
    /// rotation. Recovery alternatives are suggestions over later pending sessions and never advance or reorder the plan.
    /// </summary>
    public async Task<NextSessionView?> GetNextAsync(Guid userId, CancellationToken ct)
    {
        // Reading the current week generates the block when it is first needed, so the next session always exists once this returns.
        var current = await CurrentWeekAsync(userId, describe: false, ct);
        if (current is null) return null;
        var plan = await ActivePlanAsync(userId, ct);
        if (plan is null || current.Locked)
        {
            var mode = await db.TrainingPlans.AsNoTracking().Where(p => p.Id == current.PlanId).Select(p => p.SchedulingMode).FirstAsync(ct);
            return new NextSessionView(current.PlanId, mode.ToString(), current.Timeline, null, null, null, false, [], current.Locked);
        }
        var timeline = TimelineOf(plan);

        var pending = await db.PlannedSessions.AsNoTracking()
            .Where(s => s.PlanId == plan.Id && s.Status == PlannedSessionStatus.Planned).OrderBy(s => s.SequenceIndex).ToListAsync(ct);
        var next = timeline.Next(
            pending.Select(s => new TimelineSession(s.Id, s.SequenceIndex, s.WeekNumber, s.Date, s.Title)).ToList(), Today,
            RecoveryAdvisor.AlternativeCandidates + 1);
        var overdue = next.Overdue.Select(s => new OverdueSessionView(s.Id, s.SequenceIndex, TitleOf(s.Title), s.Date!.Value)).ToList();
        if (next.Next is null)
            return new NextSessionView(plan.Id, timeline.Mode, current.Timeline, null, null, null, false, overdue);

        var session = pending.First(s => s.Id == next.Next.Id);
        var premium = await subscriptions.HasPremiumAsync(userId, ct);
        var lastTrained = await LastTrainingAsync(plan, ct);
        int? daysAway = lastTrained is { } trained ? (int)Math.Floor((clock.GetUtcNow() - trained).TotalDays) : null;
        var behind = await WeeksBehindAsync(plan, await PositionAsync(plan, ct), ct);
        var recentResolved = await db.PlannedSessions.AsNoTracking().Where(s => s.PlanId == plan.Id && s.Status != PlannedSessionStatus.Planned)
            .OrderByDescending(s => s.SequenceIndex).Take(AdjustmentAdvisor.SkipWindow).Select(s => s.Status).ToListAsync(ct);
        var advice = AdjustmentAdvisor.Advise(new AdjustmentInput(
            IsSequence(plan), daysAway, overdue.Count, behind, recentResolved.Count, recentResolved.Count(s => s == PlannedSessionStatus.Skipped)));
        var reentry = await ReentryAsync(plan, pending, premium, advice, lastTrained, daysAway, ct);
        if (reentry is { Applied: true })
        {
            // The session may have just been made lighter: show and assess what is stored now.
            session = await db.PlannedSessions.AsNoTracking().FirstAsync(s => s.Id == session.Id, ct);
            pending[pending.FindIndex(s => s.Id == session.Id)] = session;
        }
        var logs = await db.WorkoutLogs.AsNoTracking().Where(l => l.PlanId == plan.Id && l.PlannedSessionId == session.Id).ToListAsync(ct);
        var guidance = await GuidanceAsync(userId, [session], premium, ct);
        var inPeriod = await db.PlannedSessions.AsNoTracking().Where(s => s.PlanId == plan.Id && s.WeekNumber == session.WeekNumber).Select(s => s.SequenceIndex).ToListAsync(ct);
        var totalInPeriod = inPeriod.Count;
        var mesocycle = plan.Mesocycles.FirstOrDefault(m => m.Id == session.MesocycleId);
        var position = new NextPositionView(session.WeekNumber, inPeriod.Count(i => i <= session.SequenceIndex), totalInPeriod,
            mesocycle is null ? null : new MesocycleView(mesocycle.Sequence, mesocycle.PhaseType, mesocycle.IsDeload, mesocycle.StartWeek, mesocycle.Weeks,
                Math.Max(1, session.WeekNumber - mesocycle.StartWeek + 1)));

        AvailabilityView? availability = null;
        if (premium)
        {
            var stimulus = await StoredStimulusAsync(ct);
            var candidates = next.Candidates.Select(c => pending.First(s => s.Id == c.Id)).Select(s => new RecoveryCandidate(
                s.Id, s.SequenceIndex, s.Title,
                PrescriptionJson.Read(PrescriptionJson.CompleteStimulus(s.PrescriptionJson, stimulus)).Select(e => new RecoveryPlannedExercise(
                    e.PrimaryMuscleGroups.Select(m => m.ToString()).ToList(), EffectiveSecondary(e), e.Sets, e.ExerciseId, Coefficients(e), NotCounted(e))).ToList())).ToList();
            var recommendation = RecoveryAdvisor.Recommend(
                candidates, await RecoveryHistoryAsync(userId, clock.GetUtcNow(), ct), clock.GetUtcNow(), ExperienceOf(plan), Lang,
                await RecoveryCardioAsync(userId, clock.GetUtcNow(), ct));
            availability = new AvailabilityView(
                recommendation.Next.State.ToString(), recommendation.Next.AvailableAt, recommendation.Next.Reasons,
                recommendation.Alternatives.Select(a => new RecoveryAlternativeView(a.SessionId, a.SequenceIndex, TitleOf(a.Title))).ToList());
        }

        return new NextSessionView(plan.Id, timeline.Mode, current.Timeline, ToSessionView(session, logs.FirstOrDefault(), guidance), position,
            availability, AvailabilityLocked: !premium, overdue, Reentry: reentry,
            Reschedule: behind >= 1 ? new RescheduleOfferView(behind) : null, Adjustment: AdjustmentOf(advice, daysAway, behind, overdue.Count, plan.Origin == TrainingPlanOrigin.Manual, premium),
            Frequency: await FrequencyAsync(plan, ct));
    }

    /// <summary>
    /// The user's real pace against the plan, from the one detector (<see cref="FrequencyPatternDetector"/>). It is a read: it never creates,
    /// changes or withdraws a proposal (that happens when a workout is registered); it shows the pending one only while it still applies.
    /// </summary>
    private async Task<FrequencyView> FrequencyAsync(TrainingPlan plan, CancellationToken ct)
    {
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        if (IsSequence(plan))
            return new FrequencyView("Unknown", null, Math.Max(0, plan.TrainingDays.Length), null, T("Aún no hay suficientes sesiones recientes para medir tu ritmo."));
        var reading = await ReadFrequencyAsync(plan, track: false, ct);
        var a = reading.Assessment;
        var (state, message) = a.Pattern switch
        {
            FrequencyPattern.PersistentReduction => ("Below", string.Format(
                T("Entrenas unas {0} veces por semana y el plan está hecho para {1}: recibes menos trabajo por semana del previsto. Si es tu ritmo habitual, crea un plan para {2} días y se repartirá bien."),
                a.Observed?.ToString("0.#", inv), a.NominalDays, a.TargetDays)),
            FrequencyPattern.PersistentReturn => ("Above", string.Format(
                T("Entrenas unas {0} veces por semana y el plan está hecho para {1}: el plan no añade series por su cuenta; vigila la recuperación."),
                a.Observed?.ToString("0.#", inv), a.NominalDays)),
            FrequencyPattern.OnTrack => ("OnTrack", T("Tu ritmo real coincide con el del plan.")),
            FrequencyPattern.Transient => ("OnTrack", T("Alguna semana has entrenado menos días que el plan, pero no es un cambio persistente: el plan se mantiene.")),
            _ => ("Unknown", T("Aún no hay suficientes sesiones recientes para medir tu ritmo."))
        };
        // Without Premium a plan the user wrote is only told the pace, not what to change in it.
        if (plan.Origin == TrainingPlanOrigin.Manual && state is "Below" or "Above" && !await subscriptions.HasPremiumAsync(plan.UserId, ct))
            return new FrequencyView(state, a.Observed, a.NominalDays, null, string.Format(
                T("Entrenas unas {0} veces por semana y el plan está hecho para {1}."), a.Observed?.ToString("0.#", inv), a.NominalDays));
        Guid? proposalId = null;
        if (Applicable(plan) && !await IsLockedAsync(plan, ct) && CurrentPending(reading) is { } pending)
        {
            proposalId = pending.Id;
            message = T("Tu ritmo real no coincide con el del plan y no es algo puntual: tienes una propuesta de reorganización pendiente. Revísala y acéptala si te encaja; no cambia lo que ya está generado.");
        }
        return new FrequencyView(state, a.Observed, a.NominalDays, a.Pattern == FrequencyPattern.PersistentReduction ? a.TargetDays : null, message, proposalId);
    }

    /// <summary>The advisor's decision with its explanation in the request's language.</summary>
    private AdjustmentView AdjustmentOf(AdjustmentAdvice advice, int? days, int weeksBehind, int overdue, bool manual, bool premium)
    {
        if (manual && !premium) return DescriptiveAdjustment(advice, days, weeksBehind, overdue);
        var message = advice.Reason switch
        {
            AdjustmentReason.BehindCalendar => string.Format(T("Vas {0} semana(s) por detrás del calendario: puedes mover el programa pendiente a esta semana sin perder ninguna sesión."), weeksBehind),
            AdjustmentReason.LateSessions => advice.SuggestSkip
                ? string.Format(T("Tienes {0} sesiones atrasadas. Hazlas por orden o, si ya no te conviene recuperar la más antigua, omítela."), overdue)
                : T("Tienes una sesión atrasada: sigue pendiente y es la siguiente; no se pierde nada."),
            AdjustmentReason.AbsenceShort => string.Format(T("Llevas {0} días sin entrenar: la primera sesión sale más ligera y el plan sigue donde lo dejaste."), days),
            AdjustmentReason.AbsenceLong => string.Format(T("Llevas {0} días sin entrenar: las dos primeras sesiones salen más ligeras y el plan sigue donde lo dejaste."), days),
            AdjustmentReason.AbsenceVeryLong => string.Format(T("Llevas {0} días sin entrenar: tu situación puede haber cambiado. Puedes seguir con este plan o crear uno nuevo con tu perfil actual."), days),
            AdjustmentReason.RepeatedSkips => T("Has omitido varias de tus últimas sesiones: quizá este plan ya no encaja con tu disponibilidad. Puedes crear uno nuevo con tu perfil actual."),
            _ => T("Vas al día: sigue con la siguiente sesión.")
        };
        // A plan the user wrote is never lightened by itself, so it is not said that a session comes out lighter.
        if (manual && advice.Reason is AdjustmentReason.AbsenceShort or AdjustmentReason.AbsenceLong)
            message = T($"Llevas {days} días sin entrenar. Tu plan sigue donde lo dejaste: empieza con cargas algo más ligeras y una serie menos en la primera sesión.");
        return new AdjustmentView(advice.Strategy.ToString(), advice.Reason.ToString(), message, advice.EaseBackSessions, advice.CanReschedule, advice.SuggestSkip, CanSkip: true);
    }

    /// <summary>The newest workout that was really done. An omitted session is not training, so it never resets the absence clock.</summary>
    private async Task<DateTimeOffset?> LastTrainingAsync(TrainingPlan plan, CancellationToken ct) =>
        await db.WorkoutLogs.AsNoTracking().Where(l => l.PlanId == plan.Id && l.Outcome != WorkoutOutcome.NotCompleted)
            .OrderByDescending(l => l.PerformedAt).Select(l => (DateTimeOffset?)l.PerformedAt).FirstOrDefaultAsync(ct);

    /// <summary>
    /// After <see cref="AdjustmentAdvisor.EaseBackAfterDays"/> days without training the user is told to ease back in and, with Premium, the first
    /// session (the first two after <see cref="AdjustmentAdvisor.DeepEaseBackAfterDays"/>) is made lighter on its own (one set less in every exercise and one
    /// repetition more in reserve), once per absence. The plan does not move meanwhile; the usual restoring rules give the sets back after clean
    /// sessions. Reading the next session does this, like reading the week generates its block.
    /// </summary>
    private async Task<ReentryView?> ReentryAsync(
        TrainingPlan plan, IReadOnlyList<PlannedSession> pending, bool premium, AdjustmentAdvice advice, DateTimeOffset? lastTrained, int? days, CancellationToken ct)
    {
        if (lastTrained is not { } at || days is not { } away || advice.EaseBackSessions == 0) return null;
        // Only a plan the engine generated is lightened by itself. In a manual one how to come back is a recommendation (Premium).
        if (plan.Origin == TrainingPlanOrigin.Manual && !premium) return new ReentryView(away, T($"Llevas {away} días sin entrenar."));
        var applied = premium && plan.Origin == TrainingPlanOrigin.Generated && await EaseBackInAsync(plan, pending, advice.EaseBackSessions, at, ct);
        return new ReentryView(away, T(applied
            ? $"Llevas {away} días sin entrenar. Hemos aligerado esta sesión (una serie menos y una repetición más en reserva) para que vuelvas con buen pie; tu plan sigue donde lo dejaste."
            : $"Llevas {away} días sin entrenar. Tu plan sigue donde lo dejaste: empieza con cargas algo más ligeras y una serie menos en la primera sesión."), applied);
    }

    public const string ReentryKind = "reentry";
    public const string SkipKind = "skip";
    public const string LoadUpdateKind = "load_update";
    public const string ReviewKind = "review";
    /// <summary>The load just used, written into the next session as its target: kept in the audit, not told as a change.</summary>
    public const string LoadCarryKind = "load_carry";
    public const string SwapKind = "user_swap_exercise";
    public const string AddKind = "user_add_exercise";
    public const string LimitationsKind = "user_limitations";
    public const string ManualEditKind = "user_manual_plan_edit";

    public const string ConcurrentModificationMessage = "Tu plan cambió mientras se guardaba esta modificación y no se ha aplicado nada. Recarga el plan y vuelve a intentarlo.";

    /// <summary>
    /// Saves everything tracked in one transaction. When a session was modified by another request after this one read it, the database rejects the
    /// whole save (the prescription and the history row that describes it alike): nothing is stored, the tracker is cleared so no stale copy is reused,
    /// and the caller answers with a conflict. It never retries: the same edit on a different state is a different edit.
    /// </summary>
    /// <param name="planId">With <paramref name="read"/>: the sessions the operation was built from, for an operation that also inserts sessions.</param>
    /// <param name="read">
    /// PostgreSQL runs the statements of one save in order and reports a stale DELETE or UPDATE (0 rows) only afterwards, so an INSERT that follows it can hit
    /// a unique index (the program order) before the stale statement is reported, and the failure is not a concurrency exception. The transaction is rolled back
    /// either way; it is still a conflict when the plan's sessions are no longer the ones (and versions) that were read, and a real error when they are.
    /// </param>
    private async Task<bool> SaveUnlessConflictAsync(CancellationToken ct, Guid? planId = null, IReadOnlyCollection<PlannedSession>? read = null)
    {
        var readVersions = read?.ToDictionary(x => x.Id, x => x.Version);
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            return false;
        }
        catch (DbUpdateException) when (planId is not null && readVersions is not null)
        {
            db.ChangeTracker.Clear();
            var now = await db.PlannedSessions.AsNoTracking().Where(x => x.PlanId == planId).Select(x => new { x.Id, x.Version }).ToListAsync(ct);
            if (now.Count == readVersions.Count && now.All(x => readVersions.TryGetValue(x.Id, out var v) && v == x.Version)) throw;
            return false;
        }
    }

    /// <summary>
    /// True when the next session is (now or already) lighter for this absence; false when nothing could be lightened. Each session carries the
    /// instant of the absence it was lightened for, so nothing is done twice, however many times the next session is read or whatever was omitted meanwhile.
    /// </summary>
    private async Task<bool> EaseBackInAsync(TrainingPlan plan, IReadOnlyList<PlannedSession> pending, int count, DateTimeOffset lastWorkout, CancellationToken ct)
    {
        var absence = lastWorkout.ToString("O", System.Globalization.CultureInfo.InvariantCulture);
        var targets = pending.Take(count).ToList();
        var already = targets.Count(t => PrescriptionJson.EasedBackFor(t.PrescriptionJson) == absence);
        var changedSessions = 0;
        var exerciseIds = new HashSet<string>(StringComparer.Ordinal);
        var easedChanges = new List<SessionChange>();
        var facts = await FactsAsync(ct);
        foreach (var target in targets)
        {
            if (PrescriptionJson.EasedBackFor(target.PrescriptionJson) == absence) continue;
            // A deload is already as light as it gets.
            if (plan.Mesocycles.FirstOrDefault(m => m.Id == target.MesocycleId) is { IsDeload: true } || PrescriptionJson.IsAdaptationDeload(target.PrescriptionJson))
                continue;
            var session = await db.PlannedSessions.FirstAsync(s => s.Id == target.Id, ct);
            // Another request may have eased it between our read and now: the marker of the stored row is the truth, not the one we read.
            if (PrescriptionJson.EasedBackFor(session.PrescriptionJson) == absence) { already++; continue; }
            var ids = PrescriptionJson.Read(session.PrescriptionJson).Select(e => e.ExerciseId).ToHashSet(StringComparer.Ordinal);
            var json = session.PrescriptionJson;
            var changed = false;
            if (TrainingAdaptationPrescriptionAdjuster.TryReduceSets(json, ids, out var fewer, out _)) { json = fewer; changed = true; }
            if (TrainingAdaptationPrescriptionAdjuster.TryRaiseReserve(json, out var reserve, out _)) { json = reserve; changed = true; }
            if (!changed) continue;
            var easedFrom = session.PrescriptionJson;
            Store(session, Closed(plan, PrescriptionJson.MarkEasedBack(json, absence), facts));
            session.UpdatedAt = clock.GetUtcNow();
            easedChanges.Add(Modified(session, easedFrom, session.PrescriptionJson));
            changedSessions++;
            exerciseIds.UnionWith(ids);
        }
        if (changedSessions == 0) return already > 0;

        var now = clock.GetUtcNow();
        var row = await db.PlanAdaptations.FirstOrDefaultAsync(a => a.PlanId == plan.Id && a.Kind == ReentryKind && a.EvidenceAt == lastWorkout, ct);
        if (row is null)
            db.PlanAdaptations.Add(Traced(new PlanAdaptation
            {
                Id = Guid.NewGuid(), PlanId = plan.Id, Kind = ReentryKind, ExerciseIds = exerciseIds.OrderBy(id => id, StringComparer.Ordinal).ToArray(),
                SessionsChanged = changedSessions, AppliedAt = now, EvidenceAt = lastWorkout,
                Explanation = count > 1
                    ? "Primeras sesiones tras una ausencia larga: una serie menos en cada ejercicio y una repetición más en reserva."
                    : "Primera sesión tras una ausencia larga: una serie menos en cada ejercicio y una repetición más en reserva."
            }, PrescriptionSources.Engine, easedChanges));
        else
        {
            // The same absence reaching more sessions: they are appended to the record, the entries already there stay as they were.
            row.SessionsChanged += changedSessions;
            row.SchemaVersion = PrescriptionChangeTrace.SchemaVersion;
            row.ChangesJson = PrescriptionChangeTrace.Append(row.ChangesJson, easedChanges);
            row.ExerciseIds = row.ExerciseIds.Union(exerciseIds).OrderBy(id => id, StringComparer.Ordinal).ToArray();
        }
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Another write reached one of these sessions between our read and our save. Nothing of ours was stored (neither the sessions nor the
            // record). The easing is not claimed: the next read of the next session reloads the sessions and, if the absence is still not eased
            // there, applies it on top of what is stored now. If the other write was the same easing (two reads at once), it is already done.
            db.ChangeTracker.Clear();
            var ids = targets.Select(t => t.Id).ToList();
            var stored = await db.PlannedSessions.AsNoTracking().Where(x => ids.Contains(x.Id)).Select(x => x.PrescriptionJson).ToListAsync(ct);
            return stored.Any(json => PrescriptionJson.EasedBackFor(json) == absence);
        }
        catch (DbUpdateException ex) when (DbErrors.IsUniqueViolation(ex))
        {
            // Another request lightened it first (the unique index lets only one): nothing is changed twice.
            db.ChangeTracker.Clear();
            return true;
        }
        return true;
    }

    // ---------------------------------------------------------------- reschedule from today (calendar plans)

    /// <summary>
    /// How many whole weeks the pending program is behind the calendar: the current week minus the first week that still has
    /// something to do. Zero or negative means it is on time (or ahead).
    /// </summary>
    private async Task<int> WeeksBehindAsync(TrainingPlan plan, PlanPosition position, CancellationToken ct)
    {
        if (IsSequence(plan) || position.State != PlanTimeline.InProgress) return 0;
        var firstPending = await db.PlannedSessions.AsNoTracking()
            .Where(s => s.PlanId == plan.Id && s.Status == PlannedSessionStatus.Planned).Select(s => (int?)s.WeekNumber).MinAsync(ct);
        // Everything generated is resolved: the next block starts right after the last one generated.
        var first = firstPending ?? (plan.Mesocycles.Count == 0 ? 1 : plan.Mesocycles.Max(m => m.StartWeek + m.Weeks - 1) + 1);
        return position.Week - first;
    }

    private async Task<PlanResult<RescheduleResult>> RescheduleUnderLockAsync(Guid userId, CancellationToken ct)
    {
        await UseUserClockAsync(userId, ct);
        var plan = await ActivePlanAsync(userId, ct);
        if (plan is null) return PlanResult<RescheduleResult>.Fail(PlanFailure.NoActivePlan, "No tienes un plan activo.");
        if (IsSequence(plan))
            return PlanResult<RescheduleResult>.Fail(PlanFailure.NotAllowed, "Un plan sin días fijos no tiene calendario que recolocar: sigue donde lo dejaste.");
        if (await IsLockedAsync(plan, ct)) return PlanResult<RescheduleResult>.Fail(PlanFailure.PremiumRequired, LockedMessage);

        var position = PlanSchedule.Position(plan.StartDate, plan.TotalWeeks, Today);
        var behind = await WeeksBehindAsync(plan, position, ct);
        if (behind < 1) return PlanResult<RescheduleResult>.Ok(new(0, 0, plan.StartDate, plan.StartDate.AddDays(plan.TotalWeeks * 7 - 1)));

        // Whole weeks, so every session keeps its weekday. The pending program moves; what was already done is never rewritten (it keeps its planned date and its real one), and the
        // days moved are remembered so a late workout of the days skipped can still be registered.
        var days = behind * 7;
        var first = position.Week - behind;
        var moving = await db.PlannedSessions.Where(s => s.PlanId == plan.Id && s.WeekNumber >= first && s.Status == PlannedSessionStatus.Planned).ToListAsync(ct);
        var now = clock.GetUtcNow();
        foreach (var session in moving) { session.Date = session.Date?.AddDays(days); session.UpdatedAt = now; }
        foreach (var phase in plan.Phases) { phase.StartDate = phase.StartDate?.AddDays(days); phase.EndDate = phase.EndDate?.AddDays(days); }
        plan.StartDate = plan.StartDate.AddDays(days);
        plan.ScheduleShiftDays += days;
        plan.UpdatedAt = now;
        db.PlanAdaptations.Add(new PlanAdaptation
        {
            Id = Guid.NewGuid(), PlanId = plan.Id, Kind = "reschedule", ExerciseIds = [], SessionsChanged = moving.Count, AppliedAt = now, EvidenceAt = now,
            Explanation = $"El programa pendiente se movió {behind} semana(s) para continuar desde esta semana."
        });
        if (!await SaveUnlessConflictAsync(ct)) return PlanResult<RescheduleResult>.Fail(PlanFailure.ConcurrentModification, ConcurrentModificationMessage);
        return PlanResult<RescheduleResult>.Ok(new(behind, moving.Count, plan.StartDate, plan.StartDate.AddDays(plan.TotalWeeks * 7 - 1)));
    }

    public async Task<PlanResult<PlanView>> UpdateMusclePrioritiesAsync(Guid userId, IReadOnlyDictionary<string, string>? priorities, CancellationToken ct)
    {
        await UseUserClockAsync(userId, ct);
        var plan = await ActivePlanAsync(userId, ct);
        if (plan is null) return PlanResult<PlanView>.Fail(PlanFailure.NoActivePlan, "No tienes un plan activo.");
        if (plan.Origin != TrainingPlanOrigin.Generated)
            return PlanResult<PlanView>.Fail(PlanFailure.NotAllowed, "Las prioridades musculares solo se aplican a un plan generado por TRAZO.");
        if (await IsLockedAsync(plan, ct)) return PlanResult<PlanView>.Fail(PlanFailure.PremiumRequired, LockedMessage);

        var errors = new Dictionary<string, List<string>>();
        var parsed = PlanProfileParser.ParseMusclePriorities(
            priorities, Enum.Parse<TrainingGoal>(plan.Goal!), Enum.Parse<TrainingExperience>(plan.Experience!),
            plan.SchedulingMode == PlanSchedulingMode.Sequence ? plan.SessionsPerPeriod : plan.TrainingDays.Length,
            plan.MaxSessionMinutes, (field, message) => { if (!errors.TryAdd(field, [message])) errors[field].Add(message); });
        if (errors.Count > 0)
            return PlanResult<PlanView>.Fail(PlanFailure.InvalidRequest, "Las prioridades musculares no son válidas.",
                errors.ToDictionary(pair => pair.Key, pair => pair.Value.ToArray()));

        var now = clock.GetUtcNow();
        plan.MusclePriorities = EncodePriorities(parsed);
        plan.UpdatedAt = now;
        db.PlanAdaptations.Add(new PlanAdaptation
        {
            Id = Guid.NewGuid(), PlanId = plan.Id, Kind = "muscle_priorities", ExerciseIds = [], SessionsChanged = 0, AppliedAt = now, EvidenceAt = now,
            Explanation = "Prioridades musculares actualizadas: se aplican a los bloques que se generen a partir de ahora."
        });
        await db.SaveChangesAsync(ct);
        return PlanResult<PlanView>.Ok(ToView(plan, await PositionAsync(plan, ct)) with { Notices = await NoticesAsync(plan, ct) });
    }

    public async Task<PlanResult<PlanView>> UpdateLimitationsAsync(Guid userId, IReadOnlyList<string>? limitations, CancellationToken ct)
    {
        await UseUserClockAsync(userId, ct);
        var plan = await ActivePlanAsync(userId, ct);
        if (plan is null) return PlanResult<PlanView>.Fail(PlanFailure.NoActivePlan, "No tienes un plan activo.");
        if (plan.Origin != TrainingPlanOrigin.Generated)
            return PlanResult<PlanView>.Fail(PlanFailure.NotAllowed, "Las lesiones solo se aplican a un plan generado por TRAZO.");
        if (await IsLockedAsync(plan, ct)) return PlanResult<PlanView>.Fail(PlanFailure.PremiumRequired, LockedMessage);

        var areas = new List<string>();
        var invalid = new List<string>();
        foreach (var raw in limitations ?? [])
        {
            var area = LimitationRules.Canonical(raw);
            if (area is null) invalid.Add(raw ?? string.Empty);
            else if (!areas.Contains(area)) areas.Add(area);
        }
        if (invalid.Count > 0)
            return PlanResult<PlanView>.Fail(PlanFailure.InvalidRequest, "Las zonas indicadas no son válidas.",
                new Dictionary<string, string[]> { ["limitations"] = [$"Zonas admitidas: {string.Join(", ", LimitationRules.Areas)}."] });

        // Taking an area away needs no consent; noting a new one does.
        if (areas.Except(plan.Limitations, StringComparer.Ordinal).Any() && !await HasHealthConsentAsync(userId, ct))
            return PlanResult<PlanView>.Fail(PlanFailure.HealthConsentRequired, HealthConsentMessage);

        var now = clock.GetUtcNow();
        var before = plan.Limitations;
        plan.Limitations = areas.ToArray();
        plan.UpdatedAt = now;

        // Pending sessions already generated keep nothing the new areas rule out; later blocks are generated with them.
        var candidates = (await LoadCandidatesAsync(ct)).Candidates;
        var excluded = plan.ExcludedExerciseIds.Concat(LimitationRules.ExcludedExerciseIds(plan.Limitations, candidates, plan.AvailableEquipment, plan.ExcludedExerciseIds))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var ruledOut = LimitationRules.ExcludedExerciseIds(plan.Limitations, candidates, plan.AvailableEquipment, plan.ExcludedExerciseIds).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var presses = LimitationRules.PressIds(candidates);
        var facts = ExerciseFacts.From(candidates);
        var pending = ruledOut.Count == 0 && !LimitationRules.ProtectsPresses(areas) ? [] : await db.PlannedSessions
            .Where(s => s.PlanId == plan.Id && s.Status == PlannedSessionStatus.Planned).OrderBy(s => s.SequenceIndex).ToListAsync(ct);
        var changes = new List<SessionChange>();
        var touched = new List<string>();
        bool swapped = false, withdrawn = false, protectedPress = false;
        foreach (var session in pending)
        {
            var original = session.PrescriptionJson;
            foreach (var exercise in PrescriptionJson.Read(session.PrescriptionJson).Where(e => ruledOut.Contains(e.ExerciseId)).ToArray())
            {
                var inSession = PrescriptionJson.Read(session.PrescriptionJson).Select(e => e.ExerciseId);
                var alternative = TrainingExerciseAlternativeFinder.Find(
                    exercise.ExerciseId, exercise.PrimaryMuscleGroups, candidates, excluded.Concat(inSession).ToHashSet(StringComparer.OrdinalIgnoreCase),
                    GoalOf(plan), ExperienceOf(plan), plan.AvailableEquipment, 1).Alternatives.FirstOrDefault();
                var candidate = alternative is null ? null
                    : candidates.FirstOrDefault(c => string.Equals(c.ExerciseId, alternative.ExerciseId, StringComparison.OrdinalIgnoreCase));
                if (candidate is not null && TrainingAdaptationPrescriptionAdjuster.TrySwapExercise(
                        session.PrescriptionJson, exercise.ExerciseId, candidate, out var updated, out _, FitsRepetitions(plan), plan.PriorityLifts))
                {
                    session.PrescriptionJson = updated;
                    touched.Add(candidate.ExerciseId);
                    swapped = true;
                }
                else
                {
                    // Nothing compatible can take its place: it leaves the session, as a new block would leave it out.
                    var without = LimitationRules.Withdraw(session.PrescriptionJson, exercise.ExerciseId, candidates);
                    session.PrescriptionJson = without.Json;
                    withdrawn = true;
                }
                touched.Add(exercise.ExerciseId);
            }
            var safe = LimitationRules.ProtectStored(session.PrescriptionJson, areas, presses);
            if (safe != session.PrescriptionJson)
            {
                touched.AddRange(PrescriptionJson.Read(session.PrescriptionJson).Where(e => presses.Contains(e.ExerciseId)).Select(e => e.ExerciseId));
                session.PrescriptionJson = safe;
                protectedPress = true;
            }
            if (session.PrescriptionJson == original) continue;
            Store(session, Closed(plan, session.PrescriptionJson, facts));
            session.UpdatedAt = now;
            changes.Add(Modified(session, original, session.PrescriptionJson));
        }
        // The record says what was done, and nothing that was not.
        var done = new List<string> { $"El usuario indicó zonas lesionadas ({string.Join(", ", areas.Select(SpanishArea))})." };
        if (swapped) done.Add("En las sesiones pendientes se sustituyeron ejercicios que cargan esas zonas.");
        if (withdrawn) done.Add("Los ejercicios sin un sustituto compatible se retiraron de las sesiones pendientes.");
        if (protectedPress) done.Add("Los press de las sesiones pendientes respetan el mínimo de repeticiones y de repeticiones en reserva previsto para el hombro.");
        done.Add("Estas zonas se tendrán en cuenta en los bloques siguientes.");
        db.PlanAdaptations.Add(Traced(new PlanAdaptation
        {
            Id = Guid.NewGuid(), PlanId = plan.Id, Kind = LimitationsKind, ExerciseIds = touched.Distinct().ToArray(),
            SessionsChanged = changes.Select(c => c.SessionId).Distinct().Count(), AppliedAt = now, EvidenceAt = now,
            Explanation = areas.Count == 0
                ? "El usuario indicó que ya no tiene zonas lesionadas."
                : string.Join(' ', done)
        }, PrescriptionSources.User, changes));
        if (!await SaveUnlessConflictAsync(ct)) return PlanResult<PlanView>.Fail(PlanFailure.ConcurrentModification, ConcurrentModificationMessage);
        return PlanResult<PlanView>.Ok(ToView(plan, await PositionAsync(plan, ct)) with { Notices = await NoticesAsync(plan, ct) });
    }

    // ---------------------------------------------------------------- frequency reorganisation

    private static string[] SplitDays(string days) => days.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private FrequencyProposalView ToView(FrequencyProposal p) => new(
        p.Id, p.Kind, p.Status, SplitDays(p.FromDays), SplitDays(p.ToDays), Tn(p.Reason) ?? p.Reason, TranslatedPreview(p.PreviewJson),
        p.CreatedAt, p.DecidedAt, p.AppliedFromSequence, p.PolicyVersion);

    /// <summary>The stored preview with its warnings (engine messages, stored in Spanish) in the language of the request.</summary>
    private FrequencyPreview? TranslatedPreview(string json) =>
        FrequencyReorganizer.ReadPreview(json) is { } preview ? preview with { Warnings = (preview.Warnings ?? []).Select(w => Tn(w) ?? w).ToList() } : null;

    /// <summary>The accepted reduction currently in effect (not undone by a later restore or revert), or null.</summary>
    private static FrequencyProposal? ActiveReduction(TrainingPlan plan, IReadOnlyList<FrequencyProposal> proposals)
    {
        FrequencyProposal? active = null;
        foreach (var p in proposals.Where(p => p.Status == FrequencyProposal.Accepted).OrderBy(p => p.DecidedAt))
        {
            // Days the user chose are the plan's days from then on: there is no reduction to go back from.
            if (p.Kind == UserDaysProposal) { active = null; continue; }
            var to = SplitDays(p.ToDays);
            var from = SplitDays(p.FromDays);
            if (active is not null && to.OrderBy(x => x).SequenceEqual(SplitDays(active.FromDays).OrderBy(x => x))) active = null;
            else if (active is null && to.Length < from.Length) active = p;
        }
        return active is not null && SplitDays(active.FromDays).Length > plan.TrainingDays.Length ? active : null;
    }

    /// <summary>The days the plan had before the reduction in effect, or null.</summary>
    private static string[]? OriginalDaysOf(TrainingPlan plan, IReadOnlyList<FrequencyProposal> proposals) =>
        ActiveReduction(plan, proposals) is { } reduction ? SplitDays(reduction.FromDays) : null;

    /// <summary>The first block not generated yet: where a reorganisation starts to apply (it may be a deload).</summary>
    private MesocycleSlot? NextSlotOf(TrainingPlan plan) =>
        SlotsOf(plan).FirstOrDefault(s => plan.Mesocycles.All(m => m.Sequence != s.Sequence));

    /// <summary>The first block not generated yet that is not a deload: the one a proposal is previewed and validated against.</summary>
    private MesocycleSlot? NextTrainingSlotOf(TrainingPlan plan) =>
        SlotsOf(plan).FirstOrDefault(s => !s.IsDeload && plan.Mesocycles.All(m => m.Sequence != s.Sequence));

    private async Task<IReadOnlyList<string>?> LastBlockExerciseIdsAsync(TrainingPlan plan, CancellationToken ct)
    {
        var previous = plan.Mesocycles.OrderByDescending(m => m.Sequence).FirstOrDefault();
        if (previous is null) return null;
        var lastWeek = await db.PlannedSessions.AsNoTracking().Where(s => s.MesocycleId == previous.Id)
            .OrderByDescending(s => s.WeekNumber).Select(s => s.WeekNumber).FirstOrDefaultAsync(ct);
        return (await db.PlannedSessions.AsNoTracking().Where(s => s.MesocycleId == previous.Id && s.WeekNumber == lastWeek)
                .Select(s => s.PrescriptionJson).ToListAsync(ct))
            .SelectMany(json => PrescriptionJson.Read(json).Select(e => e.ExerciseId)).Distinct().ToArray();
    }

    private static bool Applicable(TrainingPlan plan) => plan.Origin == TrainingPlanOrigin.Generated && !IsSequence(plan);

    public async Task RefreshFrequencyProposalAsync(Guid userId, CancellationToken ct)
    {
        await UseUserClockAsync(userId, ct);
        if (await ActivePlanAsync(userId, ct) is { } plan && Applicable(plan) && !await IsLockedAsync(plan, ct))
            await SyncFrequencyProposalAsync(plan, ct);
    }

    /// <summary>
    /// The refresh that follows a write already saved (a workout registered or undone): its failure is reported, but never turns
    /// that write into an error. The next write tries again.
    /// </summary>
    private async Task TryRefreshFrequencyProposalAsync(Guid userId, CancellationToken ct)
    {
        try
        {
            await RefreshFrequencyProposalAsync(userId, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // What could not be saved must not travel with a later save of this request.
            db.ChangeTracker.Clear();
            logger?.LogError(ex, "The frequency proposal could not be refreshed.");
        }
    }

    private sealed record FrequencyReading(FrequencyAssessment Assessment, IReadOnlyList<WeeklyAttendance> Weeks, List<FrequencyProposal> All);

    /// <summary>
    /// The single reading of the user's real pace: the complete weeks of the plan, the pattern they show (one detector, see
    /// <see cref="FrequencyPatternDetector"/>) and the proposals of the plan. It writes nothing; <paramref name="track"/> only says whether
    /// the proposal rows are tracked, for the callers that go on to change them.
    /// </summary>
    private async Task<FrequencyReading> ReadFrequencyAsync(TrainingPlan plan, bool track, CancellationToken ct)
    {
        var proposals = track ? db.FrequencyProposals.Where(p => p.PlanId == plan.Id) : db.FrequencyProposals.AsNoTracking().Where(p => p.PlanId == plan.Id);
        var all = await proposals.OrderBy(p => p.CreatedAt).ToListAsync(ct);
        var anchor = plan.StartDate;
        var since = anchor;
        if (all.Where(p => p.Status == FrequencyProposal.Accepted && p.DecidedAt is not null).Select(p => p.DecidedAt!.Value).DefaultIfEmpty().Max() is { } decided
            && decided != default)
            since = DateOnly.FromDateTime(decided.UtcDateTime).AddDays(1);
        var days = (await db.WorkoutLogs.AsNoTracking()
                .Where(l => l.PlanId == plan.Id && l.Outcome != WorkoutOutcome.NotCompleted)
                .Select(l => new { l.PerformedOn, l.PerformedAt, l.LoggedAt }).ToListAsync(ct))
            .Where(l => (l.LoggedAt - l.PerformedAt).TotalDays <= Trazo.Application.Planning.Longitudinal.LongitudinalPolicy.LateRegistrationDays)
            .Select(l => l.PerformedOn).ToList();
        var deloadWeeks = plan.Mesocycles.Where(m => m.IsDeload)
            .SelectMany(m => Enumerable.Range(m.StartWeek, m.Weeks).Select(w => PlanSchedule.WeekStart(plan.StartDate, w))).ToHashSet();
        var weeks = FrequencyPatternDetector.Weeks(days, Today, since, anchor, deloadWeeks.Contains);
        var assessment = FrequencyPatternDetector.Assess(plan.TrainingDays.Length, OriginalDaysOf(plan, all)?.Length, weeks);
        return new FrequencyReading(assessment, weeks, all);
    }

    /// <summary>The pending proposal, only while the pattern that created it still holds (the same number of days); a stale one is never shown nor accepted.</summary>
    private static FrequencyProposal? CurrentPending(FrequencyReading reading) =>
        reading.Assessment is { Pattern: FrequencyPattern.PersistentReduction or FrequencyPattern.PersistentReturn, TargetDays: { } target }
            ? reading.All.FirstOrDefault(p => p.Status == FrequencyProposal.Pending && SplitDays(p.ToDays).Length == target)
            : null;

    /// <summary>
    /// Keeps the pending proposal of the plan in line with the weeks the user really trained: it creates one when the change is persistent
    /// (never for an irregular week), keeps an equal one as it is (so doing it twice changes nothing) and withdraws one that no longer
    /// applies. It never changes the plan. It is called when a workout is registered, never from a read.
    /// </summary>
    private async Task<(FrequencyAssessment Assessment, FrequencyProposal? Pending, List<FrequencyProposal> All)> SyncFrequencyProposalAsync(
        TrainingPlan plan, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var reading = await ReadFrequencyAsync(plan, track: true, ct);
        var (assessment, weeks, all) = (reading.Assessment, reading.Weeks, reading.All);
        var original = OriginalDaysOf(plan, all);
        var pending = all.FirstOrDefault(p => p.Status == FrequencyProposal.Pending);

        FrequencyDraft? draft = null;
        if (assessment.Pattern is FrequencyPattern.PersistentReduction or FrequencyPattern.PersistentReturn && NextTrainingSlotOf(plan) is { } slot)
        {
            var catalog = (await LoadCandidatesAsync(ct)).Candidates;
            var originalDays = original?.Select(Enum.Parse<DayOfWeek>).ToList();
            draft = FrequencyReorganizer.Propose(
                ProfileOf(plan), assessment, weeks, originalDays, plan.Seed, slot, catalog, await LastBlockExerciseIdsAsync(plan, ct),
                ActiveReduction(plan, all)?.FromMaxSessionMinutes);
        }

        var draftDays = draft is null ? null : string.Join(",", draft.ToDays);
        if (pending is not null && (draft is null || !string.Equals(pending.ToDays, draftDays, StringComparison.Ordinal)))
        {
            pending.Status = FrequencyProposal.Superseded;
            pending.DecidedAt = now;
            pending = null;
        }
        var cooled = draft is not null && all.Any(p => p.Status == FrequencyProposal.Dismissed && p.ToDays == draftDays
            && p.DecidedAt > now.AddDays(-FrequencyPolicy.DismissCooldownDays));
        if (pending is null && draft is not null && !cooled)
        {
            pending = new FrequencyProposal
            {
                Id = Guid.NewGuid(), UserId = plan.UserId, PlanId = plan.Id, Kind = draft.Kind, Status = FrequencyProposal.Pending,
                FromDays = string.Join(",", plan.TrainingDays), ToDays = draftDays!, FromSplit = draft.ToSplit is null ? null : plan.Split, ToSplit = draft.ToSplit,
                FromMaxSessionMinutes = draft.ToMaxSessionMinutes is null ? null : plan.MaxSessionMinutes, ToMaxSessionMinutes = draft.ToMaxSessionMinutes,
                WeeksAnalysed = assessment.WeeksAnalysed, LowWeeks = assessment.LowWeeks, Reason = draft.Reason,
                PreviewJson = FrequencyReorganizer.PreviewJson(draft.Preview), PolicyVersion = FrequencyPolicy.Version, CreatedAt = now
            };
            db.FrequencyProposals.Add(pending);
            all.Add(pending);
        }
        if (db.ChangeTracker.HasChanges())
        {
            try { await db.SaveChangesAsync(ct); }
            catch (DbUpdateException ex) when (DbErrors.IsUniqueViolation(ex))
            {
                // Another request created the same proposal first: use theirs.
                db.ChangeTracker.Clear();
                all = await db.FrequencyProposals.Where(p => p.PlanId == plan.Id).OrderBy(p => p.CreatedAt).ToListAsync(ct);
                pending = all.FirstOrDefault(p => p.Status == FrequencyProposal.Pending);
            }
        }
        return (assessment, pending, all);
    }

    private FrequencyOverviewView FrequencyOverview(TrainingPlan plan, FrequencyAssessment assessment, FrequencyProposal? pending, IReadOnlyList<FrequencyProposal> all)
    {
        var canRevert = OriginalDaysOf(plan, all) is not null;
        var message = Tn(pending is not null ? pending.Reason : assessment.Reason) ?? string.Empty;
        return new FrequencyOverviewView(
            assessment.Pattern.ToString(), message, pending is null ? null : ToView(pending),
            all.Where(p => p.Status != FrequencyProposal.Pending).OrderByDescending(p => p.CreatedAt).Select(ToView).ToList(), canRevert);
    }

    public async Task<FrequencyOverviewView?> GetFrequencyAsync(Guid userId, CancellationToken ct)
    {
        await UseUserClockAsync(userId, ct);
        var plan = await ActivePlanAsync(userId, ct);
        if (plan is null) return null;
        var all = await db.FrequencyProposals.AsNoTracking().Where(p => p.PlanId == plan.Id).OrderBy(p => p.CreatedAt).ToListAsync(ct);
        if (!Applicable(plan) || await IsLockedAsync(plan, ct))
            return new FrequencyOverviewView(FrequencyPattern.Insufficient.ToString(),
                T("La reorganización por frecuencia solo se ofrece en un plan generado con calendario."), null, all.Select(ToView).ToList(), false);
        var reading = await ReadFrequencyAsync(plan, track: false, ct);
        return FrequencyOverview(plan, reading.Assessment, CurrentPending(reading), reading.All);
    }

    private async Task<PlanResult<(TrainingPlan Plan, List<FrequencyProposal> All)>> FrequencyWriteContextAsync(Guid userId, CancellationToken ct)
    {
        await UseUserClockAsync(userId, ct);
        var plan = await ActivePlanAsync(userId, ct);
        if (plan is null) return PlanResult<(TrainingPlan, List<FrequencyProposal>)>.Fail(PlanFailure.NoActivePlan, "No tienes un plan activo.");
        if (!Applicable(plan))
            return PlanResult<(TrainingPlan, List<FrequencyProposal>)>.Fail(PlanFailure.NotAllowed, "La reorganización solo se aplica a un plan generado con calendario.");
        if (await IsLockedAsync(plan, ct)) return PlanResult<(TrainingPlan, List<FrequencyProposal>)>.Fail(PlanFailure.PremiumRequired, LockedMessage);
        var all = await db.FrequencyProposals.Where(p => p.PlanId == plan.Id).OrderBy(p => p.CreatedAt).ToListAsync(ct);
        return PlanResult<(TrainingPlan, List<FrequencyProposal>)>.Ok((plan, all));
    }

    /// <summary>Applies new days to the plan for the blocks generated from now on. The sessions that already exist are not touched.</summary>
    private async Task<PlanResult<bool>> ApplyFrequencyAsync(TrainingPlan plan, FrequencyProposal proposal, CancellationToken ct)
    {
        var slot = NextTrainingSlotOf(plan);
        var toDays = SplitDays(proposal.ToDays);
        var profile = ProfileOf(plan) with
        {
            TrainingDays = toDays.Select(Enum.Parse<DayOfWeek>).ToList(),
            Split = proposal.ToSplit is null ? ProfileOf(plan).Split : Enum.Parse<TrainingProgramSplit>(proposal.ToSplit),
            MaxSessionMinutes = proposal.ToMaxSessionMinutes ?? plan.MaxSessionMinutes
        };
        if (slot is not null)
        {
            // The block that will be generated must exist with these days; a plan is never left unable to continue.
            var checkCandidates = (await LoadCandidatesAsync(ct)).Candidates;
            var checkPrevious = await LastBlockExerciseIdsAsync(plan, ct);
            var check = MesocycleGenerator.Generate(profile, plan.Seed, slot, checkCandidates, checkPrevious,
                observer: (await ObjectiveSteeringAsync(profile, plan.Seed, checkCandidates, checkPrevious, plan.UserId, null, ct))());
            if (!check.Succeeded) return PlanResult<bool>.Fail(PlanFailure.GenerationFailed, "No se puede generar el siguiente bloque con esos días; el plan no se ha modificado.");
        }
        var now = clock.GetUtcNow();
        plan.TrainingDays = toDays;
        if (proposal.ToSplit is not null) plan.Split = proposal.ToSplit;
        if (proposal.ToMaxSessionMinutes is { } maxMinutes) plan.MaxSessionMinutes = maxMinutes;
        plan.UpdatedAt = now;
        proposal.Status = FrequencyProposal.Accepted;
        proposal.DecidedAt = now;
        proposal.AppliedFromSequence = NextSlotOf(plan)?.Sequence;
        db.PlanAdaptations.Add(new PlanAdaptation
        {
            Id = Guid.NewGuid(), PlanId = plan.Id, Kind = "frequency_reorganization", ExerciseIds = [], SessionsChanged = 0, AppliedAt = now, EvidenceAt = now,
            Explanation = proposal.Kind == "revert"
                ? $"Vuelves a {toDays.Length} días ({FrequencyReorganizer.DaysEs(toDays.Select(Enum.Parse<DayOfWeek>))}) desde el próximo bloque. Lo ya generado no cambia."
                : $"Plan reorganizado a {toDays.Length} días ({FrequencyReorganizer.DaysEs(toDays.Select(Enum.Parse<DayOfWeek>))}) desde el próximo bloque. Lo ya generado no cambia."
        });
        await db.SaveChangesAsync(ct);
        return PlanResult<bool>.Ok(true);
    }

    public async Task<PlanResult<FrequencyOverviewView>> AcceptFrequencyProposalAsync(Guid userId, Guid proposalId, CancellationToken ct)
    {
        var context = await FrequencyWriteContextAsync(userId, ct);
        if (!context.Succeeded) return PlanResult<FrequencyOverviewView>.Fail(context.Failure, context.Message!);
        var (plan, all) = context.Value;
        var proposal = all.FirstOrDefault(p => p.Id == proposalId);
        if (proposal is null) return PlanResult<FrequencyOverviewView>.Fail(PlanFailure.NotAllowed, "La propuesta no existe.");
        if (proposal.Status != FrequencyProposal.Pending)
            return PlanResult<FrequencyOverviewView>.Fail(PlanFailure.NotAllowed, "La propuesta ya no está pendiente.");
        if (!SplitDays(proposal.FromDays).OrderBy(x => x).SequenceEqual(plan.TrainingDays.OrderBy(x => x)))
        {
            proposal.Status = FrequencyProposal.Superseded;
            proposal.DecidedAt = clock.GetUtcNow();
            await db.SaveChangesAsync(ct);
            return PlanResult<FrequencyOverviewView>.Fail(PlanFailure.NotAllowed, "El plan ha cambiado desde que se hizo la propuesta.");
        }
        // The pattern that created the proposal must still hold: a user whose weeks went back to normal is not reorganised by an old offer.
        if (CurrentPending(await ReadFrequencyAsync(plan, track: true, ct))?.Id != proposal.Id)
        {
            proposal.Status = FrequencyProposal.Superseded;
            proposal.DecidedAt = clock.GetUtcNow();
            await db.SaveChangesAsync(ct);
            return PlanResult<FrequencyOverviewView>.Fail(PlanFailure.NotAllowed, "La propuesta ya no aplica: tu ritmo reciente ha cambiado.");
        }
        var applied = await ApplyFrequencyAsync(plan, proposal, ct);
        if (!applied.Succeeded) return PlanResult<FrequencyOverviewView>.Fail(applied.Failure, applied.Message!);
        return PlanResult<FrequencyOverviewView>.Ok(await OverviewAfterWriteAsync(plan, ct));
    }

    public async Task<PlanResult<FrequencyOverviewView>> DismissFrequencyProposalAsync(Guid userId, Guid proposalId, CancellationToken ct)
    {
        var context = await FrequencyWriteContextAsync(userId, ct);
        if (!context.Succeeded) return PlanResult<FrequencyOverviewView>.Fail(context.Failure, context.Message!);
        var (plan, all) = context.Value;
        var proposal = all.FirstOrDefault(p => p.Id == proposalId && p.Status == FrequencyProposal.Pending);
        if (proposal is null) return PlanResult<FrequencyOverviewView>.Fail(PlanFailure.NotAllowed, "La propuesta no existe o ya no está pendiente.");
        proposal.Status = FrequencyProposal.Dismissed;
        proposal.DecidedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
        return PlanResult<FrequencyOverviewView>.Ok(await OverviewAfterWriteAsync(plan, ct));
    }

    public async Task<PlanResult<FrequencyOverviewView>> RevertFrequencyAsync(Guid userId, CancellationToken ct)
    {
        var context = await FrequencyWriteContextAsync(userId, ct);
        if (!context.Succeeded) return PlanResult<FrequencyOverviewView>.Fail(context.Failure, context.Message!);
        var (plan, all) = context.Value;
        var reduction = ActiveReduction(plan, all);
        var original = reduction is null ? null : SplitDays(reduction.FromDays);
        var last = reduction;
        if (original is null || last is null)
            return PlanResult<FrequencyOverviewView>.Fail(PlanFailure.NotAllowed, "No hay ninguna reorganización que revertir.");
        var now = clock.GetUtcNow();
        foreach (var pending in all.Where(p => p.Status == FrequencyProposal.Pending)) { pending.Status = FrequencyProposal.Superseded; pending.DecidedAt = now; }
        var revert = new FrequencyProposal
        {
            Id = Guid.NewGuid(), UserId = userId, PlanId = plan.Id, Kind = "revert", Status = FrequencyProposal.Pending,
            FromDays = string.Join(",", plan.TrainingDays), ToDays = string.Join(",", original), FromSplit = last.ToSplit is null ? null : plan.Split, ToSplit = last.ToSplit is null ? null : last.FromSplit,
            FromMaxSessionMinutes = last.ToMaxSessionMinutes is null ? null : plan.MaxSessionMinutes, ToMaxSessionMinutes = last.ToMaxSessionMinutes is null ? null : last.FromMaxSessionMinutes,
            WeeksAnalysed = 0, LowWeeks = 0, PolicyVersion = FrequencyPolicy.Version, CreatedAt = now,
            Reason = "Vuelves a la distribución anterior por decisión tuya. Se aplica desde el próximo bloque y el historial se conserva.",
            PreviewJson = "{}"
        };
        // The pending row (if any) is withdrawn first so the one-pending-per-plan rule holds when this one is added.
        await db.SaveChangesAsync(ct);
        db.FrequencyProposals.Add(revert);
        all.Add(revert);
        var applied = await ApplyFrequencyAsync(plan, revert, ct);
        if (!applied.Succeeded) return PlanResult<FrequencyOverviewView>.Fail(applied.Failure, applied.Message!);
        return PlanResult<FrequencyOverviewView>.Ok(await OverviewAfterWriteAsync(plan, ct));
    }

    private async Task<FrequencyOverviewView> OverviewAfterWriteAsync(TrainingPlan plan, CancellationToken ct)
    {
        var all = await db.FrequencyProposals.AsNoTracking().Where(p => p.PlanId == plan.Id).OrderBy(p => p.CreatedAt).ToListAsync(ct);
        var pending = all.FirstOrDefault(p => p.Status == FrequencyProposal.Pending);
        return FrequencyOverview(plan, new FrequencyAssessment(FrequencyPattern.OnTrack, plan.TrainingDays.Length, null, 0, 0, T("Tu ritmo se evaluará con las próximas semanas completas.")), pending, all);
    }

    // ---------------------------------------------------------------- omit a session on purpose

    /// <summary>Reasons that say something about the body: only these let the engine adapt the plan after an omission (Premium).</summary>
    private const int MaximumSkipNotes = 1000;
    private static readonly string[] PhysicalSkipReasons = ["Fatigue", "Illness"];

    /// <summary>
    /// Omits a pending session: the user will not do it and does not want it back. It is resolved as <see cref="PlannedSessionStatus.Skipped"/> with a
    /// log without sets (the history is kept), it is not an exposure (no progression), it is not training (the absence clock does not restart) and
    /// the plan keeps going with the next session. Omitting for a reason of agenda (time, equipment, motivation, other) changes nothing else; a
    /// physical reason (fatigue, illness) goes through the usual adaptation (Premium), like any session not completed for that reason.
    /// </summary>
    private async Task<PlanResult<SkipResult>> SkipSessionUnderLockAsync(Guid userId, Guid sessionId, string? reason, string? notes, CancellationToken ct)
    {
        await UseUserClockAsync(userId, ct);
        var plan = await ActivePlanAsync(userId, ct);
        if (plan is null) return PlanResult<SkipResult>.Fail(PlanFailure.NoActivePlan, "No tienes un plan activo.");
        var session = await db.PlannedSessions.FirstOrDefaultAsync(s => s.Id == sessionId && s.PlanId == plan.Id, ct);
        if (session is null) return PlanResult<SkipResult>.Fail(PlanFailure.SessionNotFound, "La sesión no existe.");
        if (await IsLockedAsync(plan, ct)) return PlanResult<SkipResult>.Fail(PlanFailure.PremiumRequired, LockedMessage);
        var canonical = string.IsNullOrWhiteSpace(reason)
            ? "Other"
            : LogSessionValidator.Reasons.FirstOrDefault(r => r != "None" && string.Equals(r, reason.Trim(), StringComparison.OrdinalIgnoreCase));
        if (session.Status != PlannedSessionStatus.Planned)
        {
            // The same skip again (the client lost the answer) is not an error: the session is as it was asked to be left.
            if (canonical is not null && session.Status == PlannedSessionStatus.Skipped && await ReplaySkipAsync(session, canonical, ct) is { } replay)
                return PlanResult<SkipResult>.Ok(replay);
            return PlanResult<SkipResult>.Fail(PlanFailure.AlreadyLogged, "Esta sesión ya está resuelta.");
        }
        if (canonical is null)
            return PlanResult<SkipResult>.Fail(PlanFailure.InvalidRequest, "El motivo no es válido.",
                new Dictionary<string, string[]> { ["reason"] = ["Usa Time, Fatigue, Equipment, Motivation, Illness u Other."] });
        if (canonical == "Illness" && !await HasHealthConsentAsync(userId, ct))
            return PlanResult<SkipResult>.Fail(PlanFailure.HealthConsentRequired, HealthConsentMessage);
        var note = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        if (note is { Length: > MaximumSkipNotes })
            return PlanResult<SkipResult>.Fail(PlanFailure.InvalidRequest, "Las notas son demasiado largas.",
                new Dictionary<string, string[]> { ["notes"] = [$"Máximo {MaximumSkipNotes} caracteres."] });

        var now = clock.GetUtcNow();
        var zone = await zones.ResolveAsync(userId, ct);
        var workout = new WorkoutLog
        {
            Id = Guid.NewGuid(), UserId = userId, PlanId = plan.Id, PlannedSessionId = session.Id, LoggedAt = now, PerformedAt = now,
            PerformedOn = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime), TimeZoneId = zone.Id,
            Outcome = WorkoutOutcome.NotCompleted, NonCompletionReason = canonical, Notes = note
        };
        db.WorkoutLogs.Add(workout);
        session.Status = PlannedSessionStatus.Skipped;
        session.UpdatedAt = now;

        var physical = PhysicalSkipReasons.Contains(canonical);
        var adapted = false;
        if (physical && await subscriptions.HasPremiumAsync(userId, ct))
        {
            var report = await AdaptAsync(plan, session, workout, PrescriptionJson.Read(session.PrescriptionJson), now, ct);
            adapted = report.Applied.Count > 0;
        }
        db.PlanAdaptations.Add(new PlanAdaptation
        {
            Id = Guid.NewGuid(), PlanId = plan.Id, WorkoutLogId = workout.Id, Kind = SkipKind, ExerciseIds = [], SessionsChanged = 0,
            AppliedAt = now, EvidenceAt = now,
            Explanation = $"Sesión omitida a propósito ({canonical}): no cuenta como entrenamiento ni como exposición y el plan sigue con la siguiente."
        });
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex)
        {
            // Two identical requests at once: the second one finds the session already resolved, by the same skip or by something else.
            db.ChangeTracker.Clear();
            if (ex is DbUpdateConcurrencyException
                && await db.PlannedSessions.AsNoTracking().AnyAsync(s => s.Id == sessionId && s.Status == PlannedSessionStatus.Planned, ct))
                // Still pending: what changed under us was a prescription or a date, not this same request. Say so instead of claiming it was resolved.
                return PlanResult<SkipResult>.Fail(PlanFailure.ConcurrentModification, ConcurrentModificationMessage);
            var stored = await db.PlannedSessions.AsNoTracking().FirstOrDefaultAsync(s => s.Id == sessionId, ct);
            if (stored?.Status == PlannedSessionStatus.Skipped && await ReplaySkipAsync(stored, canonical, ct) is { } replay)
                return PlanResult<SkipResult>.Ok(replay);
            return PlanResult<SkipResult>.Fail(PlanFailure.AlreadyLogged, "Esta sesión ya está resuelta.");
        }
        var withheld = await WithholdsAdviceAsync(session.PlanId, userId, ct);
        return PlanResult<SkipResult>.Ok(new SkipResult(ToSessionView(session, workout, withheld: withheld), adapted, SkipMessage(physical, plan.Origin == TrainingPlanOrigin.Manual)));
    }

    // A plan the user wrote is never changed by the engine: the reason is kept, and the message says no more than that.
    private string SkipMessage(bool physical, bool manual) => physical
        ? (manual
            ? T("Sesión omitida. El motivo queda registrado, pero este plan manual no se modifica automáticamente.")
            : T("Sesión omitida. El plan sigue con la siguiente y tiene en cuenta cómo te encuentras."))
        : T("Sesión omitida. El plan sigue con la siguiente; no se ha cambiado nada más.");

    /// <summary>The result of a skip that is already stored, when it is the same one (same reason, no sets); null when the session was resolved otherwise.</summary>
    private async Task<SkipResult?> ReplaySkipAsync(PlannedSession session, string canonical, CancellationToken ct)
    {
        var log = await db.WorkoutLogs.AsNoTracking().Include(l => l.Sets).FirstOrDefaultAsync(l => l.PlannedSessionId == session.Id, ct);
        if (log is null || log.Outcome != WorkoutOutcome.NotCompleted || log.Sets.Count > 0 || log.NonCompletionReason != canonical) return null;
        var manual = await db.TrainingPlans.AsNoTracking().AnyAsync(p => p.Id == session.PlanId && p.Origin == TrainingPlanOrigin.Manual, ct);
        // A review of a manual plan only says the session was read: it is not a change.
        var adapted = await db.PlanAdaptations.AsNoTracking().AnyAsync(a => a.WorkoutLogId == log.Id && a.Kind != SkipKind && !(manual && a.Kind == ReviewKind), ct);
        var withheld = await WithholdsAdviceAsync(session.PlanId, log.UserId, ct);
        return new SkipResult(ToSessionView(session, log, withheld: withheld), adapted, SkipMessage(PhysicalSkipReasons.Contains(canonical), manual));
    }

    /// <summary>The user's recent workouts (any plan) as the recovery advisor needs them: sets done per exercise and how it felt.</summary>
    private async Task<IReadOnlyList<RecoveryExposure>> RecoveryHistoryAsync(Guid userId, DateTimeOffset now, CancellationToken ct)
    {
        var since = now.AddDays(-RecoveryLookbackDays);
        var logs = await db.WorkoutLogs.AsNoTracking().Include(l => l.Sets)
            .Where(l => l.UserId == userId && l.PerformedAt >= since).OrderBy(l => l.PerformedAt).ToListAsync(ct);
        var ids = logs.Select(l => l.PlannedSessionId).ToList();
        var sessions = await db.PlannedSessions.AsNoTracking().Where(s => ids.Contains(s.Id)).ToDictionaryAsync(s => s.Id, ct);
        var stimulus = await StoredStimulusAsync(ct);
        var exposures = new List<RecoveryExposure>();
        foreach (var log in logs)
        {
            if (!sessions.TryGetValue(log.PlannedSessionId, out var session)) continue;
            var loaded = LoadedExercises(log.ExerciseFeedbackJson);
            var tired = MuscleAnswers.NotRecovered(log.MuscleFeedbackJson);
            var prescribed = PrescriptionJson.Read(PrescriptionJson.CompleteStimulus(session.PrescriptionJson, stimulus));
            var exercises = new List<RecoveryExercise>();
            foreach (var group in log.Sets.Where(s => s.Completed).GroupBy(s => s.ExerciseId, StringComparer.OrdinalIgnoreCase))
            {
                var exercise = prescribed.FirstOrDefault(e => string.Equals(e.ExerciseId, group.Key, StringComparison.OrdinalIgnoreCase));
                if (exercise is null) continue;
                exercises.Add(new RecoveryExercise(
                    exercise.PrimaryMuscleGroups.Select(m => m.ToString()).ToList(), EffectiveSecondary(exercise),
                    LoggedSets.EffectiveCount(group), LoggedSets.RecoveryRir(group),
                    loaded.Contains(group.Key) || exercise.PrimaryMuscleGroups.Any(m => tired.Contains(m.ToString())), exercise.ExerciseId,
                    Coefficients(exercise), NotCounted(exercise)));
            }
            exposures.Add(new RecoveryExposure(log.PerformedAt, exercises, log.Recovery, log.SessionRpe, log.PainReported));
        }
        return exposures;
    }

    /// <summary>The runs and rides of the last days. Only a day is stored, so midday of it is assumed, never a time still to come.</summary>
    private async Task<IReadOnlyList<RecoveryCardio>> RecoveryCardioAsync(Guid userId, DateTimeOffset now, CancellationToken ct)
    {
        var since = DateOnly.FromDateTime(now.AddDays(-RecoveryLookbackDays).UtcDateTime);
        var rows = await db.CardioActivities.AsNoTracking().Where(a => a.UserId == userId && a.Date >= since && a.Date <= Today).ToListAsync(ct);
        return rows.Select(a =>
        {
            var midday = new DateTimeOffset(a.Date.ToDateTime(new TimeOnly(12, 0)), TimeSpan.Zero);
            return new RecoveryCardio(midday < now ? midday : now, a.Kind, a.Minutes, a.Hard);
        }).ToList();
    }

    private static HashSet<string> LoadedExercises(string? json)
    {
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(json)) return result;
        try
        {
            foreach (var item in System.Text.Json.JsonDocument.Parse(json).RootElement.EnumerateArray())
                if (item.TryGetProperty("exerciseId", out var id) && item.TryGetProperty("preFatigue", out var fatigue)
                    && string.Equals(fatigue.GetString(), "loaded", StringComparison.OrdinalIgnoreCase) && id.GetString() is { } name)
                    result.Add(name);
        }
        catch (System.Text.Json.JsonException) { }
        return result;
    }

    /// <summary>
    /// The adjustments of the active plan. They belong to the plan (archiving it or creating another leaves them out) and, by default, to the block in
    /// progress: the one of the first pending session (the last one when everything is resolved). An adjustment is in a block when the workout that
    /// caused it is; the ones with no workout (absences, moves) belong to the block when they happened after the last workout of an earlier block.
    /// </summary>
    public async Task<VolumeDecisionsView?> GetVolumeDecisionsAsync(Guid userId, int take, CancellationToken ct)
    {
        var plan = await ActivePlanAsync(userId, ct);
        if (plan is null) return null;
        var rows = await db.LongitudinalDecisions.AsNoTracking()
            .Where(d => d.UserId == userId && d.PlanId == plan.Id)
            .OrderByDescending(d => d.MesocycleSequence).ThenBy(d => d.Muscle).Take(take).ToListAsync(ct);
        return new VolumeDecisionsView(rows.Select(d => new VolumeDecisionView(
            d.MesocycleSequence, d.Muscle, d.Action, d.BaselineSets, d.PreviousSets, d.ProposedSets, Tn(d.Reason) ?? d.Reason, d.PolicyVersion)).ToList());
    }

    public async Task<AdaptationHistoryView?> GetAdaptationsAsync(Guid userId, int take, bool wholePlan, CancellationToken ct)
    {
        await UseUserClockAsync(userId, ct);
        var plan = await ActivePlanAsync(userId, ct);
        if (plan is null) return null;
        // The engine's rows, plus what the user accepted from a recommendation: their own other edits stay out, as before.
        var planRows = db.PlanAdaptations.AsNoTracking().Where(a => a.PlanId == plan.Id && a.Kind != LoadCarryKind
            && (a.Source == null || a.Source != PrescriptionSources.User || a.Kind == AcceptedLoadKind));
        // A pause of the progression rewrites no session and is still a change, as the report of the workout counts it.
        var holdKind = TrainingAutoAdaptationPolicy.DescribeKind(TrainingAutoAdaptationKind.HoldProgression);
        var planChanges = await planRows.CountAsync(
            a => a.Kind != ReviewKind && a.Kind != SkipKind && a.Kind != AcceptedLoadKind && (a.SessionsChanged > 0 || a.Kind == holdKind), ct);
        var planCount = await planRows.CountAsync(ct);

        var all = planRows;
        if (!wholePlan)
        {
            var current = await db.PlannedSessions.AsNoTracking().Where(s => s.PlanId == plan.Id && s.Status == PlannedSessionStatus.Planned)
                              .OrderBy(s => s.SequenceIndex).Select(s => (Guid?)s.MesocycleId).FirstOrDefaultAsync(ct)
                          ?? await db.PlannedSessions.AsNoTracking().Where(s => s.PlanId == plan.Id).OrderByDescending(s => s.SequenceIndex)
                              .Select(s => (Guid?)s.MesocycleId).FirstOrDefaultAsync(ct);
            if (current is { } block)
            {
                var inBlock = db.PlannedSessions.AsNoTracking().Where(s => s.PlanId == plan.Id && s.MesocycleId == block);
                var blockStart = await inBlock.MinAsync(s => (int?)s.SequenceIndex, ct) ?? 0;
                var blockLogIds = await (from log in db.WorkoutLogs.AsNoTracking() join s in inBlock on log.PlannedSessionId equals s.Id select log.Id).ToListAsync(ct);
                var earlier = await (from log in db.WorkoutLogs.AsNoTracking()
                                     join s in db.PlannedSessions.AsNoTracking() on log.PlannedSessionId equals s.Id
                                     where log.PlanId == plan.Id && s.SequenceIndex < blockStart
                                     select (DateTimeOffset?)log.LoggedAt).MaxAsync(ct);
                all = earlier is { } after
                    ? planRows.Where(a => a.WorkoutLogId != null ? blockLogIds.Contains(a.WorkoutLogId.Value) : a.AppliedAt > after)
                    : planRows.Where(a => a.WorkoutLogId == null || blockLogIds.Contains(a.WorkoutLogId.Value));
            }
        }
        var shown = await all.CountAsync(ct);
        var reviews = await all.CountAsync(a => a.Kind == ReviewKind, ct);
        // What the user accepted is theirs: counted apart, never as a change or a session TRAZO adjusted.
        var changes = await all.CountAsync(a => a.Kind != ReviewKind && a.Kind != SkipKind && a.Kind != AcceptedLoadKind && (a.SessionsChanged > 0 || a.Kind == holdKind), ct);
        var adjusted = await all.Where(a => a.Kind != ReviewKind && a.Kind != SkipKind && a.Kind != AcceptedLoadKind).SumAsync(a => (int?)a.SessionsChanged, ct) ?? 0;
        var accepted = await all.CountAsync(a => a.Kind == AcceptedLoadKind, ct);
        var rows = await all.OrderByDescending(a => a.AppliedAt).Take(Math.Clamp(take, 1, 100)).ToListAsync(ct);

        var logIds = rows.Where(a => a.WorkoutLogId is not null).Select(a => a.WorkoutLogId!.Value).ToList();
        var sources = await (from log in db.WorkoutLogs.AsNoTracking()
                             join session in db.PlannedSessions.AsNoTracking() on log.PlannedSessionId equals session.Id
                             where logIds.Contains(log.Id)
                             select new { log.Id, session.Title, log.PerformedOn }).ToDictionaryAsync(x => x.Id, ct);
        var names = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var json in await db.PlannedSessions.AsNoTracking().Where(s => s.PlanId == plan.Id).Select(s => s.PrescriptionJson).ToListAsync(ct))
            foreach (var e in PrescriptionJson.Read(json)) names.TryAdd(e.ExerciseId, NameOf(e.ExerciseId, e.ExerciseNameSnapshot));

        var manual = plan.Origin == TrainingPlanOrigin.Manual;
        var premium = await subscriptions.HasPremiumAsync(userId, ct);
        var entries = rows.Select(a =>
        {
            var refs = a.ExerciseIds.Select(id => new ExerciseRefView(id, names.GetValueOrDefault(id) ?? T(UnknownExerciseName))).ToList();
            var source = a.WorkoutLogId is { } logId && sources.TryGetValue(logId, out var s) ? s : null;
            var summary = manual && a.Kind == ReviewKind ? T(SessionRecordedMessage) : SummaryOf(a, refs);
            return new AdaptationEntryView(
                a.Id, a.AppliedAt, a.Kind, summary, ExplanationOf(a, summary, manual, premium), refs, a.SessionsChanged,
                a.Kind != ReviewKind && (a.SessionsChanged > 0 || a.Kind == holdKind), source is null ? null : TitleOf(source.Title), source?.PerformedOn);
        }).ToList();
        return new AdaptationHistoryView(reviews, changes, adjusted, premium && !manual, entries,
            wholePlan ? "plan" : "block", planChanges, HasEarlier: planCount > shown, AcceptedByUser: accepted);
    }

    /// <summary>One line with the numbers: what changed, in which exercises and for how many sessions.</summary>
    private string SummaryOf(PlanAdaptation a, IReadOnlyList<ExerciseRefView> exercises)
    {
        var names = string.Join(", ", exercises.Select(e => e.Name));
        var sessions = a.SessionsChanged;
        return a.Kind switch
        {
            "reduction_sets" or "muscle_reduce_set" => string.Format(T("Una serie menos en {0} en las próximas {1} sesiones."), names, sessions),
            "muscle_add_set" => string.Format(T("Una serie más en {0} en las próximas {1} sesiones."), names, sessions),
            "restore_sets" => string.Format(T("Se devuelve una serie en {0} ({1} sesiones)."), names, sessions),
            "raise_reserve" => string.Format(T("Una repetición más en reserva en las próximas {0} sesiones."), sessions),
            "deload" => string.Format(T("Descarga: la mitad de las series y dos repeticiones más en reserva en {0} sesiones."), sessions),
            "hold_progression" => T("Progresión de cargas en pausa durante 7 días."),
            LoadUpdateKind => string.Format(T("Nueva carga objetivo en {0}."), names),
            AcceptedLoadKind => AcceptedSummary(a, names),
            ReentryKind => string.Format(T("Vuelta tras una ausencia: {0} sesión(es) más ligeras."), sessions),
            "muscle_priorities" => T("Prioridades musculares actualizadas: se aplican a los bloques que se generen a partir de ahora."),
            "reschedule" => string.Format(T("Programa movido: {0} sesiones cambian de fecha."), sessions),
            SkipKind => T("Sesión omitida a propósito: el plan sigue con la siguiente."),
            ReviewKind => T("Sesión revisada: no hacía falta cambiar el plan."),
            _ => Tn(a.Explanation) ?? a.Explanation
        };
    }

    public async Task<PlanResult<SessionView>> GetSessionAsync(Guid userId, Guid sessionId, CancellationToken ct)
    {
        // The names of the exercises in the person's language and what a weight means for each, as the week reads them (INC-095).
        await UseUserClockAsync(userId, ct);
        var found = await (from s in db.PlannedSessions.AsNoTracking()
                           join p in db.TrainingPlans.AsNoTracking() on s.PlanId equals p.Id
                           where s.Id == sessionId && p.UserId == userId
                           select new { Session = s, p.Origin }).FirstOrDefaultAsync(ct);
        if (found is null) return PlanResult<SessionView>.Fail(PlanFailure.SessionNotFound, "La sesión no existe.");
        var session = found.Session;
        // What the person wrote in their own plan is never translated.
        _generatedPlan = found.Origin == TrainingPlanOrigin.Generated;
        var log = await db.WorkoutLogs.AsNoTracking().Include(l => l.Sets).FirstOrDefaultAsync(l => l.PlannedSessionId == session.Id, ct);
        return PlanResult<SessionView>.Ok(log is null
            ? await PendingViewAsync(session, userId, ct)
            : ToSessionView(session, log, withheld: await WithholdsAdviceAsync(session.PlanId, userId, ct)));
    }

    public async Task<IReadOnlyList<HistoryItem>?> GetHistoryAsync(Guid userId, int take, CancellationToken ct)
    {
        var plan = await ActivePlanAsync(userId, ct);
        if (plan is null) return null;
        var logs = await db.WorkoutLogs.AsNoTracking().Include(l => l.Sets).Where(l => l.PlanId == plan.Id)
            .OrderByDescending(l => l.PerformedAt).Take(Math.Clamp(take, 1, 100)).ToListAsync(ct);
        var ids = logs.Select(l => l.PlannedSessionId).ToList();
        var sessions = await db.PlannedSessions.AsNoTracking().Where(s => ids.Contains(s.Id)).ToDictionaryAsync(s => s.Id, ct);
        return logs.Select(log =>
        {
            var session = sessions[log.PlannedSessionId];
            var planned = PrescriptionJson.Read(session.PrescriptionJson).Sum(e => e.Sets);
            return new HistoryItem(session.Id, session.WeekNumber, session.Date, TitleOf(session.Title), log.Outcome.ToString(),
                log.LoggedAt, log.Sets.Main().Count(s => s.Completed), planned, log.PerformedAt);
        }).ToList();
    }

    /// <summary>
    /// What the user has lifted over time, across every plan they ever had: per exercise (load, estimated one-repetition
    /// maximum, records), weekly sets per muscle and the streak. Read-only, so it also works for a lapsed Premium.
    /// </summary>
    public async Task<PlanLoadView?> GetLoadAsync(Guid userId, CancellationToken ct)
    {
        await UseUserClockAsync(userId, ct);
        var plan = await ActivePlanAsync(userId, ct);
        if (plan is null) return null;
        var position = await PositionAsync(plan, ct);
        var started = position.State != PlanTimeline.NotStarted;

        var sessions = await db.PlannedSessions.AsNoTracking().Where(s => s.PlanId == plan.Id)
            .Select(s => new { s.Id, s.WeekNumber, s.PrescriptionJson }).ToListAsync(ct);
        var logs = await db.WorkoutLogs.AsNoTracking().Where(l => l.PlanId == plan.Id)
            .Select(l => new { l.PlannedSessionId, Completed = l.Sets.Count(s => s.Completed && s.SegmentIndex == 0) }).ToListAsync(ct);
        var weekOfSession = sessions.ToDictionary(s => s.Id, s => s.WeekNumber);
        var plannedByWeek = sessions.GroupBy(s => s.WeekNumber)
            .ToDictionary(g => g.Key, g => (Sets: g.Sum(s => PrescriptionJson.Read(s.PrescriptionJson).Sum(e => e.Sets)), Sessions: g.Count()));
        var loggedByWeek = logs.Where(l => weekOfSession.ContainsKey(l.PlannedSessionId))
            .GroupBy(l => weekOfSession[l.PlannedSessionId])
            .ToDictionary(g => g.Key, g => (Sets: g.Sum(l => l.Completed), Sessions: g.Count()));

        var weeks = new List<WeekLoadView>(plan.TotalWeeks);
        for (var week = 1; week <= plan.TotalWeeks; week++)
        {
            var start = WeekStartOf(plan, week);
            var phase = plan.Phases.FirstOrDefault(p => week >= p.StartPeriod && week <= p.EndPeriod)?.PhaseType;
            var hasPlanned = plannedByWeek.TryGetValue(week, out var planned);
            var reached = started && week <= position.Week;
            loggedByWeek.TryGetValue(week, out var logged);
            weeks.Add(new WeekLoadView(week, start, phase, phase == "deload",
                hasPlanned ? planned.Sets : null, reached ? logged.Sets : null,
                hasPlanned ? planned.Sessions : 0, logged.Sessions));
        }
        return new PlanLoadView(plan.Id, plan.TotalWeeks, position.Week, "sets", weeks, IsSequence(plan) ? "Rotation" : "Week",
            await RollingLoadAsync(plan, sessions.Select(s => (s.WeekNumber, s.PrescriptionJson)).ToList(), position, ct));
    }

    /// <summary>
    /// What the user really received in the last seven days (from the instants of their workouts, whatever the plan period) against what
    /// the current block prescribes per seven days. A period of a plan is a group of sessions, so it is never used as if it were time.
    /// </summary>
    private async Task<RollingLoadView> RollingLoadAsync(
        TrainingPlan plan, IReadOnlyList<(int Week, string Json)> sessions, PlanPosition position, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var since = now.AddDays(-LoadMetrics.PaceWindowDays);
        var recent = await db.WorkoutLogs.AsNoTracking().Include(l => l.Sets)
            .Where(l => l.UserId == plan.UserId && l.PerformedAt > since && l.PerformedAt <= now).ToListAsync(ct);
        var prescribed = sessions.Where(s => s.Week >= 1).ToList();
        var ids = recent.SelectMany(l => l.Sets.Select(s => s.ExerciseId)).Concat(prescribed.SelectMany(s => PrescriptionJson.Read(s.Json).Select(e => e.ExerciseId)))
            .Distinct().ToList();
        var context = await CurrentEngineContextAsync(ct);
        var muscles = (await db.ExerciseCatalog.AsNoTracking().Where(e => ids.Contains(e.Id))
                .Select(e => new { e.Id, e.PrimaryMuscles, e.EffectiveSecondaryMuscles, e.MuscleContributions }).ToListAsync(ct))
            .Where(e => context.Contributions.Covers(e.Id))
            .ToDictionary(e => e.Id, e => (Primary: (IReadOnlyList<string>)e.PrimaryMuscles, Secondary: (IReadOnlyList<string>)e.EffectiveSecondaryMuscles,
                Coefficients: context.Contributions.Contributions(e.Id, e.MuscleContributions),
                Without: NullIfEmpty(context.Contributions.ParticipatingWithoutMagnitude(e.Id)), Unknown: NullIfEmpty(context.Contributions.ParticipationUnknown(e.Id))));

        var windowStart = now.AddDays(-7);
        var workouts = recent.Where(l => l.PerformedAt > windowStart).Select(l => new DoseWorkout(l.PerformedAt,
            l.Sets.Where(s => s.Completed && muscles.ContainsKey(s.ExerciseId)).GroupBy(s => s.ExerciseId)
                .Select(g => new DoseExercise(g.Key, muscles[g.Key].Primary, muscles[g.Key].Secondary, LoggedSets.EffectiveCount(g), muscles[g.Key].Coefficients, muscles[g.Key].Without, muscles[g.Key].Unknown)).ToList())).ToList();

        var slot = SlotsOf(plan).FirstOrDefault(s => s.Contains(position.Week));
        var blockSessions = slot is null ? [] : prescribed.Where(s => slot.Contains(s.Week)).ToList();
        var stored = await StoredStimulusAsync(ct);
        var perSession = blockSessions.Select(s => (IReadOnlyList<DoseExercise>)PrescriptionJson.Read(PrescriptionJson.CompleteStimulus(s.Json, stored))
            .Select(e => new DoseExercise(e.ExerciseId, e.PrimaryMuscleGroups.Select(m => m.ToString()).ToList(), EffectiveSecondary(e), e.Sets, Coefficients(e), WithoutMagnitude(e), UnknownParticipation(e))).ToList());
        return new RollingLoadView(7, windowStart, now, workouts.Count, plan.SessionsPerPeriod,
            LoadMetrics.ObservedSessionsPerSevenDays(recent.Select(l => l.PerformedAt).ToList(), now),
            LoadMetrics.Dose(workouts), slot is null ? [] : LoadMetrics.PrescribedPerSevenDays(perSession, slot.Weeks));
    }

    private async Task<PlanResult<Guid>> ArchiveUnderLockAsync(Guid userId, PlanArchiveReason? reason, Guid? planId, CancellationToken ct)
    {
        var plan = await db.TrainingPlans.FirstOrDefaultAsync(p => p.UserId == userId && p.Status == TrainingPlanStatus.Active, ct);
        if (plan is null) return PlanResult<Guid>.Fail(PlanFailure.NoActivePlan, "No tienes un plan activo.");
        if (planId is { } expected && expected != plan.Id)
            return PlanResult<Guid>.Fail(PlanFailure.ConcurrentModification, ConcurrentModificationMessage);
        plan.Status = TrainingPlanStatus.Archived;
        plan.ArchiveReason = await AllowedArchiveReasonAsync(userId, reason, ct);
        plan.UpdatedAt = clock.GetUtcNow();
        // One UPDATE writes both: the plan is never left archived without its reason, nor with a reason and still active.
        await db.SaveChangesAsync(ct);
        return PlanResult<Guid>.Ok(plan.Id);
    }

    /// <summary>What may be kept of a reason: nothing without the research consent; discomfort needs the health data consent too.</summary>
    private async Task<PlanArchiveReason?> AllowedArchiveReasonAsync(Guid userId, PlanArchiveReason? reason, CancellationToken ct)
    {
        if (reason is null) return null;
        var consent = await db.Users.AsNoTracking().Where(u => u.Id == userId)
            .Select(u => new { u.ResearchConsent, u.HealthConsentAt }).FirstOrDefaultAsync(ct);
        if (consent is not { ResearchConsent: true }) return null;
        // As the health data eraser does with pain as a reason: it stays as any other reason.
        return reason == PlanArchiveReason.Discomfort && consent.HealthConsentAt is null ? PlanArchiveReason.Other : reason;
    }

    // ---------------------------------------------------------------- log + adapt

    /// <summary>
    /// Stores a result against its planned session, even when the workout happened later (or is registered after a newer one).
    /// Idempotency is checked before the active-session state is changed; adaptation is then gated by workout chronology so
    /// an old result enriches history without rolling the already-adapted future prescription backwards.
    /// </summary>
    private async Task<PlanResult<LogResult>> LogSessionUnderLockAsync(Guid userId, Guid sessionId, ParsedLog log, CancellationToken ct)
    {
        await UseUserClockAsync(userId, ct);
        var plan = await ActivePlanAsync(userId, ct);
        if (plan is null) return PlanResult<LogResult>.Fail(PlanFailure.NoActivePlan, "No tienes un plan activo.");
        var session = await db.PlannedSessions.FirstOrDefaultAsync(s => s.Id == sessionId && s.PlanId == plan.Id, ct);
        if (session is null) return PlanResult<LogResult>.Fail(PlanFailure.SessionNotFound, "La sesión no existe.");
        // Without the consent the workout is kept and what it says about health is not. Done first, so a retry compares equal.
        var healthWithheld = false;
        if (!await HasHealthConsentAsync(userId, ct))
        {
            healthWithheld = HealthData.IsCarriedBy(log);
            log = HealthData.Withhold(log);
        }
        // A retry of a request that already succeeded (the client lost the answer) must not fail: when the stored log is
        // the same as the one sent, the saved result is returned again. A different log for the session stays a conflict.
        var existing = await db.WorkoutLogs.AsNoTracking().Include(l => l.Sets).FirstOrDefaultAsync(l => l.PlannedSessionId == session.Id, ct);
        if (log.ClientRequestId is { } requestKey)
        {
            var byKey = await db.WorkoutLogs.AsNoTracking().Include(l => l.Sets)
                .FirstOrDefaultAsync(l => l.UserId == userId && l.ClientRequestId == requestKey, ct);
            if (byKey is not null && byKey.PlannedSessionId != session.Id)
                return PlanResult<LogResult>.Fail(PlanFailure.InvalidRequest, "Ese identificador de petición ya se usó para otra sesión.",
                    new Dictionary<string, string[]> { ["clientRequestId"] = ["Ya se usó para otra sesión."] });
            existing ??= byKey;
        }
        if (existing is not null)
            return await ReplayOrConflictAsync(session, existing, log, ct);
        if (await IsLockedAsync(plan, ct)) return PlanResult<LogResult>.Fail(PlanFailure.PremiumRequired, LockedMessage);
        // There is no window: a session can be registered whenever the plan is active, however late, because the program
        // order (SequenceIndex) and the real time of the workout (PerformedAt) are what the engine reads, not the planned date.
        if (session.Status != PlannedSessionStatus.Planned)
            return PlanResult<LogResult>.Fail(PlanFailure.AlreadyLogged, "Esta sesión ya está registrada.");

        var now = clock.GetUtcNow();
        var zone = await zones.ResolveAsync(userId, ct);
        var performedAt = log.PerformedAt ?? now;
        if (performedAt > now.AddMinutes(FutureToleranceMinutes))
            return PlanResult<LogResult>.Fail(PlanFailure.InvalidRequest, "La fecha del entrenamiento no puede estar en el futuro.",
                new Dictionary<string, string[]> { ["performedAt"] = ["No puede estar en el futuro."] });
        if (performedAt > now) performedAt = now;
        var performedOn = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(performedAt, zone).DateTime);
        if (performedOn < plan.StartDate.AddDays(-plan.ScheduleShiftDays))
            return PlanResult<LogResult>.Fail(PlanFailure.InvalidRequest, "El entrenamiento no puede ser anterior al inicio del plan.",
                new Dictionary<string, string[]> { ["performedAt"] = ["Es anterior al inicio del plan."] });

        var prescribed = PrescriptionJson.Read(session.PrescriptionJson);
        // A session the limitations left empty is not one that can be done: it is reviewed (or skipped), never completed.
        if (prescribed.Count == 0)
            return PlanResult<LogResult>.Fail(PlanFailure.NotAllowed, EmptySessionMessage);
        var errors = new Dictionary<string, string[]>();
        foreach (var set in log.Sets)
        {
            var exercise = prescribed.FirstOrDefault(e => string.Equals(e.ExerciseId, set.ExerciseId, StringComparison.OrdinalIgnoreCase));
            if (exercise is null) errors[$"sets.{set.ExerciseId}"] = ["El ejercicio no pertenece a esta sesión."];
            else if (set.SetNumber > Math.Max(exercise.Sets + 2, exercise.Sets)) errors[$"sets.{set.ExerciseId}"] = [$"Esta sesión prescribe {exercise.Sets} series de este ejercicio."];
        }
        if (errors.Count > 0)
            return PlanResult<LogResult>.Fail(PlanFailure.ExerciseNotInSession, "El registro contiene series que no corresponden a la sesión.", errors);

        var workout = new WorkoutLog
        {
            Id = Guid.NewGuid(), UserId = userId, PlanId = plan.Id, PlannedSessionId = session.Id, LoggedAt = now,
            PerformedAt = performedAt, PerformedOn = performedOn, TimeZoneId = zone.Id, ClientRequestId = log.ClientRequestId,
            Outcome = log.Outcome, NonCompletionReason = log.NonCompletionReason, Recovery = log.Recovery,
            SessionRpe = log.SessionRpe, PainReported = log.Pain, Notes = log.Notes,
            ExerciseFeedbackJson = ExerciseFeedbackText(log),
            MuscleFeedbackJson = MuscleAnswers.Serialize(log.MuscleFeedback),
            RepetitionConvention = log.RepetitionConvention,
            LoadAnswersJson = LoadAnswers.Serialize((log.LoadAnswers ?? [])
                .Where(a => prescribed.Any(e => string.Equals(e.ExerciseId, a.ExerciseId, StringComparison.OrdinalIgnoreCase))).ToList())
        };
        foreach (var set in log.Sets)
            workout.Sets.Add(new WorkoutSetLog
            {
                Id = Guid.NewGuid(), WorkoutLogId = workout.Id, ExerciseId = prescribed.First(e => string.Equals(e.ExerciseId, set.ExerciseId, StringComparison.OrdinalIgnoreCase)).ExerciseId,
                SetNumber = set.SetNumber, SegmentIndex = set.Segment, WeightKg = set.WeightKg, Repetitions = set.Repetitions, Rir = set.Rir,
                Completed = set.Completed, SkippedReason = set.SkippedReason, PainReported = set.Pain
            });
        db.WorkoutLogs.Add(workout);
        await OpenPainHoldsAsync(workout, ct);
        session.Status = log.Outcome switch
        {
            WorkoutOutcome.Completed => PlannedSessionStatus.Completed,
            WorkoutOutcome.Partial => PlannedSessionStatus.Partial,
            _ => PlannedSessionStatus.Skipped
        };
        session.UpdatedAt = now;

        // Automatic adaptation is a Premium feature: without access the session is still recorded, but nothing is adapted.
        // Nothing is adapted from a log whose pain or illness was left out: the engine would read it as a clean one.
        var manual = plan.Origin == TrainingPlanOrigin.Manual;
        var premium = await subscriptions.HasPremiumAsync(userId, ct);
        var report = !healthWithheld && (premium || manual)
            // In a plan the user wrote the engine only reads: without Premium it gives the description, with no recommendation.
            ? await AdaptAsync(plan, session, workout, prescribed, now, ct)
            : !premium
                ? new AdaptationReport([], "none", AdaptationLockedMessage, [], healthWithheld ? [HealthWithheldMessage] : [], Locked: true, Manual: manual)
                : new AdaptationReport([], "none", HealthWithheldMessage, [], [HealthWithheldMessage], Manual: manual);
        report = Localized(report, new Dictionary<string, string>());
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex)
        {
            db.ChangeTracker.Clear();
            var concurrent = await db.WorkoutLogs.AsNoTracking().Include(l => l.Sets).FirstOrDefaultAsync(l => l.PlannedSessionId == session.Id, ct);
            // The session, or a future one it adapts, was changed by another request and this session has no log: nothing was stored.
            if (concurrent is null && ex is DbUpdateConcurrencyException)
                return PlanResult<LogResult>.Fail(PlanFailure.ConcurrentModification, ConcurrentModificationMessage);
            if (concurrent is null) throw;
            // Two identical requests at once: the second one gets the first one's result.
            var stored = await db.PlannedSessions.AsNoTracking().FirstAsync(s => s.Id == session.Id, ct);
            return await ReplayOrConflictAsync(stored, concurrent, log, ct);
        }
        return PlanResult<LogResult>.Ok(new LogResult(ToSessionView(session, workout, withheld: manual && !premium), report));
    }

    /// <summary>How the answers about each exercise are stored; the replay compares what was sent with this same text.</summary>
    private static string? ExerciseFeedbackText(ParsedLog log) => log.ExerciseFeedback is { Count: > 0 }
        ? System.Text.Json.JsonSerializer.Serialize(log.ExerciseFeedback.Select(p => new { exerciseId = p.Key, p.Value.Stimulus, p.Value.Discomfort, p.Value.PreFatigue, Pain = p.Value.Pain ? true : (bool?)null }), new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web) { DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull })
        : null;

    private async Task<PlanResult<LogResult>> ReplayOrConflictAsync(PlannedSession session, WorkoutLog existing, ParsedLog sent, CancellationToken ct)
    {
        var sameRequest = sent.ClientRequestId is { } key && existing.ClientRequestId == key;
        // The same identifier with another content is not a retry: the server does not pick which of the two the person meant.
        if (sameRequest && !SameLog(existing, sent))
            return PlanResult<LogResult>.Fail(PlanFailure.RequestIdReused, "Ese identificador de petición ya se usó para un registro con otro contenido.");
        if (!sameRequest && !SameLog(existing, sent))
            return PlanResult<LogResult>.Fail(PlanFailure.AlreadyLogged, "Esta sesión ya está registrada.");
        var applied = (await db.PlanAdaptations.AsNoTracking().Where(a => a.WorkoutLogId == existing.Id && a.Kind != ReviewKind && a.Kind != LoadCarryKind).OrderBy(a => a.AppliedAt).ToListAsync(ct))
            .Select(a => new AppliedAdaptationView(a.Kind, a.ExerciseIds, a.SessionsChanged, a.Explanation)).ToList();
        var manual = await db.TrainingPlans.AsNoTracking().AnyAsync(p => p.Id == session.PlanId && p.Origin == TrainingPlanOrigin.Manual, ct);
        var report = Localized(new AdaptationReport([], "none", "Este registro ya estaba guardado.", manual ? [] : applied, [], Manual: manual), new Dictionary<string, string>());
        var withheld = await WithholdsAdviceAsync(session.PlanId, existing.UserId, ct);
        return PlanResult<LogResult>.Ok(new LogResult(ToSessionView(session, existing, withheld: withheld), report, Replayed: true));
    }

    /// <summary>True when the stored log holds exactly what the request describes (outcome, notes and every set).</summary>
    private static bool SameLog(WorkoutLog stored, ParsedLog sent)
    {
        if (stored.Outcome != sent.Outcome || stored.NonCompletionReason != sent.NonCompletionReason || stored.Recovery != sent.Recovery
            || stored.SessionRpe != sent.SessionRpe || stored.PainReported != sent.Pain || (stored.Notes ?? "") != (sent.Notes ?? "")
            || stored.ExerciseFeedbackJson != ExerciseFeedbackText(sent) || stored.MuscleFeedbackJson != MuscleAnswers.Serialize(sent.MuscleFeedback)
            || stored.Sets.Count != sent.Sets.Count)
            return false;
        return sent.Sets.All(set => stored.Sets.Any(s =>
            string.Equals(s.ExerciseId, set.ExerciseId, StringComparison.OrdinalIgnoreCase) && s.SetNumber == set.SetNumber && s.SegmentIndex == set.Segment
            && s.WeightKg == set.WeightKg && s.Repetitions == set.Repetitions && s.Rir == set.Rir && s.Completed == set.Completed
            && s.SkippedReason == set.SkippedReason && s.PainReported == set.Pain));
    }

    /// <summary>
    /// Rebuilds the feedback evidence from workouts ordered by <c>PerformedAt</c>, not registration time, then evaluates
    /// session-level and exercise-level answers. Only the newest workout evidence may change the prescription; a late
    /// registration is still retained in history but cannot roll newer decisions back. Accepted actions apply only to
    /// pending sessions after the furthest resolved <c>SequenceIndex</c>, so completed or skipped work is never rewritten.
    /// Cooldowns are anchored to the evidence instant rather than request time, making retries and delayed registration safe.
    /// </summary>
    /// <summary>The sessions an extra repetition in reserve reaches: the next ones, leaving out a deload, which already asks for a far larger reserve.</summary>
    internal static IReadOnlyList<PlannedSession> ReserveWindow(IEnumerable<PlannedSession> upcoming, Func<PlannedSession, bool> isLight, int count) =>
        upcoming.Where(s => !isLight(s)).Take(count).ToList();

    private async Task<AdaptationReport> AdaptAsync(
        TrainingPlan plan, PlannedSession logged, WorkoutLog workout, IReadOnlyList<TrainingExercisePrescription> prescribed,
        DateTimeOffset now, CancellationToken ct)
    {
        await EnsureLoadModesAsync(ct);
        var facts = await FactsAsync(ct);
        var evidence = await ReadEvidenceAsync(plan, workout, logged, ct);
        var (mesocycles, logs, sessions, pain, exposures, recent, evidenceNow) =
            (evidence.Mesocycles, evidence.Logs, evidence.Sessions, evidence.Pain, evidence.Exposures, evidence.Recent, evidence.At);
        // A late log (older than a workout already saved) enters the history but must not change the plan: the plan was
        // already adapted with newer data, and applying an older reading on top would contradict it.
        var isHead = workout.PerformedAt >= evidenceNow;

        var outcome = Evaluate(evidence, prescribed.Select(e => e.ExerciseId).ToArray());

        // A plan the user wrote is never changed by the engine, whatever the subscription: its origin decides, not the plan the person has.
        // The reading above is pure and stays (it is the analysis the person is shown); nothing below it may write. Every automatic write of
        // this method comes after this line, so this is the only place that guards them.
        if (plan.Origin == TrainingPlanOrigin.Manual)
        {
            // The only thing kept is that the session was read: a review says the plan was not changed, which is also what happened. It
            // holds no change of prescription (no changes trace, no source), is not counted as an adaptation and the engine claims nothing.
            if (isHead)
                db.PlanAdaptations.Add(new PlanAdaptation
                {
                    Id = Guid.NewGuid(), PlanId = plan.Id, WorkoutLogId = workout.Id, Kind = ReviewKind, ExerciseIds = [],
                    SessionsChanged = 0, Explanation = outcome.SessionExplanation, AppliedAt = now, EvidenceAt = evidenceNow
                });
            var reading = new AdaptationReport(
                outcome.Exercises.Select(a => new ExerciseAdviceView(a.ExerciseId, a.Action, a.Explanation, a.LoadGuidance is null ? a.NextLoadKg : null, a.SuggestedRepetitions)).ToList(),
                outcome.SessionAction, outcome.SessionExplanation, [], outcome.Notes.ToList(), Manual: true);
            return Localized(await subscriptions.HasPremiumAsync(plan.UserId, ct) ? reading : DescriptiveOnly(reading),
                await NoteNamesAsync(outcome.Notes, prescribed, ct));
        }

        // Sessions that can still change: pending ones AFTER the furthest point of the program already resolved. This is the
        // program order (SequenceIndex), not the planned date: forgotten sessions of the past never use up an adaptation, and
        // a session logged out of order cannot touch the ones before it.
        var resolvedUpTo = Math.Max(logged.SequenceIndex, await db.PlannedSessions.Where(s => s.PlanId == plan.Id && s.Status != PlannedSessionStatus.Planned)
            .Select(s => (int?)s.SequenceIndex).MaxAsync(ct) ?? 0);
        var upcoming = isHead
            ? await db.PlannedSessions
                .Where(s => s.PlanId == plan.Id && s.Status == PlannedSessionStatus.Planned && s.SequenceIndex > resolvedUpTo)
                .OrderBy(s => s.SequenceIndex).Take(40).ToListAsync(ct)
            : [];
        var applied = new List<AppliedAdaptationView>();
        var lateNotes = new List<string>();
        if (!isHead)
            lateNotes.Add("Este entrenamiento es anterior a otros ya registrados: se guarda en el historial sin cambiar el plan.");

        bool IsLightSession(PlannedSession s) =>
            (mesocycles.TryGetValue(s.MesocycleId, out var block) && block.IsDeload) || PrescriptionJson.IsAdaptationDeload(s.PrescriptionJson);

        foreach (var action in isHead ? outcome.Actions : [])
        {
            var targets = action.ExerciseIds.ToHashSet(StringComparer.Ordinal);
            // A change to some exercises counts the sessions that hold each of them, not the next sessions of the plan: in a split an
            // exercise comes back several sessions later. A deload is already lighter and does not use up the change.
            var byExercise = action.Kind is TrainingAutoAdaptationKind.ReduceSets or TrainingAutoAdaptationKind.RestoreSets;
            if (action.Kind == TrainingAutoAdaptationKind.RestoreSets)
            {
                // A set the user's own answers took away stays out for the rest of that block: the fatigue rule does not give it back.
                var blockLogs = logs.Where(l => sessions.TryGetValue(l.PlannedSessionId, out var s) && s.MesocycleId == logged.MesocycleId)
                    .Select(l => (Guid?)l.Id).ToList();
                targets.ExceptWith((await db.PlanAdaptations.AsNoTracking()
                    .Where(a => a.PlanId == plan.Id && a.Kind == MuscleReduceKind && blockLogs.Contains(a.WorkoutLogId))
                    .ToListAsync(ct)).SelectMany(a => a.ExerciseIds));
            }
            var left = targets.ToDictionary(id => id, _ => MaximumFutureSessionsToAdapt, StringComparer.Ordinal);
            var changedIds = new HashSet<string>(StringComparer.Ordinal);
            var changed = 0;
            var changes = new List<SessionChange>();
            IEnumerable<PlannedSession> window = upcoming;
            if (action.Kind == TrainingAutoAdaptationKind.Deload)
                window = IsSequence(plan)
                    ? upcoming.Take(Math.Max(1, plan.SessionsPerPeriod)) // no calendar: the next rotation of sessions
                    : upcoming.Where(s => s.Date <= Today.AddDays(TrainingAutoAdaptationPolicy.DeloadWindowDays));
            // A block the plan already made a deload is not lightened a second time.
            if (action.Kind == TrainingAutoAdaptationKind.Deload)
                window = window.Where(s => !(mesocycles.TryGetValue(s.MesocycleId, out var planned) && planned.IsDeload));
            else if (action.Kind == TrainingAutoAdaptationKind.RaiseReserve)
                // A deload already asks for a reserve far above any block's: it is not made lighter a second time.
                window = ReserveWindow(upcoming, IsLightSession, MaximumFutureSessionsToAdapt);
            else if (action.Kind == TrainingAutoAdaptationKind.HoldProgression)
                window = []; // nothing to rewrite: the pause is read from its record
            foreach (var future in window)
            {
                var json = future.PrescriptionJson;
                var here = targets;
                IReadOnlySet<string> touched = new HashSet<string>(StringComparer.Ordinal);
                if (byExercise)
                {
                    if (IsLightSession(future)) continue;
                    here = PrescriptionJson.Read(json).Select(e => e.ExerciseId)
                        .Where(id => left.GetValueOrDefault(id) > 0).ToHashSet(StringComparer.Ordinal);
                    if (here.Count == 0) continue;
                    foreach (var id in here) left[id]--;
                }
                var ok = action.Kind switch
                {
                    // The automatic cut stops at two sets, also in a lighter session that already asks for few.
                    TrainingAutoAdaptationKind.ReduceSets => TrainingAdaptationPrescriptionAdjuster.TryReduceSets(json, here, out var updated, out _, out touched, minimumSets: 2) && Set(out json, updated),
                    TrainingAutoAdaptationKind.RaiseReserve => TrainingAdaptationPrescriptionAdjuster.TryRaiseReserve(json, out var updated, out _) && Set(out json, updated),
                    TrainingAutoAdaptationKind.RestoreSets => TrainingAdaptationPrescriptionAdjuster.TryRestoreSets(json, here, out var updated, out _, out touched) && Set(out json, updated),
                    TrainingAutoAdaptationKind.Deload => TrainingAdaptationPrescriptionAdjuster.TryApplyDeload(json, out var updated, out _) && Set(out json, updated),
                    _ => false
                };
                if (!ok) continue;
                if (action.Kind != TrainingAutoAdaptationKind.Deload)
                {
                    json = UserAdjustments.KeepFixed(future.PrescriptionJson, json, outcome.BlocksIncreaseFor, out var held);
                    changedIds.UnionWith(touched.Except(held, StringComparer.OrdinalIgnoreCase));
                    if (held.Count > 0 && !lateNotes.Contains(FixedKeptNote)) lateNotes.Add(FixedKeptNote);
                    if (held.Count > 0 && System.Text.Json.Nodes.JsonNode.DeepEquals(
                            System.Text.Json.Nodes.JsonNode.Parse(json), System.Text.Json.Nodes.JsonNode.Parse(future.PrescriptionJson))) continue;
                }
                var closed = Closed(plan, json, facts);
                changes.Add(Modified(future, future.PrescriptionJson, closed.Json));
                Store(future, closed);
                future.UpdatedAt = now;
                changed++;
            }

            // A change that reached no session is neither announced nor recorded, so it does not start a cooldown either.
            if (changed == 0 && action.Kind != TrainingAutoAdaptationKind.HoldProgression) continue;
            var exerciseIds = byExercise ? changedIds.Order(StringComparer.Ordinal).ToArray() : action.ExerciseIds.ToArray();
            db.PlanAdaptations.Add(Traced(new PlanAdaptation
            {
                Id = Guid.NewGuid(), PlanId = plan.Id, WorkoutLogId = workout.Id,
                Kind = TrainingAutoAdaptationPolicy.DescribeKind(action.Kind), ExerciseIds = exerciseIds,
                SessionsChanged = changed, Explanation = action.Explanation, AppliedAt = now, EvidenceAt = evidenceNow
            }, PrescriptionSources.Engine, changes));
            applied.Add(new AppliedAdaptationView(TrainingAutoAdaptationPolicy.DescribeKind(action.Kind), exerciseIds, changed, action.Explanation));
        }

        // Carry the load of the next exposure into the next upcoming session of each exercise (never into a deload block).
        // A load that is not known to be available is never written (see LoadAvailability).
        foreach (var advice in outcome.Exercises.Where(a => a.NextLoadKg is > 0 && a.LoadGuidance is null))
        {
            // A pending pain report freezes the prescribed load: only an explicit load reduction may be written.
            if (outcome.BlocksIncreaseFor(advice.ExerciseId) && advice.Action != nameof(TrainingExerciseProgressionAction.ReduceLoad)) continue;
            // The load belongs to the range it was earned in: it goes to the next session that asks the same of the exercise.
            var done = prescribed.First(e => e.ExerciseId == advice.ExerciseId);
            var next = upcoming.FirstOrDefault(s => PrescriptionJson.Read(s.PrescriptionJson).Any(e =>
                e.ExerciseId == advice.ExerciseId && e.MinRepetitions == done.MinRepetitions && e.MaxRepetitions == done.MaxRepetitions));
            if (next is null) continue;
            if ((mesocycles.TryGetValue(next.MesocycleId, out var meso) && meso.IsDeload) || PrescriptionJson.IsAdaptationDeload(next.PrescriptionJson)) continue;
            if (TrainingAdaptationPrescriptionAdjuster.TrySetLoad(next.PrescriptionJson, advice.ExerciseId, advice.NextLoadKg!.Value,
                    $"Según tu último registro: {advice.Explanation}", out var updated, out _))
            {
                var loadChange = Modified(next, next.PrescriptionJson, updated);
                next.PrescriptionJson = updated;
                next.UpdatedAt = now;
                var explanation = $"Carga objetivo de la próxima sesión: {advice.NextLoadKg.Value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)} kg. {advice.Explanation}";
                // A change is a load the engine moved, or one that differs from what this session asked for. Repeating the
                // load just used is not: told as a change, it would bury the real ones.
                var moved = advice.Action is nameof(TrainingExerciseProgressionAction.IncreaseLoad) or nameof(TrainingExerciseProgressionAction.ReduceLoad)
                    || (done.TargetLoadKg is { } asked && asked != advice.NextLoadKg.Value);
                db.PlanAdaptations.Add(Traced(new PlanAdaptation
                {
                    Id = Guid.NewGuid(), PlanId = plan.Id, WorkoutLogId = workout.Id, Kind = moved ? LoadUpdateKind : LoadCarryKind,
                    ExerciseIds = [advice.ExerciseId], SessionsChanged = 1, Explanation = explanation, AppliedAt = now, EvidenceAt = evidenceNow
                }, PrescriptionSources.Engine, [loadChange]));
                if (moved) applied.Add(new AppliedAdaptationView(LoadUpdateKind, [advice.ExerciseId], 1, explanation));
            }
        }

        var alreadyCut = applied.Where(a => a.Kind == TrainingAutoAdaptationPolicy.DescribeKind(TrainingAutoAdaptationKind.ReduceSets))
            .SelectMany(a => a.ExerciseIds).ToHashSet(StringComparer.Ordinal);
        // A deload, applied now or still running, is the whole answer to the stress behind it: the muscle questions do not change sets
        // on top of it with the same evidence.
        var deloadRunning = applied.Any(a => a.Kind == TrainingAutoAdaptationPolicy.DescribeKind(TrainingAutoAdaptationKind.Deload))
            || recent.Any(r => r.Kind == TrainingAutoAdaptationKind.Deload
                && evidenceNow - r.AppliedAt < TimeSpan.FromDays(TrainingAutoAdaptationPolicy.DeloadWindowDays));
        var feedback = isHead
            ? await MuscleFeedbackAsync(plan, logged, workout, upcoming, mesocycles, exposures, now, evidenceNow, outcome, alreadyCut, deloadRunning, facts, ct)
            : ([], []);
        applied.AddRange(feedback.Applied);

        // A session that was read and needed nothing is also a decision: the user sees that the engine looked at it and why it kept the plan.
        if (isHead && applied.Count == 0)
            db.PlanAdaptations.Add(new PlanAdaptation
            {
                Id = Guid.NewGuid(), PlanId = plan.Id, WorkoutLogId = workout.Id, Kind = ReviewKind, ExerciseIds = [],
                SessionsChanged = 0, Explanation = outcome.SessionExplanation, AppliedAt = now, EvidenceAt = evidenceNow
            });

        var allNotes = outcome.Notes.Concat(feedback.Notes).Concat(lateNotes).ToList();
        return Localized(new AdaptationReport(
            outcome.Exercises.Select(a => new ExerciseAdviceView(a.ExerciseId, a.Action, a.Explanation, a.LoadGuidance is null ? a.NextLoadKg : null, a.SuggestedRepetitions)).ToList(),
            outcome.SessionAction, outcome.SessionExplanation, applied, allNotes), await NoteNamesAsync(allNotes, prescribed, ct));

        static bool Set(out string target, string value) { target = value; return true; }
    }

    /// <summary>
    /// When the sessions of the plans the user wrote called for a pause of the progression (a hold or a deload). The engine writes no row
    /// in such a plan, so the pause is read from the workouts themselves (<see cref="AdaptationPlanner.ReadPauses"/>): nothing is stored
    /// and nothing says a change was applied. Plans of origin Generated keep their rows and are not read here.
    /// </summary>
    private async Task<List<DateTimeOffset>> ManualPlanPausesAsync(Guid userId, IReadOnlyList<WorkoutLog> logs, PainState pain, CancellationToken ct)
    {
        var manualPlans = (await db.TrainingPlans.AsNoTracking().Where(p => p.UserId == userId && p.Origin == TrainingPlanOrigin.Manual)
            .Select(p => p.Id).ToListAsync(ct)).ToHashSet();
        var manualLogs = logs.Where(l => manualPlans.Contains(l.PlanId)).ToList();
        if (manualLogs.Count == 0) return [];
        var ids = manualLogs.Select(l => l.PlannedSessionId).Distinct().ToList();
        var prescriptions = await db.PlannedSessions.AsNoTracking().Where(s => ids.Contains(s.Id))
            .Select(s => new { s.Id, s.PrescriptionJson }).ToDictionaryAsync(s => s.Id, s => s.PrescriptionJson, ct);
        var pauses = new List<DateTimeOffset>();
        foreach (var plan in manualLogs.GroupBy(l => l.PlanId))
        {
            var records = plan.OrderBy(l => l.PerformedAt).ThenBy(l => l.LoggedAt)
                .Where(l => prescriptions.ContainsKey(l.PlannedSessionId))
                .Select(l => SessionRecordOf(l, PrescriptionJson.Read(prescriptions[l.PlannedSessionId]), MuscleAnswers.Read(l.MuscleFeedbackJson), pain)).ToList();
            pauses.AddRange(AdaptationPlanner.ReadPauses(records).Select(p => p.AppliedAt));
        }
        return pauses;
    }

    /// <summary>One logged session as the session-level reading takes it.</summary>
    private static SessionRecord SessionRecordOf(
        WorkoutLog log, IReadOnlyList<TrainingExercisePrescription> exercises, IReadOnlyDictionary<string, MuscleFeedbackInput> answers, PainState pain)
    {
        var work = exercises.Select(e => ((IReadOnlyCollection<string>)e.PrimaryMuscleGroups.Select(m => m.ToString()).ToList(), e.Sets)).ToList();
        var plannedSets = exercises.Sum(e => e.Sets);
        return new SessionRecord(log.PerformedAt, log.Outcome, log.NonCompletionReason,
            SessionRecovery.ForSession(log.Recovery, answers, work), log.PainReported && pain.SessionCounts(log),
            log.SessionRpe, plannedSets > 0 ? Math.Min(1m, (decimal)log.Sets.Main().Count(s => s.Completed) / plannedSets) : null);
    }

    private const string MuscleKindPrefix = "muscle_";
    private const decimal MuscleWeeklyCeiling = 20m;
    private const int MuscleCooldownDays = 14;
    private const int MinimumSetsAfterMuscleCut = 2;
    private const string MuscleReduceKind = MuscleKindPrefix + "reduce_set";
    private const string MuscleAddKind = MuscleKindPrefix + "add_set";

    /// <summary>The set changes made from the post-exercise answers that are still within their cooldown.</summary>
    private async Task<List<PlanAdaptation>> RecentMuscleChangesAsync(Guid planId, DateTimeOffset evidenceNow, CancellationToken ct) =>
        (await db.PlanAdaptations.AsNoTracking()
            .Where(a => a.PlanId == planId && (a.Kind == MuscleAddKind || a.Kind == MuscleReduceKind)).ToListAsync(ct))
        .Where(a => (a.EvidenceAt ?? a.AppliedAt) > evidenceNow.AddDays(-MuscleCooldownDays))
        .ToList();

    /// <summary>
    /// Reads the post-exercise answers (stimulus, discomfort, pre-fatigue) with the engine's muscle-feedback adapter: one set more
    /// after two sessions with low stimulus and good recovery, one set less after repeated high stimulus with fatigue. Discomfort is
    /// never automated: it only produces a note. A change stays for the rest of the block (the sessions with the exercise, never a
    /// deload), has a 14-day cooldown per exercise (an added set, also per muscle) and is stored in the audit.
    /// </summary>
    private async Task<(List<AppliedAdaptationView> Applied, List<string> Notes)> MuscleFeedbackAsync(
        TrainingPlan plan, PlannedSession logged, WorkoutLog workout, List<PlannedSession> upcoming,
        IReadOnlyDictionary<Guid, TrainingMesocycle> mesocycles, IReadOnlyList<ExerciseExposureRecord> exposures,
        DateTimeOffset now, DateTimeOffset evidenceNow, AdaptationOutcome pain, IReadOnlySet<string> alreadyCut, bool deloadRunning,
        ExerciseFacts facts, CancellationToken ct)
    {
        var applied = new List<AppliedAdaptationView>();
        var notes = new List<string>();
        var past = await db.WorkoutLogs.AsNoTracking().Include(l => l.Sets)
            .Where(l => l.PlanId == plan.Id && l.Id != workout.Id)
            .OrderByDescending(l => l.PerformedAt).ThenByDescending(l => l.LoggedAt).Take(12).ToListAsync(ct);
        var stimulus = await StoredStimulusAsync(ct);
        // Sessions the user did NOT answer are kept on purpose: the mapper turns them into neutral exposures, so two low answers
        // separated by unanswered sessions are not read as consecutive. Only when nothing was ever answered is there nothing to read.
        var logs = new[] { workout }.Concat(past).ToList();
        if (logs.All(l => string.IsNullOrWhiteSpace(l.ExerciseFeedbackJson) && string.IsNullOrWhiteSpace(l.MuscleFeedbackJson)))
            return (applied, notes);

        var ids = logs.Select(l => l.PlannedSessionId).ToList();
        var sessions = await db.PlannedSessions.AsNoTracking().Where(s => ids.Contains(s.Id)).ToDictionaryAsync(s => s.Id, ct);
        sessions[logged.Id] = logged;
        // The engine treats records with the same date as ONE session and orders them by date. Two workouts can happen on the same
        // day, so each log gets its own ordinal "day" in chronological order (what matters to the engine is the order and that they differ).
        var ordered = logs.Where(l => sessions.ContainsKey(l.PlannedSessionId)).OrderBy(l => l.PerformedAt).ThenBy(l => l.LoggedAt).ToList();
        bool IsLight(PlannedSession s) =>
            (mesocycles.TryGetValue(s.MesocycleId, out var meso) && meso.IsDeload) || PrescriptionJson.IsAdaptationDeload(s.PrescriptionJson);
        // A deload is light on purpose, so it is never evidence for more or less volume; its discomfort answers still count.
        // A preparation is a deliberately low dose, so its answers about low stimulus say nothing about how much a muscle needs: they never
        // lead to more volume, neither inside the preparation nor in the first blocks after it. What says "too much" (fatigue, discomfort)
        // still counts there, because a conservative reduction is exactly what the preparation wants.
        bool InPreparation(PlannedSession s) => mesocycles.TryGetValue(s.MesocycleId, out var prep) && prep.PhaseType == PreparationPhase.PhaseType;
        List<TrainingMuscleFeedbackRecord> RecordsOf(IReadOnlyList<WorkoutLog> from) => from.Select((l, index) => new TrainingMuscleFeedbackRecord(
            DateOnly.FromDayNumber(index), IsLight(sessions[l.PlannedSessionId]) ? "deload" : l.Outcome.ToString(), l.ExerciseFeedbackJson,
            PrescriptionJson.CompleteStimulus(sessions[l.PlannedSessionId].PrescriptionJson, stimulus))).ToList();
        // The first sessions back after a break are lighter too: what feels little in them never adds volume, what is too much still cuts.
        var returns = await ReturnsAsync(plan.UserId, ordered, ct);
        var withoutPreparation = ordered.Where(l => !InPreparation(sessions[l.PlannedSessionId]) && !returns.Contains(l.Id)).ToList();

        // Every session of the block in progress, tracked: the pending ones carry the changes already made in this request.
        var blockSessions = await db.PlannedSessions
            .Where(s => s.PlanId == plan.Id && s.MesocycleId == logged.MesocycleId).ToListAsync(ct);
        IReadOnlyDictionary<string, decimal> WeekVolume(int week, PlannedSession? changedSession = null, string? changedJson = null) =>
            TrainingMuscleFeedbackMapper.CountPlannedEffectiveSets(blockSessions.Where(s => s.WeekNumber == week)
                .Select(s => PrescriptionJson.CompleteStimulus(
                    changedSession is not null && s.Id == changedSession.Id ? changedJson! : s.PrescriptionJson, stimulus)));
        var planned = WeekVolume(logged.WeekNumber);
        var ceilings = planned.Keys.ToDictionary(m => m, _ => MuscleWeeklyCeiling, StringComparer.Ordinal);
        var maximumSets = TrainingProgramVolumeAllocator.GetMaximumSetsPerExercise(
            Enum.TryParse<TrainingGoal>(plan.Goal, out var goal) ? goal : TrainingGoal.Hypertrophy,
            Enum.TryParse<TrainingExperience>(plan.Experience, out var level) ? level : null);
        // Without the health consent discomfort is never stored, so its absence cannot be what stops an added set.
        var discomfortNotCollected = !await HasHealthConsentAsync(plan.UserId, ct);
        IReadOnlyList<TrainingMuscleFeedbackDecision> FromExercises(IReadOnlyList<WorkoutLog> from) =>
            TrainingMuscleFeedbackAdapter.Evaluate(TrainingMuscleFeedbackMapper.Map(RecordsOf(from)), planned, ceilings,
                maximumSetsPerExercise: maximumSets, discomfortNotCollected: discomfortNotCollected);

        var recentChanges = await RecentMuscleChangesAsync(plan.Id, evidenceNow, ct);
        var cooling = recentChanges.SelectMany(a => a.ExerciseIds).ToHashSet(StringComparer.Ordinal);
        var primary = blockSessions.Concat(sessions.Values).SelectMany(s => PrescriptionJson.Read(s.PrescriptionJson))
            .GroupBy(e => e.ExerciseId, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First().PrimaryMuscleGroups.ToHashSet(), StringComparer.Ordinal);
        var raisedMuscles = recentChanges.Where(a => a.Kind == MuscleAddKind).SelectMany(a => a.ExerciseIds)
            .SelectMany(id => primary.TryGetValue(id, out var of) ? of : []).ToHashSet();

        // The answers about each muscle. A change uses them up: only what was trained after the last one counts for the next.
        var lastChange = new Dictionary<string, DateTimeOffset>(StringComparer.Ordinal);
        foreach (var change in await db.PlanAdaptations.AsNoTracking()
                     .Where(a => a.PlanId == plan.Id && (a.Kind == MuscleAddKind || a.Kind == MuscleReduceKind)).ToListAsync(ct))
            foreach (var muscle in change.ExerciseIds.SelectMany(id => primary.TryGetValue(id, out var of) ? of : []).Select(m => m.ToString()))
                if (!lastChange.TryGetValue(muscle, out var at) || (change.EvidenceAt ?? change.AppliedAt) > at)
                    lastChange[muscle] = change.EvidenceAt ?? change.AppliedAt;
        IReadOnlyList<TrainingMuscleFeedbackDecision> FromMuscles(IReadOnlyList<WorkoutLog> from) => TrainingMuscleAnswerAdapter.Evaluate(
            // Answers older than the comparison window say nothing about how the muscle is doing today.
            MuscleSessions(from.Where(l => (evidenceNow - l.PerformedAt).TotalDays <= LongitudinalPolicy.ComparableGapDays).ToList(),
                    sessions, stimulus, exposures, IsLight)
                .Where(s => !lastChange.TryGetValue(s.Session.Muscle, out var at) || s.At > at).Select(s => s.Session).ToList(),
            maximumSets);
        // Reductions read every workout; additions only read the ones that were not a preparation, and none is made inside one.
        var increases = InPreparation(logged) || returns.Contains(ordered[^1].Id) ? [] : FromMuscles(withoutPreparation).Concat(FromExercises(withoutPreparation))
            .Where(d => d.Action == TrainingMuscleFeedbackAction.AddSet);
        var decisions = FromMuscles(ordered).Concat(FromExercises(ordered)).Where(d => d.Action != TrainingMuscleFeedbackAction.AddSet).Concat(increases).ToList();

        var changedNow = new HashSet<string>(StringComparer.Ordinal);
        foreach (var decision in decisions)
        {
            if (decision.Action is TrainingMuscleFeedbackAction.PauseExercise or TrainingMuscleFeedbackAction.SuggestSwap)
            {
                notes.Add(decision.Explanation);
                continue;
            }
            if (deloadRunning || changedNow.Contains(decision.ExerciseId) || (cooling.Contains(decision.ExerciseId) && !decision.Urgent)) continue;
            var delta = decision.Action == TrainingMuscleFeedbackAction.AddSet ? 1 : -1;
            // The fatigue rule already took a set from this exercise for this workout: the same evidence does not take two.
            if (delta < 0 && alreadyCut.Contains(decision.ExerciseId)) continue;
            // Same precedence as the load and volume engines: a pending pain report (general, or on this exercise) blocks every
            // automatic increase. Reductions stay allowed because they only lower the dose.
            if (delta > 0 && pain.BlocksIncreaseFor(decision.ExerciseId))
            {
                notes.Add("No se añade ninguna serie por feedback muscular porque hay dolor sin resolver.");
                continue;
            }
            // Sets that stay for weeks are added to a muscle once per cooldown, whichever of its exercises takes them.
            var muscles = primary.TryGetValue(decision.ExerciseId, out var found) ? found : [];
            if (delta > 0 && muscles.Overlaps(raisedMuscles)) continue;
            var changed = 0;
            var changes = new List<SessionChange>();
            foreach (var future in upcoming.Where(s => s.MesocycleId == logged.MesocycleId && !IsLight(s)))
            {
                var current = PrescriptionJson.Read(future.PrescriptionJson).FirstOrDefault(e => e.ExerciseId == decision.ExerciseId);
                if (current is null || (delta < 0 && current.Sets <= MinimumSetsAfterMuscleCut)) continue;
                if (TrainingAdaptationPrescriptionAdjuster.TryAdjustSets(future.PrescriptionJson, decision.ExerciseId, delta, out var updated, out _))
                {
                    if (delta > 0)
                    {
                        // The weekly ceiling holds in every week the set reaches, not only in the one just trained.
                        var before = WeekVolume(future.WeekNumber);
                        if (WeekVolume(future.WeekNumber, future, updated).Any(m => m.Value > MuscleWeeklyCeiling && m.Value > before.GetValueOrDefault(m.Key)))
                            continue;
                    }
                    updated = UserAdjustments.KeepFixed(future.PrescriptionJson, updated, pain.BlocksIncreaseFor, out var held);
                    if (held.Count > 0)
                    {
                        if (!notes.Contains(FixedKeptNote)) notes.Add(FixedKeptNote);
                        continue;
                    }
                    var closed = Closed(plan, updated, facts);
                    changes.Add(Modified(future, future.PrescriptionJson, closed.Json));
                    Store(future, closed);
                    future.UpdatedAt = now;
                    changed++;
                }
            }
            if (changed == 0) continue;
            var kind = delta > 0 ? MuscleAddKind : MuscleReduceKind;
            if (delta > 0) raisedMuscles.UnionWith(muscles);
            db.PlanAdaptations.Add(Traced(new PlanAdaptation
            {
                Id = Guid.NewGuid(), PlanId = plan.Id, WorkoutLogId = workout.Id, Kind = kind, ExerciseIds = [decision.ExerciseId],
                SessionsChanged = changed, Explanation = decision.Explanation, AppliedAt = now, EvidenceAt = evidenceNow
            }, PrescriptionSources.Engine, changes));
            applied.Add(new AppliedAdaptationView(kind, [decision.ExerciseId], changed, decision.Explanation));
            // One exercise can be proposed for several of its muscles at once: change it only once.
            changedNow.Add(decision.ExerciseId);
        }
        return (applied, notes);
    }

    /// <summary>Each workout as the muscles it trained directly: what was answered about them and how their lifts went.</summary>
    private static IEnumerable<(DateTimeOffset At, TrainingMuscleSession Session)> MuscleSessions(
        IReadOnlyList<WorkoutLog> chronological, IReadOnlyDictionary<Guid, PlannedSession> sessions,
        IReadOnlyDictionary<string, IReadOnlyList<string>> stimulus, IReadOnlyList<ExerciseExposureRecord> exposures,
        Func<PlannedSession, bool> isLight)
    {
        for (var order = 0; order < chronological.Count; order++)
        {
            var log = chronological[order];
            var session = sessions[log.PlannedSessionId];
            var prescribed = PrescriptionJson.Read(PrescriptionJson.CompleteStimulus(session.PrescriptionJson, stimulus));
            var answers = MuscleAnswers.Read(log.MuscleFeedbackJson);
            var uncomfortable = UncomfortableExercises(log.ExerciseFeedbackJson);
            var done = log.Sets.Where(s => s.Completed).Select(s => s.ExerciseId).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var trained = prescribed.Where(e => done.Contains(e.ExerciseId)).ToList();
            foreach (var muscle in trained.SelectMany(e => e.PrimaryMuscleGroups).Distinct())
            {
                var direct = trained.Where(e => e.PrimaryMuscleGroups.Contains(muscle)).ToList();
                answers.TryGetValue(muscle.ToString(), out var answer);
                yield return (log.PerformedAt, new TrainingMuscleSession(
                    order, muscle.ToString(), answer?.Recovery, answer?.Workload,
                    log.Outcome == WorkoutOutcome.Completed && !isLight(session),
                    direct.Any(e => AdaptationPlanner.PerformanceFellAt(exposures, e.ExerciseId, log.PerformedAt)),
                    trained.Any(e => uncomfortable.Contains(e.ExerciseId)
                        && e.Contributions().ContainsKey(muscle)),   // takes part by the coefficients, as the volume does (V-X), not by the lists alone
                    direct.Select(e => new TrainingMuscleExercise(
                        e.ExerciseId, e.Sets, e.PrimaryMuscleGroups.Select(m => m.ToString()).ToList())).ToList()));
            }
        }
    }

    private static HashSet<string> UncomfortableExercises(string? json)
    {
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(json)) return result;
        try
        {
            foreach (var item in System.Text.Json.JsonDocument.Parse(json).RootElement.EnumerateArray())
                if (item.TryGetProperty("exerciseId", out var id) && item.TryGetProperty("discomfort", out var discomfort)
                    && discomfort.GetString() is "mild" or "strong" && id.GetString() is { } name)
                    result.Add(name);
        }
        catch (System.Text.Json.JsonException) { }
        return result;
    }

    /// <summary>
    /// Whether a swap may bring the replacement's own repetition range: only in generated hypertrophy plans. What a person wrote, and
    /// the ranges of the other goals, are never replaced by the catalog's preferences.
    /// </summary>
    private static bool FitsRepetitions(TrainingPlan plan) =>
        plan.Origin == TrainingPlanOrigin.Generated && string.Equals(plan.Goal, nameof(TrainingGoal.Hypertrophy), StringComparison.Ordinal);

    private static TrainingAutoAdaptationKind KindOf(string name) =>
        Enum.GetValues<TrainingAutoAdaptationKind>().FirstOrDefault(k => TrainingAutoAdaptationPolicy.DescribeKind(k) == name);

    // ---------------------------------------------------------------- alternatives and swaps

    public const string NoExplanationsMessage = "Un plan manual no tiene explicaciones: TRAZO no decidió nada en él.";

    public async Task<PlanResult<SessionRealization>> GetRealizationAsync(Guid userId, Guid sessionId, CancellationToken ct)
    {
        var plan = await ActivePlanAsync(userId, ct);
        if (plan is null) return PlanResult<SessionRealization>.Fail(PlanFailure.NoActivePlan, "No tienes un plan activo.");
        var session = await db.PlannedSessions.AsNoTracking().FirstOrDefaultAsync(s => s.Id == sessionId && s.PlanId == plan.Id, ct);
        if (session is null) return PlanResult<SessionRealization>.Fail(PlanFailure.SessionNotFound, "La sesión no existe.");
        var log = await db.WorkoutLogs.AsNoTracking().Include(l => l.Sets).FirstOrDefaultAsync(l => l.PlannedSessionId == session.Id && l.UserId == userId, ct);
        if (log is null) return PlanResult<SessionRealization>.Fail(PlanFailure.SessionNotFound, "Esta sesión no tiene un entrenamiento registrado.");
        var slots = PrescriptionJson.Read(session.PrescriptionJson).Select(e => new PrescribedSlot(e.ExerciseId, e.Sets)).ToList();
        return PlanResult<SessionRealization>.Ok(SessionRealization.Of(session.Id, log.Outcome.ToString(), slots, log.Sets));
    }

    public async Task<PlanResult<ExplanationResult>> GetExplanationAsync(Guid userId, Guid sessionId, string exerciseId, CancellationToken ct)
    {
        var plan = await ActivePlanAsync(userId, ct);
        if (plan is null) return PlanResult<ExplanationResult>.Fail(PlanFailure.NoActivePlan, "No tienes un plan activo.");
        // The session is looked up inside the user's own plan, so another user's session is simply not found.
        var session = await db.PlannedSessions.AsNoTracking().FirstOrDefaultAsync(s => s.Id == sessionId && s.PlanId == plan.Id, ct);
        if (session is null) return PlanResult<ExplanationResult>.Fail(PlanFailure.SessionNotFound, "La sesión no existe.");
        if (!PrescriptionJson.Read(session.PrescriptionJson).Any(e => string.Equals(e.ExerciseId, exerciseId, StringComparison.OrdinalIgnoreCase)))
            return PlanResult<ExplanationResult>.Fail(PlanFailure.ExerciseNotInSession, "Ese ejercicio no está en la sesión.");
        var generated = plan.Origin == TrainingPlanOrigin.Generated;
        var premium = await subscriptions.HasPremiumAsync(plan.UserId, ct);
        var access = ExplanationPolicy.For(premium, generated, lapsed: generated && !premium);
        if (access == ExplanationAccess.None) return PlanResult<ExplanationResult>.Fail(PlanFailure.NotAllowed, NoExplanationsMessage);

        var rows = (await db.PlanAdaptations.AsNoTracking().Where(a => a.PlanId == plan.Id && a.ChangesJson != null)
            .Select(a => new { a.Id, a.AppliedAt, a.ChangesJson }).ToListAsync(ct)).Select(a => new StoredDecision(a.Id, a.AppliedAt, a.ChangesJson)).ToList();
        var slot = DecisionHistory.Of(session.Id, exerciseId, PrescriptionJson.SwappedFrom(session.PrescriptionJson, exerciseId), rows);
        DecisionRecord? decision = null; VolumeChange? volume = null;
        if (slot.Chain.Count > 0)
        {
            var head = rows.Single(r => r.AdaptationId == slot.Chain[0].AdaptationId);
            decision = DecisionAuthorship.Read(head.ChangesJson).Record;
            var changes = PrescriptionChangeTrace.Read(head.ChangesJson!).Where(c => c.SessionId == session.Id).ToList();
            if (decision is not null && changes.Count > 0) volume = PrescriptionVolumeChange.Of(changes, decision.Author);
        }
        // The engine's own reasons: only what it recorded when it placed the exercise, and only while the exercise is still its own selection. An unreadable row reads as "not recorded".
        EngineSelectionFacts? engine = null; EngineRecordView? record = null;
        if (slot.EngineReasonApplies)
        {
            var stored = await db.PlanEngineFacts.AsNoTracking().FirstOrDefaultAsync(f => f.SessionId == session.Id && f.ExerciseId == exerciseId, ct);
            var reading = stored is null ? null : EngineFactsStore.Read(stored.FactsJson);
            if (stored is not null && reading is { State: EngineFactsReadState.Valid, Facts: { } facts })
            {
                // A later engine decision on the session (a new session time, a limitation) may have changed what this reason was about: the record is then reported as incomplete.
                var laterDecision = slot.Chain.Any(c => c.DecidedAt > stored.RecordedAt);
                var complete = !facts.Truncated && !stored.Truncated && !laterDecision;
                engine = complete ? facts : facts with { Truncated = true };
                record = new(stored.Origin, stored.RecordedAt, stored.EngineVersion, complete, stored.AdaptationId);
            }
        }
        var explanation = DecisionExplanations.ForSlot(slot, decision, engine, volume);
        return PlanResult<ExplanationResult>.Ok(new ExplanationResult(access == ExplanationAccess.Full ? "full" : "history", access == ExplanationAccess.ReadOnlyHistory, explanation, record));
    }

    public async Task<PlanResult<AlternativesResult>> GetAlternativesAsync(
        Guid userId, Guid sessionId, string exerciseId, int limit, CancellationToken ct)
    {
        var context = await SessionContextAsync(userId, sessionId, exerciseId, ct);
        if (context.Failure is not null) return PlanResult<AlternativesResult>.Fail(context.Failure.Value, context.Message!);
        var alternatives = FindAlternatives(context, limit);
        return PlanResult<AlternativesResult>.Ok(new AlternativesResult(
            exerciseId,
            alternatives.Alternatives.Select(a => new AlternativeView(
                a.ExerciseId, NameOf(a.ExerciseId, a.Name), a.MovementPattern, a.PrimaryMuscleGroups, a.RequiredEquipment, a.MatchLevel,
                a.Similarity, a.LostMuscles, a.LostFunctions, a.LessLoadable, TrainingAlternativeSuitability.Of(a))).ToList(),
            Tn(alternatives.Message)));
    }

    private async Task<PlanResult<SessionView>> SwapExerciseUnderLockAsync(
        Guid userId, Guid sessionId, string exerciseId, string replacementId, bool applyToRemainingBlock, CancellationToken ct)
    {
        var context = await SessionContextAsync(userId, sessionId, exerciseId, ct);
        if (context.Failure is not null) return PlanResult<SessionView>.Fail(context.Failure.Value, context.Message!);
        if (context.Session!.Status != PlannedSessionStatus.Planned)
            return PlanResult<SessionView>.Fail(PlanFailure.NotAllowed, "Solo se pueden cambiar ejercicios de sesiones pendientes.");

        var replacement = FindAlternatives(context, 10).Alternatives
            .FirstOrDefault(a => string.Equals(a.ExerciseId, replacementId, StringComparison.OrdinalIgnoreCase));
        var candidate = replacement is null ? null
            : context.Candidates!.FirstOrDefault(c => string.Equals(c.ExerciseId, replacement.ExerciseId, StringComparison.OrdinalIgnoreCase));
        if (candidate is null)
            return PlanResult<SessionView>.Fail(PlanFailure.NotAllowed, "Ese ejercicio no es una alternativa válida para tu perfil.");

        var now = clock.GetUtcNow();
        var targets = new List<PlannedSession> { context.Session };
        if (applyToRemainingBlock)
            targets.AddRange(await db.PlannedSessions.Where(s => s.PlanId == context.Plan!.Id && s.MesocycleId == context.Session.MesocycleId
                && s.Status == PlannedSessionStatus.Planned && s.SequenceIndex > context.Session.SequenceIndex).ToListAsync(ct));
        var primarySwapped = false;
        var swaps = new List<SessionChange>();
        var slots = new List<SlotSupersession>();
        var priorDecisions = await PriorDecisionsAsync(context.Plan!.Id, ct);
        var presses = LimitationRules.PressIds(context.Candidates!);
        var facts = ExerciseFacts.From(context.Candidates!);
        foreach (var target in targets)
        {
            if (!TrainingAdaptationPrescriptionAdjuster.TrySwapExercise(target.PrescriptionJson, exerciseId, candidate, out var updated, out _,
                    FitsRepetitions(context.Plan!), context.Plan!.PriorityLifts)) continue;
            var closed = Closed(context.Plan!, LimitationRules.ProtectStored(updated, context.Plan!.Limitations, presses), facts);
            // What this decision replaces is read before the prescription changes: a recorded decision, else the engine's own selection.
            slots.Add(DecisionHistory.Resolve(target.Id, exerciseId, PrescriptionJson.SwappedFrom(target.PrescriptionJson, exerciseId), priorDecisions));
            swaps.Add(Modified(target, target.PrescriptionJson, closed.Json));
            Store(target, closed);
            target.UpdatedAt = now;
            primarySwapped |= ReferenceEquals(target, context.Session);
        }
        if (!primarySwapped)
            return PlanResult<SessionView>.Fail(PlanFailure.NotAllowed, "No se pudo cambiar el ejercicio: ya está en la sesión o no existe.");
        // The user's own decision, recorded in the same save as the prescription it changes.
        db.PlanAdaptations.Add(Traced(new PlanAdaptation
        {
            Id = Guid.NewGuid(), PlanId = context.Plan!.Id, Kind = SwapKind, ExerciseIds = [exerciseId, candidate.ExerciseId],
            SessionsChanged = swaps.Count, AppliedAt = now,
            Explanation = applyToRemainingBlock
                ? "El usuario cambió un ejercicio por otro en esta sesión y en las pendientes del bloque."
                : "El usuario cambió un ejercicio por otro en esta sesión."
        }, PrescriptionSources.User, swaps,
            applyToRemainingBlock ? PrescriptionChangeTrace.BlockScope : PrescriptionChangeTrace.SessionScope,
            DecisionAuthorship.ForUserSwap(
                exerciseId, candidate.ExerciseId, applyToRemainingBlock ? PrescriptionChangeTrace.BlockScope : PrescriptionChangeTrace.SessionScope, now,
                context.Session.MesocycleId, targets.Count, slots,
                new AlternativeComparison(replacement!.MatchLevel, replacement.Similarity, replacement.LostMuscles, replacement.LostFunctions, replacement.LessLoadable, replacement.InRotationPool))));
        if (!await SaveUnlessConflictAsync(ct)) return PlanResult<SessionView>.Fail(PlanFailure.ConcurrentModification, ConcurrentModificationMessage);
        return PlanResult<SessionView>.Ok(await PendingViewAsync(context.Session, userId, ct));
    }

    /// <summary>The decisions already stored for the plan (swaps and additions the user made), so a new decision can say which one it replaces.</summary>
    private async Task<List<StoredDecision>> PriorDecisionsAsync(Guid planId, CancellationToken ct) =>
        (await db.PlanAdaptations.AsNoTracking().Where(a => a.PlanId == planId && a.ChangesJson != null && (a.Kind == SwapKind || a.Kind == AddKind))
            .Select(a => new { a.Id, a.AppliedAt, a.ChangesJson }).ToListAsync(ct))
        .Select(a => new StoredDecision(a.Id, a.AppliedAt, a.ChangesJson)).ToList();

    /// <summary>
    /// Adds one exercise to a single pending session. It is part of that session only: it is logged, counts for the history, the
    /// progress and the load like any other, but it is never copied to other sessions or blocks.
    /// </summary>
    private async Task<PlanResult<SessionView>> AddExerciseUnderLockAsync(Guid userId, Guid sessionId, AddExerciseRequest request, CancellationToken ct)
    {
        await UseUserClockAsync(userId, ct);
        var plan = await ActivePlanAsync(userId, ct);
        if (plan is null) return PlanResult<SessionView>.Fail(PlanFailure.NoActivePlan, "No tienes un plan activo.");
        if (await IsLockedAsync(plan, ct)) return PlanResult<SessionView>.Fail(PlanFailure.PremiumRequired, LockedMessage);
        var session = await db.PlannedSessions.FirstOrDefaultAsync(s => s.Id == sessionId && s.PlanId == plan.Id, ct);
        if (session is null) return PlanResult<SessionView>.Fail(PlanFailure.SessionNotFound, "La sesión no existe.");
        var window = WindowCheck(plan, session);
        if (window is not null) return PlanResult<SessionView>.Fail(PlanFailure.SessionOutOfWindow, window);
        if (session.Status != PlannedSessionStatus.Planned)
            return PlanResult<SessionView>.Fail(PlanFailure.NotAllowed, "Solo se pueden añadir ejercicios a sesiones pendientes.");

        var errors = new Dictionary<string, string[]>();
        var sets = request.Sets ?? 3;
        var min = request.MinRepetitions ?? 8;
        var max = request.MaxRepetitions ?? Math.Max(min, 12);
        var unstated = request.MinRepetitions is null && request.MaxRepetitions is null;
        var rest = request.RestSeconds ?? 90;
        if (sets is < 1 or > 10) errors["sets"] = ["Las series deben estar entre 1 y 10."];
        if (min is < 1 or > 50) errors["minRepetitions"] = ["Las repeticiones mínimas deben estar entre 1 y 50."];
        if (max < min || max > 100) errors["maxRepetitions"] = ["Las repeticiones máximas deben ser al menos las mínimas y no pasar de 100."];
        if (request.TargetRir is < 0 or > 10) errors["targetRir"] = ["El RIR debe estar entre 0 y 10."];
        if (rest is < 0 or > 600) errors["restSeconds"] = ["El descanso debe estar entre 0 y 600 segundos."];
        if (errors.Count > 0)
            return PlanResult<SessionView>.Fail(PlanFailure.InvalidRequest, "Revisa los datos del ejercicio.", errors);

        var candidates = (await LoadCandidatesAsync(ct)).Candidates;
        var candidate = candidates.FirstOrDefault(c => string.Equals(c.ExerciseId, request.ExerciseId, StringComparison.OrdinalIgnoreCase));
        if (candidate is null)
            return PlanResult<SessionView>.Fail(PlanFailure.InvalidRequest, "El ejercicio no existe en el catálogo.",
                new Dictionary<string, string[]> { ["exerciseId"] = ["El ejercicio no existe en el catálogo."] });
        var prescribed = PrescriptionJson.Read(session.PrescriptionJson);
        if (prescribed.Any(e => string.Equals(e.ExerciseId, candidate.ExerciseId, StringComparison.OrdinalIgnoreCase)))
            return PlanResult<SessionView>.Fail(PlanFailure.NotAllowed, "Ese ejercicio ya está en la sesión.");
        // The user chooses freely, but never something the profile rules out (injuries or exercises they excluded).
        var excluded = plan.ExcludedExerciseIds.Concat(LimitationRules.ExcludedExerciseIds(plan.Limitations, candidates, plan.AvailableEquipment, plan.ExcludedExerciseIds))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (excluded.Contains(candidate.ExerciseId))
            return PlanResult<SessionView>.Fail(PlanFailure.NotAllowed, "Ese ejercicio no es compatible con tu perfil.");

        if (unstated && string.Equals(plan.Goal, nameof(TrainingGoal.Hypertrophy), StringComparison.Ordinal) &&
            candidate.HypertrophyPreferredRepRange is { } preferred)
            (min, max) = (preferred.Min, preferred.Max);

        var exercise = new TrainingExercisePrescription(
            candidate.ExerciseId, candidate.CatalogVersion, candidate.Name, prescribed.Count == 0 ? 1 : prescribed.Max(e => e.Order) + 1, sets,
            min, max, request.TargetRir ?? 2m, rest, TrainingProgressionRule.DoubleProgression, "Añadido por el usuario a esta sesión.",
            candidate.PrimaryMuscleGroups, candidate.SecondaryMuscleGroups,
                    EffectiveSecondaryMuscleGroups: candidate.EffectiveSecondaryMuscleGroups ?? [], MuscleContributions: candidate.MuscleContributions, ParticipatingWithoutMagnitude: candidate.ParticipatingWithoutMagnitude, ParticipationUnknown: candidate.ParticipationUnknown);
        var beforeAdd = session.PrescriptionJson;
        Store(session, Closed(plan, LimitationRules.ProtectStored(
            PrescriptionJson.AppendExtra(session.PrescriptionJson, exercise), plan.Limitations, LimitationRules.PressIds(candidates)),
            ExerciseFacts.From(candidates)));
        session.UpdatedAt = clock.GetUtcNow();
        db.PlanAdaptations.Add(Traced(new PlanAdaptation
        {
            Id = Guid.NewGuid(), PlanId = plan.Id, Kind = AddKind, ExerciseIds = [candidate.ExerciseId], SessionsChanged = 1, AppliedAt = session.UpdatedAt,
            Explanation = "El usuario añadió un ejercicio a esta sesión."
        }, PrescriptionSources.User, [Modified(session, beforeAdd, session.PrescriptionJson)], null,
            DecisionAuthorship.ForUserAddition(candidate.ExerciseId, session.UpdatedAt, session.MesocycleId, session.Id)));
        if (!await SaveUnlessConflictAsync(ct)) return PlanResult<SessionView>.Fail(PlanFailure.ConcurrentModification, ConcurrentModificationMessage);
        return PlanResult<SessionView>.Ok(await PendingViewAsync(session, userId, ct));
    }

    private sealed record SessionContext(
        PlanFailure? Failure, string? Message, TrainingPlan? Plan, PlannedSession? Session,
        TrainingExercisePrescription? Exercise, IReadOnlyList<TrainingExerciseCandidate>? Candidates, IReadOnlyList<TrainingExercisePrescription>? Prescribed);

    private async Task<SessionContext> SessionContextAsync(Guid userId, Guid sessionId, string exerciseId, CancellationToken ct)
    {
        await UseUserClockAsync(userId, ct);
        var plan = await ActivePlanAsync(userId, ct);
        if (plan is null) return new(PlanFailure.NoActivePlan, "No tienes un plan activo.", null, null, null, null, null);
        if (await IsLockedAsync(plan, ct)) return new(PlanFailure.PremiumRequired, LockedMessage, null, null, null, null, null);
        var session = await db.PlannedSessions.FirstOrDefaultAsync(s => s.Id == sessionId && s.PlanId == plan.Id, ct);
        if (session is null) return new(PlanFailure.SessionNotFound, "La sesión no existe.", null, null, null, null, null);
        var window = WindowCheck(plan, session);
        if (window is not null) return new(PlanFailure.SessionOutOfWindow, window, null, null, null, null, null);
        var prescribed = PrescriptionJson.Read(session.PrescriptionJson);
        var exercise = prescribed.FirstOrDefault(e => string.Equals(e.ExerciseId, exerciseId, StringComparison.OrdinalIgnoreCase));
        if (exercise is null) return new(PlanFailure.ExerciseNotInSession, "El ejercicio no pertenece a esta sesión.", null, null, null, null, null);
        var candidates = (await LoadCandidatesAsync(ct)).Candidates;
        return new(null, null, plan, session, exercise, candidates, prescribed);
    }

    private static TrainingAlternativeResult FindAlternatives(SessionContext context, int limit)
    {
        var plan = context.Plan!;
        var excluded = plan.ExcludedExerciseIds
            .Concat(LimitationRules.ExcludedExerciseIds(plan.Limitations, context.Candidates!, plan.AvailableEquipment, plan.ExcludedExerciseIds))
            .Concat(context.Prescribed!.Select(e => e.ExerciseId))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        return TrainingExerciseAlternativeFinder.Find(
            context.Exercise!.ExerciseId, context.Exercise.PrimaryMuscleGroups, context.Candidates!, excluded,
            GoalOf(plan), ExperienceOf(plan), plan.AvailableEquipment,
            Math.Clamp(limit, 1, 10));
    }

    // ---------------------------------------------------------------- generation of later blocks

    private async Task<TrainingPlan?> ActivePlanAsync(Guid userId, CancellationToken ct)
    {
        var plan = await db.TrainingPlans.Include(p => p.Phases).Include(p => p.Mesocycles)
            .FirstOrDefaultAsync(p => p.UserId == userId && p.Status == TrainingPlanStatus.Active, ct);
        _generatedPlan = plan is null || plan.Origin == TrainingPlanOrigin.Generated;
        return plan;
    }

    private async Task<WeekView> BuildWeekAsync(TrainingPlan plan, PlanPosition position, CancellationToken ct, bool describe = true)
    {
        var slots = SlotsOf(plan);
        var slot = slots.First(s => s.Contains(position.Week));
        var locked = await IsLockedAsync(plan, ct);
        var mesocycle = plan.Mesocycles.FirstOrDefault(m => m.Sequence == slot.Sequence);
        if (mesocycle is null)
        {
            // A generated plan without Premium stays readable, but a GET must not silently create its next block.
            if (locked)
                return new WeekView(plan.Id, position.Week, WeekStartOf(plan, position.Week), WeekEndOf(plan, position.Week),
                    position.State.ToString(), null, [], Locked: true);
            mesocycle = await GenerateMesocycleAsync(plan, slot, ct);
            if (mesocycle is null)
                return new WeekView(plan.Id, position.Week, WeekStartOf(plan, position.Week), WeekEndOf(plan, position.Week),
                    "GenerationFailed", null, []);
        }

        if (!describe)
            return new WeekView(plan.Id, position.Week, WeekStartOf(plan, position.Week), WeekEndOf(plan, position.Week),
                position.State.ToString(), null, [], locked);

        var sessions = await db.PlannedSessions.AsNoTracking()
            .Where(s => s.PlanId == plan.Id && s.WeekNumber == position.Week).OrderBy(s => s.SequenceIndex).ToListAsync(ct);
        var ids = sessions.Select(s => s.Id).ToList();
        var logs = await db.WorkoutLogs.AsNoTracking().Include(l => l.Sets).Where(l => ids.Contains(l.PlannedSessionId)).ToListAsync(ct);
        var weekStart = WeekStartOf(plan, position.Week);
        var guidance = await GuidanceAsync(plan.UserId, sessions, await subscriptions.HasPremiumAsync(plan.UserId, ct), ct);
        return new WeekView(
            plan.Id, position.Week, weekStart, weekStart?.AddDays(6), position.State.ToString(),
            new MesocycleView(mesocycle.Sequence, mesocycle.PhaseType, mesocycle.IsDeload, mesocycle.StartWeek, mesocycle.Weeks,
                position.Week - mesocycle.StartWeek + 1),
            sessions.Select(s => ToSessionView(s, logs.FirstOrDefault(l => l.PlannedSessionId == s.Id), guidance)).ToList(), locked);
    }

    /// <summary>
    /// The latest completed sets of every exercise in the supplied generated sessions, from any session of the user
    /// (so a new plan can still start from loads lifted in an earlier plan). The proposed load repeats the
    /// heaviest load of that day, or adds one increment when every completed set reached the top of the range.
    /// </summary>
    private async Task LoadLastPerformanceAsync(
        Guid userId, IReadOnlyList<PlannedSession> sessions, bool premium, SessionGuidance guidance, CancellationToken ct)
    {
        // One reading for each way an exercise is prescribed: a heavy day and a volume day are judged on their own work.
        var wanted = new HashSet<LastKey>();
        foreach (var s in sessions)
            foreach (var e in PrescriptionJson.Read(s.PrescriptionJson))
            {
                wanted.Add(LastKey.Of(e.ExerciseId, e));
                // The exercise a swapped one replaced: its last performance is a reference for the replacement (see SwapContinuity).
                if (PrescriptionJson.SwappedFrom(s.PrescriptionJson, e.ExerciseId) is { } original) wanted.Add(LastKey.Of(original, e));
            }
        if (wanted.Count == 0) return;
        var ids = wanted.Select(k => k.ExerciseId).Distinct().ToList();
        var rows = await (from set in db.WorkoutSetLogs.AsNoTracking()
                          join log in db.WorkoutLogs.AsNoTracking() on set.WorkoutLogId equals log.Id
                          where log.UserId == userId && ids.Contains(set.ExerciseId) && set.Completed && set.SegmentIndex == 0
                          select new { set.ExerciseId, log.Id, log.PlannedSessionId, LoggedAt = log.PerformedAt, log.PerformedOn, set.SetNumber, set.WeightKg, set.Repetitions, set.Rir, set.PainReported })
            .ToListAsync(ct);
        foreach (var byExercise in rows.Where(r => r.WeightKg is > 0).GroupBy(r => r.ExerciseId))
            guidance.Lifted[byExercise.Key] = byExercise.GroupBy(r => r.Id).OrderByDescending(g => g.First().LoggedAt).First().Max(r => r.WeightKg!.Value);
        await EnsureLoadModesAsync(ct);
        // What the progression reads of each time, so that a heavier load is proposed by its rule and by no other one.
        var loads = guidance.Loads = await loadSource.ReadAsync(userId, ct);
        var records = premium
            ? await ViewExposuresAsync(userId, ids, ct)
            : new Dictionary<string, IReadOnlyList<ExerciseExposureRecord>>(StringComparer.Ordinal);
        // A set done with pain is never what a load is proposed from, and an exercise done with pain (told on the session or on
        // the exercise, also once confirmed as gone) never earns more load: only a normal session afterwards does.
        var painful = await PainfulExposuresAsync(userId, ct);
        var newest = rows.GroupBy(r => r.ExerciseId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(r => r.LoggedAt).First().Id, StringComparer.Ordinal);
        rows = rows.Where(r => !r.PainReported).ToList();

        // The range each of those workouts was asked for, read from the prescription of the session it was done in.
        var doneIn = rows.Select(r => r.PlannedSessionId).Distinct().ToList();
        var asked = new Dictionary<(Guid, string), (int Min, int Max)>();
        foreach (var session in await db.PlannedSessions.AsNoTracking().Where(s => doneIn.Contains(s.Id))
                     .Select(s => new { s.Id, s.PrescriptionJson }).ToListAsync(ct))
            foreach (var e in PrescriptionJson.Read(session.PrescriptionJson))
                asked[(session.Id, e.ExerciseId)] = (e.MinRepetitions, e.MaxRepetitions);

        foreach (var key in wanted)
        {
            var all = rows.Where(r => r.ExerciseId == key.ExerciseId).ToList();
            if (all.Count == 0) continue;
            var comparable = all.Where(r => asked.TryGetValue((r.PlannedSessionId, r.ExerciseId), out var range)
                                            && range == (key.Min, key.Max)).ToList();
            var source = comparable.Count > 0 ? comparable : all;
            var history = source.GroupBy(r => r.Id).OrderByDescending(g => g.First().LoggedAt).ToList();
            var latest = history[0];
            var sets = latest.OrderBy(r => r.SetNumber).ToList();
            var heaviest = sets.Max(r => r.WeightKg);
            var clean = history.Where(g => !painful(g.Key, key.ExerciseId)).ToList();
            var painLast = painful(newest[key.ExerciseId], key.ExerciseId) || painful(latest.Key, key.ExerciseId);
            var mode = TrainingLoadModes.Parse(LoadModeOf(key.ExerciseId));
            decimal? suggested = null;
            string? basis = null;
            int? usedSessions = null;
            string? guide = null;
            // Without work in this range, a load lifted for fewer repetitions is not one to start from.
            var heavierRange = comparable.Count == 0 && (asked.TryGetValue((latest.First().PlannedSessionId, key.ExerciseId), out var other)
                ? other.Min < key.Min
                : sets.All(r => r.Repetitions < key.Min));
            if (StaleHistory.IsStale(all.Max(r => r.LoggedAt), clock.GetUtcNow())) guidance.Stale.Add(key.ExerciseId);
            if (heaviest is > 0 && (StaleHistory.IsStale(latest.First().LoggedAt, clock.GetUtcNow()) || heavierRange))
            {
                // Too old, or too heavy, to say what to lift in this range: what was done is still shown, no load is proposed.
                basis = RecalibrateBasis;
            }
            else if (heaviest is > 0 && comparable.Count == 0)
            {
                // Lighter work in another range: it can be repeated, it earns nothing here.
                suggested = heaviest;
                basis = "repeat";
            }
            else if (heaviest is > 0 && painLast)
            {
                // Nothing goes up after pain: the lighter of what was done then and in the last normal session.
                // With assistance the number is the help, so the easier of the two is the larger one.
                suggested = clean.FirstOrDefault()?.Max(r => r.WeightKg) is not { } normal ? heaviest
                    : mode == TrainingLoadMode.Assisted ? Math.Max(normal, heaviest.Value) : Math.Min(normal, heaviest.Value);
                basis = "repeat";
            }
            else if (heaviest is > 0 && history.Skip(1).FirstOrDefault()?.Max(r => r.WeightKg) is { } before
                     && LoadJump.IsUnconfirmed(heaviest.Value, before))
            {
                // Written once and far above the time before: the earlier load is proposed until the new one is repeated.
                suggested = before;
                basis = "repeat";
            }
            else if (heaviest is > 0)
            {
                // Proposing a heavier load is automatic progression, a Premium feature; everyone gets the last load to start from.
                // Whether it should change is the progression's own answer for this range (see AdaptationPlanner): the latest sessions
                // at the top of the range with their sets done, not one good set. To which number is only said when that load is known
                // to be available (see LoadAvailability); otherwise the direction is all that is given.
                var earned = premium && records.TryGetValue(key.ExerciseId, out var own)
                    ? AdaptationPlanner.AdviseRange(own, key.Min, key.Max, holdActive: false, painPending: false)
                    : null;
                guide = earned?.LoadGuidance;
                // This screen gives the smallest step there is, and only within the progression's ceiling: a larger change is given by
                // the progression itself, which writes it as the target.
                var above = loads.For(key.ExerciseId).NextAbove(heaviest.Value);
                var atTop = guide is null && earned?.Action == nameof(TrainingExerciseProgressionAction.IncreaseLoad)
                    && earned.NextLoadKg > heaviest
                    && above - heaviest <= heaviest.Value * TrainingExerciseProgressionEngine.DefaultMaximumLoadIncreasePercent / 100m;
                suggested = atTop ? above : heaviest;
                basis = atTop ? "increase" : "repeat";
                // The progression asks for less and which load that is is known.
                var lower = guide is null && mode != TrainingLoadMode.Assisted
                    && earned?.Action == nameof(TrainingExerciseProgressionAction.ReduceLoad) && earned.NextLoadKg < heaviest;
                if (lower) (suggested, basis) = (earned!.NextLoadKg, "decrease");
                // With two or more sessions of the exercise, the best set of each (weighted towards the latest) may say that the last load
                // is now too much. It never raises it: one good set is not what earns a heavier load. Premium, like every automatic load.
                if (premium && !atTop && !lower && guide is null && mode != TrainingLoadMode.Assisted)
                {
                    var recent = StaleHistory.SinceLastBreak(clean.AsEnumerable().Reverse().ToList(), g => g.First().LoggedAt)
                        .Reverse().Take(LoadEstimationSessions).ToList();
                    if (LoadEstimation.Estimate(
                            recent.Select(g => g.Where(r => r.WeightKg is > 0 && r.Repetitions is > 0)
                                .Select(r => new TrainingExecutedSet("working", r.WeightKg, r.Repetitions, r.Rir, true)).ToList()).ToList(),
                            key.Min, key.Max, key.Rir, heaviest!.Value) is { } estimate
                        && estimate < heaviest)
                    {
                        // An estimate is not a weight they have: it is moved to one that is, or only says which way.
                        var there = loads.For(key.ExerciseId);
                        if (there.Covers(heaviest.Value) && (there.AtOrBelow(estimate) ?? there.NextBelow(heaviest.Value)) is { } real
                            && real < heaviest)
                        {
                            suggested = real;
                            basis = "estimate";
                            usedSessions = recent.Count;
                        }
                        else guide = TrainingLoadGuidance.LowerAvailable;
                    }
                }
                if (guide == TrainingLoadGuidance.LowerAvailable)
                {
                    suggested = null;
                    basis = "lower";
                }
            }
            guidance.Last[key] = new LastPerformanceView(
                sets[0].PerformedOn,
                sets.Select(r => new LastSetView(r.SetNumber, r.WeightKg, r.Repetitions, r.Rir)).ToList(), suggested, basis, usedSessions, LoadGuidance: guide);
        }
    }

    /// <summary>Whether a workout of this user was done with pain for an exercise: on the exercise, its sets or the whole session.</summary>
    private async Task<Func<Guid, string, bool>> PainfulExposuresAsync(Guid userId, CancellationToken ct)
    {
        var logs = await db.WorkoutLogs.AsNoTracking().Include(l => l.Sets).Where(l => l.UserId == userId
            && (l.PainReported || l.ExerciseFeedbackJson != null || l.Sets.Any(s => s.PainReported || s.SkippedReason == "pain"))).ToListAsync(ct);
        var sessions = logs.Where(l => l.PainReported).Select(l => l.Id).ToHashSet();
        var exercises = logs.ToDictionary(l => l.Id, PainState.PainfulExercises);
        return (log, exercise) => sessions.Contains(log) || (exercises.TryGetValue(log, out var hurt) && hurt.Contains(exercise));
    }

    private sealed record StoredAnswer(string? ExerciseId, string? Stimulus, string? Discomfort, string? PreFatigue, bool? Pain);

    private static Dictionary<string, ExerciseFeedbackInput>? AnswersOf(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            var answers = new Dictionary<string, ExerciseFeedbackInput>(StringComparer.Ordinal);
            foreach (var row in System.Text.Json.JsonSerializer.Deserialize<StoredAnswer?[]>(
                         json, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web)) ?? [])
                if (row?.ExerciseId is { Length: > 0 } id)
                    answers.TryAdd(id, new ExerciseFeedbackInput(row.Stimulus, row.Discomfort, row.PreFatigue, row.Pain == true));
            return answers.Count > 0 ? answers : null;
        }
        catch (System.Text.Json.JsonException) { return null; }
    }

    private static string SpanishArea(string area) => area switch
    {
        "Knee" => "Rodilla", "Shoulder" => "Hombro", "LowerBack" => "Zona lumbar", "Wrist" => "Muñeca", "Elbow" => "Codo", _ => area
    };

    /// <summary>
    /// The times each of these exercises was done, as the progression reads them (the same reading the recommendations use), oldest
    /// first. A session with pain stays in: the progression is the one that judges it.
    /// </summary>
    private async Task<IReadOnlyDictionary<string, IReadOnlyList<ExerciseExposureRecord>>> ViewExposuresAsync(
        Guid userId, IReadOnlyList<string> exercises, CancellationToken ct)
    {
        var logs = await db.WorkoutLogs.AsNoTracking().Include(l => l.Sets)
            .Where(l => l.UserId == userId && l.Sets.Any(s => exercises.Contains(s.ExerciseId)))
            .OrderByDescending(l => l.PerformedAt).ThenByDescending(l => l.LoggedAt).Take(LoadReferenceLogs).ToListAsync(ct);
        var ids = logs.Select(l => l.PlannedSessionId).Distinct().ToList();
        var sessions = await db.PlannedSessions.AsNoTracking().Where(s => ids.Contains(s.Id))
            .Select(s => new { s.Id, s.MesocycleId, s.PrescriptionJson, s.SequenceIndex }).ToDictionaryAsync(s => s.Id, ct);
        var blocks = sessions.Values.Select(s => s.MesocycleId).Distinct().ToList();
        var deloads = (await db.TrainingMesocycles.AsNoTracking().Where(m => m.IsDeload && blocks.Contains(m.Id)).Select(m => m.Id)
            .ToListAsync(ct)).ToHashSet();
        var pain = await PainStateAsync(userId, ct);
        var loads = await loadSource.ReadAsync(userId, ct);
        var result = exercises.ToDictionary(e => e, _ => new List<ExerciseExposureRecord>(), StringComparer.Ordinal);
        // Oldest first; workouts registered for the same instant follow the order of their sessions in the plan.
        foreach (var log in logs.OrderBy(l => l.PerformedAt).ThenBy(l => l.LoggedAt)
                     .ThenBy(l => sessions.GetValueOrDefault(l.PlannedSessionId)?.SequenceIndex ?? 0))
        {
            if (!sessions.TryGetValue(log.PlannedSessionId, out var session)) continue;
            var original = PrescriptionJson.OriginalSets(session.PrescriptionJson);
            var answers = MuscleAnswers.Read(log.MuscleFeedbackJson);
            var eligible = !deloads.Contains(session.MesocycleId) && !PrescriptionJson.IsAdaptationDeload(session.PrescriptionJson);
            foreach (var exercise in PrescriptionJson.Read(session.PrescriptionJson))
                if (result.TryGetValue(exercise.ExerciseId, out var list) && log.Sets.Any(s => s.ExerciseId == exercise.ExerciseId))
                    list.Add(ExposureOf(log, answers, session.MesocycleId, exercise, eligible, original, pain, loads));
        }
        return result.ToDictionary(p => p.Key, p => (IReadOnlyList<ExerciseExposureRecord>)p.Value, StringComparer.Ordinal);
    }

    /// <summary>
    /// The secondary muscles that count a set for each catalog exercise: what completes the sessions stored before prescriptions
    /// carried them (see <see cref="PrescriptionJson.CompleteStimulus"/>).
    /// </summary>
    private async Task<IReadOnlyDictionary<string, IReadOnlyList<string>>> StoredStimulusAsync(CancellationToken ct) =>
        (await db.ExerciseCatalog.AsNoTracking().Select(e => new { e.Id, e.EffectiveSecondaryMuscles }).ToListAsync(ct))
            .ToDictionary(e => e.Id, e => (IReadOnlyList<string>)e.EffectiveSecondaryMuscles, StringComparer.OrdinalIgnoreCase);

    private static List<string> EffectiveSecondary(TrainingExercisePrescription exercise) =>
        (exercise.EffectiveSecondaryMuscleGroups ?? []).Select(m => m.ToString()).ToList();

    /// <summary>The muscles a prescription says take part with no estimable magnitude, by name; null when it says none (every prescription made before the state existed).</summary>
    private static List<string>? WithoutMagnitude(TrainingExercisePrescription exercise) =>
        exercise.ParticipatingWithoutMagnitude is { Count: > 0 } list ? list.Select(m => m.ToString()).ToList() : null;

    /// <summary>The muscles a prescription says have an unknown participation, by name; null when it says none.</summary>
    private static List<string>? UnknownParticipation(TrainingExercisePrescription exercise) =>
        exercise.ParticipationUnknown is { Count: > 0 } list ? list.Select(m => m.ToString()).ToList() : null;

    /// <summary>For the consumers that only exclude (recovery): both states take no default and count nothing, so they travel together.</summary>
    private static List<string>? NotCounted(TrainingExercisePrescription exercise) =>
        (WithoutMagnitude(exercise) ?? []).Concat(UnknownParticipation(exercise) ?? []).Distinct().ToList() is { Count: > 0 } all ? all : null;

    /// <summary>The same two lists from the configuration, by muscle name; null when it declares none for the exercise.</summary>
    private static List<string>? NullIfEmpty(IReadOnlyList<string> names) => names.Count > 0 ? names.ToList() : null;

    /// <summary>The coefficients a prescription carries, by muscle name; null for those stored before them.</summary>
    private static Dictionary<string, decimal>? Coefficients(TrainingExercisePrescription exercise) =>
        exercise.MuscleContributions?.ToDictionary(p => p.Key.ToString(), p => p.Value, StringComparer.Ordinal);

    /// <summary>
    /// A generated plan is a Premium product: without access it can be read (and archived), but not used. Manual plans are
    /// free, and administrators always have access.
    /// </summary>
    private async Task<bool> IsLockedAsync(TrainingPlan plan, CancellationToken ct) =>
        plan.Origin == TrainingPlanOrigin.Generated && !await subscriptions.HasPremiumAsync(plan.UserId, ct);

    /// <summary>Generates the block of the given slot from the catalog and what the user has done so far.</summary>
    private async Task<TrainingMesocycle?> GenerateMesocycleAsync(TrainingPlan plan, MesocycleSlot slot, CancellationToken ct)
    {
        var candidates = await LoadCandidatesAsync(ct);
        var previous = plan.Mesocycles.Where(m => m.Sequence < slot.Sequence).OrderByDescending(m => m.Sequence).FirstOrDefault();
        IReadOnlyList<string>? previousIds = null;
        if (previous is not null)
        {
            var lastWeek = await db.PlannedSessions.AsNoTracking().Where(s => s.MesocycleId == previous.Id)
                .OrderByDescending(s => s.WeekNumber).Select(s => s.WeekNumber).FirstOrDefaultAsync(ct);
            previousIds = (await db.PlannedSessions.AsNoTracking().Where(s => s.MesocycleId == previous.Id && s.WeekNumber == lastWeek)
                    .Select(s => s.PrescriptionJson).ToListAsync(ct))
                .SelectMany(json => PrescriptionJson.Read(json).Select(e => e.ExerciseId)).Distinct().ToArray();
        }

        // The program order of the sessions that already exist says where in the rotation this block begins: a sequence plan
        // continues from its last session whatever the period or block boundary, and what is persisted is the only state it needs.
        var existingSessions = await db.PlannedSessions.AsNoTracking().Where(s => s.PlanId == plan.Id).Select(s => (int?)s.SequenceIndex).MaxAsync(ct) ?? 0;
        var firstIndex = existingSessions + 1;
        // An automatically placed deload is left out when the block before shows no need for it (see DeloadNeed).
        var skippedDeload = slot.IsDeload && await CanSkipDeloadAsync(plan, slot, ct);
        var deloadPhase = slot.PhaseSequenceNumber;
        if (skippedDeload) slot = slot with { PhaseType = "accumulation" };
        var continues = ContinuesFrom(previous, slot);
        var build = await BuildBlockAsync(plan, slot, candidates, previousIds, continues, existingSessions, learn: true, ct, recordFacts: true);
        if (!build.Generation.Succeeded) return null;

        var now = clock.GetUtcNow();
        var mesocycle = AddMesocycle(plan, slot, build.Generation, now, firstIndex, build.Trace!);
        // The plan is already tracked and the new block has a client-generated key: reached only through the plan's collection
        // EF would see it as an existing row (an UPDATE that affects nothing), so it is added explicitly.
        db.TrainingMesocycles.Add(mesocycle);
        db.LongitudinalDecisions.AddRange(build.Decisions);
        if (skippedDeload) RecordSkippedDeload(plan, deloadPhase, mesocycle.Sessions.Count, now);
        await ApplyAdjustmentsAsync(plan, mesocycle, mesocycle.Sessions, candidates, now, ct);
        db.PlanEngineFacts.AddRange(EngineFactsFor(plan.Id, build.Generation, mesocycle.Sessions, "block", null, now));
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (DbErrors.IsUniqueViolation(ex))
        {
            // Another request generated the same block first: use theirs.
            db.ChangeTracker.Clear();
            return await db.TrainingMesocycles.AsNoTracking().FirstOrDefaultAsync(m => m.PlanId == plan.Id && m.Sequence == slot.Sequence, ct);
        }
        return mesocycle;
    }

    private static readonly string[] EasingKinds = ["deload", "raise_reserve", "reduction_sets", MuscleReduceKind, ReentryKind];

    private async Task<bool> CanSkipDeloadAsync(TrainingPlan plan, MesocycleSlot slot, CancellationToken ct)
    {
        // Only a deload TRAZO placed itself, in a generated hypertrophy plan that is not a prebuilt programme.
        if (plan.Origin != TrainingPlanOrigin.Generated || plan.Goal != nameof(TrainingGoal.Hypertrophy) || plan.GenerationStrategyJson is not null
            || plan.DeloadEveryTrainingWeeks != PlanProfileParser.AutomaticDeload) return false;
        var before = plan.Mesocycles.Where(m => m.Sequence < slot.Sequence).OrderByDescending(m => m.Sequence).ToList();
        if (before.FirstOrDefault() is not { IsDeload: false } last || last.PhaseType == PreparationPhase.PhaseType) return false;
        var next = SlotsOf(plan).FirstOrDefault(s => s.Sequence == slot.Sequence + 1);
        if (next is null || next.IsDeload) return false;

        var periods = Enumerable.Range(last.StartWeek, last.Weeks).ToList();
        var rows = await LongitudinalLearning.ObserveAsync(db, plan, periods, clock.GetUtcNow(), ct);
        var sessionIds = await db.PlannedSessions.AsNoTracking().Where(s => s.MesocycleId == last.Id).Select(s => s.Id).ToListAsync(ct);
        var logs = await db.WorkoutLogs.AsNoTracking().Include(l => l.Sets).Where(l => sessionIds.Contains(l.PlannedSessionId)).ToListAsync(ct);
        var trouble = logs.Any(l => l.PainReported || l.Sets.Any(s => s.PainReported)
            || l.NonCompletionReason is "Fatigue" or "Illness");
        var logIds = logs.Select(l => (Guid?)l.Id).ToList();
        var eased = await db.PlanAdaptations.AsNoTracking()
            .AnyAsync(a => a.PlanId == plan.Id && EasingKinds.Contains(a.Kind) && logIds.Contains(a.WorkoutLogId), ct);
        var weeks = before.TakeWhile(m => !m.IsDeload && m.PhaseType != PreparationPhase.PhaseType).Sum(m => m.Weeks);
        return DeloadNeed.CanSkip(new DeloadEvidence(rows, trouble, eased, weeks, next.Weeks));
    }

    /// <summary>The phase stops being a deload and the change is written where the user sees what the engine adjusted.</summary>
    private void RecordSkippedDeload(TrainingPlan plan, int phaseSequence, int sessions, DateTimeOffset now)
    {
        var phase = plan.Phases.First(p => p.SequenceNumber == phaseSequence);
        var training = plan.Phases.Where(p => p.PhaseType == "accumulation").OrderBy(p => p.SequenceNumber).ToList();
        phase.PhaseType = "accumulation";
        phase.Name = $"Acumulación {training.Count + 1}";
        phase.Objective = training.FirstOrDefault()?.Objective ?? phase.Objective;
        db.PlanAdaptations.Add(new PlanAdaptation
        {
            Id = Guid.NewGuid(), PlanId = plan.Id, Kind = "deload_skipped", ExerciseIds = [], SessionsChanged = sessions,
            Explanation = DeloadNeed.SkippedExplanation, AppliedAt = now, EvidenceAt = now
        });
    }

    private sealed record BlockBuild(MesocycleGeneration Generation, GenerationTrace? Trace, IReadOnlyList<LongitudinalDecision> Decisions);

    /// <summary>A preparation is as light as a deload: the block after it eases in too, instead of starting at full effort.</summary>
    private static bool ContinuesFrom(TrainingMesocycle? previous, MesocycleSlot slot) =>
        previous is { IsDeload: false } && previous.PhaseType != PreparationPhase.PhaseType && previous.Sequence == slot.Sequence - 1;

    /// <summary>
    /// Runs the generator for one block with the plan as it is now. It stores nothing: the caller saves the sessions, the trace and the
    /// learning decisions together. The trace is null when the block could not be generated.
    /// </summary>
    private async Task<BlockBuild> BuildBlockAsync(
        TrainingPlan plan, MesocycleSlot slot, CandidateMappingResult candidates, IReadOnlyList<string>? previousIds, bool continues,
        int rotationPosition, bool learn, CancellationToken ct, bool rulesBeforeRoles = false,
        IReadOnlyDictionary<TrainingMuscleGroup, decimal>? recordedTargets = null, bool recordFacts = false)
    {
        var profile = ProfileOf(plan);
        var loadReferences = await LoadReferencesAsync(plan.UserId, ct);
        // What this user's own history says about the weekly dose of each muscle (see LongitudinalLearning). It only moves the targets the
        // priority planner already chose, by one set at most, and only with enough evidence; without it the block is generated as before.
        var learning = learn
            ? await LongitudinalLearning.ProposeAsync(db, plan, slot, profile, clock.GetUtcNow(), ct)
            : LongitudinalProposal.None;
        // A block generated again with its recorded inputs keeps what it had learned, and decides nothing new.
        if (recordedTargets is not null) learning = learning with { LearnedTargets = recordedTargets };
        var techniques = TechniquesFor(loadReferences);
        var density = DensityFor(loadReferences);
        // Exercises the user keeps complaining about give way to an equivalent one, also when the previous block had them.
        var poorlyTolerated = await PoorlyToleratedAsync(plan.UserId, ct);
        if (poorlyTolerated.Count > 0)
        {
            candidates = candidates with { Candidates = ExerciseTolerance.Deprioritise(candidates.Candidates, poorlyTolerated) };
            previousIds = previousIds?.Where(id => !poorlyTolerated.Contains(id)).ToArray();
        }
        // F9.2: one steering per generator call (it keeps that call's state); none at all, and no observer, unless the configuration in force names the objective rule.
        var steering = await ObjectiveSteeringAsync(profile, plan.Seed, candidates.Candidates, previousIds, plan.UserId, poorlyTolerated, ct);
        MesocycleGeneration Generate(IReadOnlyDictionary<TrainingMuscleGroup, decimal>? targets) => MesocycleGenerator.Generate(
            profile, plan.Seed, slot, candidates.Candidates, previousIds, continuesPreviousBlock: continues,
            loadReferences: loadReferences.References, rotationPosition: rotationPosition, learnedTargets: targets,
            techniques: techniques, density: density, rulesBeforeRoles: rulesBeforeRoles, observer: steering(),
            // F13.5: only the callers that store the block ask for the engine's own reasons; each call has its own recorder, and the one of the generation finally used travels with it.
            recorder: recordFacts ? new DecisionRecorder() : null);
        learning = WithoutRaisesUnderPain(learning, await PainStateAsync(plan.UserId, ct), Generate);
        learning = WithoutUndeliveredRaises(learning, Generate);
        var (generation, usedTargets) = GenerateWithFallback(learning.LearnedTargets, Generate);
        if (!generation.Succeeded) return new(generation, null, []);

        // The trace records the inputs this block was really generated from, read now: the plan may have changed since it was created.
        var trace = MesocycleGenerationTrace.Capture(
            profile, plan.Seed, slot, candidates.Candidates, generation, rotationPosition, continues, previousIds, loadReferences, usedTargets,
            clock.GetUtcNow(), techniques, await ShadowCarryAsync(plan, slot, profile, ct), density, await CurrentEngineStampAsync(ct));
        return new(generation, trace, usedTargets is null ? [] : learning.Decisions);
    }

    /// <summary>A raise an open pain hold does not allow is recorded as a hold, with its reason (see <see cref="PainSafeRaises"/>).</summary>
    private static LongitudinalProposal WithoutRaisesUnderPain(
        LongitudinalProposal learning, PainState pain, Func<IReadOnlyDictionary<TrainingMuscleGroup, decimal>, MesocycleGeneration> generate)
    {
        var blocked = PainSafeRaises.Blocked(learning.LearnedTargets, learning.Raises, pain.SessionOpen, pain.OpenExercises, generate);
        if (blocked.Count == 0) return learning;
        var targets = learning.LearnedTargets.ToDictionary(p => p.Key, p => p.Value);
        foreach (var raise in learning.Raises.Where(r => blocked.Contains(r.Muscle)))
        {
            if (raise.Previous == raise.Baseline) targets.Remove(raise.Muscle);
            else targets[raise.Muscle] = raise.Previous;
            var decision = learning.Decisions.FirstOrDefault(d => d.Action is "increase" or "restore" && d.Muscle == raise.Muscle.ToString());
            if (decision is null) continue;
            decision.Action = "hold";
            decision.ProposedSets = decision.PreviousSets;
            decision.Reason = string.Format(System.Globalization.CultureInfo.InvariantCulture, PainSafeRaises.HeldReason,
                MuscleNames.Es(decision.Muscle), decision.PreviousSets.ToString("0", System.Globalization.CultureInfo.InvariantCulture));
        }
        // What is left to check for delivery is what still goes up.
        return learning with { LearnedTargets = targets, Raises = learning.Raises.Where(r => !blocked.Contains(r.Muscle)).ToList() };
    }

    /// <summary>A raise that would not add any work to the block is recorded as a hold, with its reason (see <see cref="VolumeDelivery"/>).</summary>
    private static LongitudinalProposal WithoutUndeliveredRaises(
        LongitudinalProposal learning, Func<IReadOnlyDictionary<TrainingMuscleGroup, decimal>, MesocycleGeneration> generate)
    {
        var raises = learning.Decisions.Where(d => d.Action == "increase")
            .Select(d => (Muscle: Enum.Parse<TrainingMuscleGroup>(d.Muscle), d.PreviousSets, d.BaselineSets)).ToList();
        var undelivered = VolumeDelivery.Undelivered(learning.LearnedTargets, raises, generate);
        if (undelivered.Count == 0) return learning;
        var targets = learning.LearnedTargets.ToDictionary(p => p.Key, p => p.Value);
        foreach (var muscle in undelivered)
        {
            var decision = learning.Decisions.First(d => d.Action == "increase" && d.Muscle == muscle.ToString());
            decision.Action = "hold";
            decision.ProposedSets = decision.PreviousSets;
            decision.Reason = string.Format(System.Globalization.CultureInfo.InvariantCulture, VolumeDelivery.NotDeliveredReason,
                MuscleNames.Es(decision.Muscle), decision.PreviousSets.ToString("0", System.Globalization.CultureInfo.InvariantCulture));
            if (decision.PreviousSets == decision.BaselineSets) targets.Remove(muscle);
            else targets[muscle] = decision.PreviousSets;
        }
        return learning with { LearnedTargets = targets };
    }

    /// <summary>
    /// A learned target must never make a block impossible: the block is then generated with the plan's own targets and no
    /// decisions are kept (the returned targets are null). Only the targets differ between both attempts, so the profile, and
    /// with it the strategy of the plan, is the same.
    /// </summary>
    internal static (MesocycleGeneration Generation, IReadOnlyDictionary<TrainingMuscleGroup, decimal>? UsedTargets) GenerateWithFallback(
        IReadOnlyDictionary<TrainingMuscleGroup, decimal> learnedTargets,
        Func<IReadOnlyDictionary<TrainingMuscleGroup, decimal>?, MesocycleGeneration> generate)
    {
        var generation = generate(learnedTargets);
        return generation.Succeeded || learnedTargets.Count == 0 ? (generation, learnedTargets) : (generate(null), null);
    }

    /// <summary>
    /// What would be carried from the last training block into this one, worked out only to be stored with it (see
    /// <see cref="VolumeCarryShadow"/>). Null for blocks that learn nothing: manual or non-hypertrophy plans, deloads, preparations and
    /// the first block.
    /// </summary>
    private async Task<ShadowCarry?> ShadowCarryAsync(TrainingPlan plan, MesocycleSlot slot, PlanProfile profile, CancellationToken ct)
    {
        if (plan.Origin != TrainingPlanOrigin.Generated || profile.Goal != TrainingGoal.Hypertrophy || slot.IsDeload || slot.IsPreparation)
            return null;
        var from = plan.Mesocycles.Where(m => m.Sequence < slot.Sequence && !m.IsDeload && m.PhaseType != PreparationPhase.PhaseType)
            .OrderByDescending(m => m.Sequence).FirstOrDefault();
        if (from is null) return null;

        var sessions = await db.PlannedSessions.AsNoTracking().Where(s => s.MesocycleId == from.Id)
            .Select(s => new { s.Id, s.PrescriptionJson }).ToListAsync(ct);
        var sessionIds = sessions.Select(s => s.Id).ToList();
        var logIds = await db.WorkoutLogs.AsNoTracking().Where(l => sessionIds.Contains(l.PlannedSessionId))
            .Select(l => (Guid?)l.Id).ToListAsync(ct);
        var rows = await db.PlanAdaptations.AsNoTracking()
            .Where(a => a.PlanId == plan.Id && (a.Kind == MuscleAddKind || a.Kind == MuscleReduceKind) && logIds.Contains(a.WorkoutLogId))
            .ToListAsync(ct);
        var stored = await StoredStimulusAsync(ct);
        var counted = sessions.SelectMany(s => PrescriptionJson.Read(PrescriptionJson.CompleteStimulus(s.PrescriptionJson, stored)))
            .GroupBy(e => e.ExerciseId, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => (IReadOnlyDictionary<string, decimal>)g.First().Contributions()
                .ToDictionary(p => p.Key.ToString(), p => p.Value, StringComparer.Ordinal), StringComparer.Ordinal);
        var changes = rows.SelectMany(a => a.ExerciseIds.Where(counted.ContainsKey)
            .Select(id => new BlockSetChange(counted[id], a.Kind == MuscleAddKind ? 1 : -1))).ToList();

        // The longitudinal layer has just refreshed these rows for this block: the ones it built are tracked and not saved yet.
        await db.MuscleWeekObservations.Where(o => o.PlanId == plan.Id && o.MesocycleSequence == from.Sequence).LoadAsync(ct);
        var results = VolumeCarryShadow.ResultsOf(
            db.MuscleWeekObservations.Local.Where(o => o.PlanId == plan.Id && o.MesocycleSequence == from.Sequence));
        return VolumeCarryShadow.Compute(from.Sequence, changes, results);
    }

    /// <summary>
    /// The generator only adds techniques for an app that says it can show them, and not while recent pain holds the loads back.
    /// </summary>
    private TechniqueAllowance? TechniquesFor(LoadReferenceSelection loads) =>
        client.Techniques && !loads.SuppressedByPain ? new TechniqueAllowance(loads.WithheldForPain) : null;

    /// <summary>
    /// What recent pain holds back in a dense program: every superset, or those of the exercises that hurt. It does not depend on
    /// the app: supersets are how such a program fits its time.
    /// </summary>
    private static TrainingDensityRequest DensityFor(LoadReferenceSelection loads) =>
        new(!loads.SuppressedByPain, loads.WithheldForPain.ToArray());

    /// <summary>Numbers the sessions of a block in program order (planned date, then title), continuing from <paramref name="firstIndex"/>.</summary>
    private static int NumberSessions(TrainingMesocycle mesocycle, int firstIndex)
    {
        // A sequence plan has no dates: its sessions keep the order they were generated in (a stable sort leaves them alone).
        foreach (var session in mesocycle.Sessions.OrderBy(s => s.WeekNumber).ThenBy(s => s.Date).ThenBy(s => s.Date is null ? string.Empty : s.Title, StringComparer.Ordinal))
            session.SequenceIndex = firstIndex++;
        return firstIndex;
    }

    private static PlannedSession NewSession(Guid planId, Guid mesocycleId, GeneratedSession session, DateTimeOffset now) => new()
    {
        Id = Guid.NewGuid(), PlanId = planId, MesocycleId = mesocycleId, WeekNumber = session.WeekNumber, Date = session.Date,
        Title = session.Title, EstimatedDurationMinutes = session.EstimatedDurationMinutes,
        PrescriptionJson = session.PrescriptionJson, Status = PlannedSessionStatus.Planned, UpdatedAt = now,
        // The prescription as the engine produced it, copied verbatim: later edits (the engine's or the user's) never touch it.
        OriginalPrescriptionJson = session.PrescriptionJson, OriginalPrescriptionSchemaVersion = PrescriptionChangeTrace.SnapshotSchemaVersion,
        PrescriptionSource = PrescriptionSources.Engine
    };

    private static TrainingMesocycle AddMesocycle(
        TrainingPlan plan, MesocycleSlot slot, MesocycleGeneration generation, DateTimeOffset now, int firstIndex, GenerationTrace trace)
    {
        var mesocycle = new TrainingMesocycle
        {
            Id = Guid.NewGuid(), PlanId = plan.Id, Sequence = slot.Sequence, PhaseSequenceNumber = slot.PhaseSequenceNumber,
            PhaseType = slot.PhaseType, IsDeload = slot.IsDeload, StartWeek = slot.StartWeek, Weeks = slot.Weeks, CreatedAt = now,
            GenerationSnapshotJson = trace.SnapshotJson, SnapshotSchemaVersion = trace.SnapshotSchemaVersion,
            EngineVersion = trace.EngineVersion, CatalogFingerprint = trace.CatalogFingerprint, GeneratedAt = trace.GeneratedAt,
            EngineConfigId = trace.EngineConfigId
        };
        foreach (var session in generation.Sessions)
            mesocycle.Sessions.Add(NewSession(plan.Id, mesocycle.Id, session, now));
        NumberSessions(mesocycle, firstIndex);
        plan.Mesocycles.Add(mesocycle);
        return mesocycle;
    }

    private static TrainingGoal? GoalOf(TrainingPlan plan) =>
        Enum.TryParse<TrainingGoal>(plan.DeclaredGoal, out var goal) ? goal : null;

    private static TrainingExperience? ExperienceOf(TrainingPlan plan) =>
        Enum.TryParse<TrainingExperience>(plan.DeclaredExperience, out var level) ? level : null;

    private static ObjectiveDeclaration DeclarationOf(TrainingGoal? goal, TrainingExperience? experience) =>
        goal is null && experience is null ? ObjectiveDeclaration.NotDeclared : ObjectiveDeclaration.Declared;

    /// <summary>What an edit says about the goal and level of a plan of the user's. What it does not mention stays.</summary>
    private static void Declare(TrainingPlan plan, ManualPlan manual)
    {
        if (!manual.StatesObjective) return;
        // Saying one of the two must not turn the default stored for the other into something the user said.
        var goal = manual.StatesGoal ? manual.Goal?.ToString() : plan.DeclaredGoal;
        var experience = manual.StatesExperience ? manual.Experience?.ToString() : plan.DeclaredExperience;
        plan.Goal = goal;
        plan.Experience = experience;
        plan.ObjectiveDeclaration = goal is null && experience is null ? ObjectiveDeclaration.NotDeclared : ObjectiveDeclaration.Declared;
    }

    internal static PlanProfile ProfileOf(TrainingPlan plan) => new(
        // Only generated plans are profiled, and they always say both.
        Enum.Parse<TrainingGoal>(plan.Goal!), Enum.Parse<TrainingExperience>(plan.Experience!), plan.StartDate, plan.TotalWeeks,
        IsSequence(plan) ? [] : plan.TrainingDays.Select(Enum.Parse<DayOfWeek>).ToList(),
        plan.MaxSessionMinutes, plan.AvailableEquipment,
        plan.ExcludedExerciseIds, plan.Limitations, Enum.Parse<TrainingProgramSplit>(plan.Split), plan.IncludeDeloadPhases,
        plan.DeloadEveryTrainingWeeks, plan.SchedulingMode, plan.SessionsPerPeriod, DecodePriorities(plan.MusclePriorities),
        Enum.Parse<TrainingReadiness>(plan.Readiness), plan.PreparationWeeks, ProgramStrategy.FromJson(plan.GenerationStrategyJson), plan.LongBreak,
        plan.PriorityLifts.Select(Enum.Parse<TrainingMovementPattern>).ToArray())
    {
        // Its sessions per week were chosen then: a later block does not cut them.
        KeepsWeekWithoutPulling = TrainingSessionRotation.PredatesShortWeekWithoutPulling(plan.EngineVersion)
    };

    /// <summary>"Muscle:Priority" entries for the plan row; Grow is the default and is never stored.</summary>
    private static string[] EncodePriorities(IReadOnlyDictionary<TrainingMuscleGroup, TrainingMusclePriority>? priorities) =>
        (priorities ?? new Dictionary<TrainingMuscleGroup, TrainingMusclePriority>())
            .Where(pair => pair.Value != TrainingMusclePriority.Grow)
            .OrderBy(pair => pair.Key).Select(pair => $"{pair.Key}:{pair.Value}").ToArray();

    internal static IReadOnlyDictionary<TrainingMuscleGroup, TrainingMusclePriority> DecodePriorities(IEnumerable<string> stored)
    {
        var result = new Dictionary<TrainingMuscleGroup, TrainingMusclePriority>();
        foreach (var entry in stored)
        {
            var parts = entry.Split(':');
            if (parts.Length == 2 && Enum.TryParse<TrainingMuscleGroup>(parts[0], out var muscle) && Enum.TryParse<TrainingMusclePriority>(parts[1], out var priority))
                result[muscle] = priority;
        }
        return result;
    }

    /// <summary>
    /// The most recent completed performance of each exercise, so a new block starts from real loads. Pain precedence holds here as it does
    /// in the progression: the estimator can propose a heavier load than the one used, so a reference is never taken from
    /// - a session with a pain report, nor from an exercise with pain in any of its last three exposures
    ///   (<see cref="PainExposureWindow"/>, the window the adaptation uses), nor at all while pain is declared in the last
    ///   <see cref="PainSessionWindow"/> sessions (the window of the general pain report): the new block then prescribes no load and the
    ///   user chooses it, as for an exercise without history;
    /// - a deload session (its loads are lighter on purpose) or a workout registered long after it happened (its order is unreliable).
    /// The history itself is not touched: the last performance the user sees is read elsewhere and still shows every workout.
    /// </summary>
    private async Task<LoadReferenceSelection> LoadReferencesAsync(Guid userId, CancellationToken ct)
    {
        var logs = await db.WorkoutLogs.AsNoTracking().Include(l => l.Sets).Where(l => l.UserId == userId)
            .OrderByDescending(l => l.PerformedAt).ThenByDescending(l => l.LoggedAt).Take(LoadReferenceLogs).ToListAsync(ct);
        LoadReferenceSelection Result(
            IReadOnlyList<TrainingLoadReference> chosen, IReadOnlyList<LoadReferenceSource> sources, bool suppressed, IReadOnlyList<string> withheld) =>
            new(chosen, sources, suppressed, withheld, logs.Count, LoadReferenceLogs, PainSessionWindow, PainExposureWindow,
                Trazo.Application.Planning.Longitudinal.LongitudinalPolicy.LateRegistrationDays);
        var pain = await PainStateAsync(userId, ct);
        if (IncreaseGuard.SessionPain(logs, pain)) return Result([], [], true, []);

        var sessionIds = logs.Select(l => l.PlannedSessionId).Distinct().ToList();
        var sessions = await db.PlannedSessions.AsNoTracking().Where(s => sessionIds.Contains(s.Id))
            .Select(s => new { s.Id, s.MesocycleId, s.PrescriptionJson }).ToListAsync(ct);
        var deloadBlocks = (await db.TrainingMesocycles.AsNoTracking()
            .Where(m => m.IsDeload && sessions.Select(x => x.MesocycleId).Contains(m.Id)).Select(m => m.Id).ToListAsync(ct)).ToHashSet();
        var deloadSessions = sessions.Where(s => deloadBlocks.Contains(s.MesocycleId) || PrescriptionJson.IsAdaptationDeload(s.PrescriptionJson))
            .Select(s => s.Id).ToHashSet();

        var returns = await ReturnsAsync(userId, [], ct);
        var held = IncreaseGuard.HeldExercises(logs, pain);
        var references = new List<TrainingLoadReference>();
        var sources = new List<LoadReferenceSource>();
        var withheld = new List<string>();
        // Exposures of each exercise, most recent first.
        var byExercise = logs.SelectMany(l => l.Sets.GroupBy(s => s.ExerciseId).Select(g => (Log: l, Exercise: g.Key, Sets: g.ToList())))
            .GroupBy(x => x.Exercise);
        foreach (var exercise in byExercise)
        {
            var exposures = exercise.ToList();
            // A way back that a normal workout has replaced is not a load to start from, nor what a normal load is compared with
            // (it would make the usual one look like an unconfirmed jump).
            var settled = ReturnSessions.Settled(
                exposures.AsEnumerable().Reverse().ToList(), e => returns.Contains(e.Log.Id) || deloadSessions.Contains(e.Log.PlannedSessionId));
            exposures = exposures.Where(e => !returns.Contains(e.Log.Id) || settled.Contains(e)).ToList();
            // A load far above the one before, written once, is not a reference yet (see LoadJump).
            var loadsUsed = exposures
                .Select(e => (e.Log.Id, Load: TrainingExerciseProgressionEngine.MainLoad(e.Sets.Main().Where(s => s.Completed && s.WeightKg is > 0 && s.Repetitions is > 0)
                    .Select(s => new TrainingExecutedSet("working", s.WeightKg, s.Repetitions, s.Rir, true)))))
                .Where(x => x.Load is > 0).Take(2).ToList();
            if (loadsUsed.Count == 2 && LoadJump.IsUnconfirmed(loadsUsed[0].Load!.Value, loadsUsed[1].Load!.Value))
                exposures = exposures.Where(e => e.Log.Id != loadsUsed[0].Id).ToList();
            // Pain and strong discomfort are read on every recent exposure, also a late or deload one: the safety signal never
            // depends on data quality.
            if (held.Contains(exercise.Key)) { withheld.Add(exercise.Key); continue; }
            foreach (var exposure in exposures)
            {
                var late = (exposure.Log.LoggedAt - exposure.Log.PerformedAt).TotalDays > Trazo.Application.Planning.Longitudinal.LongitudinalPolicy.LateRegistrationDays;
                if (late || deloadSessions.Contains(exposure.Log.PlannedSessionId)) continue;
                // A pain the person has since closed no longer holds, but what was done with it is still not a reference.
                if (exposure.Log.PainReported || PainState.PainfulExercises(exposure.Log).Contains(exercise.Key)) continue;
                // Exposures come newest first: from the first stale one on, there is no reference and the user finds the load again.
                if (StaleHistory.IsStale(exposure.Log.PerformedAt, clock.GetUtcNow())) break;
                var done = exposure.Sets.Main().Where(s => s.Completed && s.WeightKg is > 0 && s.Repetitions is > 0).ToList();
                if (done.Count == 0) continue;
                // The load most sets were done with, as the progression reads it: one heavy attempt does not start the next block.
                var main = TrainingExerciseProgressionEngine.MainLoad(done.Select(s => new TrainingExecutedSet("working", s.WeightKg, s.Repetitions, s.Rir, true)));
                var top = done.Where(s => s.WeightKg == main).OrderBy(s => s.SetNumber).First();
                references.Add(new TrainingLoadReference(exercise.Key, top.WeightKg!.Value, top.Repetitions!.Value, top.Rir, done.Count));
                sources.Add(new LoadReferenceSource(
                    exercise.Key, exposure.Log.Id, top.SetNumber, exposure.Log.PerformedOn, top.WeightKg!.Value, top.Repetitions!.Value, top.Rir, done.Count));
                break;
            }
        }
        var earned = await EarnedLoadsAsync(userId, logs, references.Select(r => r.ExerciseId).ToHashSet(StringComparer.Ordinal),
            deloadSessions, sessions.ToDictionary(s => s.Id, s => (s.MesocycleId, s.PrescriptionJson)), ct);
        for (var i = 0; i < references.Count; i++)
            if (earned.TryGetValue(references[i].ExerciseId, out var loads))
            {
                references[i] = references[i] with { Earned = loads };
                sources[i] = sources[i] with { Earned = loads };
            }
        return Result(references, sources, false, withheld.Order(StringComparer.Ordinal).ToArray());
    }

    /// <summary>
    /// The load changes decided by the last normal session of each exercise and repetition range. The adaptation writes such a change into
    /// the next session that asks for the same range, but when that is a deload, or the block that follows does not exist yet, nothing
    /// receives it: without this the new block would repeat the old load. A change is not carried from a late or deload workout, nor
    /// across a pause of the progression or an automatic deload, after a long break, nor when the range was last trained long before
    /// the exercise was.
    /// </summary>
    private async Task<IReadOnlyDictionary<string, IReadOnlyList<TrainingEarnedLoad>>> EarnedLoadsAsync(
        Guid userId, IReadOnlyList<WorkoutLog> logs, IReadOnlySet<string> exercises, IReadOnlySet<Guid> deloadSessions,
        IReadOnlyDictionary<Guid, (Guid MesocycleId, string PrescriptionJson)> sessions, CancellationToken ct)
    {
        await EnsureLoadModesAsync(ct);
        var hold = TrainingAutoAdaptationPolicy.DescribeKind(TrainingAutoAdaptationKind.HoldProgression);
        var deload = TrainingAutoAdaptationPolicy.DescribeKind(TrainingAutoAdaptationKind.Deload);
        // Compared in memory: SQLite cannot filter by a DateTimeOffset, and these rows are few.
        var pauses = (await db.PlanAdaptations.AsNoTracking()
                .Where(a => (a.Kind == hold || a.Kind == deload) && db.TrainingPlans.Any(p => p.Id == a.PlanId && p.UserId == userId))
                .Select(a => new { a.EvidenceAt, a.AppliedAt }).ToListAsync(ct))
            .Select(a => a.EvidenceAt ?? a.AppliedAt).ToList();

        var pain = await PainStateAsync(userId, ct);
        var book = await loadSource.ReadAsync(userId, ct);
        var history = new List<(ExerciseExposureRecord Record, Guid PlanId, bool Late)>();
        foreach (var log in logs.OrderBy(l => l.PerformedAt).ThenBy(l => l.LoggedAt))
        {
            if (!sessions.TryGetValue(log.PlannedSessionId, out var session)) continue;
            var original = PrescriptionJson.OriginalSets(session.PrescriptionJson);
            var answers = MuscleAnswers.Read(log.MuscleFeedbackJson);
            var late = (log.LoggedAt - log.PerformedAt).TotalDays > Trazo.Application.Planning.Longitudinal.LongitudinalPolicy.LateRegistrationDays;
            foreach (var exercise in PrescriptionJson.Read(session.PrescriptionJson).Where(e => exercises.Contains(e.ExerciseId)))
                history.Add((ExposureOf(log, answers, session.MesocycleId, exercise, !deloadSessions.Contains(log.PlannedSessionId), original, pain, book),
                    log.PlanId, late));
        }

        pauses.AddRange(await ManualPlanPausesAsync(userId, logs, pain, ct));
        // A way back that a normal workout of the exercise has replaced decides no load and is not part of its history.
        var returns = await ReturnsAsync(userId, [], ct);
        var returnTimes = logs.Where(l => returns.Contains(l.Id)).Select(l => l.PerformedAt).ToHashSet();
        history = history.GroupBy(x => x.Record.ExerciseId, StringComparer.Ordinal)
            .SelectMany(g => ReturnSessions.Settled(g.ToList(), x => returnTimes.Contains(x.Record.At))).ToList();
        var result = new Dictionary<string, IReadOnlyList<TrainingEarnedLoad>>(StringComparer.Ordinal);
        foreach (var exercise in history.GroupBy(x => x.Record.ExerciseId, StringComparer.Ordinal))
        {
            var normal = exercise.Where(x => x.Record.ProgressionEligible && !x.Late).ToList();
            if (normal.Count == 0) continue;
            var oldest = normal[^1].Record.At.AddDays(-EarnedLoadRangeAgeDays);
            var loads = new List<TrainingEarnedLoad>();
            foreach (var range in normal.GroupBy(x => (x.Record.MinRepetitions, x.Record.MaxRepetitions)).OrderBy(g => g.Key))
            {
                var last = range.Last();
                var since = last.Record.At.AddDays(-AdaptationPlanner.ProgressionHoldDays);
                if (last.Record.At < oldest || last.Record.At < clock.GetUtcNow().AddDays(-EarnedLoadMaximumAgeDays)
                    || pauses.Any(at => at > since)) continue;
                var upTo = exercise.Where(x => x.PlanId == last.PlanId).Select(x => x.Record).ToList();
                upTo = upTo.Take(upTo.FindIndex(record => ReferenceEquals(record, last.Record)) + 1).ToList();
                if (AdaptationPlanner.LoadChange(upTo) is not { NextLoadKg: { } load } advice) continue;
                var basis = $"Según tu último registro: {advice.Explanation}";
                loads.Add(new TrainingEarnedLoad(range.Key.MinRepetitions, range.Key.MaxRepetitions, load,
                    basis.Length <= 300 ? basis : basis[..300]));
            }
            if (loads.Count > 0) result[exercise.Key] = loads;
        }
        return result;
    }

    /// <summary>One exercise of a logged session as the progression reads it.</summary>
    private ExerciseExposureRecord ExposureOf(
        WorkoutLog log, IReadOnlyDictionary<string, MuscleFeedbackInput> answers, Guid mesocycleId, TrainingExercisePrescription exercise,
        bool eligible, IReadOnlyDictionary<string, int> originalSets, PainState pain, LoadBook loads)
    {
        var id = exercise.ExerciseId;
        var counts = pain.ExerciseCounts(id, log);
        var painful = PainState.PainfulExercises(log).Contains(id);
        // A pain the person has closed is no longer a pain signal, but a session done with it is no basis for an increase either:
        // that needs a normal session afterwards.
        var closed = (painful && !counts) || (log.PainReported && !pain.SessionCounts(log));
        IReadOnlyList<SetRecord> sets = LoggedSets.ProgressionRecords(log.Sets.Where(s => s.ExerciseId == id)).ToList();
        if (!counts)
            sets = sets.Select(s => s with
            {
                Pain = false, SkippedReason = string.Equals(s.SkippedReason, "pain", StringComparison.OrdinalIgnoreCase) ? "other" : s.SkippedReason
            }).ToList();
        return new(log.PerformedAt, id, exercise.Sets, exercise.MinRepetitions, exercise.MaxRepetitions,
            exercise.TargetRepetitionsInReserve, exercise.ProgressionRule, eligible && !closed, sets, log.Outcome,
            SessionRecovery.ForExercise(log.Recovery, answers, exercise.PrimaryMuscleGroups.Select(m => m.ToString()).ToList()),
            originalSets.TryGetValue(id, out var dose) ? dose : null, mesocycleId,
            TrainingLoadModes.Parse(LoadModeOf(id)),
            IncreaseGuard.ToldStrong(log.ExerciseFeedbackJson).Contains(id) || (counts && IncreaseGuard.ToldPain(log.ExerciseFeedbackJson).Contains(id)),
            ClosedPain: closed,
            Availability: loads.For(id));
    }

    /// <summary>See <see cref="ExerciseTolerance"/>: only what the user reported about discomfort and pain.</summary>
    private async Task<IReadOnlySet<string>> PoorlyToleratedAsync(Guid userId, CancellationToken ct)
    {
        var logs = await db.WorkoutLogs.AsNoTracking().Include(l => l.Sets).Where(l => l.UserId == userId)
            .OrderByDescending(l => l.PerformedAt).Take(LoadReferenceLogs).ToListAsync(ct);
        var exposures = new List<ToleranceExposure>();
        foreach (var log in logs)
        {
            var uncomfortable = Uncomfortable(log.ExerciseFeedbackJson);
            foreach (var group in log.Sets.GroupBy(s => s.ExerciseId, StringComparer.OrdinalIgnoreCase))
                exposures.Add(new ToleranceExposure(group.Key, log.PerformedAt, uncomfortable.Contains(group.Key)
                    || group.Any(s => s.PainReported || string.Equals(s.SkippedReason, "pain", StringComparison.OrdinalIgnoreCase))));
        }
        return ExerciseTolerance.PoorlyTolerated(exposures, clock.GetUtcNow());
    }

    private static HashSet<string> Uncomfortable(string? json)
    {
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(json)) return result;
        try
        {
            using var document = System.Text.Json.JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != System.Text.Json.JsonValueKind.Array) return result;
            foreach (var item in document.RootElement.EnumerateArray())
                if (item.TryGetProperty("exerciseId", out var id) && item.TryGetProperty("discomfort", out var d)
                    && d.ValueKind == System.Text.Json.JsonValueKind.String && d.GetString()?.ToLowerInvariant() is "mild" or "strong"
                    && id.GetString() is { } name)
                    result.Add(name);
        }
        catch (System.Text.Json.JsonException) { /* Unreadable feedback is missing feedback, never a complaint. */ }
        return result;
    }

    private Task<Trazo.Application.EngineConfig.EngineSnapshot>? engineSnapshot;

    /// <summary>
    /// The engine configuration in force, resolved once per request: the calculation and the trace of the block both read it from this one
    /// snapshot. If it cannot be resolved the operation fails (<see cref="Trazo.Application.EngineConfig.EngineConfigurationUnavailableException"/>).
    /// </summary>
    private Task<Trazo.Application.EngineConfig.EngineSnapshot> CurrentEngineSnapshotAsync(CancellationToken ct) =>
        engineSnapshot ??= engineConfig.SnapshotAsync(ct: ct);

    private async Task<Trazo.Application.EngineConfig.EngineContext> CurrentEngineContextAsync(CancellationToken ct) =>
        (await CurrentEngineSnapshotAsync(ct)).Context;

    private async Task<Trazo.Application.EngineConfig.EngineConfigStamp> CurrentEngineStampAsync(CancellationToken ct) =>
        (await CurrentEngineSnapshotAsync(ct)).Stamp;

    /// <summary>
    /// F9.2: how a generator call is steered by the objective priority rule. The snapshot is the one of this operation (resolved once). With a configuration whose rule
    /// is the legacy one the answer builds nothing and returns no observer, so the generator is called exactly as before. Otherwise every call of the returned factory
    /// is a fresh steering: its tally and its holes belong to one generator run.
    /// </summary>
    private async Task<Func<ISelectionObserver?>> ObjectiveSteeringAsync(
        PlanProfile profile, int seed, IReadOnlyCollection<TrainingExerciseCandidate> candidates, IReadOnlyList<string>? previous, Guid userId,
        IReadOnlySet<string>? discouraged, CancellationToken ct)
    {
        var objective = (await CurrentEngineSnapshotAsync(ct)).Context.Objective;
        if (objective is null) return static () => null;
        var tolerated = discouraged ?? await PoorlyToleratedAsync(userId, ct);
        return () => objective.Steering(profile.Goal.ToString(), seed, candidates, previous, tolerated);
    }

    private async Task<CandidateMappingResult> LoadCandidatesAsync(CancellationToken ct) =>
        ExerciseCandidateMapper.Map(await db.ExerciseCatalog.AsNoTracking().ToListAsync(ct), await CurrentEngineContextAsync(ct));

    /// <summary>Sessions can be used in the current week and the one before (to log a late workout).</summary>
    private string? WindowCheck(TrainingPlan plan, PlannedSession session)
    {
        if (IsSequence(plan)) return null; // no clock to measure against: any session of the plan can be used
        var position = PlanSchedule.Position(plan.StartDate, plan.TotalWeeks, Today);
        if (position.State == PlanTimeline.Finished) return "El plan ha terminado.";
        return session.WeekNumber == position.Week || session.WeekNumber == position.Week - 1
            ? null
            : "Solo puedes usar las sesiones de la semana en curso.";
    }

    // ---------------------------------------------------------------- views

    private PlanView ToView(TrainingPlan plan, PlanPosition position)
    {
        // The phase is read from the periods in both modes (the week of a calendar plan, the cycle of a sequence plan).
        var phase = position.State == PlanTimeline.Finished ? null
            : plan.Phases.OrderBy(p => p.SequenceNumber).FirstOrDefault(p => position.Week >= p.StartPeriod && position.Week <= p.EndPeriod);
        return new PlanView(
            plan.Id, plan.Status.ToString(), plan.Origin.ToString(), position.State.ToString(), position.Week, plan.TotalWeeks, plan.StartDate,
            IsSequence(plan) ? null : plan.StartDate.AddDays(plan.TotalWeeks * 7 - 1),
            plan.DeclaredGoal ?? ManualPlanParser.NotDeclared, plan.DeclaredExperience ?? ManualPlanParser.NotDeclared, plan.Split, plan.TrainingDays,
            plan.MaxSessionMinutes, plan.AvailableEquipment, plan.ExcludedExerciseIds, plan.Limitations, phase?.SequenceNumber,
            new MacrocycleView(
                plan.Origin == TrainingPlanOrigin.Generated ? T(plan.MacrocycleName) : plan.MacrocycleName,
                plan.Origin == TrainingPlanOrigin.Generated ? T(plan.MacrocycleNotes) : plan.MacrocycleNotes,
                plan.Phases.OrderBy(p => p.SequenceNumber)
                    .Select(p => new PhaseView(
                        p.SequenceNumber, plan.Origin == TrainingPlanOrigin.Generated ? T(p.Name) : p.Name, p.PhaseType, p.StartDate, p.EndDate,
                        T(p.Objective), p.StartPeriod, p.EndPeriod)).ToList()),
            T(plan.Origin == TrainingPlanOrigin.Manual ? ManualDisclaimer : Disclaimer),
            plan.SchedulingMode.ToString(), plan.SessionsPerPeriod,
            DecodePriorities(plan.MusclePriorities).ToDictionary(pair => pair.Key.ToString(), pair => pair.Value.ToString()),
            EarliestLogDate: plan.StartDate.AddDays(-plan.ScheduleShiftDays),
            CanChangeTrainingDays: plan.Status == TrainingPlanStatus.Active && CanChangeDays(plan) && position.State != PlanTimeline.Finished,
            PriorityLifts: plan.PriorityLifts);
    }

    /// <summary>What the user did with the exercise a swapped one replaced, shown only while the replacement has no history of its own.</summary>
    private static LastPerformanceView? ReplacedReference(
        PlannedSession session, TrainingExercisePrescription exercise, Dictionary<LastKey, LastPerformanceView>? last)
    {
        if (last is null || PrescriptionJson.SwappedFrom(session.PrescriptionJson, exercise.ExerciseId) is not { } original) return null;
        return SwapContinuity.Reference(last.GetValueOrDefault(LastKey.Of(original, exercise)), last.ContainsKey(LastKey.Of(exercise.ExerciseId, exercise)));
    }

    private SessionView ToSessionView(PlannedSession session, WorkoutLog? log, SessionGuidance? guidance = null, bool withheld = false)
    {
        var last = guidance?.Last;
        withheld |= guidance is not null && Withholds(session, guidance);
        // A session already done keeps its prescription; one still to be done goes through the guards.
        var shown = PrescriptionJson.Read(session.PrescriptionJson).OrderBy(e => e.Order)
            .Select(e => log is null && guidance is not null ? Guard(session, e, guidance) : Done(session, e, guidance))
            .ToList();
        return new(
        session.Id, session.WeekNumber, session.Date, session.Date?.DayOfWeek, TitleOf(session.Title), session.EstimatedDurationMinutes,
        session.Status.ToString(),
        shown.Select(x => { var e = x.Exercise; return new ExerciseView(
            e.ExerciseId, NameOf(e.ExerciseId, e.ExerciseNameSnapshot), e.Order, e.Sets, e.MinRepetitions, e.MaxRepetitions, e.TargetRepetitionsInReserve,
            e.RestSeconds, e.ProgressionRule.ToString(), e.TargetLoadKg, ShownBasis(e.LoadBasis, withheld), e.WarmupSets, Tn(e.WarmupNote),
            e.PrimaryMuscleGroups.Select(m => m.ToString()).ToList(), e.SecondaryMuscleGroups.Select(m => m.ToString()).ToList(),
            PrescriptionJson.SwappedFrom(session.PrescriptionJson, e.ExerciseId),
            guidance?.ShowLast == true ? x.Last : null,
            PrescriptionJson.SupersetGroup(session.PrescriptionJson, e.ExerciseId),
            PrescriptionJson.IsExtra(session.PrescriptionJson, e.ExerciseId),
            guidance?.ShowLast == true && ReplacedReference(session, e, last) is { } replaced
                ? withheld ? Withheld(replaced) : replaced
                : null,
            client.Techniques ? e.Technique : null,
            LoadModeOf(e.ExerciseId), x.Held, DumbbellCountOf(e.ExerciseId), IsOneSided(e.ExerciseId)); }).ToList(),
        log is null ? null : new LogView(
            log.Id, log.LoggedAt, log.Outcome.ToString(), log.NonCompletionReason, log.Recovery, log.SessionRpe, log.PainReported, log.Notes,
            (client.Techniques ? log.Sets : log.Sets.Main()).OrderBy(s => s.ExerciseId, StringComparer.Ordinal).ThenBy(s => s.SetNumber).ThenBy(s => s.SegmentIndex)
                .Select(s => new LoggedSetView(s.ExerciseId, s.SetNumber, s.WeightKg, s.Repetitions, s.Rir, s.Completed, s.SkippedReason, s.PainReported, s.SegmentIndex)).ToList(),
            log.PerformedAt, log.PerformedOn, AnswersOf(log.ExerciseFeedbackJson)),
        session.SequenceIndex,
        client.Techniques
            ? TechniqueRules.WithinSets(PrescriptionJson.Supersets(session.PrescriptionJson),
                PrescriptionJson.Read(session.PrescriptionJson).Select(e => (PrescriptionJson.SupersetGroup(session.PrescriptionJson, e.ExerciseId), e.Sets)))
            : null,
        session.PrescriptionJson.Contains(UserAdjustments.FixedMark, StringComparison.Ordinal),
        session.Status == PlannedSessionStatus.Planned && shown.Count == 0,
        withheld || guidance?.ManualPlans.Contains(session.PlanId) == true,
        withheld);
    }
}
