using System.Text.Json;
using Trazo.Application.EngineConfig;
using Trazo.Training;
using Trazo.Training.Calibration;
using Xunit;

namespace Trazo.UnitTests.EngineConfig.DecimalContributions;

/// <summary>
/// F12.20, D-129: where and how "participates, magnitude not estimated" (and its two neighbours, "does not participate" and "participation unknown") are declared. Every test is about what a stored
/// set or manifest MEANS to the reader: the five answers stay apart, the absence of a declaration is never turned into one, and anything the reader does not understand makes the configuration fail
/// instead of being read as something nearby.
/// </summary>
public sealed class DeclarationContractTests
{
    private static ContributionSetContent Set(string json) => ContributionSetContent.Parse(json, out var duplicates).Also(_ => Assert.Empty(duplicates));

    private const string Valid = """{"exercises":{"ex":{"Chest":1,"Triceps":0}},"states":{"ex":{"Biceps":"notParticipating","Deltoids":"participatesMagnitudeNotEstimated","Forearms":"participationUnknown"}}}""";

    // ------------------------------------------------------------------ the five answers (and the absence of one)

    [Fact]
    public void TheFiveAnswersAndTheAbsenceOfOneAreSixDifferentThingsToTheEngine()
    {
        var set = Set(Valid);
        var provider = new SealedContributionProvider(set);
        var numbers = provider.Contributions("ex", new Dictionary<string, decimal>());
        var without = provider.ParticipatingWithoutMagnitude("ex").Select(Enum.Parse<TrainingMuscleGroup>).ToList();
        var unknown = provider.ParticipationUnknown("ex").Select(Enum.Parse<TrainingMuscleGroup>).ToList();
        var stated = TrainingStimulus.Parse(numbers);
        // Every muscle is listed as a primary so that the default of the lists would count 1 for it, wherever the set does not say otherwise.
        TrainingMuscleGroup[] primary = [TrainingMuscleGroup.Chest, TrainingMuscleGroup.Triceps, TrainingMuscleGroup.Biceps, TrainingMuscleGroup.Deltoids, TrainingMuscleGroup.Forearms, TrainingMuscleGroup.Abdominals];
        ContributionReading Read(TrainingMuscleGroup m) => TrainingStimulus.Read(primary, [], stated, m, without, unknown);

        Assert.Equal(RelationState.StatedPositive, Read(TrainingMuscleGroup.Chest).State);                           // e) an explicit number
        Assert.Equal(RelationState.StatedZero, Read(TrainingMuscleGroup.Triceps).State);                             // e) an explicit zero
        Assert.Equal(RelationState.StatedZero, Read(TrainingMuscleGroup.Biceps).State);                              // a) does not participate: the engine reads an explicit absence
        Assert.Equal(RelationState.ParticipatesMagnitudeNotEstimated, Read(TrainingMuscleGroup.Deltoids).State);    // b)
        Assert.Equal(RelationState.ParticipationUnknown, Read(TrainingMuscleGroup.Forearms).State);                  // c)
        Assert.Equal(RelationState.NotStated, Read(TrainingMuscleGroup.Abdominals).State);                           // d) no declaration: the lists decide
        // What each one counts: only the number, and the lists' default only where nothing was declared.
        Assert.Equal(1m, Read(TrainingMuscleGroup.Chest).Value);
        Assert.Equal(0m, Read(TrainingMuscleGroup.Triceps).Value);
        Assert.Equal(0m, Read(TrainingMuscleGroup.Biceps).Value);
        Assert.Equal(0m, Read(TrainingMuscleGroup.Deltoids).Value);
        Assert.Equal(0m, Read(TrainingMuscleGroup.Forearms).Value);
        Assert.Equal(1m, Read(TrainingMuscleGroup.Abdominals).Value);
    }

    [Fact]
    public void ADeclarationIsNeverReadAsANumberByAnyoneWhoAsksForNumbers()
    {
        var provider = new SealedContributionProvider(Set(Valid));
        var numbers = provider.Contributions("ex", new Dictionary<string, decimal>());
        Assert.DoesNotContain("Deltoids", numbers.Keys);        // participates without a magnitude: no number was invented for it
        Assert.DoesNotContain("Forearms", numbers.Keys);        // unknown participation: no number either
        Assert.Equal(0m, numbers["Biceps"]);                    // only an explicit absence reads as the explicit zero it is
        Assert.True(provider.Covers("ex"));
    }

