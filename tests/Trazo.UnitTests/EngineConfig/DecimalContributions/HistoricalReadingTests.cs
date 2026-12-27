using Trazo.Application.EngineConfig;
using Trazo.Application.Planning;
using Trazo.Training;
using Trazo.UnitTests.Planning;
using Xunit;

namespace Trazo.UnitTests.EngineConfig.DecimalContributions;

/// <summary>
/// What a prescription stored BEFORE the decimal chain (#428-#432) says when it is read AFTER it. A stored prescription keeps the muscle lists and, when it was written after
/// the coefficients existed, the coefficients as the configuration of its block stated them; the block keeps the stamp of that configuration, and the sealed set it names is immutable.
/// The only reading that changed is V-X: a coefficient above zero that no list names now counts. So a stored prescription is read exactly as before unless it holds such a coefficient,
/// and the first test proves that none of the current history can: every coefficient above zero of the reviewed catalog (and so of set 1, which was captured from it) is named by a list.
/// The other tests keep the five cases of the review apart: A listed relation, B relation only in the set, C explicit zero, D no row, E voluntary recalculation with a later configuration.
/// </summary>
public sealed class HistoricalReadingTests
{
    /// <summary>The reading before V-X (#430): lists gate which muscles count; a row only changes the size of a muscle a list names.</summary>
    private static IReadOnlyDictionary<TrainingMuscleGroup, decimal> BeforeVx(
        IEnumerable<TrainingMuscleGroup> primary, IEnumerable<TrainingMuscleGroup>? effective, IReadOnlyDictionary<TrainingMuscleGroup, decimal>? stated)
    {
        var result = new Dictionary<TrainingMuscleGroup, decimal>();
        void Add(TrainingMuscleGroup muscle, decimal fallback)
        {
            var value = stated is not null && stated.TryGetValue(muscle, out var own) ? own : fallback;
            if (value > 0m) result.TryAdd(muscle, Math.Min(1m, value));
        }
        foreach (var muscle in primary) Add(muscle, 1m);
        foreach (var muscle in effective ?? []) Add(muscle, 0.5m);
        return result;
    }

    private static TrainingExercisePrescription Stored(
        TrainingMuscleGroup[] primary, TrainingMuscleGroup[]? effective, Dictionary<TrainingMuscleGroup, decimal>? coefficients) =>
        PrescriptionJson.Read(PrescriptionJson.Serialize([new TrainingExercisePrescription(
            "ex", "v1", "Exercise", 1, 3, 8, 12, 2m, 90, TrainingProgressionRule.DoubleProgression, "history", primary, [], null, null, null, null, null, null,
            effective, null, coefficients)])).Single();

    [Fact]
    public void EveryCoefficientAboveZeroOfTheReviewedCatalogIsNamedByAListSoItsHistoryReadsTheSameBeforeAndAfterVx()
    {
        var checkedExercises = 0;
        foreach (var candidate in DecimalContributionStudy.Worlds()[0].Candidates)
        {
            checkedExercises++;
            var before = BeforeVx(candidate.PrimaryMuscleGroups, candidate.EffectiveSecondaryMuscleGroups, candidate.MuscleContributions);
            var after = candidate.Contributions();
            Assert.Equal(before.OrderBy(p => p.Key), after.OrderBy(p => p.Key));
        }
        Assert.True(checkedExercises > 100);
    }

    [Fact]
    public void ACaseARelationNamedByTheListsIsReadTheSame()
    {
        var stored = Stored([TrainingMuscleGroup.Chest], [TrainingMuscleGroup.Triceps],
            new() { [TrainingMuscleGroup.Chest] = 1m, [TrainingMuscleGroup.Triceps] = 0.5m });
        Assert.Equal(BeforeVx(stored.PrimaryMuscleGroups, stored.EffectiveSecondaryMuscleGroups, stored.MuscleContributions).OrderBy(p => p.Key), stored.Contributions().OrderBy(p => p.Key));
        Assert.Equal(1m, stored.Contribution(TrainingMuscleGroup.Chest));
        Assert.Equal(0.5m, stored.Contribution(TrainingMuscleGroup.Triceps));
    }

    [Fact]
    public void BCaseARelationOnlyInTheStoredSetIsTheOneReadingThatChangesAndItIsNamedAsSuch()
    {
        // Only a coefficient the lists do not name moves: before V-X it was ignored, now it counts. No prescription of the reviewed catalog holds one (first test); a set sealed
        // from here on that does is read with V-X by design, and the pre-integration query of the integration plan lists any such set that already exists.
        var stored = Stored([TrainingMuscleGroup.Chest], [], new() { [TrainingMuscleGroup.Chest] = 1m, [TrainingMuscleGroup.Deltoids] = 0.3m });
        var before = BeforeVx(stored.PrimaryMuscleGroups, stored.EffectiveSecondaryMuscleGroups, stored.MuscleContributions);
        Assert.False(before.ContainsKey(TrainingMuscleGroup.Deltoids));
        Assert.Equal(0.3m, stored.Contribution(TrainingMuscleGroup.Deltoids));
        Assert.Equal(1m, stored.Contribution(TrainingMuscleGroup.Chest));        // what the lists name does not move
        var read = TrainingStimulus.Read(stored.PrimaryMuscleGroups, stored.EffectiveSecondaryMuscleGroups, stored.MuscleContributions, TrainingMuscleGroup.Deltoids);
        Assert.Equal(RelationState.StatedPositive, read.State);
        Assert.False(read.IsListedSecondary);
    }

