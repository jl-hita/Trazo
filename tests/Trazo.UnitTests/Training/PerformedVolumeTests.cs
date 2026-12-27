using System.Text.Json;
using System.Text.Json.Nodes;
using Trazo.Application.EngineConfig;
using Trazo.Application.Planning;
using Trazo.Domain.Planning;
using Trazo.Training;
using Trazo.UnitTests.EngineConfig.DecimalContributions;
using Trazo.UnitTests.Planning;
using Xunit;

namespace Trazo.UnitTests.Training;

/// <summary>
/// F12.20, T4 and T2. T4: the volume a workout really gave, read from the persisted log and not from the prescription. T2: the road a declaration takes from a stored configuration to the response the
/// application serves, through the one provider, the candidate, the stored prescription and every consumer, with the figures that arrive at the end checked against each other.
/// </summary>
public sealed class PerformedVolumeTests
{
    private static readonly IReadOnlyCollection<TrainingExerciseCandidate> Real = RealCatalog.Candidates();

    private static PerformedExerciseFacts Facts(string id, string[]? withoutMagnitude = null, string[]? unknown = null)
    {
        var c = Real.Single(x => x.ExerciseId == id);
        return new PerformedExerciseFacts(id, c.PrimaryMuscleGroups.Select(m => m.ToString()).ToList(), (c.EffectiveSecondaryMuscleGroups ?? []).Select(m => m.ToString()).ToList(),
            c.MuscleContributions?.ToDictionary(p => p.Key.ToString(), p => p.Value).Where(p => !(withoutMagnitude ?? []).Concat(unknown ?? []).Contains(p.Key)).ToDictionary(p => p.Key, p => p.Value),
            withoutMagnitude, unknown);
    }

    private static IReadOnlyDictionary<string, PerformedExerciseFacts> FactsOf(params PerformedExerciseFacts[] facts) => facts.ToDictionary(f => f.ExerciseId, StringComparer.OrdinalIgnoreCase);

    private static List<WorkoutSetLog> Sets(string id, int count, int completed, int firstNumber = 1) =>
        Enumerable.Range(0, count).Select(i => new WorkoutSetLog { ExerciseId = id, SetNumber = firstNumber + i, Completed = i < completed, WeightKg = 50, Repetitions = 10 }).ToList();

    /// <summary>Two real exercises that train the chest and one that does not, by id, so the tests name what they use.</summary>
    private static readonly string[] ChestIds = [.. Real.Where(c => c.PrimaryMuscleGroups.Contains(TrainingMuscleGroup.Chest)).Select(c => c.ExerciseId).Order(StringComparer.Ordinal).Take(2)];

    // ------------------------------------------------------------------ what was done is what is credited

    [Fact]
    public void ASubstituteIsCreditedAsItselfAndTheExerciseItReplacedGetsNothing()
    {
        var planned = ChestIds[0]; var done = ChestIds[1];
        var report = PerformedVolume.Of(Sets(done, 3, 3), [new PrescribedSlot(done, 3, planned)], FactsOf(Facts(planned), Facts(done)), new Dictionary<string, string> { [done] = "user" });
        var row = Assert.Single(report.Exercises);
        Assert.Equal(done, row.ExerciseId); Assert.Equal(PerformedStatus.AsPrescribed, row.Status);
        Assert.Equal(planned, row.ReplacedExerciseId); Assert.Equal("user", row.ReplacementAuthor);
        var chest = report.Muscles.Single(m => m.Muscle == "Chest");
        Assert.All(chest.Sources, s => Assert.Equal(done, s.ExerciseId));        // nothing is attributed to the replaced exercise
        Assert.DoesNotContain(report.Muscles.SelectMany(m => m.Sources), s => s.ExerciseId == planned);
    }