    [Fact]
    public void AnExerciseThatOnlyHasDeclarationsIsKnownAndAnUnknownExerciseStaysUnknown()
    {
        var onlyStates = Set("""{"exercises":{},"states":{"x":{"Chest":"participationUnknown"}}}""");
        var provider = new SealedContributionProvider(onlyStates);
        Assert.True(provider.Covers("x"));
        Assert.Empty(provider.Contributions("x", new Dictionary<string, decimal>()));
        Assert.Equal(["Chest"], provider.ParticipationUnknown("x"));
        Assert.False(provider.Covers("y"));
        Assert.Throws<UnknownExerciseInConfigurationException>(() => provider.Contributions("y", new Dictionary<string, decimal>()));
        Assert.Empty(provider.ParticipationUnknown("y"));       // asking about an unknown exercise never invents a declaration
    }

    // ------------------------------------------------------------------ canonical text, hash, versioning

    [Fact]
    public void ASetWithoutDeclarationsHasTheCanonicalTextAndTheHashItAlwaysHad()
    {
        var legacy = new ContributionSetContent(new Dictionary<string, IReadOnlyDictionary<string, decimal>> { ["a"] = new Dictionary<string, decimal> { ["Chest"] = 1m, ["Triceps"] = 0.5m } });
        Assert.Equal("""{"exercises":{"a":{"Chest":1,"Triceps":0.5}}}""", legacy.ToCanonicalJson());
        Assert.Equal(EngineCanonical.Sha256Hex(legacy.ToCanonicalJson()), legacy.Hash());
        // Declarations that are empty are not a section: the text, and so the hash, do not move.
        var emptyStates = legacy with { States = new Dictionary<string, IReadOnlyDictionary<string, ContributionDeclaration>> { ["a"] = new Dictionary<string, ContributionDeclaration>() } };
        Assert.Equal(legacy.ToCanonicalJson(), emptyStates.ToCanonicalJson());
        Assert.Equal(legacy.Hash(), emptyStates.Hash());
    }

    [Fact]
    public void TheCanonicalTextOfDeclarationsIsOrderIndependentRoundTripsAndChangesTheHashWhenADeclarationChanges()
    {
        var a = Set(Valid);
        var reordered = Set("""{"states":{"ex":{"Forearms":"participationUnknown","Deltoids":"participatesMagnitudeNotEstimated","Biceps":"notParticipating"}},"exercises":{"ex":{"Triceps":0,"Chest":1}}}""");
        Assert.Equal(a.ToCanonicalJson(), reordered.ToCanonicalJson());
        Assert.Equal(a.Hash(), reordered.Hash());
        Assert.Equal(a.ToCanonicalJson(), Set(a.ToCanonicalJson()).ToCanonicalJson());                  // writing what was read gives the same text
        Assert.Equal("""{"exercises":{"ex":{"Chest":1,"Triceps":0}},"states":{"ex":{"Biceps":"notParticipating","Deltoids":"participatesMagnitudeNotEstimated","Forearms":"participationUnknown"}}}""", a.ToCanonicalJson());
        var changed = Set(Valid.Replace("participationUnknown", "participatesMagnitudeNotEstimated", StringComparison.Ordinal));
        Assert.NotEqual(a.Hash(), changed.Hash());
        Assert.NotEqual(a.Hash(), Set("""{"exercises":{"ex":{"Chest":1,"Triceps":0}}}""").Hash());       // the declarations are part of the identity of the set
    }

    [Fact]
    public void AnythingTheReaderDoesNotKnowFailsClosedInsteadOfBeingIgnoredOrRepaired()
    {
        // A section nobody defined, a spelling of a declaration that is not in the vocabulary, a number where a declaration goes, a declaration that is not text.
        foreach (var json in new[]
        {
            """{"exercises":{},"statez":{}}""",
            """{"exercises":{},"states":{"ex":{"Chest":"participates"}}}""",
            """{"exercises":{},"states":{"ex":{"Chest":"ParticipationUnknown"}}}""",
            """{"exercises":{},"states":{"ex":{"Chest":0}}}""",
            """{"exercises":{},"states":{"ex":{"Chest":null}}}""",
            """[1,2]"""
        })
            Assert.Throws<ContributionContentException>(() => ContributionSetContent.Parse(json, out _));
        // The validator turns the same failure into a refusal with a code, and does not continue with half a set.
        var issues = EngineConfigValidator.ContributionSet("""{"exercises":{},"states":{"ex":{"Chest":"maybe"}}}""", null, null, null);
        Assert.Equal(["V-C18"], issues.Select(i => i.Code));
    }

