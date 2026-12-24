using Trazo.Application.EngineConfig;
using Xunit;

namespace Trazo.UnitTests.EngineConfig.F9;

/// <summary>
/// F12.6: "primary muscle" is a ROLE read from the catalog's primary list, not the number 1.0. For the contribution set in force the two readings give the same groups for every
/// exercise (so nothing observable changes); for a decimal set only the role reading stays right.
/// </summary>
public sealed class PrimaryMuscleRoleTests
{
    private static readonly IReadOnlyDictionary<string, CatalogEntry> Catalog = F9ContentTests.CatalogOf;

    private static string[] OldReading(IReadOnlyDictionary<string, decimal> v) => v.Where(c => c.Value == 1m).Select(c => c.Key).OrderBy(g => g, StringComparer.Ordinal).ToArray();

    [Fact]
    public void ForTheSetInForceTheRoleIsExactlyTheMusclesCountingOneWholeSet()
    {
        var role = PrimaryMuscleRole.OfCatalog(F9ContentTests.Contributions, Catalog);
        Assert.NotEmpty(role);
        foreach (var (id, groups) in role)
            Assert.True(OldReading(F9ContentTests.Contributions.Exercises[id]).SequenceEqual(groups), $"{id}: role [{string.Join(',', groups)}] differs from the numeric reading");
    }

    [Fact]
    public void TheSetInForceIsConsistentWithTheRole() => Assert.Empty(PrimaryMuscleRole.Consistency(F9ContentTests.Contributions, Catalog));

    [Fact]
    public void TheCandidateBuiltWithTheRoleHasTheSameHashAsBefore()
    {
        // The pinned hash is the one of F9ContentTests/F9.6 (set 1 comes from the same cells): the role changes how they are derived, never what they are.
        var build = F9ContentTests.Build();
        Assert.True(build.Valid);
        Assert.Equal("98e588ae6e09fdaf21efeeaea4cfe4d3085273a760d32681ac562332ecd40bca", build.Set.Hash());
    }

    private static (ContributionSetContent Set, IReadOnlyDictionary<string, CatalogEntry> Catalog) Fixture(decimal primary, decimal synergist)
    {
        var set = new ContributionSetContent(new Dictionary<string, IReadOnlyDictionary<string, decimal>>
        {
            ["x"] = new Dictionary<string, decimal> { ["Chest"] = primary, ["Triceps"] = synergist, ["Biceps"] = 0m }
        });
        return (set, new Dictionary<string, CatalogEntry> { ["x"] = new("Push", true, 0, ["Chest"]) });
    }

    [Theory]
    [InlineData("0.7")]
    [InlineData("0.8")]
    [InlineData("1.0")]
    public void APrincipalRelationStaysPrimaryWhateverItsDecimalValue(string value)
    {
        var (set, catalog) = Fixture(decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture), 0.5m);
        Assert.Equal(["Chest"], PrimaryMuscleRole.OfCatalog(set, catalog)["x"]);
        Assert.Empty(PrimaryMuscleRole.Consistency(set, catalog));
    }

    [Fact]
    public void ASynergistNeverBecomesPrimaryByHavingAHighCoefficient()
    {
        var (set, catalog) = Fixture(0.8m, 0.6m);
        Assert.DoesNotContain("Triceps", PrimaryMuscleRole.OfCatalog(set, catalog)["x"]);
        var (high, _) = Fixture(1m, 1m);
        // The numeric reading would have made the triceps primary; the role does not. The divergence is legitimate (not an error) and is noted instead of being absorbed.
        Assert.DoesNotContain("Triceps", PrimaryMuscleRole.OfCatalog(high, catalog)["x"]);
        Assert.Empty(PrimaryMuscleRole.Consistency(high, catalog));
        Assert.Contains(PrimaryMuscleRole.Observations(high, catalog), p => p.StartsWith("x/Triceps"));
    }

    [Fact]
    public void AMarginalOrNonParticipatingMuscleIsNotPrimary()
    {
        var (set, catalog) = Fixture(0.7m, 0.3m);
        var groups = PrimaryMuscleRole.OfCatalog(set, catalog)["x"];
        Assert.DoesNotContain("Triceps", groups);
        Assert.DoesNotContain("Biceps", groups);
    }

    [Fact]
    public void APrimaryThatNoLongerTakesPartIsNotListedAndAPartialOneIsAcceptedAndNoted()
    {
        var (zero, catalog) = Fixture(0m, 0.5m);
        Assert.Empty(PrimaryMuscleRole.OfCatalog(zero, catalog)["x"]);   // the cardio case: a primary that counts nothing
        var (weak, _) = Fixture(0.4m, 0.5m);
        Assert.Empty(PrimaryMuscleRole.Consistency(weak, catalog));                                  // a primary may count 0.4: the role is explicit, the coefficient is a quantity
        Assert.Contains(PrimaryMuscleRole.Observations(weak, catalog), p => p.StartsWith("x/Chest"));
        Assert.Equal(["Chest"], PrimaryMuscleRole.OfCatalog(weak, catalog)["x"]);
    }

    [Fact]
    public void ACatalogEntryWithoutItsPrimaryListIsRefusedNotReadAsNumbers()
    {
        var (set, _) = Fixture(1m, 0.5m);
        var bare = new Dictionary<string, CatalogEntry> { ["x"] = new("Push", true) };
        Assert.Throws<InvalidOperationException>(() => PrimaryMuscleRole.OfCatalog(set, bare));
    }

    [Fact]
    public void QuantityConsumersKeepReadingTheDecimalValueWhileTheRoleStaysPrimary()
    {
        // 0.75 is the one non-whole value of the current production scale that is also inside the principal band: the volume it feeds is the decimal, the role is unchanged.
        var stated = new Dictionary<string, decimal> { ["Chest"] = 0.75m, ["Triceps"] = 0.5m };
        var parsed = Trazo.Training.TrainingStimulus.Parse(stated)!;
        Assert.Equal(0.75m, parsed[Trazo.Training.TrainingMuscleGroup.Chest]);
        var set = new ContributionSetContent(new Dictionary<string, IReadOnlyDictionary<string, decimal>> { ["x"] = stated });
        var catalog = new Dictionary<string, CatalogEntry> { ["x"] = new("Push", true, 0, ["Chest"]) };
        Assert.Equal(["Chest"], PrimaryMuscleRole.OfCatalog(set, catalog)["x"]);
        Assert.Empty(PrimaryMuscleRole.Consistency(set, catalog));
    }

    [Fact]
    public void AnInactiveExerciseHasNoRoleAndAnAbsentRelationIsNotAssumedPrimary()
    {
        var set = new ContributionSetContent(new Dictionary<string, IReadOnlyDictionary<string, decimal>>
        {
            ["off"] = new Dictionary<string, decimal> { ["Chest"] = 1m }, ["on"] = new Dictionary<string, decimal> { ["Triceps"] = 0.5m }
        });
        var catalog = new Dictionary<string, CatalogEntry> { ["off"] = new("Push", false, 0, ["Chest"]), ["on"] = new("Push", true, 0, ["Chest"]) };
        var role = PrimaryMuscleRole.OfCatalog(set, catalog);
        Assert.False(role.ContainsKey("off"));
        Assert.Empty(role["on"]);   // the listed primary has no relation: nothing is invented for it (the evaluation reports it as a missing relation)
    }
}