    [Fact]
    public void TheAuthorOfASwapIsNeverInferredFromTheLog()
    {
        var planned = ChestIds[0]; var done = ChestIds[1];
        var report = PerformedVolume.Of(Sets(done, 3, 3), [new PrescribedSlot(done, 3, planned)], FactsOf(Facts(done)));
        Assert.Null(report.Exercises.Single().ReplacementAuthor);                 // the trace was not given: the author is unknown, not "the engine"
        var noSwap = PerformedVolume.Of(Sets(done, 3, 3), [new PrescribedSlot(done, 3)], FactsOf(Facts(done)), new Dictionary<string, string> { [done] = "engine" });
        Assert.Null(noSwap.Exercises.Single().ReplacementAuthor);                 // an author is only reported for a prescription that says it replaced something
        Assert.Null(noSwap.Exercises.Single().ReplacedExerciseId);
    }

    [Fact]
    public void WhatTheUserDidInsteadIsCreditedAndWhatWasPrescribedAndSkippedIsListedWithNothingCounted()
    {
        var planned = ChestIds[0]; var instead = ChestIds[1];
        var report = PerformedVolume.Of(Sets(instead, 4, 4), [new PrescribedSlot(planned, 4)], FactsOf(Facts(planned), Facts(instead)));
        Assert.Equal(PerformedStatus.NotPerformed, report.Exercises.Single(e => e.ExerciseId == planned).Status);
        Assert.Equal(0m, report.Exercises.Single(e => e.ExerciseId == planned).CompletedSets);
        var added = report.Exercises.Single(e => e.ExerciseId == instead);
        Assert.Equal(PerformedStatus.NotInPrescription, added.Status);          // the log does not say whether it replaced something: nothing is claimed
        Assert.Null(added.ReplacedExerciseId);
        Assert.Equal(4m, report.Muscles.Single(m => m.Muscle == "Chest").Sources.Where(s => s.ExerciseId == instead).Sum(s => s.Sets));
        Assert.DoesNotContain(report.Muscles.SelectMany(m => m.Sources), s => s.ExerciseId == planned);
    }

    [Fact]
    public void OnlyCompletedSetsCountAndAPartialExerciseSaysSo()
    {
        var id = ChestIds[0];
        var partial = PerformedVolume.Of(Sets(id, 4, 3), [new PrescribedSlot(id, 4)], FactsOf(Facts(id)));
        var row = Assert.Single(partial.Exercises);
        Assert.Equal((PerformedStatus.Partial, 3m, 4), (row.Status, row.CompletedSets, row.PrescribedSets));
        Assert.Equal(4, partial.PrescribedSets); Assert.Equal(3m, partial.CompletedSets);
        var more = PerformedVolume.Of(Sets(id, 5, 5), [new PrescribedSlot(id, 4)], FactsOf(Facts(id)));
        Assert.Equal(PerformedStatus.AsPrescribed, more.Exercises.Single().Status);          // doing more is not a deviation the volume corrects
        Assert.Equal(5m, more.Exercises.Single().CompletedSets);
    }

    [Fact]
    public void ASegmentOfATechniqueSetCountsWithTheRuleTheRestOfTheApplicationUses()
    {
        var id = ChestIds[0];
        var sets = Sets(id, 3, 3);
        sets.Add(new WorkoutSetLog { ExerciseId = id, SetNumber = 1, SegmentIndex = 1, Completed = true });
        var report = PerformedVolume.Of(sets, [new PrescribedSlot(id, 3)], FactsOf(Facts(id)));
        Assert.Equal(LoggedSets.EffectiveCount(sets), report.Exercises.Single().CompletedSets);
        Assert.Equal(3m + LoggedSets.SegmentsWeight, report.Exercises.Single().CompletedSets);
    }

    // ------------------------------------------------------------------ what cannot be known is not invented

    [Fact]
    public void AnExerciseTheConfigurationOfTheRecordDoesNotKnowIsUncoveredAndCreditedToNothing()
    {
        var id = ChestIds[0];
        var report = PerformedVolume.Of(Sets(id, 3, 3), [new PrescribedSlot(id, 3)], FactsOf());          // an old record whose configuration is gone
        Assert.Empty(report.Muscles);
        var uncovered = Assert.Single(report.Uncovered);
        Assert.Equal((id, 3m), (uncovered.ExerciseId, uncovered.CompletedSets));
        Assert.False(report.Exercises.Single().Counted);
        Assert.Equal(3m, report.CompletedSets);                                                              // the sets were done and are reported; they are not zero sets
    }

