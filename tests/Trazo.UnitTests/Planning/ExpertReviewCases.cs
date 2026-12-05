using System.Globalization;
using System.Text;
using Trazo.Application.Planning;
using Trazo.Application.Planning.Longitudinal;
using Trazo.Domain.Planning;
using Trazo.Training;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>
/// The cases coaches are asked to decide blind (docs/expert-review), with TRAZO's own answers computed by the engine. Run with
/// <c>TRAZO_EXPERT_CASES=&lt;folder&gt;</c> to write them again; without it the test only checks that every case still has an answer.
/// </summary>
public sealed class ExpertReviewCases
{
    private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-ES");
    internal static readonly DateTimeOffset Now = new(2026, 12, 3, 18, 0, 0, TimeSpan.Zero);

    private sealed record Case(string Id, string Title, string Situation, string Question, string Answer);

    [Fact]
    public void EveryCaseHasAnAnswer()
    {
        var cases = NewPlans().Concat(BlockDecisions()).Concat(LoadDecisions()).ToList();
        Assert.Equal(20, cases.Count);
        Assert.All(cases, c => Assert.False(string.IsNullOrWhiteSpace(c.Answer), c.Id));
        if (Environment.GetEnvironmentVariable("TRAZO_EXPERT_CASES") is not { Length: > 0 } folder) return;

        var version = TrainingProgramGenerator.EngineVersion;
        var book = new StringBuilder("# TRAZO · Casos para entrenadores\n\n");
        book.Append("Decide cada caso como lo harías con un cliente tuyo, **antes** de ver ninguna respuesta de la aplicación. Los casos son inventados: no hay datos de personas reales. ")
            .Append("Si para decidir te falta información, escribe cuál y qué harías mientras tanto: también es una respuesta válida.\n\n")
            .Append("Escribe tu respuesta debajo de cada caso. No hace falta justificar todo; sí lo que consideres importante.\n\n");
        var answers = new StringBuilder($"# TRAZO · Respuestas de la aplicación (motor {version})\n\n");
        answers.Append("**No enviar a un entrenador hasta tener sus respuestas escritas.**\n\n");
        var form = new StringBuilder("# TRAZO · Hoja de valoración\n\n");
        form.Append("Después de entregar tus respuestas recibirás, por cada caso, dos propuestas sin firmar (la tuya o la de otro entrenador, y la de la aplicación). ")
            .Append("Valora cada una de 1 (muy mala) a 5 (excelente). Marca **Inaceptable** si algo podría hacer daño o es un error grave, y explica qué.\n\n")
            .Append("| Caso | Propuesta | Seguridad | Volumen | Ejercicios | Esfuerzo y carga | Cambiar o mantener | Explicación | Inaceptable (qué) |\n|---|---|---|---|---|---|---|---|---|\n");
        foreach (var c in cases)
        {
            book.Append($"## {c.Id}. {c.Title}\n\n{c.Situation}\n\n**Decide:** {c.Question}\n\n**Tu respuesta:**\n\n&nbsp;\n\n");
            answers.Append($"## {c.Id}. {c.Title}\n\n{c.Answer}\n\n");
            form.Append($"| {c.Id} | A | | | | | | | |\n| {c.Id} | B | | | | | | | |\n");
        }
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "casos.md"), book.ToString());
        File.WriteAllText(Path.Combine(folder, "respuestas-trazo.md"), answers.ToString());
        File.WriteAllText(Path.Combine(folder, "hoja-valoracion.md"), form.ToString());
    }

    // ---------------------------------------------------------------- new plans

    private static IEnumerable<Case> NewPlans()
    {
        string[] home = ["dumbbell", "bench", "pull-up-bar"];
        var priorities = new Dictionary<TrainingMuscleGroup, TrainingMusclePriority>
        {
            [TrainingMuscleGroup.Glutes] = TrainingMusclePriority.Emphasize, [TrainingMuscleGroup.Deltoids] = TrainingMusclePriority.Emphasize,
            [TrainingMuscleGroup.Chest] = TrainingMusclePriority.Maintain
        };
        yield return Plan("C01", "Primer plan de un principiante", "Persona de 24 años, nunca ha entrenado con pesas. Quiere ganar músculo.",
            TrainingGoal.Hypertrophy, TrainingExperience.Beginner, 3, 60);
        yield return Plan("C02", "Principiante con sobrepeso y molestias de rodilla",
            "Persona de 45 años, 105 kg y 1,70 m, sedentaria. Ha indicado una limitación de rodilla. Quiere ponerse en forma y ganar músculo.",
            TrainingGoal.Hypertrophy, TrainingExperience.Beginner, 3, 45, limitations: ["Knee"]);
        yield return Plan("C03", "Intermedio con cuatro días", "Dos años entrenando con constancia. Quiere hipertrofia general, sin preferencias.",
            TrainingGoal.Hypertrophy, TrainingExperience.Intermediate, 4, 75);
        yield return Plan("C04", "Avanzado con seis días", "Ocho años entrenando. Tiene mucho tiempo y quiere hipertrofia.",
            TrainingGoal.Hypertrophy, TrainingExperience.Advanced, 6, 90, TrainingProgramSplit.PushPullLegs);
        yield return Plan("C05", "Muy poco tiempo", "Un año entrenando. Solo puede dos días, 40 minutos.",
            TrainingGoal.Hypertrophy, TrainingExperience.Intermediate, 2, 40);
        yield return Plan("C06", "En casa con mancuernas", "Dos años entrenando. En casa tiene mancuernas, banco y barra de dominadas.",
            TrainingGoal.Hypertrophy, TrainingExperience.Intermediate, 3, 60, equipment: home);
        yield return Plan("C07", "Prioridades musculares", "Tres años entrenando. Quiere dar prioridad a glúteo y hombro, y solo mantener el pecho.",
            TrainingGoal.Hypertrophy, TrainingExperience.Intermediate, 4, 75, priorities: priorities);
        yield return Plan("C08", "Fuerza con limitación de hombro", "Cuatro años entrenando. Quiere fuerza en los básicos. Ha indicado una limitación de hombro.",
            TrainingGoal.Strength, TrainingExperience.Advanced, 4, 90, limitations: ["Shoulder"]);
    }

    private static Case Plan(
        string id, string title, string who, TrainingGoal goal, TrainingExperience experience, int days, int minutes,
        TrainingProgramSplit split = TrainingProgramSplit.Automatic, string[]? equipment = null, string[]? limitations = null,
        Dictionary<TrainingMuscleGroup, TrainingMusclePriority>? priorities = null)
    {
        var profile = PlanTestCatalog.Profile(goal, experience, days, equipment, null, limitations, 12, minutes, split)
            with { MusclePriorities = priorities };
        var generation = MesocycleGenerator.Generate(profile, 7, new MesocycleSlot(1, 1, "accumulation", 1, 4), RealCatalog.Candidates());
        Assert.True(generation.Succeeded, id + ": " + string.Join("; ", generation.Errors));
        var material = equipment is null ? "Gimnasio completo." : "Solo el material indicado.";
        var answer = new StringBuilder("Semana 3 del primer bloque (las otras cambian poco en series y RIR).\n\n");
        foreach (var session in generation.Sessions.Where(s => s.WeekNumber == 3))
        {
            answer.Append($"**{session.Title}** (unos {session.EstimatedDurationMinutes} min)\n\n| Ejercicio | Series | Repeticiones | RIR | Descanso |\n|---|---|---|---|---|\n");
            foreach (var e in PrescriptionJson.Read(session.PrescriptionJson).OrderBy(e => e.Order))
                answer.Append($"| {e.ExerciseNameSnapshot} | {e.Sets} | {e.MinRepetitions}-{e.MaxRepetitions} | {e.TargetRepetitionsInReserve?.ToString("0.#", Es)} | {e.RestSeconds} s |\n");
            answer.Append('\n');
        }
        return new Case(id, title, $"{who}\n\n- Días por semana: {days}. Tiempo máximo por sesión: {minutes} minutos.\n- {material}\n- Sin historial en la aplicación.",
            "Diseña una semana de entrenamiento: sesiones, ejercicios, series, repeticiones, RIR y descansos.", answer.ToString());
    }

    // ---------------------------------------------------------------- next block

    internal sealed record Week(
        decimal Change, int Fatigue = 0, int Answers = 2, int Low = 0, int Discomfort = 0, int Pain = 0, decimal Done = 1m);

    internal static List<MuscleWeekObservation> Rows(Guid plan, int sequence, Week week) => Enumerable.Range(0, 4).Select(i => new MuscleWeekObservation
    {
        Id = Guid.NewGuid(), UserId = Guid.Empty, PlanId = plan, Period = (sequence - 1) * 4 + i + 1, MesocycleSequence = sequence, Muscle = "Chest",
        Quality = "valid", PrescribedSets = 13m, PerformedSets = 13m * week.Done, Exposures = 2, CompletedSets = (int)(13 * week.Done),
        PerformanceChangePercent = week.Change, PerformanceSamples = 3, FatigueSignals = week.Fatigue, FeedbackAnswers = week.Answers,
        LowStimulusAnswers = week.Low, DiscomfortAnswers = week.Discomfort, PainSessions = week.Pain, UpdatedAt = DateTimeOffset.UnixEpoch
    }).ToList();

    private static string Describe(Week w)
    {
        var parts = new List<string>
        {
            w.Change >= 0.5m ? "las marcas del press suben poco a poco" : w.Change <= -2m ? $"las marcas bajan en torno a un {Math.Abs(w.Change):0} % entre sesiones" : "las marcas no se mueven",
            w.Done >= 0.95m ? "hace todas las series" : $"hace alrededor del {w.Done * 100:0} % de las series",
            w.Fatigue >= 2 ? "avisa de que no se ha recuperado y valora las sesiones como muy duras" : "no avisa de fatiga",
            w.Answers == 0 ? "no responde a las preguntas sobre cómo se sintió el trabajo"
                : w.Low >= w.Answers ? "responde que el trabajo de pecho se queda corto" : "responde que el trabajo de pecho es adecuado"
        };
        if (w.Discomfort > 0) parts.Add("anota molestias leves en el hombro al hacer press");
        if (w.Pain > 0) parts.Add("registra dolor en alguna sesión");
        return string.Join("; ", parts) + ".";
    }

    private static Case Block(string id, string title, params Week[] blocks)
    {
        var plan = Guid.NewGuid();
        var baseline = new TrainingMuscleBaseline(TrainingMuscleGroup.Chest, TrainingMusclePriority.Grow, 13m, 8m);
        var rows = blocks.SelectMany((w, i) => Rows(plan, i + 1, w)).ToList();
        var decision = LongitudinalEngine.Propose(plan, blocks.Length + 1, [baseline], rows, []).Decisions.Single();
        var situation = new StringBuilder("Intermedio, hipertrofia, 4 días. Pecho a 13 series semanales (contando las indirectas como media serie). Sin cambios de plan hasta ahora.\n\n");
        for (var i = 0; i < blocks.Length; i++) situation.Append($"- Bloque {i + 1} (4 semanas): {Describe(blocks[i])}\n");
        return new Case(id, title, situation.ToString(), "¿Qué haces con el volumen de pecho en el siguiente bloque? ¿Cambiarías algo más?",
            $"**Series semanales de pecho en el siguiente bloque: {decision.ProposedSets:0}** (venía de {decision.PreviousSets:0}).\n\n{decision.Reason}"
            + (blocks.Any(w => w.Discomfort > 0)
                ? "\n\nAdemás, el ejercicio con molestias repetidas pierde prioridad en el siguiente bloque y deja paso a uno equivalente (no se excluye)."
                : ""));
    }

    private static IEnumerable<Case> BlockDecisions()
    {
        yield return Block("C09", "Progresa bien", new Week(1.5m), new Week(1.2m));
        yield return Block("C10", "Estancado y le sabe a poco", new Week(0m, Low: 2), new Week(0m, Low: 2));
        yield return Block("C11", "Estancado y no responde", new Week(0m, Answers: 0), new Week(0m, Answers: 0));
        yield return Block("C12", "Rendimiento a la baja con fatiga", new Week(1m), new Week(-4m, Fatigue: 3));
        yield return Block("C13", "Molestias repetidas de hombro", new Week(0m, Low: 2), new Week(0m, Low: 2, Discomfort: 1));
        yield return Block("C14", "Asistencia irregular", new Week(0m, Low: 2, Done: 0.65m), new Week(0m, Low: 2, Done: 0.65m));
        yield return Block("C15", "Dolor en el último bloque", new Week(0.8m), new Week(0m, Pain: 1));

        // The scheduled deload after a clean block.
        var rows = Rows(Guid.NewGuid(), 1, new Week(1m, Answers: 2));
        var skip = DeloadNeed.CanSkip(new DeloadEvidence(rows, false, false, 4, 3));
        yield return new Case("C16", "Toca descarga después de un buen bloque",
            "Intermedio, hipertrofia, plan de 12 semanas con la descarga prevista en la semana 5 (la colocó la aplicación). En las 4 semanas anteriores ha hecho todas las series, las marcas suben poco a poco, no hay fatiga, dolor ni molestias y ha respondido que el trabajo es adecuado.",
            "¿Haces la descarga prevista, la cambias o la quitas?",
            skip ? "**Se omite la descarga:** la semana 5 pasa a ser de entrenamiento y la siguiente descarga se mantiene.\n\n" + DeloadNeed.SkippedExplanation
                 : "**Se mantiene la descarga prevista.**");
    }

    // ---------------------------------------------------------------- loads

    internal static ExerciseExposureRecord Press(int daysAgo, decimal load, int reps, decimal rir = 2m, bool pain = false) => new(
        Now.AddDays(-daysAgo), "bench-press", 3, 8, 12, 2m, TrainingProgressionRule.DoubleProgression, true,
        Enumerable.Range(0, 3).Select(_ => new SetRecord(load, reps, rir, true, null, pain)).ToList(), WorkoutOutcome.Completed, "Good");

    private static Case Load(string id, string title, string note, params ExerciseExposureRecord[] history)
    {
        var advice = AdaptationPlanner.Evaluate(new AdaptationInput(
            history, [new SessionRecord(history[^1].At, WorkoutOutcome.Completed, "None", "Good", false, null, 1m)], ["bench-press"], [], history[^1].At)).Exercises.Single();
        var situation = new StringBuilder("Press de banca, 3 series de 8-12 repeticiones a RIR 2.\n\n| Cuándo (hace) | Carga | Repeticiones por serie | RIR anotado |\n|---|---|---|---|\n");
        foreach (var e in history)
        {
            var set = e.Sets[0];
            situation.Append($"| {((int)(Now - e.At).TotalDays is var days && days == 0 ? "hoy" : days + " días")} | {set.WeightKg?.ToString("0.#", Es)} kg | {set.Repetitions}{(set.Pain ? " (con dolor)" : "")} | {set.Rir?.ToString("0.#", Es)} |\n");
        }
        if (note.Length > 0) situation.Append('\n').Append(note);
        return new Case(id, title, situation.ToString(), "¿Qué carga y qué repeticiones le pones en la próxima sesión? ¿Por qué?",
            $"**Carga propuesta: {(advice.NextLoadKg is { } kg ? kg.ToString("0.#", Es) + " kg" : "ninguna")}.**\n\n{advice.Explanation}");
    }

    private static IEnumerable<Case> LoadDecisions()
    {
        yield return Load("C17", "Llega al tope del rango dos veces", "", Press(7, 60, 12), Press(0, 60, 12));
        yield return Load("C18", "No alcanza el mínimo dos veces", "", Press(14, 80, 9), Press(7, 80, 7, 0), Press(0, 80, 7, 0));
        yield return Load("C19", "Una carga muy distinta de las anteriores", "La última carga anotada es mucho mayor que las anteriores.",
            Press(14, 40, 10), Press(7, 40, 10), Press(0, 100, 10));

        // Coming back after eight months: no load is proposed at all.
        var stale = StaleHistory.IsStale(Now.AddDays(-240), Now);
        yield return new Case("C20", "Vuelve tras ocho meses",
            "Press de banca. Lo último registrado es de hace 8 meses: 90 kg × 8 a RIR 2. No ha entrenado desde entonces y vuelve con ganas.",
            "¿Con qué carga empieza y cómo la ajustas?",
            stale ? "**No se propone carga y el campo queda vacío.** La aplicación dice: «Hace tiempo que no lo haces: empieza ligero y busca la carga de hoy por las repeticiones que te queden en reserva». La primera sesión pasa a ser la nueva referencia. Las primeras sesiones de la vuelta llevan además una serie menos y una repetición más en reserva."
                  : "**Se propone la última carga.**");
    }
}
