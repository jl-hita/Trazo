using Trazo.Application.EngineConfig;
using Trazo.Training;
using Trazo.UnitTests.EngineConfig;
using Trazo.UnitTests.Planning;
using Xunit;

namespace Trazo.UnitTests.Training;

/// <summary>
/// Delivery 2 of the decimal-contribution work. V-X: a relation the sealed set states is never lost because the catalog lists do not name it; a relation that is absent is not a relation
/// evaluated as zero; the role (the lists) and the size (the coefficient) are separate; one definition of a valid value serves every layer.
/// </summary>
public sealed class ContributionRelationTests
{
    private const TrainingMuscleGroup Chest = TrainingMuscleGroup.Chest, Triceps = TrainingMuscleGroup.Triceps, Biceps = TrainingMuscleGroup.Biceps;

    private static IReadOnlyDictionary<TrainingMuscleGroup, decimal> Stated(params (TrainingMuscleGroup, decimal)[] rows) => rows.ToDictionary(r => r.Item1, r => r.Item2);

    [Fact]
    public void ARelationTheSetStatesCountsEvenWhenNoListNamesTheMuscle()
    {
        var counted = TrainingStimulus.Of([Chest], [Triceps], Stated((Chest, 0.8m), (Biceps, 0.2m)));
        Assert.Equal(0.8m, counted[Chest]);
        Assert.Equal(0.5m, counted[Triceps]);   // listed, no row: the default of the list
        Assert.Equal(0.2m, counted[Biceps]);    // not listed, a row: the set has the last word
    }

    [Fact]
    public void AZeroRowRemovesAListedMuscleButAMissingRowDoesNot()
    {
        var removed = TrainingStimulus.Of([Chest], [Triceps], Stated((Triceps, 0m)));
        Assert.False(removed.ContainsKey(Triceps));
        Assert.Equal(1m, removed[Chest]);       // the primary has no row: it keeps its default, it is not read as zero
    }

    [Fact]
    public void TheFiveQuestionsAreAnsweredApart()
    {
        var stated = Stated((Chest, 0.7m), (Triceps, 0m), (Biceps, 0.3m));
        var primary = TrainingStimulus.Read([Chest], [Triceps], stated, Chest);
        Assert.Equal((RelationState.StatedPositive, 0.7m, ContributionBand.Principal, true, false), (primary.State, primary.Value, primary.Band, primary.IsPrimaryRole, primary.IsListedSecondary));
        var zero = TrainingStimulus.Read([Chest], [Triceps], stated, Triceps);
        Assert.Equal((RelationState.StatedZero, 0m, ContributionBand.None, false, true), (zero.State, zero.Value, zero.Band, zero.IsPrimaryRole, zero.IsListedSecondary));
        Assert.False(zero.Counts);
        var small = TrainingStimulus.Read([Chest], [Triceps], stated, Biceps);
        Assert.Equal((RelationState.StatedPositive, ContributionBand.Small, false, false), (small.State, small.Band, small.IsPrimaryRole, small.IsListedSecondary));
        var notStatedDefault = TrainingStimulus.Read([Chest], [Triceps], Stated((Biceps, 0.3m)), Chest);
        Assert.True(notStatedDefault.IsDefault && notStatedDefault.Value == 1m && notStatedDefault.IsPrimaryRole);   // absent: a default of the list, not an evaluation
        var nothing = TrainingStimulus.Read([Chest], [Triceps], stated, TrainingMuscleGroup.Calves);
        Assert.True(nothing.IsDefault && !nothing.Counts && nothing.Band == ContributionBand.None);                  // no row, no list: not evaluated, not a zero
        Assert.NotEqual(nothing.State, zero.State);                                                                     // absence is not zero
    }

    [Fact]
    public void WithTheLegacyDataEveryExerciseCountsExactlyWhatItCountedBeforeVX()
    {
        var offenders = new List<string>();
        foreach (var c in RealCatalog.Candidates())
        {
            var legacy = new Dictionary<TrainingMuscleGroup, decimal>();
            foreach (var m in c.PrimaryMuscleGroups) { var v = c.MuscleContributions is { } s && s.TryGetValue(m, out var own) ? own : 1m; if (v > 0m) legacy.TryAdd(m, Math.Min(1m, v)); }
            foreach (var m in c.EffectiveSecondaryMuscleGroups ?? []) { var v = c.MuscleContributions is { } s && s.TryGetValue(m, out var own) ? own : 0.5m; if (v > 0m) legacy.TryAdd(m, Math.Min(1m, v)); }
            var now = c.Contributions();
            if (legacy.Count != now.Count || legacy.Any(p => now.GetValueOrDefault(p.Key) != p.Value)) offenders.Add(c.ExerciseId);
        }
        Assert.Empty(offenders);
    }

