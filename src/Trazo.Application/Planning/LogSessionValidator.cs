using Trazo.Domain.Planning;

namespace Trazo.Application.Planning;

public sealed record ParsedSet(string ExerciseId, int SetNumber, decimal? WeightKg, int? Repetitions, decimal? Rir, bool Completed, string? SkippedReason, bool Pain, int Segment = 0);

public sealed record ParsedLog(
    WorkoutOutcome Outcome, string NonCompletionReason, string Recovery, decimal? SessionRpe, bool Pain, string? Notes,
    IReadOnlyList<ParsedSet> Sets, IReadOnlyDictionary<string, ExerciseFeedbackInput>? ExerciseFeedback = null,
    DateTimeOffset? PerformedAt = null, Guid? ClientRequestId = null,
    IReadOnlyDictionary<string, MuscleFeedbackInput>? MuscleFeedback = null,
    IReadOnlyList<LoadAnswer>? LoadAnswers = null, int RepetitionConvention = 0);

public sealed record ParsedLogResult(ParsedLog? Log, IReadOnlyDictionary<string, string[]> Errors)
{
    public bool Succeeded => Log is not null && Errors.Count == 0;
}

/// <summary>Validates the shape and ranges of a session log. Whether the exercises belong to the session is checked by the service.</summary>
public static class LogSessionValidator
{
    public const int MaximumSets = 60;
    public const int MaximumSetNumber = 12;
    public const int MaximumSegment = 10;
    /// <summary>Main sets and segments together.</summary>
    public const int MaximumRows = 200;
    public static readonly string[] Reasons = ["None", "Time", "Fatigue", "Equipment", "Motivation", "Illness", "Other"];
    public static readonly string[] Recoveries = ["Unknown", "Good", "Partial", "Insufficient"];
    public static readonly string[] SetSkipReasons = ["fatigue", "pain", "time", "equipment", "illness", "motivation", "load_too_heavy", "other"];

    public static ParsedLogResult Parse(LogSessionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var errors = new Dictionary<string, List<string>>();
        void Fail(string field, string message)
        {
            if (!errors.TryGetValue(field, out var list)) errors[field] = list = [];
            list.Add(message);
        }

        if (!Enum.TryParse<WorkoutOutcome>(request.Outcome?.Trim(), true, out var outcome) || !Enum.IsDefined(outcome) || int.TryParse(request.Outcome, out _))
            Fail("outcome", "El resultado debe ser Completed, Partial o NotCompleted.");

        var reason = Canonical(request.NonCompletionReason, Reasons, "None");
        if (reason is null) Fail("nonCompletionReason", $"El motivo debe ser uno de: {string.Join(", ", Reasons)}.");
        var recovery = Canonical(request.Recovery, Recoveries, "Unknown");
        if (recovery is null) Fail("recovery", $"La recuperación debe ser una de: {string.Join(", ", Recoveries)}.");
        if (request.SessionRpe is < 0 or > 10) Fail("sessionRpe", "El esfuerzo de la sesión (RPE) debe estar entre 0 y 10.");
        var notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();
        if (notes?.Length > 1000) Fail("notes", "Las notas admiten hasta 1000 caracteres.");

        var sets = new List<ParsedSet>();
        if ((request.Sets?.Length ?? 0) > MaximumRows || (request.Sets?.Count(s => s is { Segment: null or 0 }) ?? 0) > MaximumSets)
            Fail("sets", $"Se admiten como máximo {MaximumSets} series.");
        var seen = new HashSet<(string, int, int)>();
        foreach (var (set, index) in (request.Sets ?? []).Take(MaximumRows).Select((s, i) => (s, i)))
        {
            var prefix = $"sets[{index}]";
            var id = set.ExerciseId?.Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(id) || id.Length > 100) { Fail(prefix, "El identificador del ejercicio es obligatorio."); continue; }
            if (set.SetNumber is not (>= 1 and <= MaximumSetNumber)) { Fail(prefix, $"El número de serie debe estar entre 1 y {MaximumSetNumber}."); continue; }
            var segment = set.Segment ?? 0;
            if (segment is < 0 or > MaximumSegment) { Fail(prefix, $"El segmento debe estar entre 0 y {MaximumSegment}."); continue; }
            if (!seen.Add((id, set.SetNumber.Value, segment))) { Fail(prefix, "La serie está repetida."); continue; }
            var completed = set.Completed ?? true;
            if (set.WeightKg is < 0 or > 1000) Fail(prefix, "El peso debe estar entre 0 y 1000 kg.");
            if (set.Repetitions is < 0 or > 100) Fail(prefix, "Las repeticiones deben estar entre 0 y 100.");
            if (completed && set.Repetitions is null) Fail(prefix, "Una serie completada necesita las repeticiones.");
            if (set.Rir is < 0 or > 10) Fail(prefix, "El RIR debe estar entre 0 y 10.");
            var skipped = string.IsNullOrWhiteSpace(set.SkippedReason) ? null : set.SkippedReason.Trim().ToLowerInvariant();
            if (skipped is not null && !SetSkipReasons.Contains(skipped)) Fail(prefix, $"El motivo de la serie debe ser uno de: {string.Join(", ", SetSkipReasons)}.");
            sets.Add(new ParsedSet(id, set.SetNumber.Value, set.WeightKg, set.Repetitions, set.Rir, completed, skipped,
                set.PainReported ?? string.Equals(skipped, "pain", StringComparison.Ordinal), segment));
        }
        if (sets.Any(s => s.Segment > 0 && !seen.Contains((s.ExerciseId, s.SetNumber, 0))))
            Fail("sets", "Cada segmento necesita su serie principal.");

