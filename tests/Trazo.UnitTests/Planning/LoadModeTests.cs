using Trazo.Application.Catalog;
using Trazo.Application.Planning;
using Trazo.Domain.Planning;
using Trazo.Infrastructure.Seeding;
using Trazo.Training;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>
/// What the weight of a set means for each exercise: the rules of the catalog, the classification of the seed and how the progression
/// reads a bodyweight, loadable or assisted exercise. External exercises keep the double progression they always had.
/// </summary>
public sealed class LoadModeTests
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 16, 9, 0, 0, TimeSpan.Zero);

    private static SetRecord Set(decimal? kg, int reps, decimal? rir = 2) => new(kg, reps, rir, true, null, false);

    /// <summary>Plates of 2.5 kg and nothing smaller, for added weight and for the levels of an assisted machine.</summary>
    private static readonly LoadAvailability Plates = LoadAvailability.Of(Enumerable.Range(1, 40).Select(step => step * 2.5m));

    private static ExerciseAdvice Advise(
        TrainingLoadMode mode, SetRecord[][] exposures, string exercise = "x", LoadAvailability? loads = null)
    {
        var history = exposures.Select((sets, i) => new ExerciseExposureRecord(
            T0.AddDays(3 * i), exercise, sets.Length, 6, 10, 2m, TrainingProgressionRule.DoubleProgression, true, sets,
            WorkoutOutcome.Completed, "Good", LoadMode: mode, Availability: loads ?? Trazo.UnitTests.Planning.StandardLoads.Everything)).ToArray();
        var sessions = history.Select(e => new SessionRecord(e.At, WorkoutOutcome.Completed, "None", "Good", false, 7, 1m)).ToArray();
        return AdaptationPlanner.Evaluate(new AdaptationInput(history, sessions, [exercise], [], history[^1].At)).Exercises.Single();
    }

    private static SetRecord[] Sets(decimal? kg, int reps, int count = 3, decimal? rir = 2) => Enumerable.Range(0, count).Select(_ => Set(kg, reps, rir)).ToArray();

    // ---------------------------------------------------------------- the catalog

    private static ExerciseMetadata Body() => new(
        "test-push-up", "Flexión", "Push-up", "Empuje.", ["Uno.", "Dos.", "Tres."], ["Consejo."], "push", "compound", "beginner",
        null, "chest", 4, false, true, "HorizontalPush", ["Chest"], ["Triceps"], "Beginner", ["Hypertrophy"], [], 50);

    [Fact]
    public void ABodyweightExerciseWithNoModeIsBodyweight_AndAnythingElseIsExternal()
    {
        Assert.Equal("Bodyweight", ExerciseMetadataValidator.Validate(Body()).Metadata.LoadMode);
        var external = Body() with { IsBodyweight = false, RequiredEquipment = ["barbell"] };
        Assert.Equal("External", ExerciseMetadataValidator.Validate(external).Metadata.LoadMode);
    }

    [Theory]
    [InlineData("BodyweightLoadable", true, true)]
    [InlineData("Bodyweight", true, true)]
    [InlineData("External", true, false)]
    [InlineData("Assisted", true, false)]
    [InlineData("Bodyweight", false, false)]
    [InlineData("BodyweightLoadable", false, false)]
    [InlineData("Assisted", false, true)]
    [InlineData("External", false, true)]
    [InlineData("Heavy", false, false)]
    public void TheModeAgreesWithWhetherTheExerciseIsBodyweight(string mode, bool isBodyweight, bool valid)
    {
        var metadata = Body() with { IsBodyweight = isBodyweight, LoadMode = mode, RequiredEquipment = isBodyweight ? [] : ["barbell"] };
        var result = ExerciseMetadataValidator.Validate(metadata);
        Assert.Equal(valid, result.IsValid);
        if (!valid) Assert.Contains("loadMode", result.Errors.Keys);
    }

    [Fact]
    public async Task TheSeedStatesTheModeOfEveryBodyweightAndAssistedExercise()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "Trazo.Infrastructure", "Seeds"))) dir = dir.Parent;
        var seed = await ExerciseSeed.LoadAsync(Path.Combine(dir!.FullName, "src", "Trazo.Infrastructure", "Seeds"));
        var modes = seed.Entries.ToDictionary(e => e.Id, e => e.LoadMode);

        string[] loadable = ["glute-bridge", "single-leg-glute-bridge", "pull-up", "chin-ups", "bodyweight-squat", "bodyweight-reverse-lunge", "bodyweight-calf-raise", "step-ups"];
        foreach (var id in loadable) Assert.Equal("BodyweightLoadable", modes[id]);
        Assert.Equal("Assisted", modes["assisted-pull-ups"]);
        Assert.Equal("Bodyweight", modes["push-up"]);
        Assert.Equal("Bodyweight", modes["pistol-squat"]);
        Assert.Equal("Bodyweight", modes["parallel-bar-dips"]);

        foreach (var entry in seed.Entries.Where(e => e.IsBodyweight))
            Assert.Contains(entry.LoadMode, new[] { "Bodyweight", "BodyweightLoadable" });
        foreach (var entry in seed.Entries.Where(e => !e.IsBodyweight && e.Id != "assisted-pull-ups"))
            Assert.True(entry.LoadMode is null or "External", $"{entry.Id}: {entry.LoadMode}");
        Assert.Equal(8, modes.Values.Count(m => m == "BodyweightLoadable"));
        Assert.Equal(23, modes.Values.Count(m => m == "Bodyweight"));
    }

    // ---------------------------------------------------------------- bodyweight

    [Fact]
    public void ABodyweightExerciseProgressesByRepetitionsAndNeverGetsALoad()
    {
        var advice = Advise(TrainingLoadMode.Bodyweight, [Sets(null, 7), Sets(null, 8)]);

        Assert.Equal(nameof(TrainingExerciseProgressionAction.AddRepetitions), advice.Action);
        Assert.Null(advice.NextLoadKg);
        Assert.DoesNotContain("carga", advice.Explanation);
    }

    [Fact]
    public void AWeightTypedOnABodyweightExerciseIsNotTakenAsALoad()
    {
        // The body weight typed by mistake: 80 kg at the top of the range twice would otherwise ask for 82.5 kg.
        var advice = Advise(TrainingLoadMode.Bodyweight, [Sets(80, 10), Sets(80, 10)]);

        Assert.NotEqual(nameof(TrainingExerciseProgressionAction.IncreaseLoad), advice.Action);
        Assert.Equal(nameof(TrainingExerciseProgressionAction.AdvanceVariation), advice.Action);
        Assert.Null(advice.NextLoadKg);
    }

    [Fact]
    public void TheTopOfTheRangeIsConfirmedOnceBeforeMovingOn()
    {
        var first = Advise(TrainingLoadMode.Bodyweight, [Sets(null, 10)]);
        Assert.Equal(nameof(TrainingExerciseProgressionAction.ConfirmTopOfRange), first.Action);
        Assert.Null(first.NextLoadKg);

        var second = Advise(TrainingLoadMode.Bodyweight, [Sets(null, 10), Sets(null, 10)]);
        Assert.Equal(nameof(TrainingExerciseProgressionAction.AdvanceVariation), second.Action);
    }

    [Fact]
    public void ABodyweightExerciseThatFallsShortIsReviewedNotLightened()
    {
        var advice = Advise(TrainingLoadMode.Bodyweight, [Sets(null, 4), Sets(null, 4)]);

        Assert.Equal(nameof(TrainingExerciseProgressionAction.HoldAndReview), advice.Action);
        Assert.Null(advice.NextLoadKg);
    }

    // ---------------------------------------------------------------- bodyweight with an optional load

    [Fact]
    public void ALoadableExerciseWithoutLoadStartsAddingWeightAtTheTop()
    {
        var advice = Advise(TrainingLoadMode.BodyweightLoadable, [Sets(null, 10), Sets(0, 10)], loads: Plates);

        Assert.Equal(nameof(TrainingExerciseProgressionAction.IncreaseLoad), advice.Action);
        Assert.Equal(2.5m, advice.NextLoadKg);
    }

    [Fact]
    public void ALoadableExerciseWithoutLoadKeepsAddingRepetitionsBelowTheTop()
    {
        var advice = Advise(TrainingLoadMode.BodyweightLoadable, [Sets(null, 7), Sets(0, 8)]);

        Assert.Equal(nameof(TrainingExerciseProgressionAction.AddRepetitions), advice.Action);
        Assert.Null(advice.NextLoadKg);
    }

    [Fact]
    public void AnAddedLoadIsProgressedLikeAnyLoad()
    {
        var advice = Advise(TrainingLoadMode.BodyweightLoadable, [Sets(10, 10), Sets(10, 10)]);

        Assert.Equal(nameof(TrainingExerciseProgressionAction.IncreaseLoad), advice.Action);
        // A light load goes up by the engine's small step (1 kg), as for any exercise.
        Assert.Equal(11m, advice.NextLoadKg);
    }

    [Fact]
    public void ALoadableExerciseLoggedWithoutLoadNeverReportsATargetOfZero()
    {
        var advice = Advise(TrainingLoadMode.BodyweightLoadable, [Sets(0, 7), Sets(0, 8)]);

        Assert.Null(advice.NextLoadKg);
    }

    // ---------------------------------------------------------------- assisted

    [Fact]
    public void LessHelpIsProgressOnAnAssistedExercise()
    {
        var advice = Advise(TrainingLoadMode.Assisted, [Sets(40, 10), Sets(40, 10)]);

        Assert.Equal(nameof(TrainingExerciseProgressionAction.ReduceLoad), advice.Action);
        Assert.Equal(37.5m, advice.NextLoadKg);
    }

    [Fact]
    public void WithAlmostNoHelpLeftTheNextStepIsTheUnassistedExercise()
    {
        var advice = Advise(TrainingLoadMode.Assisted, [Sets(2.5m, 10), Sets(2.5m, 10)], loads: Plates);

        Assert.Equal(nameof(TrainingExerciseProgressionAction.AdvanceVariation), advice.Action);
        // No further reduction is suggested: the help the exercise was done with stays as the reference.
        Assert.Equal(2.5m, advice.NextLoadKg);
    }

    [Fact]
    public void AnAssistedExerciseThatFallsShortNeverAsksForMoreHelpOrLessByItself()
    {
        var advice = Advise(TrainingLoadMode.Assisted, [Sets(40, 4), Sets(40, 4)]);

        Assert.Equal(nameof(TrainingExerciseProgressionAction.HoldAndReview), advice.Action);
        Assert.Equal(40m, advice.NextLoadKg);
    }

    // ---------------------------------------------------------------- the words

    [Fact]
    public void EveryExplanationOfTheModesIsTranslatedIntoEveryLanguage()
    {
        var cases = new[]
        {
            Advise(TrainingLoadMode.Bodyweight, [Sets(null, 7), Sets(null, 8)]),
            Advise(TrainingLoadMode.Bodyweight, [Sets(null, 10)]),
            Advise(TrainingLoadMode.Bodyweight, [Sets(null, 10), Sets(null, 10)]),
            Advise(TrainingLoadMode.BodyweightLoadable, [Sets(null, 10), Sets(null, 10)]),
            Advise(TrainingLoadMode.Assisted, [Sets(40, 10), Sets(40, 10)]),
        };
        foreach (var advice in cases)
        {
            NewTextsInBothLanguagesTests.AssertEnglish(advice.Explanation, advice.Action);
            foreach (var language in Trazo.Application.Localization.ServerTranslations.Available)
            {
                var translated = Trazo.Application.Localization.Localizer.Translate(advice.Explanation, language)!;
                Assert.False(string.IsNullOrWhiteSpace(translated), $"{language}: {advice.Action}");
                Assert.NotEqual(advice.Explanation, translated);
            }
        }
    }

    // ---------------------------------------------------------------- external, as before

    [Fact]
    public void AnExternalLoadKeepsTheDoubleProgression()
    {
        var advice = Advise(TrainingLoadMode.External, [Sets(60, 10), Sets(60, 10)]);

        Assert.Equal(nameof(TrainingExerciseProgressionAction.IncreaseLoad), advice.Action);
        Assert.Equal(62.5m, advice.NextLoadKg);
    }
}
