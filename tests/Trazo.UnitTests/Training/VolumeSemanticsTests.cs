using System.Text.Json;
using System.Text.Json.Nodes;
using Trazo.Application.Catalog;
using Trazo.Application.Planning;
using Trazo.Domain.Planning;
using Trazo.Training;
using Trazo.UnitTests.Planning;
using Xunit;

namespace Trazo.UnitTests.Training;

/// <summary>
/// F12.19: the volume of a muscle read in states that must not be mixed up (direct, secondary credited, participates with no estimable magnitude, stated zero, not evaluated), and the change of volume between
/// two recorded prescriptions with the author of the change. Every assertion is about what a figure MEANS, not about whether the code runs.
/// </summary>
public sealed class VolumeSemanticsTests
{
    private static readonly IReadOnlyCollection<TrainingExerciseCandidate> Real = RealCatalog.Candidates();
    private static TrainingExerciseCandidate Cand(string id) => Real.Single(c => c.ExerciseId == id);

    /// <summary>What a configuration that does not estimate a magnitude gives the engine: no number for the muscle (a stated one would win) and the state.</summary>
    private static TrainingExerciseCandidate WithState(TrainingExerciseCandidate c, params TrainingMuscleGroup[] muscles) => c with
    {
        MuscleContributions = c.MuscleContributions?.Where(p => !muscles.Contains(p.Key)).ToDictionary(p => p.Key, p => p.Value),
        ParticipatingWithoutMagnitude = muscles
    };

    private static TrainingExercisePrescription Rx(string id, int sets, IReadOnlyList<TrainingMuscleGroup>? withoutMagnitude = null, IReadOnlyDictionary<TrainingMuscleGroup, decimal>? contributions = null)
    {
        var c = Cand(id);
        if (withoutMagnitude is { Count: > 0 } && contributions is null) c = WithState(c, [.. withoutMagnitude]);
        return new TrainingExercisePrescription(id, c.CatalogVersion, c.Name, 1, sets, 8, 12, 2m, 120, TrainingProgressionRule.DoubleProgression, "test", c.PrimaryMuscleGroups, c.SecondaryMuscleGroups,
            EffectiveSecondaryMuscleGroups: c.EffectiveSecondaryMuscleGroups ?? [], MuscleContributions: contributions ?? c.MuscleContributions, ParticipatingWithoutMagnitude: withoutMagnitude);
    }

    // ------------------------------------------------------------------ the states are different statements

    [Fact]
    public void ParticipationWithoutMagnitudeIsNotAZeroNorAnUnevaluatedRelationNorAnInventedNumber()
    {
        // The plank lists the abdominals as primary: the default of the lists would count 1 for it.
        var plank = Cand("plank");
        Assert.Contains(TrainingMuscleGroup.Abdominals, plank.PrimaryMuscleGroups);
        Assert.Equal(1m, plank.Contributions()[TrainingMuscleGroup.Abdominals]);

        var without = WithState(plank, TrainingMuscleGroup.Abdominals);
        Assert.DoesNotContain(TrainingMuscleGroup.Abdominals, without.Contributions().Keys);           // nothing is counted, and the list default did not invent a 1
        Assert.Equal(RelationState.ParticipatesMagnitudeNotEstimated, without.ReadingOf(TrainingMuscleGroup.Abdominals).State);
        Assert.False(without.ReadingOf(TrainingMuscleGroup.Abdominals).Counts);

        // A stated zero says "evaluated, does not count": a different state with the same volume.
        var zero = plank with { MuscleContributions = new Dictionary<TrainingMuscleGroup, decimal> { [TrainingMuscleGroup.Abdominals] = 0m } };
        Assert.Equal(RelationState.StatedZero, zero.ReadingOf(TrainingMuscleGroup.Abdominals).State);
        Assert.DoesNotContain(TrainingMuscleGroup.Abdominals, zero.Contributions().Keys);

        // A muscle nobody evaluated is a third thing.
        Assert.Equal(RelationState.NotStated, plank.ReadingOf(TrainingMuscleGroup.Chest).State);
        Assert.Equal(3, new[] { without.ReadingOf(TrainingMuscleGroup.Abdominals).State, zero.ReadingOf(TrainingMuscleGroup.Abdominals).State, plank.ReadingOf(TrainingMuscleGroup.Chest).State }.Distinct().Count());
    }