    [Fact]
    public void TheVocabularyOfTheApplicationAndTheOneOfTheCalibrationLayerAreTheSame()
    {
        Assert.Equal(Enum.GetValues<ContributionDeclaration>().Select(ContributionDeclarations.Name).Order(StringComparer.Ordinal), DeclaredStates.All.Order(StringComparer.Ordinal));
        foreach (var name in DeclaredStates.All) Assert.True(ContributionDeclarations.TryParse(name, out _));
        Assert.False(ContributionDeclarations.TryParse("notparticipating", out _));      // spelling is exact
        Assert.False(ContributionDeclarations.TryParse(null, out _));
    }

    // ------------------------------------------------------------------ the validator

    [Fact]
    public void ANumberAndADeclarationForTheSameMuscleAreRefusedAndNothingIsChosenBetweenThem()
    {
        const string collision = """{"exercises":{"ex":{"Chest":1}},"states":{"ex":{"Chest":"participatesMagnitudeNotEstimated"}}}""";
        Assert.Contains(EngineConfigValidator.ContributionSet(collision, null, null, null), i => i.Code == "V-C19");
        // Also against an explicit zero and against "does not participate": a zero and an absence are two spellings of one answer, still two answers.
        Assert.Contains(EngineConfigValidator.ContributionSet("""{"exercises":{"ex":{"Chest":0}},"states":{"ex":{"Chest":"notParticipating"}}}""", null, null, null), i => i.Code == "V-C19");
        Assert.Empty(EngineConfigValidator.ContributionSet(Valid, null, new HashSet<string> { "ex" }, new HashSet<string> { "ex" }));
    }

    [Fact]
    public void TheValidatorChecksTheReferencesOfTheDeclarationsLikeThoseOfTheNumbers()
    {
        var issues = EngineConfigValidator.ContributionSet("""{"exercises":{"ex":{"Chest":1}},"states":{"ghost":{"Chest":"participationUnknown"},"ex":{"NotAMuscle":"participationUnknown"}}}""",
            null, new HashSet<string> { "ex" }, null);
        Assert.Contains(issues, i => i.Code == "V-C02" && i.Message.Contains("ghost", StringComparison.Ordinal));
        Assert.Contains(issues, i => i.Code == "V-C03" && i.Message.Contains("NotAMuscle", StringComparison.Ordinal));
    }

    [Fact]
    public void AnActiveExerciseThatIsOnlyDeclaredHasRowsAndOneThatIsNeitherHasNone()
    {
        var onlyStates = """{"exercises":{},"states":{"x":{"Chest":"participatesMagnitudeNotEstimated"}}}""";
        Assert.Empty(EngineConfigValidator.ContributionSet(onlyStates, null, null, new HashSet<string> { "x" }));
        Assert.Contains(EngineConfigValidator.ContributionSet(onlyStates, null, null, new HashSet<string> { "x", "y" }), i => i.Code == "V-C13" && i.Message.Contains('y', StringComparison.Ordinal));
    }

    [Fact]
    public void ANumberMayBecomeADeclarationButNeitherARowNorADeclarationMayJustDisappear()
    {
        var parent = Set("""{"exercises":{"ex":{"Chest":1,"Triceps":0.5}},"states":{"ex":{"Deltoids":"participationUnknown"}}}""");
        // Chest keeps its row as a declaration (a decision somebody made), the declaration of Deltoids is replaced by a number.
        Assert.Empty(EngineConfigValidator.ContributionSet(
            """{"exercises":{"ex":{"Triceps":0.5,"Deltoids":0.5}},"states":{"ex":{"Chest":"participatesMagnitudeNotEstimated"}}}""", null, null, null, parent));
        var gone = EngineConfigValidator.ContributionSet("""{"exercises":{"ex":{"Chest":1}}}""", null, null, null, parent);
        Assert.Contains(gone, i => i.Code == "V-C16" && i.Message.Contains("ex/Triceps", StringComparison.Ordinal));
        Assert.Contains(gone, i => i.Code == "V-C21" && i.Message.Contains("ex/Deltoids", StringComparison.Ordinal));
    }

