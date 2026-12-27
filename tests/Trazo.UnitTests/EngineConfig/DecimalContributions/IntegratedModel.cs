using System.Globalization;
using System.Text;
using Trazo.Application.EngineConfig;
using Trazo.Training;
using Trazo.Training.Calibration;

namespace Trazo.UnitTests.EngineConfig.DecimalContributions;

/// <summary>
/// The integrated model of F12.16 read over the data that already exists (edition 8 of the proposal, the calibration audit, the F5.7 candidate cells and the zero relations of the study). It re-expresses every
/// relation in the vocabulary of participation, magnitude and resolution, builds the reference families, grades the intrinsic hypertrophic potential with the candidate rules and lists the 14 inherited
/// values above their judgement range. Nothing here is read by the engine, no value moves and no priority changes.
/// </summary>
internal static class IntegratedModel
{
    internal sealed record Reference(StimulusReference Ref);
    internal sealed record PotentialRow(string ExerciseId, string Group, string Name, string ActiveTier, string Evidence, string Participation, bool Target, string RuleCode, string Candidate, string Reason);
    internal sealed record Inherited(string ExerciseId, string Group, string Name, int Percent, int Low, int High, string Class, string Foundation, string State, string EvidenceType, string Limitation, string Proposal, string Resolves);
    internal sealed record Built(
        List<RelationEstimate> Relations, List<StimulusReference> References, List<string> Problems, List<PotentialRow> Potential, List<string> PotentialProblems, List<Inherited> Outside,
        int Legacy273, int Marginal42, int NotInvolved, int Unknown, CalibrationAudit.Built Audit, Dictionary<(string Exercise, string Muscle), PotentialInput> Inputs);

    /// <summary>Reference families. Nothing is Established: no direct comparison of equivalent sets exists for any muscle. Aggregated groups state their limits.</summary>
    internal static List<StimulusReference> References() =>
    [
        R("REF-Chest-1", "Chest", null, ReferenceStatus.Provisional, "One hard set of a horizontal barbell or dumbbell press (flat or slightly inclined) taken to a stated proximity to failure.", ["bench-press", "db-bench-press"], "Low", "The clavicular and sternal portions are not separated; the conventional press is a convention, not a measured equivalence."),
        R("REF-Lats-1", "Lats", null, ReferenceStatus.Provisional, "One hard set of a vertical pull to the chest (pull-up or pulldown) taken to a stated proximity to failure.", ["pull-up", "lat-pulldown"], "Low", "Only two studies compare pulldown and rows against a curl; the lats are never measured against a pull-up in a growth trial."),
        R("REF-UpperBack-0", "UpperBack", null, ReferenceStatus.NotEstablished, "", [], "Low", "The group aggregates the upper, middle and lower trapezius and the rhomboid major and minor; they are not interchangeable and no single family stands for all of them."),
        R("REF-Deltoids-0", "Deltoids", null, ReferenceStatus.NotEstablished, "", [], "Low", "The group aggregates the anterior, lateral and posterior portions; a reference exists only per portion."),
        R("REF-Deltoids-LAT", "Deltoids", "lateral", ReferenceStatus.Provisional, "One hard set of a dumbbell or cable lateral raise taken to a stated proximity to failure.", ["lateral-raise"], "Low", "Valid for the lateral portion only; it is not a reference for the anterior or the posterior portion."),
        R("REF-Biceps-1", "Biceps", null, ReferenceStatus.Provisional, "One hard set of a dumbbell or barbell curl taken to a stated proximity to failure.", ["barbell-curl", "dumbbell-curl"], "Low", "The heads and the brachialis are not separated."),
        R("REF-Triceps-1", "Triceps", null, ReferenceStatus.Provisional, "One hard set of an overhead or cable triceps extension taken to a stated proximity to failure.", ["overhead-tricep-extension", "tricep-pushdown"], "Low", "The long head and the other heads are not separated."),
        R("REF-Quadriceps-1", "Quadriceps", null, ReferenceStatus.Provisional, "One hard set of a squat pattern or a leg press taken to a stated proximity to failure.", ["squat", "leg-press"], "Low", "The rectus femoris is not separated from the vasti."),
        R("REF-Hamstrings-1", "Hamstrings", null, ReferenceStatus.Provisional, "One hard set of a leg curl taken to a stated proximity to failure.", ["seated-leg-curl", "leg-curl"], "Low", "Hip-hinge work trains the hamstrings at another muscle length: it is not an equivalent of a leg curl."),
        R("REF-Glutes-1", "Glutes", null, ReferenceStatus.Provisional, "One hard set of a hip thrust or a squat pattern taken to a stated proximity to failure.", ["hip-thrust", "squat"], "Low", "The portions of the gluteus maximus and the medius are not separated."),
        R("REF-Calves-0", "Calves", null, ReferenceStatus.NotEstablished, "", [], "Low", "The group aggregates gastrocnemius and soleus; standing and seated work load them differently and no single family stands for both."),
        R("REF-Abdominals-0", "Abdominals", null, ReferenceStatus.NotEstablished, "", [], "Low", "No growth reference exists for trunk work; the group is not graded."),
        R("REF-Obliques-0", "Obliques", null, ReferenceStatus.NotEstablished, "", [], "Low", "No growth reference exists for trunk work; the group is not graded."),
        R("REF-Adductors-0", "Adductors", null, ReferenceStatus.NotEstablished, "", [], "Low", "The adductors are a group of several muscles with no growth reference."),
        R("REF-Forearms-0", "Forearms", null, ReferenceStatus.NotEstablished, "", [], "Low", "Forearm flexors and extensors are not separated and no reference exists."),
    ];