    [Fact]
    public void TheStateOnlyTakesAwayWhatItNamesAndAStatedNumberStillWinsAndIsReportedAsAContradiction()
    {
        var plank = Cand("plank");
        var others = plank.Contributions().Where(p => p.Key != TrainingMuscleGroup.Abdominals).ToDictionary(p => p.Key, p => p.Value);
        var with = WithState(plank, TrainingMuscleGroup.Abdominals).Contributions();
        Assert.Equal(others.OrderBy(p => p.Key), with.OrderBy(p => p.Key));
        // The stated number for the same muscle is what the candidate has here: the state alone, without removing it, does not override it.
        Assert.Equal(plank.Contributions()[TrainingMuscleGroup.Abdominals], (plank with { ParticipatingWithoutMagnitude = [TrainingMuscleGroup.Abdominals] }).Contributions()[TrainingMuscleGroup.Abdominals]);                              // every other muscle is read exactly as before
        // Contradiction: a muscle that both states a number and participates without one. The number wins in the read (it is what the set said) and the validator refuses the prescription.
        var contradictory = Rx("plank", 3, [TrainingMuscleGroup.Abdominals], new Dictionary<TrainingMuscleGroup, decimal> { [TrainingMuscleGroup.Abdominals] = 1m });
        Assert.Equal(1m, contradictory.Contributions()[TrainingMuscleGroup.Abdominals]);
        var plan = new TrainingProgramPrescription("t", "Hypertrophy", new DateOnly(2026, 11, 16), 1, [new TrainingSessionPrescription(1, DayOfWeek.Monday, "S", 60, [contradictory])]);
        Assert.Contains(TrainingPrescriptionValidator.Validate(plan), e => e.Contains("sin magnitud estimada", StringComparison.Ordinal));
    }

    // ------------------------------------------------------------------ the breakdown

    [Fact]
    public void DirectAndSecondaryAreNeverMixedAndTheTotalIsTheDefinitionTheEngineAlreadyUses()
    {
        var plan = new[] { Rx("bench-press", 4), Rx("seated-cable-row", 3), Rx("dumbbell-curl", 2) };
        var breakdown = TrainingVolumeBreakdown.Of(plan);
        var triceps = breakdown[TrainingMuscleGroup.Triceps];
        Assert.Equal(0, triceps.DirectSets);                                                              // the triceps are never a primary of these exercises
        Assert.Equal(2m, triceps.SecondaryCredited);                                                      // 4 sets x 0.5 of the bench press
        Assert.Equal(2m, triceps.TotalEquivalent);
        var biceps = breakdown[TrainingMuscleGroup.Biceps];
        Assert.Equal(2, biceps.DirectSets);                                                               // the curl
        Assert.Equal(2m, biceps.DirectCredited);
        Assert.Equal(1.5m, biceps.SecondaryCredited);                                                     // 3 sets x 0.5 of the row, credited, not a direct set
        Assert.Equal(3.5m, biceps.TotalEquivalent);
        Assert.Equal(["dumbbell-curl", "seated-cable-row"], biceps.Sources.Select(s => s.ExerciseId).Order(StringComparer.Ordinal).ToArray());
        Assert.Equal([VolumeWorkKind.Direct, VolumeWorkKind.Secondary], biceps.Sources.OrderBy(s => s.ExerciseId, StringComparer.Ordinal).Select(s => s.Kind).ToArray());
        // The total of every muscle is the engine's one definition.
        var effective = TrainingStimulus.Volume(plan);
        Assert.Equal(effective.OrderBy(p => p.Key).Select(p => (p.Key, p.Value)), breakdown.OrderBy(p => p.Key).Select(p => (p.Key, p.Value.TotalEquivalent)));
    }