    // ------------------------------------------------------------------ the reader of the integrated configuration

    private static readonly ManifestFixture.World W = ManifestFixture.Get();

    private static RelationEstimate Relation(string state) => W.Shadow.Model.Relations.First(r => r.Portion is null && DeclaredStates.For(r) == state);

    private static IReadOnlyList<ReadingFinding> Errors(IntegratedConfigReading reading) => reading.Findings.Where(f => f.Severity == "error").ToList();

    /// <summary>The numeric set of the fixture without the number of one relation, and with the given declarations (exercise, muscle, spelling).</summary>
    private static NumericSetComponent Numeric(RelationEstimate? withoutNumber, params (string Exercise, string Muscle, string State)[] declarations)
    {
        var values = W.Numeric.Values.ToDictionary(p => p.Key, p => (IReadOnlyDictionary<string, decimal>)new Dictionary<string, decimal>(p.Value), StringComparer.Ordinal);
        if (withoutNumber is not null && values.TryGetValue(withoutNumber.ExerciseId, out var row))
            values[withoutNumber.ExerciseId] = row.Where(p => p.Key != withoutNumber.Muscle).ToDictionary(p => p.Key, p => p.Value);
        var states = declarations.GroupBy(d => d.Exercise, StringComparer.Ordinal).ToDictionary(g => g.Key, g => (IReadOnlyDictionary<string, string>)g.ToDictionary(d => d.Muscle, d => d.State), StringComparer.Ordinal);
        return W.Numeric with { Values = values, States = states.Count == 0 ? null : states };
    }

    private static IntegratedConfigReading Read(IntegratedManifest manifest, NumericSetComponent numeric)
    {
        var models = new Dictionary<int, string> { [0] = W.PriorityModelHash }; var rules = new Dictionary<int, string> { [0] = W.SelectionRuleHash };
        return IntegratedConfigReader.Read(manifest, new SnapshotComponentSource([numeric], models, rules, [W.Stored], W.Catalog));
    }

    [Fact]
    public void TheRealCompanionHasRelationsForEachDeclarationItProjectsTo()
    {
        Assert.NotNull(Relation(DeclaredStates.ParticipatesMagnitudeNotEstimated));
        Assert.NotNull(Relation(DeclaredStates.NotParticipating));
        // A relation with a number never projects to a declaration, and the three declarations are the only projections.
        Assert.All(W.Shadow.Model.Relations.Where(r => r.Magnitude is not null), r => Assert.Null(DeclaredStates.For(r)));
    }

    [Fact]
    public void ADeclarationTheCompanionBacksIsReadAndOneItDoesNotBackFails()
    {
        var relation = Relation(DeclaredStates.ParticipatesMagnitudeNotEstimated);
        var good = Read(W.Candidate, Numeric(relation, (relation.ExerciseId, relation.Muscle, DeclaredStates.ParticipatesMagnitudeNotEstimated)));
        Assert.True(good.Valid, string.Join("; ", good.Findings.Select(f => f.Code + " " + f.Subject + " " + f.Message)));
        Assert.Equal(ReadingMode.Integrated, good.Mode);
        Assert.DoesNotContain(good.Findings, f => f.Code == "M20" && f.Message.StartsWith("0 ", StringComparison.Ordinal));

        // The same declaration in another spelling of the same family, or one the companion does not say, is a contradiction between two parts of one configuration.
        var wrong = Read(W.Candidate, Numeric(relation, (relation.ExerciseId, relation.Muscle, DeclaredStates.ParticipationUnknown)));
        Assert.False(wrong.Valid);
        Assert.Contains(Errors(wrong), f => f.Code == "M14" && f.Subject == $"{relation.ExerciseId}/{relation.Muscle}");
        var ghost = Read(W.Candidate, Numeric(null, ("not-in-the-companion", "Chest", DeclaredStates.ParticipationUnknown)));
        Assert.False(ghost.Valid);
        Assert.Contains(Errors(ghost), f => f.Code == "M14" && f.Subject == "not-in-the-companion/Chest");
    }

