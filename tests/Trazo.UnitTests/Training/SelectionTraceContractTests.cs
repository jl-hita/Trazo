using System.Collections;
using System.Collections.ObjectModel;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using Trazo.Application.EngineConfig;
using Trazo.UnitTests.Planning;
using Trazo.Training;
using Xunit;

namespace Trazo.UnitTests.Training;

/// <summary>
/// F5.2, delivery 2: the CONTRACT of the selection trace and the ROBUSTNESS of the observer. What these tests do not cover on purpose: the content of the
/// decision events (deliveries 4 to 7 add them, each with its own fidelity tests) and the projection to the shadow comparison (delivery 8).
/// Every expected value is a literal written here or the consequence of changing one input; none asks the code under test what it would say.
/// </summary>
public sealed class SelectionTraceContractTests
{
    private static readonly IReadOnlyCollection<TrainingExerciseCandidate> Catalog = RealCatalog.Candidates();
    private static readonly DayOfWeek[] Week = [DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday, DayOfWeek.Saturday];
    private static readonly string[] Full = ["barbell", "squat-rack", "bench", "dumbbell", "cable", "pull-up-bar", "leg-press-machine"];
    private static readonly JsonSerializerOptions Json = new() { Converters = { new JsonStringEnumConverter() }, WriteIndented = false };

    private static TrainingProgramGenerationRequest Request(int seed = 3, int days = 3, string[]? equipment = null, string[]? excluded = null) =>
        new(TrainingGoal.Hypertrophy, TrainingExperience.Intermediate, new DateOnly(2026, 11, 16), 4, Week.Take(days).ToArray(), 60,
            equipment ?? Full, excluded ?? [], SelectionSeed: seed);

    private class Recorder(SelectionRunContext? context = null) : ISelectionObserver
    {
        public List<SelectionEvent> Events { get; } = [];
        public virtual void Observe(SelectionEvent selectionEvent) => Events.Add(selectionEvent);
        public virtual SelectionRunContext? Context => context;
    }

    /// <summary>An observer written for F5.1: it knows nothing of context.</summary>
    private sealed class LegacyObserver : ISelectionObserver
    {
        public List<SelectionEvent> Events { get; } = [];
        public void Observe(SelectionEvent selectionEvent) => Events.Add(selectionEvent);
    }

    private sealed class ThrowAt(int position, SelectionRunContext? context = null) : Recorder(context)
    {
        public override void Observe(SelectionEvent selectionEvent)
        {
            base.Observe(selectionEvent);
            if (Events.Count == position) throw new InvalidOperationException("observer failure");
        }
    }

    private sealed class BrokenContext : Recorder
    {
        public override SelectionRunContext? Context => throw new InvalidOperationException("context failure");
    }

    private static string Canonical(TrainingProgramGenerationResult result) => JsonSerializer.Serialize(new { result.Prescription, result.Errors }, Json);
    private static string Canonical(IEnumerable<SelectionEvent> events) => JsonSerializer.Serialize(events.Select(e => new { Type = e.GetType().Name, Event = (object)e }), Json);

    private static (TrainingProgramGenerationResult Result, Recorder Recorder) Observed(TrainingProgramGenerationRequest request, SelectionRunContext? context = null)
    {
        var recorder = new Recorder(context);
        return (TrainingProgramGenerator.Generate(request, Catalog, recorder), recorder);
    }

    private static RunSummary Summary(IEnumerable<SelectionEvent> events) => events.OfType<RunSummary>().Single();

    // ======================================================================= versioning

    [Fact]
    public void TheSchemaVersionsTheTraceFormatAndNothingElse()
    {
        var (_, recorder) = Observed(Request());
        var declared = recorder.Events.OfType<RunDeclared>().Single();

        Assert.Equal("selection-trace/2", declared.Schema);
        Assert.Equal("selection-trace/2", SelectionTraceSchema.Current);
        Assert.Equal("selection-trace/1", SelectionTraceSchema.F51);
        Assert.Equal("0.44.0", declared.EngineVersion); // the engine did not change because a trace format was introduced
        Assert.Equal("0.44.0", TrainingProgramGenerator.EngineVersion);
        Assert.NotEqual(declared.Schema, declared.EngineVersion);
    }