    [Fact]
    public void TheLegacySetAndTheCatalogColumnStateNoRelationOutsideTheLists()
    {
        foreach (var item in RealCatalog.Items())
        {
            var listed = item.PrimaryMuscles.Concat(item.EffectiveSecondaryMuscles).ToHashSet(StringComparer.Ordinal);
            Assert.True(item.MuscleContributions.Where(p => p.Value > 0m).All(p => listed.Contains(p.Key)), item.Id);
        }
    }

    [Fact]
    public void TheVolumeAndTheStimulatedMusclesSeeTheRelationButTheListsKeepTheirRole()
    {
        var baseline = RealCatalog.Candidates().First(c => c.ExerciseId == "bench-press");
        var extended = baseline with { MuscleContributions = new Dictionary<TrainingMuscleGroup, decimal>(baseline.Contributions()) { [TrainingMuscleGroup.Calves] = 0.3m } };
        Assert.Contains(TrainingMuscleGroup.Calves, extended.StimulatedMuscles());
        Assert.DoesNotContain(TrainingMuscleGroup.Calves, extended.PrimaryMuscleGroups);   // the role is untouched
        Assert.DoesNotContain(TrainingMuscleGroup.Calves, extended.SecondaryMuscleGroups);
    }

    // ---- one definition of a valid value

    public static IEnumerable<object[]> Valid() => Enumerable.Range(0, 11).Select(t => new object[] { t / 10m });

    [Theory, MemberData(nameof(Valid))]
    public void EveryTenthIsAcceptedByEveryLayer(decimal value)
    {
        Assert.Null(MuscleContribution.Refusal(value));
        Assert.True(EngineConfigValidator.OnContributionScale(value));
        var set = new ContributionSetContent(new Dictionary<string, IReadOnlyDictionary<string, decimal>> { ["squat"] = new Dictionary<string, decimal> { ["Quadriceps"] = value } });
        Assert.DoesNotContain("V-C04", EngineConfigValidator.ContributionSet(set.ToCanonicalJson(), null, null, null).Select(i => i.Code));
    }

    [Theory]
    [InlineData("0.05")] [InlineData("0.15")] [InlineData("0.25")] [InlineData("0.33")] [InlineData("0.75")] [InlineData("1.1")] [InlineData("-0.1")] [InlineData("2")]
    public void ANonCanonicalValueIsRefusedByEveryLayerWithTheSameReason(string text)
    {
        var value = decimal.Parse(text, System.Globalization.CultureInfo.InvariantCulture);
        Assert.NotNull(MuscleContribution.Refusal(value));
        var set = new ContributionSetContent(new Dictionary<string, IReadOnlyDictionary<string, decimal>> { ["squat"] = new Dictionary<string, decimal> { ["Quadriceps"] = value } });
        var issue = Assert.Single(EngineConfigValidator.ContributionSet(set.ToCanonicalJson(), null, null, null), i => i.Code == "V-C04");
        Assert.Contains(MuscleContribution.Refusal(value)!, issue.Message);
    }

    [Theory]
    [InlineData("NaN")] [InlineData("Infinity")] [InlineData("-Infinity")] [InlineData("1e400")] [InlineData("\"0.5\"")]
    public void ANumberThatIsNotADecimalNeverReachesTheSet(string number)
    {
        var json = $"{{\"exercises\":{{\"squat\":{{\"Quadriceps\":{number}}}}}}}";
        Assert.ThrowsAny<Exception>(() => ContributionSetContent.Parse(json, out _).Exercises["squat"]["Quadriceps"].ToString());
    }

    [Fact]
    public void AValueAndItsWrittenFormsAreOneValueAndHistoricalSetsKeepTheirHash()
    {
        var set = new ContributionSetContent(RealCatalog.Items().ToDictionary(i => i.Id, i => (IReadOnlyDictionary<string, decimal>)new Dictionary<string, decimal>(i.MuscleContributions), StringComparer.Ordinal));
        Assert.StartsWith("1f18485ab8a3b807", set.Hash());
        Assert.Empty(EngineConfigValidator.ContributionSet(set.ToCanonicalJson(), set.Hash(), null, null));
    }
}