    [Fact]
    public void TheBreakdownTotalsEqualTheEffectiveVolumeOfEveryPlanOfTheRealGenerator()
    {
        var checkedPlans = 0;
        string[] material = ["barbell", "dumbbell", "cable", "bench"];
        foreach (var goal in new[] { TrainingGoal.Hypertrophy, TrainingGoal.Strength })
            foreach (var level in new[] { TrainingExperience.Beginner, TrainingExperience.Intermediate, TrainingExperience.Advanced })
                foreach (var seed in new[] { 1, 5 })
                {
                    var result = TrainingProgramGenerator.Generate(new TrainingProgramGenerationRequest(goal, level, new DateOnly(2026, 11, 16), 4,
                        [DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday], 60, material, [], SelectionSeed: seed), Real);
                    Assert.NotNull(result.Prescription);
                    var exercises = result.Prescription!.Sessions.SelectMany(s => s.Exercises).ToList();
                    var breakdown = TrainingVolumeBreakdown.Of(exercises); var volume = TrainingStimulus.Volume(exercises);
                    Assert.Equal(volume.Keys.Order(), breakdown.Keys.Order());
                    foreach (var (muscle, total) in volume)
                    {
                        var b = breakdown[muscle];
                        Assert.Equal(total, b.TotalEquivalent);
                        Assert.Equal(total, b.Sources.Where(s => s.Kind != VolumeWorkKind.ParticipatesNotEstimated).Sum(s => s.Credited));       // sources reconcile with the total
                        Assert.Equal(0, b.SetsParticipatingNotEstimated);                                                                          // legacy plans have no such state
                        Assert.Equal(b.Sources.Count, b.Sources.Select(s => (s.ExerciseId, s.Kind, s.Contribution)).Distinct().Count());           // one source per exercise and relation: no set counted twice
                    }
                    checkedPlans++;
                }
        Assert.Equal(12, checkedPlans);
    }

    [Fact]
    public void SetsWithNoEstimableMagnitudeAreReportedBesideTheVolumeAndNeverAddedToIt()
    {
        var exercises = new[] { Rx("plank", 3, [TrainingMuscleGroup.Abdominals]), Rx("hanging-leg-raise", 2) };
        var abs = TrainingVolumeBreakdown.Of(exercises)[TrainingMuscleGroup.Abdominals];
        Assert.Equal(3, abs.SetsParticipatingNotEstimated);
        var credited = abs.Sources.Where(s => s.Kind != VolumeWorkKind.ParticipatesNotEstimated).Sum(s => s.Credited);
        Assert.Equal(abs.TotalEquivalent, credited);                                                       // the 3 plank sets are not in the total...
        Assert.Equal(2m, abs.TotalEquivalent);                                                             // ...only the 2 sets of the leg raise are
        Assert.Contains(abs.Sources, s => s.ExerciseId == "plank" && s.Kind == VolumeWorkKind.ParticipatesNotEstimated && s.Credited == 0m);
        Assert.Equal(TrainingStimulus.Volume(exercises)[TrainingMuscleGroup.Abdominals], abs.TotalEquivalent);
    }

    [Fact]
    public void TheSameExerciseInSeveralSessionsIsOneSourceWithTheSumOfItsSets()
    {
        var breakdown = TrainingVolumeBreakdown.Of([Rx("bench-press", 3), Rx("bench-press", 4), Rx("dumbbell-curl", 2)]);
        var chest = breakdown[TrainingMuscleGroup.Chest];
        var source = Assert.Single(chest.Sources);
        Assert.Equal((7, 7m, VolumeWorkKind.Direct), (source.Sets, source.Credited, source.Kind));
        Assert.Equal(7, chest.DirectSets);
    }

    // ------------------------------------------------------------------ the change, who made it, and what it is made of

    [Fact]
    public void ASwapIsReadFromTheTwoRecordedPrescriptionsAndEachPartOfTheChangeIsSeparate()
    {
        // The user replaces a pulldown by a row: the relations of the two exercises are their own (nothing is inherited from the original).
        var before = new[] { Rx("lat-pulldown", 3) }; var after = new[] { Rx("seated-cable-row", 3) };
        var change = VolumeChange.Between(before, after, VolumeAuthors.User, new Dictionary<string, string> { ["seated-cable-row"] = "lat-pulldown" });
        Assert.Equal(VolumeAuthors.User, change.Author);
        var lats = change.Muscles.Single(m => m.Muscle == TrainingMuscleGroup.Lats);
        var added = lats.Exercises.Single(e => e.ExerciseId == "seated-cable-row"); var removed = lats.Exercises.Single(e => e.ExerciseId == "lat-pulldown");
        Assert.Equal(ExerciseChangeKind.Replaced, added.Kind); Assert.Equal("lat-pulldown", added.ReplacedExerciseId);
        Assert.Equal(ExerciseChangeKind.Removed, removed.Kind);
        // each part is reported apart and they reconcile with the muscle
        Assert.Equal(lats.TotalDelta, lats.Exercises.Sum(e => e.TotalDelta));
        Assert.Equal(lats.DirectCreditedDelta, lats.Exercises.Sum(e => e.DirectCreditedDelta));
        Assert.Equal(lats.SecondaryCreditedDelta, lats.Exercises.Sum(e => e.SecondaryCreditedDelta));
        Assert.Equal(lats.DirectSetsDelta, lats.Exercises.Sum(e => e.DirectSetsDelta));
        // The biceps are credited as secondary work by both exercises: the figure moves because of what each exercise credits, not because someone added a direct set.
        var biceps = change.Muscles.SingleOrDefault(m => m.Muscle == TrainingMuscleGroup.Biceps);
        if (biceps is not null)
        {
            Assert.Equal(0, biceps.DirectSetsDelta);
            Assert.Equal(biceps.TotalDelta, biceps.SecondaryCreditedDelta + biceps.DirectCreditedDelta);
            Assert.All(biceps.Exercises, e => Assert.Equal(0, e.DirectSetsDelta));
        }
        Assert.Equal(before.Sum(e => e.Sets), lats.Before!.DirectSets + lats.Before.SecondarySets + lats.Before.SetsParticipatingNotEstimated);
    }