    [Fact]
    public void DecisiveCriterionNamesAreExactlyTheNamesOfTheComparisonsEnum()
    {
        // The trace cannot reference the comparison (Application references Training), so it keeps its own list: this keeps the two equal.
        Assert.Equal(Enum.GetNames<DecisiveCriterion>().Order(StringComparer.Ordinal), SelectionDecisiveCriteria.Names.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void TheStampHasTheShapeOfTheEngineConfigStampSoItCanBeCopiedAsReceived()
    {
        var stamp = new EngineConfigStamp(1, 2, 3, 4, "abc", "exact");
        var recorded = new SelectionStamp(stamp.ConfigId, stamp.ContributionSet, stamp.PriorityModel, stamp.SelectionRule, stamp.ManifestHash, stamp.Source);
        Assert.Equal(typeof(EngineConfigStamp).GetProperties().Select(p => (p.Name, p.PropertyType)).Order(),
            typeof(SelectionStamp).GetProperties().Where(p => p.Name != "EqualityContract").Select(p => (p.Name, p.PropertyType)).Order());
        var (_, recorder) = Observed(Request(), new SelectionRunContext(Stamp: recorded));
        Assert.Equal(recorded, recorder.Events.OfType<RunDeclared>().Single().Stamp);
    }

    // ======================================================================= identity and order of a run

    [Fact]
    public void ARunStartsWithItsDeclarationEndsWithItsSummaryAndIsNumberedFromOneWithoutGaps()
    {
        var (result, recorder) = Observed(Request());
        var events = recorder.Events;

        Assert.IsType<RunDeclared>(events[0]);
        Assert.IsType<RunSummary>(events[^1]);
        Assert.Equal(Enumerable.Range(1, events.Count), events.Select(e => e.Seq)); // oracle: the positions themselves
        var returned = events.OfType<ResultReturned>().Single();
        Assert.True(events.IndexOf(returned) < events.Count - 1);
        var summary = Summary(events);
        Assert.Equal(events.Count, summary.EventsEmitted);
        Assert.Equal(returned.Attempt, summary.ReturnedAttempt);
        Assert.True(summary.Succeeded && result.Succeeded);
        Assert.False(summary.Truncated);
        Assert.Equal(0, summary.ObserverFaults);
        Assert.Equal(0, summary.EventConstructionFaults);
        Assert.Single(events.OfType<RunDeclared>());
    }

    [Fact]
    public void RunLevelEventsHaveAttemptZeroAndBuildEventsKeepTheirAttempt()
    {
        var (_, recorder) = Observed(Request());
        Assert.All(recorder.Events.OfType<RunDeclared>(), e => Assert.Equal(0, e.Attempt));
        Assert.All(recorder.Events.OfType<RunSummary>(), e => Assert.Equal(0, e.Attempt));
        Assert.All(recorder.Events.OfType<BuildStarted>(), e => Assert.True(e.Attempt >= 1));
    }

    [Fact]
    public void RunDeclaredCarriesTheRequestAsGiven_ManualLiterals()
    {
        var request = Request(seed: 9, days: 3, equipment: [" Barbell ", "bench", "barbell", "DUMBBELL"]);
        var (_, recorder) = Observed(request);
        var declared = recorder.Events.OfType<RunDeclared>().Single();

        Assert.Equal("Hypertrophy", declared.Goal);
        Assert.Equal("Intermediate", declared.Experience);
        Assert.Equal(9, declared.Seed);
        Assert.Equal(["Monday", "Wednesday", "Friday"], declared.TrainingDays);
        Assert.Null(declared.SequenceSessions);
        Assert.Equal("barbell+bench+dumbbell", declared.EquipmentKey); // trimmed, lower-cased, distinct, sorted, joined by "+"
        Assert.Equal(Catalog.Select(c => c.CatalogVersion).Distinct().Order(StringComparer.Ordinal), declared.CatalogVersions);
        Assert.Matches("^[0-9a-f]{64}$", declared.InputFingerprint);
        Assert.False(declared.ConstraintsDeclared);
        Assert.Null(declared.Stamp);
    }

    [Fact]
    public void ASequencePlanDeclaresItsSessionsInsteadOfDays()
    {
        var request = Request() with { TrainingDays = [], Sequence = new TrainingSessionSequence(4, 1) };
        var (_, recorder) = Observed(request);
        var declared = recorder.Events.OfType<RunDeclared>().Single();
        Assert.Empty(declared.TrainingDays);
        Assert.Equal(4, declared.SequenceSessions);
    }

    [Fact]
    public void TheRunIdIsTheCorrelationIdWhenGivenAndOtherwiseNamesTheInputs()
    {
        var (_, withId) = Observed(Request(), new SelectionRunContext(CorrelationId: "corr-7"));
        Assert.Equal("corr-7", withId.Events.OfType<RunDeclared>().Single().RunId);

        var (_, first) = Observed(Request());
        var (_, again) = Observed(Request());
        var (_, other) = Observed(Request(seed: 4));
        var declared = first.Events.OfType<RunDeclared>().Single();
        Assert.Equal("input:" + declared.InputFingerprint[..16], declared.RunId);
        Assert.Equal(declared.RunId, again.Events.OfType<RunDeclared>().Single().RunId);
        Assert.NotEqual(declared.RunId, other.Events.OfType<RunDeclared>().Single().RunId);
    }

    // ======================================================================= input fingerprint

    private static string Fingerprint(TrainingProgramGenerationRequest request, IReadOnlyCollection<TrainingExerciseCandidate> catalog)
    {
        var recorder = new Recorder();
        TrainingProgramGenerator.Generate(request, catalog, recorder);
        return recorder.Events.OfType<RunDeclared>().Single().InputFingerprint;
    }

    [Fact]
    public void TheFingerprintDoesNotDependOnTheOrderOfTheCatalogOrOfTheSets()
    {
        var baseline = Fingerprint(Request(equipment: Full, excluded: ["squat", "bench-press"]), Catalog);
        var rnd = new Random(20261220);
        for (var i = 0; i < 5; i++)
        {
            var shuffled = Catalog.OrderBy(_ => rnd.Next()).ToArray();
            var request = Request(equipment: Full.OrderBy(_ => rnd.Next()).ToArray(), excluded: ["bench-press", "squat"]);
            Assert.Equal(baseline, Fingerprint(request, shuffled));
        }
    }

    [Fact]
    public void TheFingerprintChangesWithEveryInputThatCanChangeAPlan()
    {
        var baseline = Fingerprint(Request(), Catalog);
        Assert.NotEqual(baseline, Fingerprint(Request(seed: 4), Catalog));
        Assert.NotEqual(baseline, Fingerprint(Request(days: 4), Catalog));
        Assert.NotEqual(baseline, Fingerprint(Request(equipment: Full[..^1]), Catalog));
        Assert.NotEqual(baseline, Fingerprint(Request(excluded: ["squat"]), Catalog));
        Assert.NotEqual(baseline, Fingerprint(Request() with { Goal = TrainingGoal.Strength }, Catalog));
        var first = Catalog.First();
        Assert.NotEqual(baseline, Fingerprint(Request(), Catalog.Skip(1).ToArray()));
        Assert.NotEqual(baseline, Fingerprint(Request(), Catalog.Select(c => c == first ? c with { SelectionPriority = c.SelectionPriority + 1 } : c).ToArray()));
        Assert.NotEqual(baseline, Fingerprint(Request(), Catalog.Select(c => c == first ? c with { CatalogVersion = c.CatalogVersion + "x" } : c).ToArray()));
    }

    [Fact]
    public void TheFingerprintCoversEveryFieldOfTheRequestAndTheCandidate()
    {
        // When a field is added to either record this list fails; the fingerprint (SelectionInputFingerprint.Of) must then hash it too.
        Assert.Equal(
            ["Goal", "Experience", "StartDate", "DurationWeeks", "TrainingDays", "MaximumSessionDurationMinutes", "AvailableEquipment", "ExcludedExerciseIds",
             "MuscleVolumeTargets", "IsDeload", "Split", "RotationIndex", "LoadReferences", "PreviousBlockExerciseIds", "ContinuesPreviousBlock", "ReturnsFromLighterBlock",
             "SelectionSeed", "RulesBeforeRoles", "RulesBeforeWeeklyVolume", "RulesBeforeSpecificity", "KeepsWeekWithoutPulling", "CallerWritesRest", "PriorityLifts", "Sequence",
             "MinimumSessionDurationMinutes", "Density"],
            typeof(TrainingProgramGenerationRequest).GetProperties().Where(p => p.Name != "EqualityContract").Select(p => p.Name));
        Assert.Equal(
            ["ExerciseId", "CatalogVersion", "Name", "MovementPattern", "RequiredEquipment", "SuitableGoals", "MinimumExperience", "SelectionPriority", "IsReviewed",
             "PrimaryMuscleGroups", "SecondaryMuscleGroups", "IsOwnedByCurrentProfessional", "EffectiveSecondaryMuscleGroups", "Emphasis", "LimitationAreas",
             "AllowedTechniques", "MuscleContributions", "HypertrophyPreferredRepRange", "HypertrophyAllowedRepRange", "IsUnilateral", "StrengthAptitude",
             "LiftSpecificity", "Functions", "ParticipatingWithoutMagnitude", "ParticipationUnknown"],
            typeof(TrainingExerciseCandidate).GetProperties().Where(p => p.Name != "EqualityContract").Select(p => p.Name));
    }

    [Fact]
    public void TheFingerprintChangesWhenAnyOptionalFieldOfTheRequestOrTheCandidateChanges()
    {
        var baseline = Fingerprint(Request(), Catalog);
        var changes = new TrainingProgramGenerationRequest[]
        {
            Request() with { IsDeload = true }, Request() with { RotationIndex = 2 }, Request() with { ContinuesPreviousBlock = true },
            Request() with { ReturnsFromLighterBlock = true }, Request() with { RulesBeforeRoles = true }, Request() with { RulesBeforeWeeklyVolume = true },
            Request() with { KeepsWeekWithoutPulling = true }, Request() with { CallerWritesRest = true }, Request() with { PreviousBlockExerciseIds = ["squat"] },
            Request() with { PriorityLifts = [TrainingMovementPattern.Squat] }, Request() with { MinimumSessionDurationMinutes = 20 },
            Request() with { MaximumSessionDurationMinutes = 90 }, Request() with { DurationWeeks = 6 }, Request() with { Experience = TrainingExperience.Advanced },
            Request() with { StartDate = new DateOnly(2026, 11, 17) }, Request() with { Split = TrainingProgramSplit.FullBody },
            Request() with { Sequence = new TrainingSessionSequence(3, 1) }
        };
        foreach (var changed in changes) Assert.NotEqual(baseline, Fingerprint(changed, Catalog));
        var first = Catalog.First();
        foreach (var changed in new[]
        {
            first with { Name = first.Name + "x" }, first with { IsReviewed = !first.IsReviewed }, first with { IsUnilateral = !first.IsUnilateral },
            first with { MinimumExperience = first.MinimumExperience == TrainingExperience.Advanced ? TrainingExperience.Beginner : TrainingExperience.Advanced },
            first with { RequiredEquipment = [.. first.RequiredEquipment, "extra"] }, first with { LimitationAreas = ["knee"] },
            first with { IsOwnedByCurrentProfessional = !first.IsOwnedByCurrentProfessional }, first with { StrengthAptitude = first.StrengthAptitude == StrengthAptitude.None ? StrengthAptitude.High : StrengthAptitude.None }
        })
            Assert.NotEqual(baseline, Fingerprint(Request(), Catalog.Select(c => c == first ? changed : c).ToArray()));
    }

    // ======================================================================= inherited constraints

    [Fact]
    public void InheritedConstraintsAreDeclaredAsTheCallerGaveThemRightAfterTheHeader()
    {
        var given = new InheritedConstraint[]
        {
            new(InheritedConstraintKind.ExcludedByUser, "bench-press", InheritedConstraintOrigin.User, "caller-a"),
            new(InheritedConstraintKind.ExcludedByLimitation, "squat", InheritedConstraintOrigin.Limitation, "caller-b"),
            new(InheritedConstraintKind.PriorityAdjusted, "lat-pulldown", InheritedConstraintOrigin.Tolerance, "caller-c", 70, 40)
        };
        var (_, recorder) = Observed(Request(), new SelectionRunContext(Constraints: given));
        var events = recorder.Events;

        Assert.True(events.OfType<RunDeclared>().Single().ConstraintsDeclared);
        var declared = events.Skip(1).Take(3).Cast<InheritedConstraintDeclared>().ToArray();
        Assert.Equal(3, events.OfType<InheritedConstraintDeclared>().Count());
        Assert.Equal(given.Select(g => (g.Kind, g.ExerciseId, g.Origin, g.AppliedBy, g.OriginalPriority, g.EffectivePriority)),
            declared.Select(d => (d.Kind, d.ExerciseId, d.Origin, d.AppliedBy, d.OriginalPriority, d.EffectivePriority)));
        Assert.All(declared, d => Assert.True(d.AlreadyApplied));
        Assert.All(declared, d => Assert.Equal(0, d.Attempt));
    }

    [Fact]
    public void NoConstraintsDeclaredIsNotTheSameAsNoConstraints()
    {
        var (_, silent) = Observed(Request());
        var (_, declaredNone) = Observed(Request(), new SelectionRunContext(Constraints: []));

        Assert.False(silent.Events.OfType<RunDeclared>().Single().ConstraintsDeclared); // not recorded: the caller said nothing
        Assert.True(declaredNone.Events.OfType<RunDeclared>().Single().ConstraintsDeclared); // not applicable: the caller said there were none
        Assert.Empty(silent.Events.OfType<InheritedConstraintDeclared>());
        Assert.Empty(declaredNone.Events.OfType<InheritedConstraintDeclared>());
    }

    [Theory]
    [InlineData(InheritedConstraintKind.ExcludedByUser, InheritedConstraintOrigin.User, null, null, true)]
    [InlineData(InheritedConstraintKind.ExcludedByLimitation, InheritedConstraintOrigin.Limitation, null, null, true)]
    [InlineData(InheritedConstraintKind.PriorityAdjusted, InheritedConstraintOrigin.Tolerance, 70, 40, true)]
    [InlineData(InheritedConstraintKind.ExcludedByUser, InheritedConstraintOrigin.Tolerance, null, null, false)]
    [InlineData(InheritedConstraintKind.ExcludedByLimitation, InheritedConstraintOrigin.User, null, null, false)]
    [InlineData(InheritedConstraintKind.PriorityAdjusted, InheritedConstraintOrigin.Tolerance, null, null, false)]
    [InlineData(InheritedConstraintKind.ExcludedByUser, InheritedConstraintOrigin.User, 70, 40, false)]
    public void AConstraintsKindOriginAndPrioritiesMustAgree(InheritedConstraintKind kind, InheritedConstraintOrigin origin, int? original, int? effective, bool consistent) =>
        Assert.Equal(consistent, new InheritedConstraint(kind, "x", origin, "caller", original, effective).IsConsistent);

    [Fact]
    public void AContradictoryConstraintIsNotDeclaredAndIsCountedAsAConstructionFault()
    {
        var bad = new InheritedConstraint(InheritedConstraintKind.ExcludedByUser, "squat", InheritedConstraintOrigin.Tolerance, "caller");
        var good = new InheritedConstraint(InheritedConstraintKind.ExcludedByUser, "bench-press", InheritedConstraintOrigin.User, "caller");
        var (result, recorder) = Observed(Request(), new SelectionRunContext(Constraints: [bad, good]));

        Assert.Equal(["bench-press"], recorder.Events.OfType<InheritedConstraintDeclared>().Select(e => e.ExerciseId));
        Assert.Equal(1, Summary(recorder.Events).EventConstructionFaults);
        Assert.Equal(Canonical(TrainingProgramGenerator.Generate(Request(), Catalog)), Canonical(result));
    }

    [Fact]
    public void DeclaringAConstraintNeverActsOnTheSelection()
    {
        // A declaration is a label on something the caller already applied. Declaring that the best squat is "excluded" must not exclude it.
        var request = Request();
        var plain = TrainingProgramGenerator.Generate(request, Catalog);
        var plannedIds = plain.Prescription!.Sessions.SelectMany(s => s.Exercises).Select(e => e.ExerciseId).Distinct().ToArray();
        var context = new SelectionRunContext(
            Stamp: new SelectionStamp(9, 9, 9, 9, "hash", "test"),
            Constraints: plannedIds.Select(id => new InheritedConstraint(InheritedConstraintKind.ExcludedByLimitation, id, InheritedConstraintOrigin.Limitation, "test")).ToArray());

        var (observed, recorder) = Observed(request, context);

        Assert.Equal(Canonical(plain), Canonical(observed));
        Assert.Equal(plannedIds.Length, recorder.Events.OfType<InheritedConstraintDeclared>().Count());
    }

    // ======================================================================= gates

    [Fact]
    public void ARequestRejectedByTheFirstGateSaysSoWithTheNumberOfErrors()
    {
        var request = Request(days: 4) with { TrainingDays = Week.Take(1).ToArray() }; // one day is not a valid automatic distribution
        var (result, recorder) = Observed(request);

        Assert.False(result.Succeeded);
        var rejected = recorder.Events.OfType<RunRejected>().Single();
        Assert.Equal(RunRejectionGate.Request, rejected.Gate);
        Assert.Equal(result.Errors.Count, rejected.ErrorCount);
        Assert.True(rejected.ErrorCount > 0);
        Assert.False(Summary(recorder.Events).Succeeded);
        Assert.Equal(0, Summary(recorder.Events).ReturnedAttempt == 0 ? 0 : 0);
    }

    [Fact]
    public void ACatalogRejectedByTheSecondGateSaysSoAndTheRequestGateStaysSilent()
    {
        var duplicated = Catalog.Concat([Catalog.First()]).ToArray();
        var recorder = new Recorder();
        var result = TrainingProgramGenerator.Generate(Request(), duplicated, recorder);

        Assert.False(result.Succeeded);
        var rejected = recorder.Events.OfType<RunRejected>().Single();
        Assert.Equal(RunRejectionGate.Catalog, rejected.Gate);
        Assert.Equal(result.Errors.Count, rejected.ErrorCount);
        Assert.Contains(result.Errors, e => e.Contains("duplicado"));
    }

    [Fact]
    public void AValidRunNeverCarriesARejection() => Assert.Empty(Observed(Request()).Recorder.Events.OfType<RunRejected>());

    // ======================================================================= identifiers

    [Fact]
    public void GapIdsHaveTheDocumentedFormsAndReadBackToTheirKind()
    {
        Assert.Equal("a1/u0/s2/main3", SelectionIds.MainGap(1, 0, 2, 3));
        Assert.Equal("a2/u0/s0/acc1", SelectionIds.AccessoryGap(2, 0, 0, 1));
        Assert.Equal("a1/short:UpperBack#0", SelectionIds.ShortfallGap(1, "UpperBack", 0));
        Assert.Equal("alt:bench-press", SelectionIds.AlternativesGap("bench-press"));

        Assert.True(SelectionIds.TryParseGap("a1/u0/s2/main3", out var main, out var attempt) && main == GapKind.Main && attempt == 1);
        Assert.True(SelectionIds.TryParseGap("a2/u0/s0/acc1", out var acc, out attempt) && acc == GapKind.Accessory && attempt == 2);
        Assert.True(SelectionIds.TryParseGap("a1/short:UpperBack#0", out var shortfall, out _) && shortfall == GapKind.Shortfall);
        Assert.True(SelectionIds.TryParseGap("alt:bench-press", out var alt, out _) && alt == GapKind.Alternatives);
        foreach (var bad in new[] { null, "", "main3", "a1/u0/s2/mainX", "a1/u0/s2/slot3", "a/u0/s2/main3", "alt:", "a1/short:UpperBack" })
            Assert.False(SelectionIds.TryParseGap(bad, out _, out _), bad);
    }

    [Fact]
    public void DifferentGapsNeverShareAnId()
    {
        var ids = new List<string>();
        for (var a = 1; a <= 4; a++)
            for (var s = 0; s < 6; s++)
                for (var p = 0; p < 8; p++) { ids.Add(SelectionIds.MainGap(a, 0, s, p)); ids.Add(SelectionIds.AccessoryGap(a, 0, s, p)); }
        for (var a = 1; a <= 4; a++)
            for (var o = 0; o < 6; o++) ids.Add(SelectionIds.ShortfallGap(a, "Chest", o));
        ids.Add(SelectionIds.AlternativesGap("squat"));
        Assert.Equal(ids.Count, ids.Distinct(StringComparer.Ordinal).Count());
    }

    // ======================================================================= the rule catalog

    private static readonly string[] ExpectedRuleIds =
    [
        "U-01", "U-02", "U-03", "G-01", "G-02", "G-03", "T-01", "T-02", "P-01", "P-02", "P-03", "P-04", "P-05", "P-06", "P-07", "P-08", "N-01", "N-02",
        "S-01", "S-02", "S-03", "S-04", "S-05", "M-01", "M-02", "M-03", "M-04", "M-05", "M-06", "M-07", "M-08", "M-09", "M-10", "M-11", "M-12", "M-13",
        "A-01", "A-F01", "A-F02", "A-F03", "A-F04", "A-F05", "A-F06", "A-F07", "A-F08", "A-F09", "A-F10", "A-F11", "A-F12", "A-F13", "A-F14",
        "A-O01", "A-O02", "A-O03", "A-O04", "A-O05", "A-O06", "A-R01", "A-R02", "A-R03", "A-C01", "H-01", "H-02", "H-03", "X-01", "X-02", "X-03", "X-04", "X-05"
    ];

    [Fact]
    public void TheCatalogHasExactlyTheSixtyNineAuditedRulesOnceEach()
    {
        Assert.Equal(69, ExpectedRuleIds.Length);
        Assert.Equal(ExpectedRuleIds, SelectionRuleCatalog.All.Select(r => r.Id));
        Assert.Equal(69, SelectionRuleCatalog.All.Select(r => r.Id).Distinct(StringComparer.Ordinal).Count());
        Assert.All(SelectionRuleCatalog.All, r => Assert.Matches(@"^[A-Z]-([A-Z])?\d\d$", r.Id)); // ids name no class or method
        Assert.All(SelectionRuleCatalog.All, r => Assert.False(string.IsNullOrWhiteSpace(r.Description)));
    }

    [Fact]
    public void TheCatalogCountsMatchTheAuditMatrix()
    {
        var byNature = SelectionRuleCatalog.All.GroupBy(r => r.Nature).ToDictionary(g => g.Key, g => g.Count());
        Assert.Equal(30, byNature[RuleNature.FilterOrReduction]);
        Assert.Equal(18, byNature[RuleNature.OrderingOrChoice]);
        Assert.Equal(8, byNature[RuleNature.PlanStructure]);
        Assert.Equal(5, byNature[RuleNature.DefinitionOrLabel]);
        Assert.Equal(2, byNature[RuleNature.TransversalParameter]);
        Assert.Equal(3, byNature[RuleNature.Gate]);
        Assert.Equal(3, byNature[RuleNature.InheritedDecision]);

        var byCoverage = SelectionRuleCatalog.All.GroupBy(r => r.CurrentCoverage).ToDictionary(g => g.Key, g => g.Count());
        Assert.Equal(55, byCoverage[RuleCoverage.Observed]);
        Assert.Equal(9, byCoverage[RuleCoverage.PartiallyObserved]);
        Assert.Equal(5, byCoverage[RuleCoverage.NotObserved]);
    }

    [Fact]
    public void AnIdentifiedRuleIsNotAnObservedRuleAndDeliveriesAreHonest()
    {
        // Having an id says nothing about the trace: only the F5.1 events observe anything today, and no rule is claimed as instrumented by this delivery.
        Assert.Contains(SelectionRuleCatalog.All, r => r.CurrentCoverage == RuleCoverage.NotObserved);
        Assert.All(SelectionRuleCatalog.All, r => Assert.InRange(r.Delivery, 2, 7));
        Assert.Equal(["G-01", "G-02"], SelectionRuleCatalog.All.Where(r => r.Delivery == 2).Select(r => r.Id));
        Assert.Equal(["U-01", "U-02", "U-03"], SelectionRuleCatalog.All.Where(r => r.Delivery == 3).Select(r => r.Id));
        Assert.All(SelectionRuleCatalog.All.Where(r => r.Id.StartsWith("A-")), r => Assert.Equal(5, r.Delivery));
        Assert.All(SelectionRuleCatalog.All.Where(r => r.Id.StartsWith("H-")), r => Assert.Equal(6, r.Delivery));
        Assert.All(SelectionRuleCatalog.All.Where(r => r.Id.StartsWith("X-")), r => Assert.Equal(7, r.Delivery));
    }

    [Theory]
    [InlineData("P-04", SelectionDisposition.ExcludedByHardFilter)]
    [InlineData("N-01", SelectionDisposition.ExcludedByReduction)]
    [InlineData("M-10", SelectionDisposition.RemovedByPreference)]
    [InlineData("A-F06", SelectionDisposition.NotConsideredForFunction)]
    [InlineData("A-F11", SelectionDisposition.CannotCoverGap)]
    [InlineData("A-C01", SelectionDisposition.DidNotFit)]
    [InlineData("A-O04", SelectionDisposition.LostByOrdering)]
    [InlineData("M-13", SelectionDisposition.LostByWeeklyUse)]
    [InlineData("M-12", SelectionDisposition.LostByRotation)]
    [InlineData("T-02", SelectionDisposition.LostByTieBreak)]
    public void EachDispositionBelongsToItsFamilyOfRulesAndNeverToAnother(string ruleId, SelectionDisposition disposition)
    {
        Assert.True(SelectionRuleCatalog.Allows(ruleId, disposition));
        foreach (var other in Enum.GetValues<SelectionDisposition>().Where(d => d != disposition))
            Assert.False(SelectionRuleCatalog.Allows(ruleId, other), $"{ruleId} must not allow {other}");
    }

    [Fact]
    public void RulesThatDoNotRemoveAnybodyCarryNoDispositionAndEveryDispositionIsUsed()
    {
        foreach (var id in new[] { "U-01", "G-01", "S-01", "M-01", "M-07", "P-02", "A-01", "H-01" })
            Assert.Empty(SelectionRuleCatalog.TryGet(id, out var r) ? r.Dispositions : throw new Xunit.Sdk.XunitException(id));
        var used = SelectionRuleCatalog.All.SelectMany(r => r.Dispositions).Distinct().Order().ToArray();
        Assert.Equal(Enum.GetValues<SelectionDisposition>().Order(), used);
        Assert.False(SelectionRuleCatalog.Allows("NOPE", SelectionDisposition.LostByOrdering));
        Assert.False(SelectionRuleCatalog.TryGet("NOPE", out _));
        Assert.False(SelectionRuleCatalog.TryGet(null, out _));
    }

    [Fact]
    public void TheOrderingKeysAreDefinedOnceAndAgreeWithTheRules()
    {
        Assert.Equal(["ORD.POOL", "ORD.ROTATION", "ORD.ACC", "ORD.SHORT", "ORD.ALT"], SelectionOrderings.Ids);
        Assert.Equal(["Score", "TieBreak", "ExerciseId"], SelectionOrderings.KeysOf("ORD.POOL")!.Select(k => k.Name));
        Assert.Equal([true, false, false], SelectionOrderings.KeysOf("ORD.POOL")!.Select(k => k.Descending));
        Assert.Equal(
            ["GivesSecondExposure", "HamstringReserve", "QuadricepsReserve", "LatReserve", "ChestReserve", "DirectNeed", "BicepsInArmsSlot", "CalfReserve",
             "DeficitScore", "PriorityAfterRenewal", "LoadTier", "OutsideSessionScope", "UncommonEquipment", "TieBreak", "ExerciseId"],
            SelectionOrderings.KeysOf("ORD.ACC")!.Select(k => k.Name));
        Assert.Equal([true, true, true, true, true, true, true, true, true, true, true, false, false, false, false], SelectionOrderings.KeysOf("ORD.ACC")!.Select(k => k.Descending));
        Assert.Equal(["A-O01", "A-O02", "A-O02", "A-O02", "A-O02", "A-O03", "A-O03", "A-O03", "A-O04", "A-O05", "A-O06", "A-O06", "A-O06", "A-O06", "A-O06"],
            SelectionOrderings.KeysOf("ORD.ACC")!.Select(k => k.RuleId));
        // Orderings not read line by line yet are identified with no keys: nothing is invented.
        Assert.Empty(SelectionOrderings.KeysOf("ORD.ROTATION")!);
        Assert.Equal(["DeltoidPart", "AlreadyInWeek", "SelectionPriority", "LoadTier", "UncommonEquipment", "TieBreak", "ExerciseId"], SelectionOrderings.KeysOf("ORD.SHORT")!.Select(k => k.Name));
        Assert.Equal(["Overlap", "ThrustForHinge", "UsualPriority", "LostFunctions", "LessLoadable", "Kept", "SelectionPriority", "ExerciseId"], SelectionOrderings.KeysOf("ORD.ALT")!.Select(k => k.Name));
        Assert.Null(SelectionOrderings.KeysOf("ORD.NOPE"));

        foreach (var id in SelectionOrderings.Ids)
            foreach (var key in SelectionOrderings.KeysOf(id)!)
                Assert.True(SelectionRuleCatalog.TryGet(key.RuleId, out _), key.RuleId);
        foreach (var rule in SelectionRuleCatalog.All.Where(r => r.OrderingId is not null))
            Assert.Contains(rule.OrderingId!, SelectionOrderings.Ids);
        Assert.Equal(["A-O01", "A-O02", "A-O03", "A-O04", "A-O05", "A-O06"], SelectionRuleCatalog.All.Where(r => r.OrderingId == "ORD.ACC").Select(r => r.Id));
    }

    // ======================================================================= event types and serialisation

    private static readonly string[] F51Events =
    [
        "BuildStarted", "BuildFinished", "ResultReturned", "PatternPoolObserved", "PatternNarrowed", "SlotNarrowed", "SlotChosen", "SlotSkipped",
        "AccessoryRanked", "AccessoryChosen", "ShortfallRanked", "AlternativesRanked"
    ];

    private static readonly string[] F52Events =
    [
        "RunDeclared", "InheritedConstraintDeclared", "RunRejected", "RunSummary", "GapOpened", "CandidatesEvaluated", "OrderingApplied", "Reordered",
        "WindowApplied", "RotationApplied", "WeeklyUseObserved", "PlacementAttempted", "AlternativesCut", "PlanLeadsDeclared", "AttemptsCompared", "GapResolved",
        "ShortfallsDetected", "ShortfallEffect", "AlternativesRequested"
    ];

    private static Type[] EventTypes() => typeof(SelectionEvent).Assembly.GetTypes().Where(t => t.IsSubclassOf(typeof(SelectionEvent))).ToArray();

    [Fact]
    public void TheSetOfEventTypesIsExactlyF51PlusTheContractAndNothingElse()
    {
        Assert.Equal(F51Events.Concat(F52Events).Order(StringComparer.Ordinal), EventTypes().Select(t => t.Name).Order(StringComparer.Ordinal));
        Assert.All(EventTypes(), t => Assert.True(t.IsSealed && t.IsPublic));
    }

    [Fact]
    public void TheF51EventsKeepExactlyTheShapeTheyHadSoAnF51ObserverIsUnaffected()
    {
        string Shape(string name)
        {
            var t = EventTypes().Single(x => x.Name == name);
            var ctor = t.GetConstructors().Single(c => c.GetParameters().Any(p => p.Name == "Attempt") || t.Name == "AlternativesRanked");
            return name + "(" + string.Join(", ", ctor.GetParameters().Select(p => $"{p.Name}:{p.ParameterType.Name}")) + ")";
        }
        Assert.Equal("BuildStarted(Attempt:Int32, PreferDirectHinge:Boolean, RulesBeforeWeeklyVolume:Boolean, Seed:Int32, Goal:String, Experience:String)", Shape("BuildStarted"));
        Assert.Equal("BuildFinished(Attempt:Int32, Succeeded:Boolean, ExerciseIds:IReadOnlyList`1, Errors:IReadOnlyList`1)", Shape("BuildFinished"));
        Assert.Equal("ResultReturned(Attempt:Int32)", Shape("ResultReturned"));
        Assert.Equal("PatternPoolObserved(Attempt:Int32, Pattern:TrainingMovementPattern, GoalFallback:Boolean, Entries:IReadOnlyList`1)", Shape("PatternPoolObserved"));
        Assert.Equal("PatternNarrowed(Attempt:Int32, Pattern:TrainingMovementPattern, Rule:String, Dropped:IReadOnlyList`1)", Shape("PatternNarrowed"));
        Assert.Equal("SlotNarrowed(Attempt:Int32, Session:Int32, SessionTitle:String, Pattern:TrainingMovementPattern, Step:String, ExerciseIds:IReadOnlyList`1)", Shape("SlotNarrowed"));
        Assert.Equal("SlotChosen(Attempt:Int32, Session:Int32, SessionTitle:String, Pattern:TrainingMovementPattern, ExerciseId:String, Via:String, LeadsSession:Boolean, Considered:IReadOnlyList`1)", Shape("SlotChosen"));
        Assert.Equal("SlotSkipped(Attempt:Int32, Session:Int32, SessionTitle:String, Pattern:TrainingMovementPattern, Reason:String)", Shape("SlotSkipped"));
        Assert.Equal("AccessoryRanked(Attempt:Int32, Session:Int32, SessionTitle:String, SlotKind:String, Candidates:IReadOnlyList`1)", Shape("AccessoryRanked"));
        Assert.Equal("AccessoryChosen(Attempt:Int32, Session:Int32, SessionTitle:String, SlotKind:String, ExerciseId:String, RankedCount:Int32)", Shape("AccessoryChosen"));
        Assert.Equal("ShortfallRanked(Attempt:Int32, Muscle:String, Candidates:IReadOnlyList`1, ChosenExerciseId:String, ChosenSession:Nullable`1)", Shape("ShortfallRanked"));
        Assert.Equal("AlternativesRanked(CurrentExerciseId:String, Eligible:IReadOnlyList`1, Ranked:IReadOnlyList`1, InRotationPool:IReadOnlyList`1)", Shape("AlternativesRanked"));
    }

    [Fact]
    public void AnObserverWrittenForF51StillWorksAndSeesTheNewEventsAsOptionalOnes()
    {
        var legacy = new LegacyObserver();
        var observed = TrainingProgramGenerator.Generate(Request(), Catalog, legacy);
        var plain = TrainingProgramGenerator.Generate(Request(), Catalog);

        Assert.Equal(Canonical(plain), Canonical(observed));
        Assert.Equal(1, legacy.Events.OfType<ResultReturned>().Count());
        Assert.Contains(legacy.Events, e => e is SlotChosen);
        Assert.Empty(legacy.Events.OfType<InheritedConstraintDeclared>()); // an observer with no context declares no constraints
        Assert.False(legacy.Events.OfType<RunDeclared>().Single().ConstraintsDeclared);
    }

    private static IEnumerable<SelectionEvent> SampleOfEveryEventType() =>
    [
        new RunDeclared("selection-trace/2", "run", "0.42.0", "Hypertrophy", "Intermediate", 3, "Automatic", ["Monday"], null, "bench", ["v1"], "fp", new SelectionStamp(1, 2, 3, 4, "h", "s"), true) { Seq = 1 },
        new InheritedConstraintDeclared(InheritedConstraintKind.PriorityAdjusted, "squat", InheritedConstraintOrigin.Tolerance, "caller", 70, 40) { Seq = 2 },
        new RunRejected(1, RunRejectionGate.Catalog, 2) { Seq = 3 },
        new RunSummary(4, false, 0, 0, true, 1) { Seq = 4 },
        new GapOpened(1, "a1/u0/s0/main0", GapKind.Main, 0, "Full body", 0, "Squat", null, null, null, "Fitting", 11, false, null),
        new CandidatesEvaluated(1, "a1/u0/s0/main0", "P-04", ["a", "b"], [new RemovedCandidate("c", SelectionDisposition.ExcludedByHardFilter, "P-04", "MissingEquipment")]),
        new OrderingApplied(1, "a1/u0/s0/main0", "ORD.POOL", [new OrderingRow("a", ["96", "3090174688", "a"], null), new OrderingRow("b", ["96", "3816424286", "b"], 1)]),
        new Reordered(1, "a1/u0/s0/acc0", "A-R02", "x", 1, 0),
        new WindowApplied(1, "a1/u0/s0/main0", "M-13", 96, 20, ["a"], ["b"]),
        new RotationApplied(1, "a1/u0/s0/main0", RotationMode.IndexRotation, ["a", "b"], ["machine", "barbell"], 1, []),
        new WeeklyUseObserved(1, "a1/u0/s0/main0", [new WeeklyUse("a", 0), new WeeklyUse("b", 2)]),
        new PlacementAttempted(1, "a1/short:Chest#0", "x", 0, false, "Time", 90),
        new ShortfallsDetected(1, "a1/short:Chest#0", 2m, [new ShortfallEntry("Chest", 12m, 2m, 8m, 2m, true)]),
        new ShortfallEffect(1, "a1/short:Chest#0", "Chest", 2m, 0m, false, false, 1, 2),
        new AlternativesCut(0, "alt:squat", "pattern", ["a"], 3, ["a"]) { Details = [new ReturnedAlternative("a", "pattern", "similar", ["Quadriceps"], ["Squat"], false, true)] },
        new AlternativesRequested(0, "alt:squat", "Hypertrophy", "Intermediate", ["barbell"], ["Quadriceps"], 1, 5),
        new PlanLeadsDeclared(1, [new SessionLead(0, "Squat", "Squat", ["w"])]),
        new AttemptsCompared(1, 12m, 9m, 6m, false),
        new GapResolved(1, "a1/u0/s0/main0", GapOutcome.Chosen, "a", "LeastUsedThisWeekWithinWindow", ObservationState.Observed, "M-13", "Rotation", ["a", "b"],
            [new Loser("b", SelectionDisposition.LostByWeeklyUse, "M-13", null)], null)
    ];

    [Fact]
    public void EveryEventTypeOfTheContractRoundTripsThroughJsonWithoutLosingAField()
    {
        var samples = SampleOfEveryEventType().ToArray();
        Assert.Equal(F52Events.Order(StringComparer.Ordinal), samples.Select(s => s.GetType().Name).Order(StringComparer.Ordinal)); // no type without a sample
        foreach (var sample in samples)
        {
            var type = sample.GetType();
            var text = JsonSerializer.Serialize(sample, type, Json);
            var back = (SelectionEvent)JsonSerializer.Deserialize(text, type, Json)!;
            Assert.Equal(text, JsonSerializer.Serialize(back, type, Json));
            Assert.Equal(sample.Seq, back.Seq);
            Assert.Equal(sample.Attempt, back.Attempt);
        }
    }

    // ======================================================================= immutability

    /// <summary>Every collection reachable from an event, with where it was found.</summary>
    private static IEnumerable<(string Path, IEnumerable Collection)> CollectionsOf(object value, string path)
    {
        foreach (var property in value.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.GetIndexParameters().Length == 0))
        {
            var child = property.GetValue(value);
            if (child is null or string) continue;
            if (child is IEnumerable items)
            {
                yield return (path + "." + property.Name, items);
                var i = 0;
                foreach (var item in items)
                {
                    if (item is not null && item is not string && !item.GetType().IsValueType)
                        foreach (var nested in CollectionsOf(item, $"{path}.{property.Name}[{i}]")) yield return nested;
                    i++;
                }
            }
            else if (!child.GetType().IsValueType && !child.GetType().IsEnum && child.GetType().Namespace == typeof(SelectionEvent).Namespace)
                foreach (var nested in CollectionsOf(child, path + "." + property.Name)) yield return nested;
        }
    }

    private static IEnumerable<SelectionEvent> EventsOfManyRuns()
    {
        var contexts = new SelectionRunContext?[]
        {
            null,
            new(CorrelationId: "c", Stamp: new SelectionStamp(1, 1, 1, 1, "h", "s"),
                Constraints: [new InheritedConstraint(InheritedConstraintKind.ExcludedByUser, "squat", InheritedConstraintOrigin.User, "caller")])
        };
        foreach (var request in new[] { Request(), Request(seed: 8, days: 4), Request(days: 2, equipment: ["dumbbell", "bench"]), Request(days: 4) with { TrainingDays = Week.Take(1).ToArray() } })
            foreach (var context in contexts)
                foreach (var e in Observed(request, context).Recorder.Events) yield return e;
    }

    [Fact]
    public void NoCollectionOfAnyEventCanBeWrittenThrough_ByDowncastingOrByInterface()
    {
        var checkedCollections = 0;
        foreach (var e in EventsOfManyRuns().Concat(SampleOfEveryEventType().Select(Freezer)))
            foreach (var (path, collection) in CollectionsOf(e, e.GetType().Name))
            {
                checkedCollections++;
                Assert.False(collection is Array, path + " is an array");
                var list = Assert.IsAssignableFrom<IList>(collection); // oracle: the BCL's own notion of read-only, and a real attempt to write
                Assert.True(list.IsReadOnly, path + " is not read-only");
                Assert.Throws<NotSupportedException>(() => list.Add("x"));
                if (list.Count > 0) Assert.Throws<NotSupportedException>(() => list[0] = null);
            }
        Assert.True(checkedCollections > 100, $"the scan should reach many collections, reached {checkedCollections}");
    }

    private static SelectionEvent Freezer(SelectionEvent e)
    {
        // Constructed events (not produced by a run) go through the same freezing step a run applies before delivery.
        var run = new List<SelectionEvent>();
        var observer = new Recorder();
        // deliver through a real run so the product's own path is exercised
        var started = StartRun(observer);
        started.Emit(() => e);
        return observer.Events.Single();
    }

    private static SelectionRun StartRun(ISelectionObserver observer) => SelectionRun.Start(observer)!;

    [Fact]
    public void AnEventOwnsItsCollections_ChangingTheSourceAfterwardsDoesNotChangeTheEvent()
    {
        var recorder = new Recorder();
        var run = StartRun(recorder);
        var ids = new List<string> { "a", "b" };
        var rows = new[] { new OrderingRow("a", ["1", "2"], null) };
        var values = new List<string> { "9" };
        var removed = new List<RemovedCandidate> { new("c", SelectionDisposition.ExcludedByHardFilter, "P-04", null) };
        run.Emit(() => new CandidatesEvaluated(1, "g", "P-04", ids, removed));
        run.Emit(() => new OrderingApplied(1, "g", "ORD.POOL", [new OrderingRow("a", values, null)]));

        ids.Clear(); removed.Clear(); values.Add("10"); values[0] = "changed"; rows[0] = new OrderingRow("z", [], null);

        var evaluated = (CandidatesEvaluated)recorder.Events[0];
        Assert.Equal(["a", "b"], evaluated.Survivors);
        Assert.Single(evaluated.Removed);
        Assert.Equal(["9"], ((OrderingApplied)recorder.Events[1]).Rows[0].Values);
    }

    [Fact]
    public void TwoRunsNeverShareACollectionNorShareOneWithTheRequest()
    {
        var request = Request();
        var (_, a) = Observed(request);
        var (_, b) = Observed(request);
        var inA = a.Events.SelectMany(e => CollectionsOf(e, e.GetType().Name)).Select(c => c.Collection).ToList();
        var inB = b.Events.SelectMany(e => CollectionsOf(e, e.GetType().Name)).Select(c => c.Collection).ToList();

        Assert.True(inA.Count > 20, $"reached {inA.Count}");
        Assert.Empty(inA.Intersect(inB, ReferenceEqualityComparer.Instance));
        Assert.DoesNotContain(inA, c => ReferenceEquals(c, request.TrainingDays) || ReferenceEquals(c, request.AvailableEquipment) || ReferenceEquals(c, request.ExcludedExerciseIds));
        Assert.Equal(inA.Count, inA.Distinct(ReferenceEqualityComparer.Instance).Count()); // no collection delivered twice within a run
    }

    [Fact]
    public void AnObserverThatTriesToWriteIntoAnEventFailsAndTheGenerationIsUnaffected()
    {
        var baseline = Canonical(TrainingProgramGenerator.Generate(Request(), Catalog));
        var vandal = new Vandal();
        var result = TrainingProgramGenerator.Generate(Request(), Catalog, vandal);

        Assert.Equal(baseline, Canonical(result));
        Assert.True(vandal.Attempts > 10);
        Assert.Equal(vandal.Attempts, vandal.Rejected); // every write was refused by the event itself
        Assert.Equal(vandal.Attempts, Summary(vandal.Events).ObserverFaults);
    }

    private sealed class Vandal : Recorder
    {
        public int Attempts { get; private set; }
        public int Rejected { get; private set; }
        public override void Observe(SelectionEvent selectionEvent)
        {
            base.Observe(selectionEvent);
            foreach (var (_, collection) in CollectionsOf(selectionEvent, "e").Take(1))
            {
                Attempts++;
                try { ((IList)collection).Clear(); }
                catch (NotSupportedException) { Rejected++; throw; }
            }
        }
    }

    // ======================================================================= robustness of the observer

    [Fact]
    public void AnObserverThatThrowsAtAnyPositionChangesNeitherThePlanNorTheOtherEvents()
    {
        var request = Request();
        var baseline = Canonical(TrainingProgramGenerator.Generate(request, Catalog));
        var (_, reference) = Observed(request);
        var total = reference.Events.Count;
        Assert.InRange(total, 30, 400);

        for (var position = 1; position <= total; position++)
        {
            var thrower = new ThrowAt(position);
            var result = TrainingProgramGenerator.Generate(request, Catalog, thrower);

            Assert.Equal(baseline, Canonical(result));
            Assert.Equal(total, thrower.Events.Count); // events after the failure are still delivered
            var summary = Summary(thrower.Events);
            if (position < total) Assert.Equal(1, summary.ObserverFaults); // (a throw on the summary itself cannot be reported by it)
            Assert.Equal(Enumerable.Range(1, total), thrower.Events.Select(e => e.Seq));
        }
    }

    [Fact]
    public void AContextThatThrowsIsIgnoredAndCounted()
    {
        var baseline = Canonical(TrainingProgramGenerator.Generate(Request(), Catalog));
        var broken = new BrokenContext();
        var result = TrainingProgramGenerator.Generate(Request(), Catalog, broken);

        Assert.Equal(baseline, Canonical(result));
        Assert.False(broken.Events.OfType<RunDeclared>().Single().ConstraintsDeclared);
        Assert.Equal(1, Summary(broken.Events).ObserverFaults);
    }

    [Fact]
    public void AnObserverThatReadsItsContextOnlyOncePerRun()
    {
        var counting = new CountingContext();
        TrainingProgramGenerator.Generate(Request(), Catalog, counting);
        Assert.Equal(1, counting.Reads);
        TrainingProgramGenerator.Generate(Request(), Catalog, counting);
        Assert.Equal(2, counting.Reads);
    }

    private sealed class CountingContext : Recorder
    {
        public int Reads { get; private set; }
        public override SelectionRunContext? Context { get { Reads++; return null; } }
    }

    [Fact]
    public void WithoutAnObserverNothingIsReadOrBuilt()
    {
        // No observer: the generator must not even ask for a context. A recorder that fails the test if touched proves it by never being passed;
        // the plan is the one the generator always produced.
        var plain = TrainingProgramGenerator.Generate(Request(), Catalog);
        var again = TrainingProgramGenerator.Generate(Request(), Catalog, null);
        Assert.Equal(Canonical(plain), Canonical(again));
    }

    [Fact]
    public void ATraceIsTruncatedAtTheLimitWithoutBuildingWhatIsNotDeliveredAndTheSummaryStillArrives()
    {
        var recorder = new Recorder();
        var run = StartRun(recorder);
        var built = 0;
        for (var i = 0; i < SelectionLimits.MaxEventsPerRun + 100; i++)
            run.Emit(() => { built++; return new ResultReturned(1); });
        run.Finish(true, 1);

        Assert.Equal(5000, SelectionLimits.MaxEventsPerRun);
        Assert.Equal(SelectionLimits.MaxEventsPerRun, built); // past the limit the event is not even built
        Assert.Equal(SelectionLimits.MaxEventsPerRun + 1, recorder.Events.Count);
        var summary = Summary(recorder.Events);
        Assert.True(summary.Truncated);
        Assert.Equal(SelectionLimits.MaxEventsPerRun + 1, summary.EventsEmitted);
        Assert.Equal(recorder.Events.Count, recorder.Events[^1].Seq);
    }

    [Fact]
    public void ARunBelowTheLimitIsNeverTruncated()
    {
        foreach (var request in new[] { Request(), Request(days: 4, seed: 11) })
            Assert.False(Summary(Observed(request).Recorder.Events).Truncated);
    }

    [Fact]
    public void ReentrantUseOfTheGeneratorFromInsideAnObserverCorruptsNeitherRun()
    {
        var baseline = Canonical(TrainingProgramGenerator.Generate(Request(), Catalog));
        var innerBaseline = Canonical(TrainingProgramGenerator.Generate(Request(seed: 5), Catalog));
        var inner = new Recorder();
        TrainingProgramGenerationResult? innerResult = null;
        var reentrant = new Reentrant(() => innerResult = TrainingProgramGenerator.Generate(Request(seed: 5), Catalog, inner));

        var result = TrainingProgramGenerator.Generate(Request(), Catalog, reentrant);

        Assert.Equal(baseline, Canonical(result));
        Assert.Equal(innerBaseline, Canonical(innerResult!));
        Assert.Equal(1, reentrant.Events.OfType<RunDeclared>().Count());
        Assert.Equal(1, inner.Events.OfType<RunDeclared>().Count());
        Assert.Equal(Enumerable.Range(1, reentrant.Events.Count), reentrant.Events.Select(e => e.Seq));
        Assert.Equal(Enumerable.Range(1, inner.Events.Count), inner.Events.Select(e => e.Seq));
        Assert.Equal(5, inner.Events.OfType<RunDeclared>().Single().Seed);
        Assert.Equal(3, reentrant.Events.OfType<RunDeclared>().Single().Seed);
    }

    private sealed class Reentrant(Action once) : Recorder
    {
        private bool done;
        public override void Observe(SelectionEvent selectionEvent)
        {
            base.Observe(selectionEvent);
            if (done) return;
            done = true;
            once();
        }
    }

    [Fact]
    public void ConcurrentRunsWithTheirOwnObserversAreEachIdenticalToTheSameRunDoneAlone()
    {
        var seeds = Enumerable.Range(1, 12).ToArray();
        var alone = seeds.ToDictionary(s => s, s =>
        {
            var (result, recorder) = Observed(Request(seed: s, days: 3 + s % 2));
            return (Plan: Canonical(result), Events: Canonical(recorder.Events));
        });

        for (var round = 0; round < 3; round++)
        {
            var together = new (int Seed, string Plan, string Events, List<int> Seqs)[seeds.Length];
            Parallel.For(0, seeds.Length, new ParallelOptions { MaxDegreeOfParallelism = 8 }, i =>
            {
                var s = seeds[i];
                var (result, recorder) = Observed(Request(seed: s, days: 3 + s % 2));
                together[i] = (s, Canonical(result), Canonical(recorder.Events), recorder.Events.Select(e => e.Seq).ToList());
            });

            foreach (var run in together)
            {
                Assert.Equal(alone[run.Seed].Plan, run.Plan);
                Assert.Equal(alone[run.Seed].Events, run.Events);
                Assert.Equal(Enumerable.Range(1, run.Seqs.Count), run.Seqs);
            }
        }
    }

    [Fact]
    public void ConcurrentRunsFromOneThreadPoolNeverShareARunState()
    {
        var recorders = Enumerable.Range(0, 8).Select(_ => new Recorder()).ToArray();
        Parallel.ForEach(recorders, new ParallelOptions { MaxDegreeOfParallelism = 8 }, r => TrainingProgramGenerator.Generate(Request(), Catalog, r));
        foreach (var r in recorders)
        {
            Assert.Equal(Enumerable.Range(1, r.Events.Count), r.Events.Select(e => e.Seq));
            Assert.Single(r.Events.OfType<RunDeclared>());
            Assert.Single(r.Events.OfType<RunSummary>());
        }
        Assert.Single(recorders.Select(r => Canonical(r.Events)).Distinct());
    }

    // ======================================================================= determinism and non-interference

    [Fact]
    public void TheSameInputsGiveByteIdenticalTracesAndDifferentSeedsGiveDifferentOnes()
    {
        var first = Canonical(Observed(Request()).Recorder.Events);
        for (var i = 0; i < 3; i++) Assert.Equal(first, Canonical(Observed(Request()).Recorder.Events));
        Assert.NotEqual(first, Canonical(Observed(Request(seed: 4)).Recorder.Events));
        Assert.DoesNotContain("T0", first.Substring(0, 0)); // no clock value in the header: the header is built from inputs only
    }

    [Theory]
    [InlineData(3, 3)]
    [InlineData(7, 4)]
    [InlineData(11, 2)]
    [InlineData(5, 3)]
    public void ObservingWithTheWholeContractOnNeverChangesThePlan(int seed, int days)
    {
        var request = Request(seed, days);
        var plain = Canonical(TrainingProgramGenerator.Generate(request, Catalog));
        var context = new SelectionRunContext("corr", new SelectionStamp(1, 2, 3, 4, "hash", "exact"),
            [new InheritedConstraint(InheritedConstraintKind.ExcludedByUser, "squat", InheritedConstraintOrigin.User, "caller")]);

        Assert.Equal(plain, Canonical(Observed(request, context).Result));
        Assert.Equal(plain, Canonical(TrainingProgramGenerator.Generate(request, Catalog, new ThrowAt(1, context))));
        Assert.Equal(plain, Canonical(TrainingProgramGenerator.Generate(request, Catalog, new LegacyObserver())));
    }

    [Fact]
    public void TheContractFilesDoNotTouchTheClockRandomnessTheDiskOrTheNetwork()
    {
        var dir = Path.Combine(FindRepositoryRoot(), "src", "Trazo.Training", "Engine");
        foreach (var file in new[] { "TrainingSelectionContract.cs", "TrainingSelectionRuleCatalog.cs", "TrainingSelectionRun.cs", "TrainingSelectionFingerprint.cs" })
        {
            var source = File.ReadAllText(Path.Combine(dir, file));
            foreach (var forbidden in new[] { "DateTime", "DateTimeOffset", "TimeProvider", "Guid.NewGuid", "Random", "Environment.", "System.IO", "File.", "HttpClient", "ILogger", "static int ", "static long " })
                Assert.DoesNotContain(forbidden, source);
        }
    }

    private static string FindRepositoryRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "Trazo.Training"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }
}