        // The result and the sets must not contradict each other. Only what cannot be true is refused: a session with nothing done is not
        // completed or partial, and one with something done is not "not completed". How much was done is the person's to say (a completed
        // session may still carry a set that was left out); the server does not second-guess it.
        if (!errors.ContainsKey("outcome"))
        {
            var done = sets.Count(s => s.Segment == 0 && s.Completed);
            if (outcome == WorkoutOutcome.NotCompleted && done > 0)
                Fail("outcome", "Una sesión con series hechas no es NotCompleted: usa Partial o Completed.");
            else if (outcome != WorkoutOutcome.NotCompleted && done == 0)
                Fail("outcome", "Una sesión sin ninguna serie hecha es NotCompleted, no Completed ni Partial.");
        }

        var feedback = new Dictionary<string, ExerciseFeedbackInput>(StringComparer.Ordinal);
        if ((request.ExerciseFeedback?.Count ?? 0) > MaximumFeedbackExercises) Fail("exerciseFeedback", $"Se admiten respuestas de como máximo {MaximumFeedbackExercises} ejercicios.");
        foreach (var (rawId, answer) in (request.ExerciseFeedback ?? []).Take(MaximumFeedbackExercises))
        {
            var id = rawId?.Trim().ToLowerInvariant();
            var field = $"exerciseFeedback.{id}";
            if (string.IsNullOrEmpty(id) || id.Length > 100 || answer is null) { Fail("exerciseFeedback", "Cada respuesta necesita un ejercicio."); continue; }
            var stimulus = Answer(answer.Stimulus, StimulusAnswers);
            var discomfort = Answer(answer.Discomfort, DiscomfortAnswers);
            var preFatigue = Answer(answer.PreFatigue, PreFatigueAnswers);
            if (stimulus == Invalid) Fail(field, $"El estímulo debe ser: {string.Join(", ", StimulusAnswers)}.");
            if (discomfort == Invalid) Fail(field, $"Las molestias deben ser: {string.Join(", ", DiscomfortAnswers)}.");
            if (preFatigue == Invalid) Fail(field, $"La fatiga previa debe ser: {string.Join(", ", PreFatigueAnswers)}.");
            if (stimulus is null && discomfort is null && preFatigue is null && !answer.Pain) continue;
            feedback[id] = new ExerciseFeedbackInput(stimulus, discomfort, preFatigue, answer.Pain);
        }