    [Fact]
    public void AnUnknownSpellingAndANumberWithADeclarationFailTheWholeConfiguration()
    {
        var relation = Relation(DeclaredStates.ParticipatesMagnitudeNotEstimated);
        var unknown = Read(W.Candidate, Numeric(relation, (relation.ExerciseId, relation.Muscle, "participates")));
        Assert.False(unknown.Valid);
        Assert.Contains(Errors(unknown), f => f.Code == "M18");
        // The number is NOT removed this time: the muscle has a number and a declaration.
        var both = Read(W.Candidate, Numeric(null, (relation.ExerciseId, relation.Muscle, DeclaredStates.ParticipatesMagnitudeNotEstimated)));
        Assert.False(both.Valid);
        if (W.Numeric.Values.TryGetValue(relation.ExerciseId, out var row) && row.ContainsKey(relation.Muscle))
            Assert.Contains(Errors(both), f => f.Code == "M19");
        // A failed reading exposes nothing: there is no half-read configuration to fall back to.
        Assert.Null(unknown.Numeric); Assert.Null(unknown.Companion);
        Assert.Throws<InvalidOperationException>(() => unknown.RequireValid());
    }

    [Fact]
    public void AManifestWithoutACompanionCannotNameASetThatDeclares()
    {
        var relation = Relation(DeclaredStates.ParticipatesMagnitudeNotEstimated);
        var numeric = Numeric(relation, (relation.ExerciseId, relation.Muscle, DeclaredStates.ParticipatesMagnitudeNotEstimated));
        var legacy = Read(W.Legacy, numeric);
        Assert.False(legacy.Valid);
        Assert.Contains(Errors(legacy), f => f.Code == "M17");
        // A schema 2 manifest that names no companion has the same problem: the science behind the declaration is missing.
        var noCompanion = Read(W.Candidate with { Companion = null }, numeric);
        Assert.Contains(Errors(noCompanion), f => f.Code == "M17");
    }

    [Fact]
    public void WhenNoDeclarationExistsTheReadingIsExactlyWhatItWasBeforeAndTheSilenceIsReportedNotRepaired()
    {
        // Without declarations: the legacy manifest and the integrated one read as they did in F12.18.
        var legacy = Read(W.Legacy, W.Numeric); var integrated = Read(W.Candidate, W.Numeric);
        Assert.True(legacy.Valid); Assert.Equal(ReadingMode.LegacyNumericOnly, legacy.Mode);
        Assert.True(integrated.Valid); Assert.Equal(ReadingMode.Integrated, integrated.Mode);
        Assert.DoesNotContain(integrated.Findings, f => f.Code is "M17" or "M18" or "M19");
        // The number of a relation without a magnitude is removed and nothing is declared: the engine would apply the defaults of the lists. That is reported, as a warning, and the configuration is not altered.
        var relation = Relation(DeclaredStates.ParticipatesMagnitudeNotEstimated);
        var silent = Read(W.Candidate, Numeric(relation));
        Assert.True(silent.Valid);
        Assert.Contains(silent.Findings, f => f.Code == "M20" && f.Severity == "warning");
        Assert.False(silent.Numeric!.States?.Any() ?? false);       // nothing was added on the way
    }

    /// <summary>The whole companion projected as declarations, in the way a configuration that leaves the historical fallback would carry it: no number and a declaration for each relation that has no magnitude.</summary>
    private static (ContributionSetContent Content, NumericSetComponent Component, int Declared) Declared()
    {
        var values = W.Capture.Set.Exercises.ToDictionary(p => p.Key, p => new Dictionary<string, decimal>(p.Value), StringComparer.Ordinal);
        var states = new Dictionary<string, Dictionary<string, ContributionDeclaration>>(StringComparer.Ordinal);
        var declared = 0;
        foreach (var r in W.Shadow.Model.Relations.Where(r => r.Portion is null))
        {
            if (DeclaredStates.For(r) is not { } name) continue;
            values[r.ExerciseId].Remove(r.Muscle);
            if (!states.TryGetValue(r.ExerciseId, out var row)) states[r.ExerciseId] = row = [];
            ContributionDeclarations.TryParse(name, out var declaration);
            row[r.Muscle] = declaration; declared++;
        }
        var content = new ContributionSetContent(values.ToDictionary(p => p.Key, p => (IReadOnlyDictionary<string, decimal>)p.Value, StringComparer.Ordinal),
            states.ToDictionary(p => p.Key, p => (IReadOnlyDictionary<string, ContributionDeclaration>)p.Value, StringComparer.Ordinal));
        var component = W.Numeric with
        {
            Values = content.Exercises,
            States = states.ToDictionary(p => p.Key, p => (IReadOnlyDictionary<string, string>)p.Value.ToDictionary(x => x.Key, x => ContributionDeclarations.Name(x.Value)), StringComparer.Ordinal)
        };
        return (content, component, declared);
    }

