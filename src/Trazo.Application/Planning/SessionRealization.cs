using Trazo.Domain.Planning;

namespace Trazo.Application.Planning;

/// <summary>One exercise of a workout: the sets prescribed against the effective sets the person logged as done (<see cref="LoggedSets.EffectiveCount"/>).</summary>
public sealed record RealizedExercise(string ExerciseId, int PrescribedSets, decimal CompletedSets, PerformedStatus Status);

/// <summary>
/// What a logged workout really was, set against its prescription: sets prescribed, sets done, and the gap. It counts SETS, never kilograms and never muscle volume: the muscle volume that was
/// performed depends on the configuration of the record and is a separate question (<see cref="PerformedVolume"/>), and tonnage is not hypertrophic stimulus.
/// Nothing is invented: a set the person did not complete is not done, an exercise that was never prescribed is reported as <see cref="PerformedStatus.NotInPrescription"/>.
/// </summary>
public sealed record SessionRealization(
    Guid SessionId, string Outcome, int PrescribedSets, decimal CompletedSets, decimal MissingSets, decimal ExtraSets, IReadOnlyList<RealizedExercise> Exercises)
{
    public static SessionRealization Of(Guid sessionId, string outcome, IReadOnlyList<PrescribedSlot> prescribed, IEnumerable<WorkoutSetLog> sets)
    {
        var done = sets.Where(s => s.Completed).GroupBy(s => s.ExerciseId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => LoggedSets.EffectiveCount(g), StringComparer.OrdinalIgnoreCase);
        var slots = prescribed.GroupBy(p => p.ExerciseId, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.Sum(x => x.Sets), StringComparer.OrdinalIgnoreCase);
        var rows = new List<RealizedExercise>();
        foreach (var id in slots.Keys.Concat(done.Keys).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var planned = slots.GetValueOrDefault(id);
            var did = done.GetValueOrDefault(id);
            var status = !slots.ContainsKey(id) ? PerformedStatus.NotInPrescription
                : did <= 0m ? PerformedStatus.NotPerformed
                : did < planned ? PerformedStatus.Partial : PerformedStatus.AsPrescribed;
            rows.Add(new RealizedExercise(id, planned, did, status));
        }
        // The gap is counted only over what was prescribed; extra work is shown apart and never offsets a missing set.
        var missing = rows.Where(r => r.Status != PerformedStatus.NotInPrescription).Sum(r => Math.Max(0m, r.PrescribedSets - r.CompletedSets));
        var extra = rows.Sum(r => r.Status == PerformedStatus.NotInPrescription ? r.CompletedSets : Math.Max(0m, r.CompletedSets - r.PrescribedSets));
        return new SessionRealization(sessionId, outcome, rows.Sum(r => r.PrescribedSets), rows.Sum(r => r.CompletedSets), missing, extra, rows);
    }
}