    private static StimulusReference R(string id, string muscle, string? portion, ReferenceStatus status, string def, string[] ex, string conf, string limits) =>
        new(id, muscle, portion, status, def, ex, [], conf, limits, 1);

    private static MuscleParticipation ParticipationOf(string cls) => cls switch
    {
        "Principal" => MuscleParticipation.Principal, "RelevantSynergist" => MuscleParticipation.RelevantSynergist, "Marginal" => MuscleParticipation.Marginal,
        "NotInvolved" => MuscleParticipation.NotInvolved, _ => MuscleParticipation.Unknown
    };

    /// <summary>A decision of the round for each of the 14 relations whose inherited 100 % is above the judgement range. The value does not move and none of these becomes a coefficient.</summary>
    internal const string PendingNotEstimable = "Mark pending: participation kept, magnitude not estimable";
    internal const string KeepFlagged = "Keep the inherited value, flagged provisional";

    internal static readonly IReadOnlyDictionary<string, (string Proposal, string Resolves)> OutsideDecisions = new Dictionary<string, (string, string)>(StringComparer.Ordinal)
    {
        ["plank|Abdominals"] = (PendingNotEstimable, "A growth trial of isometric trunk work against a direct trunk reference; until the abdominals have a reference family, 100 % has no meaning for them."),
        ["side-plank|Abdominals"] = (PendingNotEstimable, "Evidence of participation first (the registry class is Unknown), then a trunk reference family."),
        ["dead-bug|Abdominals"] = (PendingNotEstimable, "A growth trial of the exercise or a defensible comparison with another trunk exercise, and a trunk reference family."),
        ["hanging-knee-raise|Abdominals"] = (PendingNotEstimable, "Measurements of the rectus abdominis in hanging raises against a trunk reference with a growth outcome."),
        ["hanging-leg-raise|Abdominals"] = (PendingNotEstimable, "The same as the hanging knee raise; the hip flexors dominate the movement and are not separated."),
        ["lying-leg-raise|Abdominals"] = (PendingNotEstimable, "The same as the hanging knee raise."),
        ["captains-chair-knee-raise|Abdominals"] = (PendingNotEstimable, "The same as the hanging knee raise."),
        ["cable-pallof-press|Abdominals"] = (PendingNotEstimable, "Evidence of participation first (the registry class is Unknown), then a trunk reference family."),
        ["cable-pallof-press|Obliques"] = (PendingNotEstimable, "Growth evidence for anti-rotation work and a reference family for the obliques."),
        ["face-pull|Deltoids"] = (PendingNotEstimable, "A portion reference for the posterior deltoid (the group has none) and a measurement of the exercise against it."),
        ["band-pull-apart|Deltoids"] = (PendingNotEstimable, "The same as the face pull, with the band's own resistance profile."),
        ["seated-calf-raise|Calves"] = (KeepFlagged, "Owner decision of F12.14: both seated calf exercises keep 1.0 for now. Resolves with a gastrocnemius and soleus subdivision of the calves and a growth trial per portion."),
        ["seated-dumbbell-calf-raise|Calves"] = (KeepFlagged, "The same as the seated calf raise."),
        ["sumo-deadlift|Adductors"] = (KeepFlagged, "A direct measurement of the adductors in sumo against conventional deadlift with a growth outcome; the 0.5 kept for the other eleven adductor relations is not touched."),
    };