    [Fact]
    public void ParticipationWithoutMagnitudeAndUnknownParticipationAreReportedBesideTheVolumeNeverInsideIt()
    {
        var plank = Facts("plank", withoutMagnitude: ["Abdominals"]);
        var other = Real.First(c => c.ExerciseId != "plank" && c.PrimaryMuscleGroups.Contains(TrainingMuscleGroup.Chest));
        var withUnknown = Facts(other.ExerciseId, unknown: ["Chest"]);
        var report = PerformedVolume.Of([.. Sets("plank", 3, 3), .. Sets(other.ExerciseId, 2, 2)], [new PrescribedSlot("plank", 3), new PrescribedSlot(other.ExerciseId, 2)], FactsOf(plank, withUnknown));
        var abs = report.Muscles.Single(m => m.Muscle == "Abdominals");
        Assert.Equal(3m, abs.SetsParticipatingNotEstimated);
        Assert.Equal(0m, abs.TotalEquivalent);                                                               // no figure was made up for it: the exposure is not volume
        Assert.Equal(0m, abs.DirectSets);
        var chest = report.Muscles.Single(m => m.Muscle == "Chest");
        Assert.Equal(2m, chest.SetsParticipationUnknown);
        Assert.Equal(chest.Sources.Where(s => s.Kind is VolumeWorkKind.Direct or VolumeWorkKind.Secondary).Sum(s => s.Credited), chest.TotalEquivalent);
        Assert.All(report.Muscles.SelectMany(m => m.Sources).Where(s => s.Kind is VolumeWorkKind.ParticipatesNotEstimated or VolumeWorkKind.ParticipationUnknown), s => Assert.Equal(0m, s.Credited));
    }

    // ------------------------------------------------------------------ consistency with the rest of the application