    [Fact]
    public void ChangesInSetsAndChangesInTheRelationAreToldApartAndTheAuthorIsOnlyEverTheOneGiven()
    {
        var before = new[] { Rx("bench-press", 3) };
        var moreSets = VolumeChange.Between(before, [Rx("bench-press", 5)], VolumeAuthors.Engine);
        var chest = moreSets.Muscles.Single(m => m.Muscle == TrainingMuscleGroup.Chest);
        var e = Assert.Single(chest.Exercises);
        Assert.Equal((ExerciseChangeKind.SetsChanged, 3, 5), (e.Kind, e.SetsBefore, e.SetsAfter));
        Assert.Equal(2m, chest.TotalDelta); Assert.Equal(VolumeAuthors.Engine, moreSets.Author);
        Assert.Equal(2m / 3m, chest.RelativeTotal);

        // The same exercise whose relation to the triceps changed between configurations (a new tenth): a change of contribution, not of sets.
        var tenth = Rx("bench-press", 3, contributions: new Dictionary<TrainingMuscleGroup, decimal>(Cand("bench-press").MuscleContributions!) { [TrainingMuscleGroup.Triceps] = 0.6m });
        var moved = VolumeChange.Between(before, [tenth]);
        Assert.Null(moved.Author);                                                                         // an author nobody recorded is never guessed
        var triceps = moved.Muscles.Single(m => m.Muscle == TrainingMuscleGroup.Triceps);
        Assert.Equal(ExerciseChangeKind.ContributionChanged, Assert.Single(triceps.Exercises).Kind);
        Assert.Equal(0.3m, triceps.SecondaryCreditedDelta);
        Assert.Equal(0, triceps.DirectSetsDelta);

        // A relation that becomes "participates, not estimated": the credited volume drops and the sets are reported apart, not as a zero.
        var plank = VolumeChange.Between([Rx("plank", 3)], [Rx("plank", 3, [TrainingMuscleGroup.Abdominals])]);
        var abs = plank.Muscles.Single(m => m.Muscle == TrainingMuscleGroup.Abdominals);
        Assert.Equal(-3m, abs.TotalDelta); Assert.Equal(3, abs.NotEstimatedSetsDelta);
        Assert.Equal(ExerciseChangeKind.ContributionChanged, Assert.Single(abs.Exercises).Kind);
    }

    [Fact]
    public void TheAuthorStringsAreTheOnesTheStoredRecordsAlreadyUse()
    {
        Assert.Equal(PrescriptionSources.Engine, VolumeAuthors.Engine);
        Assert.Equal(PrescriptionSources.User, VolumeAuthors.User);
        Assert.Equal(PrescriptionSources.Administrator, VolumeAuthors.Administrator);
    }

    // ------------------------------------------------------------------ recorded operations (the real adjuster and the stored trace)

    private static string Session(params TrainingExercisePrescription[] exercises) => PrescriptionJson.Serialize(exercises);