    [Fact]
    public void CCaseAnExplicitZeroRemovesTheMuscleBeforeAndAfter()
    {
        var stored = Stored([TrainingMuscleGroup.Chest], [TrainingMuscleGroup.Triceps],
            new() { [TrainingMuscleGroup.Chest] = 1m, [TrainingMuscleGroup.Triceps] = 0m });
        Assert.Equal(BeforeVx(stored.PrimaryMuscleGroups, stored.EffectiveSecondaryMuscleGroups, stored.MuscleContributions).OrderBy(p => p.Key), stored.Contributions().OrderBy(p => p.Key));
        Assert.DoesNotContain(TrainingMuscleGroup.Triceps, stored.Contributions().Keys);
        Assert.Equal(RelationState.StatedZero,
            TrainingStimulus.Read(stored.PrimaryMuscleGroups, stored.EffectiveSecondaryMuscleGroups, stored.MuscleContributions, TrainingMuscleGroup.Triceps).State);
    }

    [Fact]
    public void DCaseNoRowKeepsTheListDefaultAndAMuscleNoListNamesCountsNothing()
    {
        // The stored prescriptions that carry no coefficients at all (written before the field) and the muscles a stored set has no row for.
        var old = Stored([TrainingMuscleGroup.Chest], [TrainingMuscleGroup.Triceps], null);
        Assert.Equal(1m, old.Contribution(TrainingMuscleGroup.Chest));
        Assert.Equal(0.5m, old.Contribution(TrainingMuscleGroup.Triceps));
        Assert.Equal(0m, old.Contribution(TrainingMuscleGroup.Calves));
        Assert.Equal(BeforeVx(old.PrimaryMuscleGroups, old.EffectiveSecondaryMuscleGroups, null).OrderBy(p => p.Key), old.Contributions().OrderBy(p => p.Key));
        var partial = Stored([TrainingMuscleGroup.Chest], [TrainingMuscleGroup.Triceps], new() { [TrainingMuscleGroup.Chest] = 0.8m });
        Assert.Equal(0.5m, partial.Contribution(TrainingMuscleGroup.Triceps));      // no row is the default, not zero
        Assert.Equal(RelationState.NotStated,
            TrainingStimulus.Read(partial.PrimaryMuscleGroups, partial.EffectiveSecondaryMuscleGroups, partial.MuscleContributions, TrainingMuscleGroup.Triceps).State);
    }

    [Fact]
    public void ECaseAVoluntaryRecalculationWithALaterConfigurationNeverTouchesTheStoredRecord()
    {
        var stored = Stored([TrainingMuscleGroup.Chest], [TrainingMuscleGroup.Triceps],
            new() { [TrainingMuscleGroup.Chest] = 1m, [TrainingMuscleGroup.Triceps] = 0.5m });
        var json = PrescriptionJson.Serialize([stored]);
        // The later configuration states other values; reading with them is a different computation over the same lists, and the stored text is not written by it.
        var later = new Dictionary<TrainingMuscleGroup, decimal> { [TrainingMuscleGroup.Chest] = 0.9m, [TrainingMuscleGroup.Triceps] = 0.3m, [TrainingMuscleGroup.Deltoids] = 0.2m };
        var recalculated = TrainingStimulus.Of(stored.PrimaryMuscleGroups, stored.EffectiveSecondaryMuscleGroups, later);
        Assert.Equal(0.9m, recalculated[TrainingMuscleGroup.Chest]);
        Assert.Equal(0.2m, recalculated[TrainingMuscleGroup.Deltoids]);
        Assert.Equal(1m, stored.Contribution(TrainingMuscleGroup.Chest));
        Assert.Equal(json, PrescriptionJson.Serialize(PrescriptionJson.Read(json)));   // reading and recalculating write nothing
    }

    [Fact]
    public void ASetThatReadsDifferentlyBecauseOfVxCanBeListedBeforeItIsSealedOrIntegrated()
    {
        var items = RealCatalog.Items().ToList();
        var lists = items.ToDictionary(i => i.Id, i => ((IReadOnlyList<string>)i.PrimaryMuscles, (IReadOnlyList<string>)i.EffectiveSecondaryMuscles));
        var set = DecimalContributionStudy.ContributionSetOf(items);
        Assert.Empty(ContributionReadingGuard.RelationsOnlyTheSetStates(set, lists));
        var extra = new Dictionary<string, IReadOnlyDictionary<string, decimal>>(set.Exercises)
        {
            ["bench-press"] = new Dictionary<string, decimal>(set.Exercises["bench-press"]) { ["Calves"] = 0.1m, ["Forearms"] = 0m }
        };
        var found = Assert.Single(ContributionReadingGuard.RelationsOnlyTheSetStates(new ContributionSetContent(extra), lists));   // a stated zero changes nothing
        Assert.Equal(("bench-press", "Calves", 0.1m), (found.ExerciseId, found.Muscle, found.Value));
    }
}