    internal static Built Build(IReadOnlyDictionary<string, (string Proposal, string Resolves)>? decisions = null)
    {
        decisions ??= OutsideDecisions;
        var audit = CalibrationAudit.Build();
        var refs = References();
        var byGroup = refs.Where(r => r.Portion is null).ToDictionary(r => r.Muscle, StringComparer.Ordinal);
        var relations = new List<RelationEstimate>();
        var rowOf = audit.Rows.ToDictionary(r => (r.ExerciseId, r.Group));
        var outside = CalibrationAudit.OutsideRange(audit).Select(e => (e.Base.ExerciseId, e.Base.Group)).ToHashSet();
        foreach (var r in audit.Rows)
        {
            var participation = ParticipationOf(r.Class);
            var reference = byGroup.GetValueOrDefault(r.Group);
            var value = r.Percent / 100m;
            var wide = r.IntervalLow is { } lo && r.IntervalHigh is { } hi && lo <= r.Percent && r.Percent <= hi;
            var referenceOk = reference is { Status: not ReferenceStatus.NotEstablished };
            RelationEstimate rel;
            if ((r.State is "A" or "B") && referenceOk && wide)
                rel = new(r.ExerciseId, r.Group, null, participation, new(value, r.IntervalLow / 100m, r.IntervalHigh / 100m, IntervalKind.Judgement, reference!.Id, EstimateProvenance.InheritedAndChecked, "inherited value checked against the registry (judgement range of the class)"),
                    MagnitudeResolution.ReasonedEstimate, "registry class " + r.Class, [r.InferenceId]);
            else
                rel = new(r.ExerciseId, r.Group, null, r.State == "E" ? MuscleParticipation.Unknown : participation,
                    new(value, wide ? r.IntervalLow / 100m : null, wide ? r.IntervalHigh / 100m : null, wide ? IntervalKind.Judgement : null, referenceOk ? reference!.Id : null, EstimateProvenance.Inherited, "inherited legacy working value"),
                    MagnitudeResolution.ProvisionalLowConfidence, "registry class " + r.Class, r.State == "E" ? [] : [r.InferenceId],
                    outside.Contains((r.ExerciseId, r.Group)) ? $"inherited value above its judgement range {r.IntervalLow}-{r.IntervalHigh} %" : null);
            relations.Add(rel);
        }
        for (var i = 0; i < relations.Count; i++)
        {
            var r = relations[i];
            if (decisions.GetValueOrDefault($"{r.ExerciseId}|{r.Muscle}").Proposal == PendingNotEstimable)
                relations[i] = r.Participation == MuscleParticipation.Unknown
                    ? r with { Magnitude = null, Resolution = MagnitudeResolution.NotEvaluated, Note = "participation unknown and magnitude not estimable; the numeric set keeps the inherited 1.0 as a compatibility working value" }
                    : r with { Magnitude = null, Resolution = MagnitudeResolution.ParticipationOnlyMagnitudeNotEstimable, Note = "participation shown, magnitude not estimable; the numeric set keeps the inherited 1.0 as a compatibility working value" };
        }
        int marginal = 0, notInvolved = 0, unknown = 0;
        foreach (var z in audit.V2.Zeros.OrderBy(z => z.ExerciseId, StringComparer.Ordinal).ThenBy(z => z.Group, StringComparer.Ordinal))
        {
            if (z.Category == "MarginalIndicatedNoneAssigned")
            { relations.Add(new(z.ExerciseId, z.Group, null, MuscleParticipation.Marginal, null, MagnitudeResolution.ParticipationOnlyMagnitudeNotEstimable, "registry class Marginal", [z.InferenceId], "none assigned in the catalogue; participation shown, magnitude not estimable")); marginal++; }
            else if (z.Category == "NoContribution")
            { relations.Add(new(z.ExerciseId, z.Group, null, MuscleParticipation.NotInvolved, null, MagnitudeResolution.NotEvaluated, "registry class NotInvolved (reasoned)", [z.InferenceId])); notInvolved++; }
            else
            { relations.Add(new(z.ExerciseId, z.Group, null, MuscleParticipation.Unknown, null, MagnitudeResolution.NotEvaluated, null, [])); unknown++; }
        }
        var problems = RelationEstimateValidator.ValidateSet(relations, refs).Concat(StimulusReferenceValidator.Validate(refs)).OrderBy(x => x, StringComparer.Ordinal).ToList();

        // Potential
        var primary = audit.V2.Catalog.ToDictionary(c => c.Id, c => (IReadOnlyList<string>)c.Primary.ToList(), StringComparer.Ordinal);
        var cells = PriorityCandidateData.HypertrophyCells(primary).ToDictionary(c => (c.ExerciseId, c.Group));
        var potential = new List<PotentialRow>(); var pproblems = new List<string>(); var inputs = new Dictionary<(string, string), PotentialInput>();
        foreach (var r in audit.Rows)
        {
            var target = cells.TryGetValue((r.ExerciseId, r.Group), out var cell);
            var tier = target ? (PotentialLevel)(int)cell!.Tier : PotentialLevel.NotEvaluated;
            var basis = target ? cell!.Basis switch { EvidenceBasis.DirectEvidence => PotentialBasis.DirectEvidence, EvidenceBasis.IndirectEvidence => PotentialBasis.IndirectEvidence, EvidenceBasis.ReasonableInference => PotentialBasis.ReasonedInference, EvidenceBasis.PatternDefault => PotentialBasis.PatternDefault, _ => PotentialBasis.ProgrammingHeuristic } : PotentialBasis.PatternDefault;
            var evidence = r.Directness switch { "DirectHypertrophy" => GrowthEvidence.Direct, "Indirect" => GrowthEvidence.Indirect, _ => GrowthEvidence.None };
            var participation = ParticipationOf(r.Class);
            var input = new PotentialInput(r.ExerciseId, r.Group, null, tier, basis, target ? cell!.Confidence.ToString() : "Low", target ? cell!.RationaleKey : "-", target, participation, evidence);
            inputs[(r.ExerciseId, r.Group)] = input;
            var d = HypertrophicPotentialRules.Decide(input);
            pproblems.AddRange(HypertrophicPotentialRules.Validate(input, d));
            potential.Add(new(r.ExerciseId, r.Group, r.Name, target ? tier.ToString() : "NotGraded", evidence.ToString(), participation.ToString(), target, input.RuleCode, d.Level.ToString(), d.Reason));
        }
        var outsideRows = CalibrationAudit.OutsideRange(audit).Select(e =>
        {
            var row = rowOf[(e.Base.ExerciseId, e.Base.Group)];
            var (p, rs) = decisions.GetValueOrDefault($"{e.Base.ExerciseId}|{e.Base.Group}", ("pending", ""));
            return new Inherited(e.Base.ExerciseId, e.Base.Group, e.Base.Name, e.Base.Percent, e.Base.IntervalLow, e.Base.IntervalHigh, e.Base.Class, e.Base.Foundation, row.State, row.EvidenceType, row.MainLimitation, p, rs);
        }).ToList();
        return new Built(relations, refs, problems, potential, pproblems, outsideRows, audit.Rows.Count, marginal, notInvolved, unknown, audit, inputs);
    }