    [Fact]
    public void ASwapThroughTheRealAdjusterNeverInheritsTheStateOfTheOriginalExerciseAndTheRecordedVolumeMatches()
    {
        var json = Session(Rx("plank", 3, [TrainingMuscleGroup.Abdominals]), Rx("lat-pulldown", 3));
        // swap the plank (state on the original) for a leg raise, which has its own relations
        Assert.True(TrainingAdaptationPrescriptionAdjuster.TrySwapExercise(json, "plank", Cand("hanging-leg-raise"), out var swapped, out _));
        var after = PrescriptionJson.Read(swapped).Single(e => e.ExerciseId == "hanging-leg-raise");
        Assert.Null(after.ParticipatingWithoutMagnitude);                                                  // the original's state did not travel with the slot
        Assert.Equal(Cand("hanging-leg-raise").Contributions().Where(p => true).OrderBy(p => p.Key), after.Contributions().OrderBy(p => p.Key));
        Assert.Equal("plank", PrescriptionJson.SwappedFrom(swapped, "hanging-leg-raise"));
        // the replacement that has a state of its own gets that one, not the original's
        var own = Cand("plank") with { ParticipatingWithoutMagnitude = [TrainingMuscleGroup.Obliques] };
        Assert.True(TrainingAdaptationPrescriptionAdjuster.TrySwapExercise(Session(Rx("hanging-leg-raise", 3)), "hanging-leg-raise", own, out var swapped2, out _));
        Assert.Equal([TrainingMuscleGroup.Obliques], PrescriptionJson.Read(swapped2).Single().ParticipatingWithoutMagnitude);

        // the volume change read from the stored operation is the before/after really recorded, with the author the row stored
        var stored = PrescriptionChangeTrace.Serialize([new SessionChange("modified", Guid.NewGuid(), Guid.NewGuid(), 1, 0, json, swapped)], PrescriptionChangeTrace.SessionScope);
        var viaUser = PrescriptionVolumeChange.Of(stored, PrescriptionSources.User); var viaEngine = PrescriptionVolumeChange.Of(stored, PrescriptionSources.Engine);
        Assert.Equal(PrescriptionSources.User, viaUser.Author); Assert.Equal(PrescriptionSources.Engine, viaEngine.Author);
        Assert.Equal(viaUser.Muscles.Select(m => (m.Muscle, m.TotalDelta)), viaEngine.Muscles.Select(m => (m.Muscle, m.TotalDelta)));      // the figures do not depend on who did it
        var abs = viaUser.Muscles.Single(m => m.Muscle == TrainingMuscleGroup.Abdominals);
        Assert.Equal(-3, abs.NotEstimatedSetsDelta);                                                      // the 3 plank sets without magnitude left; they were never credited
        Assert.Contains(abs.Exercises, e => e.ExerciseId == "hanging-leg-raise" && e.Kind == ExerciseChangeKind.Replaced && e.ReplacedExerciseId == "plank");
        Assert.Null(PrescriptionVolumeChange.Of(stored, null).Author);
        Assert.True(PrescriptionVolumeChange.IsKnownAuthor(PrescriptionSources.Administrator)); Assert.False(PrescriptionVolumeChange.IsKnownAuthor("someone"));
    }

    [Fact]
    public void ACreatedOrRemovedSessionIsReadAsNoExercisesOnTheMissingSide()
    {
        var json = Session(Rx("bench-press", 4));
        var created = PrescriptionVolumeChange.Of([new SessionChange("added", Guid.NewGuid(), Guid.NewGuid(), 2, 0, null, json)], PrescriptionSources.Engine);
        Assert.Equal(4m, created.Muscles.Single(m => m.Muscle == TrainingMuscleGroup.Chest).TotalDelta);
        var removed = PrescriptionVolumeChange.Of([new SessionChange("removed", Guid.NewGuid(), Guid.NewGuid(), 2, 0, json, null)], PrescriptionSources.User);
        Assert.Equal(-4m, removed.Muscles.Single(m => m.Muscle == TrainingMuscleGroup.Chest).TotalDelta);
        Assert.Null(removed.Muscles.Single(m => m.Muscle == TrainingMuscleGroup.Chest).After);
    }

    // ------------------------------------------------------------------ storage and history stay as they were

    [Fact]
    public void AStoredPlanWithoutTheStateReadsAndWritesExactlyAsBeforeAndTheStateRoundTrips()
    {
        var plain = Rx("bench-press", 3);
        var json = PrescriptionJson.Serialize([plain]);
        Assert.DoesNotContain("participatingWithoutMagnitude", json, StringComparison.Ordinal);               // not written when absent: stored plans are byte-identical
        Assert.Null(PrescriptionJson.Read(json).Single().ParticipatingWithoutMagnitude);
        var with = Rx("plank", 3, [TrainingMuscleGroup.Abdominals]);
        var back = PrescriptionJson.Read(PrescriptionJson.Serialize([with])).Single();
        Assert.Equal([TrainingMuscleGroup.Abdominals], back.ParticipatingWithoutMagnitude);
        Assert.Equal(RelationState.ParticipatesMagnitudeNotEstimated, back.ReadingOf(TrainingMuscleGroup.Abdominals).State);
        // an old prescription read today keeps the meaning it had
        Assert.Equal(plain.Contributions().OrderBy(p => p.Key), PrescriptionJson.Read(json).Single().Contributions().OrderBy(p => p.Key));
    }

