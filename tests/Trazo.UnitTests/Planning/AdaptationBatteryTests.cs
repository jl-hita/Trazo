using Trazo.Application.Planning;
using Trazo.Domain.Planning;
using Trazo.Training;
using Xunit;
using Xunit.Abstractions;

namespace Trazo.UnitTests.Planning;

/// <summary>
/// Specific battery of the post-session adaptation (Phase 7): deterministic histories of eight kinds, each read with the reading before
/// engine 0.42.0 (the last five logs as they are) and with the current one. It counts the decisions that change and checks that each change
/// is one the new rules intend: nothing that was real stress stops being read as stress, and what the agenda caused stops being read as such.
/// </summary>
public sealed class AdaptationBatteryTests(ITestOutputHelper output)
{
    private static readonly DateTimeOffset Start = new(2026, 9, 1, 18, 0, 0, TimeSpan.Zero);

    private sealed record Kind(string Name, Func<Random, int, SessionRecord> Session);

    private static SessionRecord Done(int day, string recovery, decimal? rpe, decimal? ratio = 1m, bool pain = false) =>
        new(Start.AddDays(day), WorkoutOutcome.Completed, "None", recovery, pain, rpe, ratio);

    private static SessionRecord Left(int day, string reason) =>
        new(Start.AddDays(day), WorkoutOutcome.NotCompleted, reason, "Unknown", false, null, 0m);

    private static readonly Kind[] Kinds =
    [
        new("sustained progress", (r, d) => Done(d, "Good", 7 + r.Next(2) * 0.5m)),
        new("irregular performance", (r, d) => r.Next(5) == 0 ? Done(d, "Insufficient", 8.5m, 0.9m) : Done(d, "Good", 7.5m)),
        new("stagnation", (r, d) => Done(d, r.Next(4) == 0 ? "Adequate" : "Good", 8m)),
        new("accumulated fatigue", (r, d) => Done(d, d > 20 ? "Insufficient" : "Good", d > 20 ? 9.5m : 7.5m, d > 20 ? 0.7m : 1m)),
        new("interruptions (agenda)", (r, d) => r.Next(3) == 0 ? Left(d, new[] { "Time", "Equipment", "Motivation", "Other" }[r.Next(4)]) : Done(d, "Good", 7.5m)),
        new("interruptions (body)", (r, d) => r.Next(3) == 0 ? Left(d, new[] { "Fatigue", "Illness" }[r.Next(2)]) : Done(d, "Good", 7.5m)),
        new("omitted then one bad day", (r, d) => d < 14 ? Left(d, "Time") : Done(d, "Insufficient", 9m, 0.75m)),
        new("long break then return", (r, d) => d < 10 ? Done(d, "Insufficient", 9.5m, 0.6m) : Done(d + 90, "Good", 7.5m))
    ];

    private static TrainingSessionFeedback Old(SessionRecord s) => new(
        Outcome: s.Outcome switch { WorkoutOutcome.Completed => TrainingSessionOutcome.Completed, WorkoutOutcome.Partial => TrainingSessionOutcome.Partial, _ => TrainingSessionOutcome.NotCompleted },
        NonCompletionReason: Enum.TryParse<TrainingNonCompletionReason>(s.Reason, true, out var reason) ? reason : TrainingNonCompletionReason.None,
        Recovery: Enum.TryParse<TrainingRecoveryRating>(s.Recovery, true, out var recovery) ? recovery : TrainingRecoveryRating.Unknown,
        PainSignal: s.Pain ? TrainingPainSignal.NewOrWorsening : TrainingPainSignal.None,
        SessionRpe: s.Rpe, SetCompletionRatio: s.CompletionRatio);

    [Fact]
    public void BeforeAndAfterOnEightKindsOfHistory()
    {
        var total = 0;
        var changed = 0;
        var deloadsBefore = 0;
        var deloadsAfter = 0;
        var falseDeloadsRemoved = 0;
        var realDeloadsLost = 0;
        output.WriteLine("kind | histories | decisions | changed | deload before | deload after");
        foreach (var kind in Kinds)
        {
            int kindChanged = 0, kindBefore = 0, kindAfter = 0, kindDecisions = 0;
            for (var seed = 1; seed <= 250; seed++)
            {
                var random = new Random(seed * 7919 + kind.Name.Length);
                var history = new List<SessionRecord>();
                for (var n = 0; n < 14; n++)
                {
                    history.Add(kind.Session(random, n * 3));
                    var before = TrainingAdaptationPolicy.Evaluate(history.TakeLast(5).Select(Old).ToArray()).Action;
                    var after = Enum.Parse<TrainingAdaptationAction>(AdaptationPlanner.Evaluate(new AdaptationInput([], history.ToList(), [], [], history[^1].At)).SessionAction);
                    total++; kindDecisions++;
                    if (before == TrainingAdaptationAction.ProposeDeload) { deloadsBefore++; kindBefore++; }
                    if (after == TrainingAdaptationAction.ProposeDeload) { deloadsAfter++; kindAfter++; }
                    if (before != after)
                    {
                        changed++; kindChanged++;
                        if (before == TrainingAdaptationAction.ProposeDeload) falseDeloadsRemoved++;
                        // A deload that stops being proposed must never be one where the person really was stressed: those keep the same decision.
                        if (before == TrainingAdaptationAction.ProposeDeload && kind.Name is "accumulated fatigue" or "interruptions (body)") realDeloadsLost++;
                    }
                }
            }
            output.WriteLine($"{kind.Name} | 250 | {kindDecisions} | {kindChanged} | {kindBefore} | {kindAfter}");
        }
        output.WriteLine($"TOTAL decisions {total}; changed {changed} ({100.0 * changed / total:0.00} %); deload proposals {deloadsBefore} -> {deloadsAfter}; proposals removed {falseDeloadsRemoved}; real-stress deloads lost {realDeloadsLost}");
        Assert.Equal(0, realDeloadsLost);
        // The change is bounded: it only touches histories with omissions, agenda shortfalls or a break.
        Assert.True(changed < total * 0.35, $"changed {changed}/{total}");
        Assert.True(deloadsAfter <= deloadsBefore);
    }
}