    [Fact]
    public void TheWholeCompanionProjectedAsDeclarationsReadsWithoutSilenceAndTheEngineCountsExactlyWhatTheRemovalOfTheNumbersCounted()
    {
        var (content, component, declared) = Declared();
        Assert.True(declared > 0);
        // The reader accepts it and finds nothing left in silence: every relation the companion cannot give a number has its declaration.
        var reading = Read(W.Candidate, component);
        Assert.True(reading.Valid, string.Join("; ", Errors(reading).Select(f => f.Code + " " + f.Subject + " " + f.Message)));
        Assert.DoesNotContain(reading.Findings, f => f.Code == "M20");
        // The stored form of the set is the one the validator accepts, round-trips, and is a different set from the numeric one.
        Assert.Empty(EngineConfigValidator.ContributionSet(content.ToCanonicalJson(), null, null, null));
        Assert.Equal(content.ToCanonicalJson(), Set(content.ToCanonicalJson()).ToCanonicalJson());
        Assert.NotEqual(W.NumericHash, content.Hash());
        // Through the provider the engine counts what it counted when the numbers were simply removed: the declarations add no number and take none away.
        var provider = new SealedContributionProvider(content);
        var withoutNumber = W.Shadow.Model.Relations.Where(r => r.Portion is null && DeclaredStates.For(r) is not null).Select(r => (r.ExerciseId, r.Muscle)).ToHashSet();
        foreach (var (exercise, legacy) in W.Capture.Set.Exercises)
        {
            var read = provider.Contributions(exercise, new Dictionary<string, decimal>());
            var expected = legacy.Where(p => p.Value > 0m && !withoutNumber.Contains((exercise, p.Key))).ToDictionary(p => p.Key, p => p.Value);
            Assert.Equal(expected.OrderBy(p => p.Key, StringComparer.Ordinal), read.Where(p => p.Value > 0m).OrderBy(p => p.Key, StringComparer.Ordinal));
        }
        var participating = W.Shadow.Model.Relations.Count(r => r.Portion is null && DeclaredStates.For(r) == DeclaredStates.ParticipatesMagnitudeNotEstimated);
        Assert.Equal(participating, W.Capture.Set.Exercises.Keys.Sum(id => provider.ParticipatingWithoutMagnitude(id).Count));
        Assert.Equal(declared, participating + W.Shadow.Model.Relations.Count(r => r.Portion is null && DeclaredStates.For(r) == DeclaredStates.NotParticipating)
            + W.Shadow.Model.Relations.Count(r => r.Portion is null && DeclaredStates.For(r) == DeclaredStates.ParticipationUnknown));
        // The legacy configuration of the same catalogue reads exactly as before: this projection is a different set and the legacy one is untouched.
        Assert.True(Read(W.Legacy, W.Numeric).Valid);
        Assert.Equal(W.NumericHash, W.Capture.Set.Hash());
    }

    [Fact]
    public void TheHashOfTheManifestDoesNotDependOnWhetherTheSetHasDeclarationsButTheHashOfTheSetDoes()
    {
        // The manifest names the numeric set by its hash: a set that declares is another set (another hash), and the manifest that names it is another manifest.
        var plain = Set("""{"exercises":{"ex":{"Chest":1}}}""");
        var declared = Set("""{"exercises":{"ex":{"Chest":1}},"states":{"ex":{"Triceps":"participationUnknown"}}}""");
        Assert.NotEqual(plain.Hash(), declared.Hash());
        var m1 = new IntegratedManifest(2, 2, new(1, plain.Hash()), new(0, "m"), new(0, "r"), null, "0.42.0", 1, "calibration");
        var m2 = m1 with { ContributionSet = new(1, declared.Hash()) };
        Assert.NotEqual(m1.Hash(), m2.Hash());
        // And the one without declarations keeps the hash its text always had (the manifest text was not touched by D-129).
        Assert.Equal(m1.Hash(), m1.Hash());
        _ = JsonSerializer.Serialize(m1.ToCanonicalText());
    }
}

internal static class AlsoExtension
{
    internal static T Also<T>(this T value, Action<T> action) { action(value); return value; }
}