    [Fact]
    public void TheSelectionFingerprintOfACatalogWithoutTheStateIsTheOneItAlwaysHadAndTheStateChangesIt()
    {
        var catalog = Real.Take(40).ToList();
        string Hash(IEnumerable<TrainingExerciseCandidate> c) => SelectionInputFingerprint.Of(new TrainingProgramGenerationRequest(TrainingGoal.Hypertrophy, TrainingExperience.Intermediate, new DateOnly(2026, 11, 16), 4,
            [DayOfWeek.Monday, DayOfWeek.Thursday], 60, [], [], SelectionSeed: 1), c.ToList());
        var plain = Hash(catalog);
        Assert.Equal(plain, Hash(catalog.Select(c => c with { ParticipatingWithoutMagnitude = null })));
        Assert.Equal(plain, Hash(catalog.Select(c => c with { ParticipatingWithoutMagnitude = [] })));
        Assert.NotEqual(plain, Hash(catalog.Select((c, i) => i == 0 ? c with { ParticipatingWithoutMagnitude = [TrainingMuscleGroup.Abdominals] } : c)));
    }

    // ------------------------------------------------------------------ the consumers outside the training project

    [Fact]
    public void RecoveryLoadAndProgressReadTheStateAsNoVolumeAndNeverAsTheListDefault()
    {
        string[] primary = ["Abdominals"]; string[] none = [];
        var plain = Trazo.Training.TrainingStimulus.ByName(primary, none);
        Assert.Equal(1m, plain["Abdominals"]);
        var with = Trazo.Training.TrainingStimulus.ByName(primary, none, null, ["Abdominals"]);
        Assert.DoesNotContain("Abdominals", with.Keys);

        var dose = LoadMetrics.Direct([new DoseExercise("plank", primary, none, 3m, null, ["Abdominals"]), new DoseExercise("leg-raise", primary, none, 2m)]);
        Assert.Equal(2m, dose.Single(p => p.Key == "Abdominals").Value);                                   // only the exercise whose relation is estimated counts

        var withState = new RecoveryExercise(primary, none, 3m, 2m, true, "plank", null, ["Abdominals"]);
        var withoutState = withState with { ParticipatingWithoutMagnitude = null };
        Assert.NotEqual(withState, withoutState);
    }

    [Fact]
    public void TheContributionKeeperWritesNoNumberForAMuscleWhoseMagnitudeIsNotEstimated()
    {
        var plank = RealCatalog.AllItems().Single(i => i.Id == "plank");
        ExerciseMetadata Meta() => new(plank.Id, plank.NameEs, plank.NameEn, "d", [], [], "Static", "Isolation", "Beginner", null, "Core", 3.0, false, true, plank.MovementPattern,
            plank.PrimaryMuscles.ToArray(), plank.SecondaryMuscles.ToArray(), "Beginner", ["Hypertrophy"], [], 50, plank.EffectiveSecondaryMuscles.ToArray(), null, null, true, null, plank.MuscleContributions);
        var kept = ExerciseContributionKeeper.Keep(Meta(), Meta());
        Assert.Contains("Abdominals", kept.Keys);
        var withoutMagnitude = ExerciseContributionKeeper.Keep(Meta(), Meta(), ["Abdominals"]);
        Assert.DoesNotContain("Abdominals", withoutMagnitude.Keys);
        Assert.Equal(kept.Where(p => p.Key != "Abdominals").OrderBy(p => p.Key), withoutMagnitude.OrderBy(p => p.Key));      // nothing else changed
    }

    [Fact]
    public void TheMapperCarriesTheStateOfTheConfigurationToTheCandidateAndTheLegacyProvidersStateNone()
    {
        var items = RealCatalog.Items();
        var plain = ExerciseCandidateMapper.MapCatalogFacts(items).Candidates;
        Assert.All(plain, c => Assert.Null(c.ParticipatingWithoutMagnitude));
        Assert.Empty(((Trazo.Application.EngineConfig.IMuscleContributionProvider)Trazo.Application.EngineConfig.CatalogFactsProvider.Instance).ParticipatingWithoutMagnitude("plank"));
    }
}