        var muscles = new SortedDictionary<string, MuscleFeedbackInput>(StringComparer.Ordinal);
        foreach (var (rawName, answer) in (request.MuscleFeedback ?? []).Take(MaximumFeedbackMuscles + 1))
        {
            var name = rawName?.Trim() ?? string.Empty;
            if (answer is null || !Enum.TryParse<Trazo.Training.TrainingMuscleGroup>(name, true, out var muscle)
                || !Enum.IsDefined(muscle) || int.TryParse(name, out _))
            {
                Fail("muscleFeedback", "Cada respuesta necesita un músculo válido.");
                continue;
            }
            var field = $"muscleFeedback.{muscle}";
            var muscleRecovery = Answer(answer.Recovery, MuscleRecoveryAnswers);
            var workload = Answer(answer.Workload, WorkloadAnswers);
            if (muscleRecovery == Invalid) Fail(field, $"La recuperación del músculo debe ser: {string.Join(", ", MuscleRecoveryAnswers)}.");
            if (workload == Invalid) Fail(field, $"La carga de trabajo debe ser: {string.Join(", ", WorkloadAnswers)}.");
            if (muscleRecovery is null && workload is null) continue;
            muscles[muscle.ToString()] = new MuscleFeedbackInput(muscleRecovery, workload);
        }
        if ((request.MuscleFeedback?.Count ?? 0) > MaximumFeedbackMuscles) Fail("muscleFeedback", $"Se admiten respuestas de como máximo {MaximumFeedbackMuscles} músculos.");

        if (request.PerformedAt is { } performed && performed.Year < 2000) Fail("performedAt", "La fecha del entrenamiento no es válida.");
        if (request.ClientRequestId == Guid.Empty) Fail("clientRequestId", "El identificador de la petición no es válido.");
        if (request.RepetitionConvention is not (null or 0 or 1)) Fail("repetitionConvention", "Usa 1 (repeticiones por lado) o no lo envíes.");

        if (errors.Count > 0) return new(null, errors.ToDictionary(p => p.Key, p => p.Value.ToArray()));
        return new(new ParsedLog(outcome, reason!, recovery!, request.SessionRpe, request.PainReported ?? false, notes, sets, feedback,
                request.PerformedAt, request.ClientRequestId, muscles, LoadAnswers.Parse(request.LoadAnswers), request.RepetitionConvention ?? 0),
            new Dictionary<string, string[]>());
    }

    private const int MaximumFeedbackExercises = 30;
    private const int MaximumFeedbackMuscles = 24;
    private static readonly string[] MuscleRecoveryAnswers = ["recovered", "justRecovered", "notRecovered"];
    private static readonly string[] WorkloadAnswers = ["low", "adequate", "high"];
    private const string Invalid = "\u0000";
    private static readonly string[] StimulusAnswers = ["low", "adequate", "high"];
    private static readonly string[] DiscomfortAnswers = ["none", "mild", "strong"];
    private static readonly string[] PreFatigueAnswers = ["recovered", "loaded"];

    /// <summary>Null when not answered, <see cref="Invalid"/> when the value is not one of the allowed ones.</summary>
    private static string? Answer(string? value, string[] allowed) =>
        string.IsNullOrWhiteSpace(value) ? null : allowed.FirstOrDefault(a => a.Equals(value.Trim(), StringComparison.OrdinalIgnoreCase)) ?? Invalid;

    private static string? Canonical(string? value, string[] allowed, string fallback) =>
        string.IsNullOrWhiteSpace(value) ? fallback
        : allowed.FirstOrDefault(a => a.Equals(value.Trim(), StringComparison.OrdinalIgnoreCase));
}
