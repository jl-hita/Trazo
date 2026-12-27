using System.Globalization;
using Trazo.Application.Catalog;
using Trazo.Training;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>
/// Delivery 3 of the decimal-contribution work: the catalog column admits the eleven tenths, shares the one definition of a valid value, and keeps the role (the lists) apart from the size
/// (the coefficient). The catalog is the origin and seed of a set; the sealed set stays what the engine reads (D-1).
/// </summary>
public sealed class CatalogDecimalContributionTests
{
    private static ExerciseMetadata Press() => new(
        "test-press", "Press", "Press", "Empuje.", ["Uno.", "Dos.", "Tres."], ["Consejo."], "push", "compound", "intermediate",
        "barbell", "chest", 5, false, false, "HorizontalPush", ["Chest"], ["Triceps", "Biceps"], "Beginner", ["Hypertrophy"],
        ["barbell", "bench"], 60);

    public static IEnumerable<object[]> Tenths() => Enumerable.Range(0, 11).Select(t => new object[] { t / 10m });
    public static IEnumerable<object[]> PositiveTenths() => Enumerable.Range(1, 10).Select(t => new object[] { t / 10m });

    private static ExerciseValidation Check(decimal primary, decimal secondary) => ExerciseMetadataValidator.Validate(Press() with
    {
        MuscleContributions = new Dictionary<string, decimal> { ["Chest"] = primary, ["Triceps"] = secondary, ["Biceps"] = 0m }
    });

    [Theory, MemberData(nameof(Tenths))]
    public void ASecondaryMuscleMayCountAnyTenth(decimal value)
    {
        var result = Check(1m, value);
        Assert.True(result.IsValid, result.Describe());
        Assert.Equal(value, result.Metadata.MuscleContributions!["Triceps"]);
        Assert.Equal(value > 0m, result.Metadata.EffectiveSecondaryMuscles!.Contains("Triceps"));   // a secondary that counts is an effective secondary
        Assert.Equal(["Chest"], result.Metadata.PrimaryMuscles);                                      // the role is the list, not the number
    }

    [Theory, MemberData(nameof(PositiveTenths))]
    public void APrimaryMuscleMayCountAnyTenthAboveZeroAndKeepsItsRole(decimal value)
    {
        var result = Check(value, 0.5m);
        Assert.True(result.IsValid, result.Describe());
        Assert.Equal(value, result.Metadata.MuscleContributions!["Chest"]);
        Assert.Equal(["Chest"], result.Metadata.PrimaryMuscles);
        Assert.DoesNotContain("Chest", result.Metadata.SecondaryMuscles);
    }

    [Fact]
    public void ARoleAndASizeCoexistInEveryCombination()
    {
        foreach (var (primary, secondary) in new[] { (0.7m, 0.2m), (0.8m, 0.7m), (0.5m, 0.9m), (1m, 1m), (0.1m, 0.1m) })
        {
            var result = Check(primary, secondary);
            Assert.True(result.IsValid, $"{primary}/{secondary}: {result.Describe()}");
            Assert.Equal(["Chest"], result.Metadata.PrimaryMuscles);
            Assert.Equal(["Triceps", "Biceps"], result.Metadata.SecondaryMuscles);   // a synergist at 0.7 or 1.0 is not promoted
        }
    }

    [Fact]
    public void APrimaryThatDoesNotTakePartIsRefusedExceptInCardio()
    {
        var result = Check(0m, 0.5m);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors["muscleContributions"], e => e.Contains("takes part"));
        var cardio = ExerciseMetadataValidator.Validate(Press() with
        {
            MovementPattern = "Cardio", MuscleContributions = new Dictionary<string, decimal> { ["Chest"] = 0m, ["Triceps"] = 0m, ["Biceps"] = 0m }
        });
        Assert.DoesNotContain("muscleContributions", cardio.Errors.Keys);
    }

    [Theory]
    [InlineData("0.05")] [InlineData("0.15")] [InlineData("0.25")] [InlineData("0.33")] [InlineData("0.75")] [InlineData("1.1")] [InlineData("-0.1")] [InlineData("2")]
    public void ANonCanonicalValueIsRefusedForARoleAndForAnother(string text)
    {
        var value = decimal.Parse(text, CultureInfo.InvariantCulture);
        foreach (var result in new[] { Check(value, 0.5m), Check(1m, value) })
        {
            Assert.False(result.IsValid);
            var message = Assert.Single(result.Errors["muscleContributions"]);
            Assert.Contains(MuscleContribution.Refusal(value)!, message);   // the same reason the sealed-set validator gives
        }
    }

    [Fact]
    public void ACoefficientForAMuscleOfNeitherListIsStillRefusedInTheCatalogAndOnlyASetMayState_ItBeyondTheLists()
    {
        var result = ExerciseMetadataValidator.Validate(Press() with { MuscleContributions = new Dictionary<string, decimal> { ["Calves"] = 0.2m } });
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors["muscleContributions"], e => e.Contains("not a muscle of the exercise"));
    }

    [Fact]
    public void TheEffectiveListStillFollowsTheCoefficients()
    {
        var result = ExerciseMetadataValidator.Validate(Press() with
        {
            EffectiveSecondaryMuscles = ["Triceps", "Biceps"],
            MuscleContributions = new Dictionary<string, decimal> { ["Chest"] = 1m, ["Triceps"] = 0.3m, ["Biceps"] = 0m }
        });
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors["effectiveSecondaryMuscles"], e => e.Contains("contribution above zero"));
    }

    [Fact]
    public void AnEditThatDoesNotStateTheCoefficientsKeepsTheStoredTenthsAndTheRoles()
    {
        var stored = Press() with
        {
            EffectiveSecondaryMuscles = ["Triceps"], MuscleContributions = new Dictionary<string, decimal> { ["Chest"] = 0.7m, ["Triceps"] = 0.3m, ["Biceps"] = 0m }
        };
        var kept = ExerciseContributionKeeper.Keep(stored, stored with { MuscleContributions = null });
        Assert.Equal(0.7m, kept["Chest"]);      // the primary keeps what it counted (it used to be forced to 1)
        Assert.Equal(0.3m, kept["Triceps"]);    // the counted secondary keeps its tenth
        Assert.Equal(0m, kept["Biceps"]);
        // a muscle that becomes counted gets the legacy default; a primary that was never stated gets a whole set
        var changed = stored with { EffectiveSecondaryMuscles = ["Triceps", "Biceps"], MuscleContributions = null };
        Assert.Equal(0.5m, ExerciseContributionKeeper.Keep(stored, changed)["Biceps"]);
        Assert.Equal(1m, ExerciseContributionKeeper.Keep(stored with { MuscleContributions = new Dictionary<string, decimal>() }, stored)["Chest"]);
        // a stored value off the scale (a quarter written before delivery 3) is not carried: it falls back to the default instead of failing the edit
        var legacyQuarter = stored with { MuscleContributions = new Dictionary<string, decimal> { ["Chest"] = 0.75m, ["Triceps"] = 0.25m } };
        var fallback = ExerciseContributionKeeper.Keep(legacyQuarter, stored with { MuscleContributions = null });
        Assert.Equal(1m, fallback["Chest"]); Assert.Equal(0.5m, fallback["Triceps"]);
    }
}