    [Fact]
    public void TheTotalOfEveryMuscleIsTheFigureTheStatisticsAlreadyGiveForTheSameWorkout()
    {
        var a = ChestIds[0]; var b = ChestIds[1];
        var sets = new List<WorkoutSetLog>(); sets.AddRange(Sets(a, 4, 4)); sets.AddRange(Sets(b, 3, 3)); sets.AddRange(Sets("plank", 2, 2));
        var facts = FactsOf(Facts(a), Facts(b), Facts("plank", withoutMagnitude: ["Abdominals"]));
        var report = PerformedVolume.Of(sets, [new PrescribedSlot(a, 4), new PrescribedSlot(b, 3), new PrescribedSlot("plank", 2)], facts);
        var dose = facts.Values.Select(f => new DoseExercise(f.ExerciseId, f.PrimaryMuscles, f.EffectiveSecondaryMuscles, sets.Where(s => s.ExerciseId == f.ExerciseId && s.Completed).Count(),
            f.ProviderContributions, f.ParticipatingWithoutMagnitude, f.ParticipationUnknown)).ToList();
        var effective = LoadMetrics.Effective(dose); var direct = LoadMetrics.Direct(dose); var uncounted = LoadMetrics.UncountedExposure(dose);
        foreach (var m in report.Muscles)
        {
            Assert.Equal(effective.GetValueOrDefault(m.Muscle), m.TotalEquivalent);
            Assert.Equal(direct.GetValueOrDefault(m.Muscle), m.DirectCredited);
            Assert.Equal(uncounted.GetValueOrDefault(m.Muscle).NotEstimated, m.SetsParticipatingNotEstimated);
        }
        Assert.Equal(effective.Keys.Order(StringComparer.Ordinal), report.Muscles.Where(m => m.TotalEquivalent > 0m).Select(m => m.Muscle).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void ANewExposureOfTheSameMuscleInAnotherExerciseAddsAndNeverCountsTheSameSetTwice()
    {
        var a = ChestIds[0]; var b = ChestIds[1];
        var one = PerformedVolume.Of(Sets(a, 3, 3), [new PrescribedSlot(a, 3)], FactsOf(Facts(a), Facts(b)));
        var two = PerformedVolume.Of([.. Sets(a, 3, 3), .. Sets(b, 3, 3)], [new PrescribedSlot(a, 3), new PrescribedSlot(b, 3)], FactsOf(Facts(a), Facts(b)));
        var chestOne = one.Muscles.Single(m => m.Muscle == "Chest"); var chestTwo = two.Muscles.Single(m => m.Muscle == "Chest");
        Assert.Equal(chestOne.TotalEquivalent + chestTwo.Sources.Where(s => s.ExerciseId == b).Sum(s => s.Credited), chestTwo.TotalEquivalent);
        Assert.Equal(chestTwo.Sources.Sum(s => s.Credited), chestTwo.TotalEquivalent);
    }

    [Fact]
    public void AnExerciseInTwoSlotsIsFlaggedBecauseTheSetNumbersOfTheLogMayCollideAndNothingIsCorrected()
    {
        var id = ChestIds[0];
        // Two slots of the same exercise, each logged from set 1: the counting rule of the application groups by (exercise, set number), so the second slot's sets merge into the first's.
        var sets = new List<WorkoutSetLog>(); sets.AddRange(Sets(id, 3, 3)); sets.AddRange(Sets(id, 3, 3));
        var report = PerformedVolume.Of(sets, [new PrescribedSlot(id, 3), new PrescribedSlot(id, 3)], FactsOf(Facts(id)));
        var row = Assert.Single(report.Exercises);
        Assert.True(row.AmbiguousSetNumbers);
        Assert.Equal(LoggedSets.EffectiveCount(sets), row.CompletedSets);        // the figure is the application's own; the doubt is shown beside it
        Assert.Equal(6, row.PrescribedSets);
    }

    [Fact]
    public void TheReportIsTheSameWhateverTheOrderOfTheInputAndTheCaseOfTheIdentifiers()
    {
        var a = ChestIds[0]; var b = ChestIds[1];
        var sets = new List<WorkoutSetLog>(); sets.AddRange(Sets(a, 3, 3)); sets.AddRange(Sets(b, 2, 2)); sets.AddRange(Sets("plank", 2, 2));
        var prescribed = new List<PrescribedSlot> { new(a, 3), new(b, 2), new("plank", 2) };
        var facts = FactsOf(Facts(a), Facts(b), Facts("plank", withoutMagnitude: ["Abdominals"]));
        var first = JsonSerializer.Serialize(PerformedVolume.Of(sets, prescribed, facts));
        var shuffled = JsonSerializer.Serialize(PerformedVolume.Of(Enumerable.Reverse(sets).ToList(), Enumerable.Reverse(prescribed).ToList(), facts));
        Assert.Equal(first, shuffled);
        var upper = sets.Select(s => new WorkoutSetLog { ExerciseId = s.ExerciseId.ToUpperInvariant(), SetNumber = s.SetNumber, Completed = s.Completed }).ToList();
        var again = PerformedVolume.Of(upper, prescribed, facts);
        Assert.Equal(PerformedVolume.Of(sets, prescribed, facts).Muscles.Select(m => (m.Muscle, m.TotalEquivalent)), again.Muscles.Select(m => (m.Muscle, m.TotalEquivalent)));
        Assert.Equal(first, JsonSerializer.Serialize(PerformedVolume.Of(sets, prescribed, facts)));
    }

    // ------------------------------------------------------------------ T2: the road from a stored configuration to the response

    private static readonly ManifestFixture.World W = ManifestFixture.Get();

    /// <summary>The real set of the catalogue where the plank's abdominals take part without a magnitude and the chest of one chest exercise has an unknown participation.</summary>
    private static (ContributionSetContent Set, string Unknown) ConfiguredSet()
    {
        var unknownId = ChestIds[0];
        var exercises = W.Capture.Set.Exercises.ToDictionary(p => p.Key, p => (IReadOnlyDictionary<string, decimal>)new Dictionary<string, decimal>(p.Value), StringComparer.Ordinal);
        exercises["plank"] = exercises["plank"].Where(p => p.Key != "Abdominals").ToDictionary(p => p.Key, p => p.Value);
        exercises[unknownId] = exercises[unknownId].Where(p => p.Key != "Chest").ToDictionary(p => p.Key, p => p.Value);
        var states = new Dictionary<string, IReadOnlyDictionary<string, ContributionDeclaration>>(StringComparer.Ordinal)
        {
            ["plank"] = new Dictionary<string, ContributionDeclaration> { ["Abdominals"] = ContributionDeclaration.ParticipatesMagnitudeNotEstimated },
            [unknownId] = new Dictionary<string, ContributionDeclaration> { ["Chest"] = ContributionDeclaration.ParticipationUnknown }
        };
        return (new ContributionSetContent(exercises, states), unknownId);
    }

    [Fact]
    public void ADeclarationTravelsFromTheStoredSetToTheResponseAndEveryConsumerReadsItTheSameWay()
    {
        var (set, unknownId) = ConfiguredSet();
        // 1. The stored text is read back exactly (no section is ignored) and the validator accepts it.
        var text = set.ToCanonicalJson();
        Assert.Empty(EngineConfigValidator.ContributionSet(text, null, null, null));
        var provider = new SealedContributionProvider(ContributionSetContent.Parse(text, out var duplicates)); Assert.Empty(duplicates);
        // 2. The one mapper puts it on the candidate.
        var mapped = ExerciseCandidateMapper.Map(RealCatalog.Items(), new EngineContext(provider, CatalogFactsProvider.Instance));
        var plank = mapped.Candidates.Single(c => c.ExerciseId == "plank"); var chestOne = mapped.Candidates.Single(c => c.ExerciseId == unknownId);
        Assert.Equal([TrainingMuscleGroup.Abdominals], plank.ParticipatingWithoutMagnitude);
        Assert.Equal([TrainingMuscleGroup.Chest], chestOne.ParticipationUnknown);
        Assert.Null(mapped.Candidates.First(c => c.ExerciseId != "plank" && c.ExerciseId != unknownId).ParticipatingWithoutMagnitude);
        // 3. The prescription stores it, and a prescription without it is written exactly as before.
        TrainingExercisePrescription Rx(TrainingExerciseCandidate c, int sets) => new(c.ExerciseId, c.CatalogVersion, c.Name, 1, sets, 8, 12, 2m, 120, TrainingProgressionRule.DoubleProgression, "test",
            c.PrimaryMuscleGroups, c.SecondaryMuscleGroups, EffectiveSecondaryMuscleGroups: c.EffectiveSecondaryMuscleGroups ?? [], MuscleContributions: c.MuscleContributions,
            ParticipatingWithoutMagnitude: c.ParticipatingWithoutMagnitude, ParticipationUnknown: c.ParticipationUnknown);
        var plain = mapped.Candidates.First(c => c.ExerciseId != "plank" && c.ExerciseId != unknownId && !c.Contributions().ContainsKey(TrainingMuscleGroup.Abdominals));
        var stored = PrescriptionJson.Serialize([Rx(plank, 3) with { Order = 1 }, Rx(chestOne, 4) with { Order = 2 }, Rx(plain, 3) with { Order = 3 }]);
        var read = PrescriptionJson.Read(stored);
        Assert.Equal([TrainingMuscleGroup.Abdominals], read.Single(e => e.ExerciseId == "plank").ParticipatingWithoutMagnitude);
        Assert.Equal([TrainingMuscleGroup.Chest], read.Single(e => e.ExerciseId == unknownId).ParticipationUnknown);
        var root = JsonNode.Parse(stored)!; var array = root is JsonArray whole ? whole : root["exercises"]!.AsArray();
        var plainJson = array.Single(n => n!["exerciseId"]!.GetValue<string>() == plain.ExerciseId)!.AsObject();
        Assert.False(plainJson.ContainsKey("participatingWithoutMagnitude")); Assert.False(plainJson.ContainsKey("participationUnknown"));
        // 4. The validator of a prescription accepts it, and refuses a number for the same muscle.
        var program = new TrainingProgramPrescription("t", "Hypertrophy", new DateOnly(2026, 11, 16), 1, [new TrainingSessionPrescription(1, DayOfWeek.Monday, "S", 60, read)]);
        Assert.Empty(TrainingPrescriptionValidator.Validate(program));
        var contradictory = read.Select(e => e.ExerciseId == unknownId ? e with { MuscleContributions = new Dictionary<TrainingMuscleGroup, decimal> { [TrainingMuscleGroup.Chest] = 1m } } : e).ToList();
        Assert.NotEmpty(TrainingPrescriptionValidator.Validate(program with { Sessions = [program.Sessions[0] with { Exercises = contradictory }] }));
        // 5. Every consumer of the stored prescription leaves both muscles out of the volume and agrees with the others.
        var volume = TrainingStimulus.Volume(read);
        var chestFromOthers = read.Where(e => e.ExerciseId != unknownId).Sum(e => e.Sets * e.Contributions().GetValueOrDefault(TrainingMuscleGroup.Chest));
        Assert.Equal(chestFromOthers, volume.GetValueOrDefault(TrainingMuscleGroup.Chest));
        Assert.DoesNotContain(TrainingMuscleGroup.Abdominals, volume.Keys.Where(m => read.All(e => e.ExerciseId == "plank" || !e.Contributions().ContainsKey(m))));
        var breakdown = TrainingVolumeBreakdown.Of(read);
        Assert.Equal(3, breakdown[TrainingMuscleGroup.Abdominals].SetsParticipatingNotEstimated);
        Assert.Equal(4, breakdown[TrainingMuscleGroup.Chest].SetsParticipationUnknown);
        Assert.All(breakdown, p => Assert.Equal(volume.GetValueOrDefault(p.Key), p.Value.TotalEquivalent));
        var session = program.Sessions[0];
        Assert.Equal(volume.ToDictionary(p => p.Key.ToString(), p => p.Value).Where(p => p.Value > 0m).OrderBy(p => p.Key, StringComparer.Ordinal),
            TrainingMuscleFeedbackMapper.CountPlannedEffectiveSets([stored]).Where(p => p.Value > 0m).OrderBy(p => p.Key, StringComparer.Ordinal));      // feedback
        Assert.DoesNotContain(TrainingMuscleGroup.Chest, TrainingProgramVolumeAllocator.CalculatePrimaryVolume([session]).Where(p => read.Where(e => e.PrimaryMuscleGroups.Contains(p.Key)).All(e => e.ExerciseId == unknownId)).Select(p => p.Key));
        // 6. The statistics read it with the same facts and the response carries the parts apart from the volume.
        FactsOfPrescription(read, out var dose, out var info);
        var effective = LoadMetrics.Effective(dose);
        Assert.Equal(volume.ToDictionary(p => p.Key.ToString(), p => p.Value).Where(p => p.Value > 0m).OrderBy(p => p.Key, StringComparer.Ordinal), effective.Where(p => p.Value > 0m).OrderBy(p => p.Key, StringComparer.Ordinal));
        var rows = dose.SelectMany(d => Enumerable.Range(1, (int)d.Sets).Select(n => new ProgressSetRow(d.ExerciseId, Guid.Parse("00000000-0000-0000-0000-000000000001"), new DateTimeOffset(2026, 11, 18, 9, 0, 0, TimeSpan.Zero), 50, 10, n))).ToList();
        var view = ProgressCalculator.Build(rows, info, TimeZoneInfo.Utc, new DateOnly(2026, 11, 20), 3);
        var json = JsonSerializer.SerializeToNode(view, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        var muscles = json["muscles"]!.AsArray().ToDictionary(n => n!["muscle"]!.GetValue<string>(), n => n!.AsObject());
        Assert.Equal(3m, muscles["Abdominals"]["notEstimatedSetsByWeek"]!.AsArray().Sum(n => n!.GetValue<decimal>()));
        Assert.Equal(4m, muscles["Chest"]["unknownSetsByWeek"]!.AsArray().Sum(n => n!.GetValue<decimal>()));
        Assert.Equal(0m, muscles["Abdominals"]["setsByWeek"]!.AsArray().Sum(n => n!.GetValue<decimal>()));     // exposure is not volume
        Assert.Null(muscles["Chest"]["notEstimatedSetsByWeek"]);                                                  // a muscle with nothing of the kind has no array of zeros
        Assert.Equal(effective.GetValueOrDefault("Chest"), muscles["Chest"]["setsByWeek"]!.AsArray().Sum(n => n!.GetValue<decimal>()));
        // 7. Recovery does not count them either.
        var plannedState = new RecoveryCandidate(Guid.Empty, 0, "t", [new RecoveryPlannedExercise(["Abdominals"], [], 6, "plank", null, ["Abdominals"])]);
        var exposure = new RecoveryExposure(new DateTimeOffset(2026, 11, 20, 8, 0, 0, TimeSpan.Zero), [new RecoveryExercise(["Abdominals"], [], 6, null, false, "plank")], "Good", 8, false);
        Assert.Equal(RecoveryState.Ready, RecoveryAdvisor.Assess(plannedState, [exposure], new DateTimeOffset(2026, 11, 20, 9, 0, 0, TimeSpan.Zero), TrainingExperience.Intermediate).State);
    }

    private static void FactsOfPrescription(IReadOnlyList<TrainingExercisePrescription> read, out List<DoseExercise> dose, out Dictionary<string, ProgressExerciseInfo> info)
    {
        static List<string>? Names(IReadOnlyList<TrainingMuscleGroup>? l) => l is { Count: > 0 } ? l.Select(m => m.ToString()).ToList() : null;
        dose = read.Select(e => new DoseExercise(e.ExerciseId, e.PrimaryMuscleGroups.Select(m => m.ToString()).ToList(), (e.EffectiveSecondaryMuscleGroups ?? []).Select(m => m.ToString()).ToList(), e.Sets,
            e.MuscleContributions?.ToDictionary(p => p.Key.ToString(), p => p.Value), Names(e.ParticipatingWithoutMagnitude), Names(e.ParticipationUnknown))).ToList();
        info = dose.ToDictionary(d => d.ExerciseId, d => new ProgressExerciseInfo(d.ExerciseId, d.PrimaryMuscles, d.EffectiveSecondaryMuscles, d.MuscleContributions, d.ParticipatingWithoutMagnitude, d.ParticipationUnknown));
    }

    [Fact]
    public void ARecordWithoutDeclarationsIsServedExactlyAsBeforeAndTheNewFieldsAreAbsentNotZero()
    {
        var a = ChestIds[0];
        var dose = new List<DoseExercise> { new(a, ["Chest"], ["Triceps"], 3) };
        var info = new Dictionary<string, ProgressExerciseInfo> { [a] = new(a, ["Chest"], ["Triceps"]) };
        var rows = Enumerable.Range(1, 3).Select(n => new ProgressSetRow(a, Guid.Parse("00000000-0000-0000-0000-000000000002"), new DateTimeOffset(2026, 11, 18, 9, 0, 0, TimeSpan.Zero), 50, 10, n)).ToList();
        var json = JsonSerializer.SerializeToNode(ProgressCalculator.Build(rows, info, TimeZoneInfo.Utc, new DateOnly(2026, 11, 20), 3), new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        foreach (var muscle in json["muscles"]!.AsArray())
        {
            Assert.Null(muscle!["notEstimatedSetsByWeek"]); Assert.Null(muscle["unknownSetsByWeek"]);
            Assert.NotNull(muscle["setsByWeek"]);
        }
        var dosage = LoadMetrics.Dose([new DoseWorkout(new DateTimeOffset(2026, 11, 18, 9, 0, 0, TimeSpan.Zero), dose)]);
        Assert.All(dosage, d => { Assert.Null(d.NotEstimatedSets); Assert.Null(d.UnknownSets); });
    }

    [Fact]
    public void AMuscleThatOnlyHasUncountedExposureIsListedWithNoCountedSetsInsteadOfBeingHidden()
    {
        var dose = new List<DoseExercise> { new("plank", ["Abdominals"], [], 3, null, ["Abdominals"]) };
        var view = LoadMetrics.Dose([new DoseWorkout(new DateTimeOffset(2026, 11, 18, 9, 0, 0, TimeSpan.Zero), dose)]);
        var abs = Assert.Single(view);
        Assert.Equal((0m, 3m, null), (abs.Sets, abs.NotEstimatedSets, abs.UnknownSets));
    }
}