    internal static RelationEstimateSet Companion(Built b) => new(b.Relations, b.References);

    private static string Count<T>(IEnumerable<T> items, Func<T, string> key) => string.Join(", ", items.GroupBy(key).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => $"{g.Key} {g.Count()}"));

    internal static readonly string[] NamedPatterns = ["lateral-raise", "overhead-press", "ohp", "shoulder-press", "bench-press", "chest-press", "incline-db-press", "row", "pulldown", "pull-up", "curl", "tricep"];

    internal static string Tables(Built b)
    {
        var sb = new StringBuilder();
        var set = Companion(b);
        sb.AppendLine("INTEGRATED MODEL OF PARTICIPATION, MAGNITUDE AND RESOLUTION (F12.16): candidate layer over registry version 10, edition 8. Nothing here is read by the engine; no value moves.");
        sb.AppendLine($"schema {RelationEstimateSet.SchemaId}; relations {b.Relations.Count} (positive legacy relations {b.Legacy273}, marginal participation with none assigned {b.Marginal42}, reasoned no participation {b.NotInvolved}, not evaluated {b.Unknown}); references {b.References.Count}");
        sb.AppendLine($"companion canonical hash (unbound): {set.Hash()[..16]}; validation problems: {b.Problems.Count}");
        sb.AppendLine();
        sb.AppendLine("PARTICIPATION: " + Count(b.Relations, r => r.Participation.ToString()));
        sb.AppendLine("RESOLUTION: " + Count(b.Relations, r => r.Resolution.ToString()));
        sb.AppendLine("KNOWLEDGE (the five readings): " + Count(b.Relations, r => EquivalentSetWeight.Classify(r).ToString()));
        sb.AppendLine("RELATIONS THAT CARRY A NUMBER: " + b.Relations.Count(r => r.Magnitude is not null) + "; relations that carry none: " + b.Relations.Count(r => r.Magnitude is null));
        sb.AppendLine($"NUMERIC PROJECTION (IncludeProvisional): {set.Projection().Sum(e => e.Value.Count)} relations; (ReasonedAndQuantifiedOnly): {set.Projection(WeightPolicy.ReasonedAndQuantifiedOnly).Sum(e => e.Value.Count)} relations");
        sb.AppendLine();
        sb.AppendLine("REFERENCE FAMILIES (nothing is Established: no growth trial compares equivalent sets of two exercises for any muscle)");
        foreach (var r in b.References) sb.AppendLine($"{r.Id,-18} {r.Muscle,-12} {r.Portion ?? "-",-8} {r.Status,-14} {r.Confidence,-5} exercises {(r.ReferenceExercises.Count == 0 ? "-" : string.Join("+", r.ReferenceExercises))}; limits: {r.Limitations}");
        sb.AppendLine();
        sb.AppendLine("RESOLUTION BY GROUP (relations that carry a number)");
        foreach (var g in b.Relations.Where(r => r.Magnitude is not null).GroupBy(r => r.Muscle).OrderBy(g => g.Key, StringComparer.Ordinal))
            sb.AppendLine($"{g.Key,-16}{g.Count(),4}  {Count(g, r => r.Resolution.ToString())}");
        sb.AppendLine();
        sb.AppendLine("HYPERTROPHIC POTENTIAL, candidate rule " + HypertrophicPotentialRules.RuleVersion + ": active tier (rows) against candidate level (columns), over the 273 positive relations");
        var tiers = new[] { "High", "Medium", "Low", "NotEvaluated", "NotGraded" }; var levels = new[] { "High", "Medium", "Low", "NotEvaluated" };
        sb.AppendLine($"{"active \\ candidate",-22}" + string.Concat(levels.Select(l => l.PadLeft(14))));
        foreach (var t in tiers) sb.AppendLine($"{t,-22}" + string.Concat(levels.Select(l => b.Potential.Count(p => p.ActiveTier == t && p.Candidate == l).ToString(CultureInfo.InvariantCulture).PadLeft(14))));
        sb.AppendLine($"potential problems: {b.PotentialProblems.Count}; graded targets that changed: {b.Potential.Count(p => p.Target && p.ActiveTier != p.Candidate)}; synergists graded Medium: {b.Potential.Count(p => !p.Target && p.Candidate == "Medium")}");
        sb.AppendLine();
        sb.AppendLine("CHANGES OF TIER (targets): the isolation exercises raised by direct growth evidence and the High that rested on reasoning only");
        foreach (var p in b.Potential.Where(p => p.Target && p.ActiveTier != p.Candidate).OrderBy(p => p.ExerciseId, StringComparer.Ordinal).ThenBy(p => p.Group, StringComparer.Ordinal))
            sb.AppendLine($"{p.ExerciseId,-42}{p.Group,-12}{p.ActiveTier,-8}> {p.Candidate,-8} {p.RuleCode,-16} evidence {p.Evidence}");
        sb.AppendLine();
        sb.AppendLine("SYNERGISTS GRADED (not targets, direct growth evidence of the relation): Medium at most");
        foreach (var p in b.Potential.Where(p => !p.Target && p.Candidate == "Medium").OrderBy(p => p.ExerciseId, StringComparer.Ordinal).ThenBy(p => p.Group, StringComparer.Ordinal)) sb.AppendLine($"{p.ExerciseId,-42}{p.Group}");
        sb.AppendLine();
        sb.AppendLine("NAMED REVIEW: targets of the exercises named by the round (lateral raises, overhead presses, chest presses, rows, pulldowns and pull-ups, curls, triceps work)");
        foreach (var p in b.Potential.Where(p => p.Target && NamedPatterns.Any(n => p.ExerciseId.Contains(n, StringComparison.Ordinal))).OrderBy(p => p.ExerciseId, StringComparer.Ordinal).ThenBy(p => p.Group, StringComparer.Ordinal))
            sb.AppendLine($"{p.ExerciseId,-42}{p.Group,-12}{p.ActiveTier,-8}> {p.Candidate,-12} {p.RuleCode,-16} evidence {p.Evidence,-8} participation {p.Participation}");
        sb.AppendLine();
        sb.AppendLine("THE 14 INHERITED VALUES ABOVE THEIR JUDGEMENT RANGE (the value does not move; the proposal is a state in the candidate layer)");
        foreach (var x in b.Outside)
            sb.AppendLine($"{x.ExerciseId}/{x.Group}: {x.Percent} % against {x.Low}-{x.High} %; class {x.Class}, foundation {x.Foundation}, state {x.State}; evidence: {x.EvidenceType}. Proposal: {x.Proposal}. Resolves with: {x.Resolves}");
        return sb.ToString().ReplaceLineEndings("\n");
    }
}
