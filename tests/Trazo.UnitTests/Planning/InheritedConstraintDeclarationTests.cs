using Trazo.Application.Planning;
using Trazo.Training;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>
/// F5.2, delivery 3: the constraints the caller of the generator applied before it, declared to the selection trace.
/// Oracles: literals written here (what the real catalog says a knee limitation rules out; a priority of 85 lowered by 30 is 55), counterfactuals that change
/// one input, the plan of a run without observer, and the F5.1 pool events, which show independently which exercises the generator itself saw as excluded.
/// </summary>
public sealed class InheritedConstraintDeclarationTests
{
    private static readonly IReadOnlyCollection<TrainingExerciseCandidate> Catalog = RealCatalog.Candidates();
    private static readonly MesocycleSlot Slot = new(1, 1, "accumulation", 1, 4);

    // What the real catalog marks as avoided for the knee (its LimitationAreas), written out: the oracle for the limitation source.
    private static readonly string[] KneeExclusions =
    [
        "barbell-bulgarian-split-squat", "bodyweight-reverse-lunge", "bulgarian-split-squat", "pistol-squat", "reverse-lunge", "reverse-nordic-curl", "step-ups", "walking-lunge"
    ];

    private static PlanProfile Profile(string[]? excluded = null, string[]? limitations = null) =>
        PlanTestCatalog.Profile(TrainingGoal.Hypertrophy, TrainingExperience.Intermediate, 3, [], excluded, limitations, 12, 75);

    private sealed class Recorder(SelectionRunContext? context = null) : ISelectionObserver
    {
        public List<SelectionEvent> Events { get; } = [];
        public void Observe(SelectionEvent selectionEvent) => Events.Add(selectionEvent);
        public SelectionRunContext? Context => context;
    }

    private sealed class BrokenContext : ISelectionObserver
    {
        public List<SelectionEvent> Events { get; } = [];
        public void Observe(SelectionEvent selectionEvent) => Events.Add(selectionEvent);
        public SelectionRunContext? Context => throw new InvalidOperationException("context failure");
    }

    private static string Plan(MesocycleGeneration g) => string.Join("\n", g.Sessions.Select(s => $"{s.WeekNumber}|{s.Title}|{s.EstimatedDurationMinutes}|{s.PrescriptionJson}")) + "|" + string.Join(";", g.Errors);

    private static (MesocycleGeneration Result, Recorder Recorder) Observed(
        PlanProfile profile, IReadOnlyCollection<TrainingExerciseCandidate>? catalog = null, SelectionRunContext? context = null,
        IReadOnlyList<InheritedConstraint>? upstream = null, int seed = 7)
    {
        var recorder = new Recorder(context);
        return (MesocycleGenerator.Generate(profile, seed, Slot, catalog ?? Catalog, observer: recorder, upstreamConstraints: upstream), recorder);
    }

    private static InheritedConstraintDeclared[] Declared(Recorder r) => r.Events.OfType<InheritedConstraintDeclared>().ToArray();
    private static RunDeclared Header(Recorder r) => r.Events.OfType<RunDeclared>().Single();
    private static RunSummary Summary(Recorder r) => r.Events.OfType<RunSummary>().Single();

    // ======================================================================= sources

    [Fact]
    public void ALimitationIsDeclaredAsWhatTheCallerAppliedAndNotAsAUserChoice()
    {
        var (result, recorder) = Observed(Profile(limitations: ["Knee"]));

        Assert.True(result.Succeeded);
        var declared = Declared(recorder);
        Assert.Equal(KneeExclusions, declared.Select(d => d.ExerciseId));
        Assert.All(declared, d =>
        {
            Assert.Equal(InheritedConstraintKind.ExcludedByLimitation, d.Kind);
            Assert.Equal(InheritedConstraintOrigin.Limitation, d.Origin);
            Assert.Equal("limitation-rule", d.AppliedBy);
            Assert.Null(d.OriginalPriority);
            Assert.Null(d.EffectivePriority);
            Assert.True(d.AlreadyApplied);
            Assert.Equal(0, d.Attempt);
        });
        Assert.True(Header(recorder).ConstraintsDeclared);
    }

    [Fact]
    public void AUserExclusionIsDeclaredAsTheUsersAndOrderedByIdWhateverTheOrderGiven()
    {
        var (_, recorder) = Observed(Profile(excluded: ["walking-lunge", "leg-press", "squat"]));

        Assert.Equal([("leg-press", InheritedConstraintKind.ExcludedByUser), ("squat", InheritedConstraintKind.ExcludedByUser), ("walking-lunge", InheritedConstraintKind.ExcludedByUser)],
            Declared(recorder).Select(d => (d.ExerciseId, d.Kind)));
        Assert.All(Declared(recorder), d => { Assert.Equal(InheritedConstraintOrigin.User, d.Origin); Assert.Equal("profile-exclusion", d.AppliedBy); });
    }

    [Fact]
    public void AnExerciseInBothSourcesIsDeclaredOncePerSourceEvenThoughTheGeneratorSeesOne()
    {
        var (_, recorder) = Observed(Profile(excluded: ["reverse-lunge", "squat"], limitations: ["Knee"]));
        var declared = Declared(recorder);

        // user first (squat, reverse-lunge sorted), then the limitation list: reverse-lunge appears in both, for two different reasons.
        Assert.Equal(["reverse-lunge", "squat"], declared.Where(d => d.Kind == InheritedConstraintKind.ExcludedByUser).Select(d => d.ExerciseId));
        Assert.Equal(KneeExclusions, declared.Where(d => d.Kind == InheritedConstraintKind.ExcludedByLimitation).Select(d => d.ExerciseId));
        Assert.Equal(2, declared.Count(d => d.ExerciseId == "reverse-lunge"));
        Assert.Equal(KneeExclusions.Length + 2, declared.Length);
        // the order of the events: every user declaration before every limitation one
        var lastUser = Array.FindLastIndex(declared, d => d.Kind == InheritedConstraintKind.ExcludedByUser);
        var firstLimitation = Array.FindIndex(declared, d => d.Kind == InheritedConstraintKind.ExcludedByLimitation);
        Assert.True(lastUser < firstLimitation);
    }

    [Fact]
    public void WithNothingToDeclareTheRunSaysSoInsteadOfStayingSilent()
    {
        var (_, recorder) = Observed(Profile());

        Assert.Empty(Declared(recorder));
        Assert.True(Header(recorder).ConstraintsDeclared); // "declared, and there were none", not "not recorded"
    }

    [Fact]
    public void WithoutThisCallerTheRunStaysNotRecorded()
    {
        // The generator observed directly (no caller that knows its constraints) must not claim an empty declaration.
        var profile = Profile(excluded: ["squat"]);
        var recorder = new Recorder();
        TrainingProgramGenerator.Generate(new TrainingProgramGenerationRequest(
            profile.Goal, profile.Experience, new DateOnly(2026, 11, 16), 4, profile.TrainingDays, 75, [], ["squat"]), Catalog, recorder);

        Assert.False(Header(recorder).ConstraintsDeclared);
        Assert.Empty(Declared(recorder));
    }

    [Fact]
    public void BlankDuplicateAndDifferentlyCasedIdsDoNotInventDeclarations()
    {
        var declared = InheritedConstraints.Exclusions(["Squat", "squat", " ", "", "leg-press"], ["Leg-Press", "squat", "  "]);

        Assert.Equal([("Squat", InheritedConstraintKind.ExcludedByUser), ("leg-press", InheritedConstraintKind.ExcludedByUser),
                      ("Leg-Press", InheritedConstraintKind.ExcludedByLimitation), ("squat", InheritedConstraintKind.ExcludedByLimitation)],
            declared.Select(d => (d.ExerciseId, d.Kind)));
        Assert.All(declared, d => Assert.True(d.IsConsistent));
    }

    // ======================================================================= what the generator really received

    [Fact]
    public void EveryDeclaredExclusionIsSeenByTheGeneratorAsExcludedOrAlreadyOutAndNothingElseIs()
    {
        // Independent oracle: the F5.1 pool events say, per exercise, why the generator itself dropped it. The first filter that fails wins, so an exercise
        // that was also out for material or level shows that reason instead; what must never happen is a declared exercise ranked, or an Excluded one undeclared.
        var profile = Profile(excluded: ["reverse-lunge", "squat"], limitations: ["Knee"]);
        var (_, recorder) = Observed(profile);
        var declared = Declared(recorder).Select(d => d.ExerciseId).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var entries = recorder.Events.OfType<PatternPoolObserved>().SelectMany(e => e.Entries).ToArray();

        var excludedByGenerator = entries.Where(e => e.DiscardedBy == "Excluded").Select(e => e.ExerciseId).ToHashSet();
        Assert.NotEmpty(excludedByGenerator);
        Assert.True(excludedByGenerator.IsSubsetOf(declared), string.Join(",", excludedByGenerator.Except(declared)));
        Assert.Contains("reverse-lunge", excludedByGenerator);
        Assert.Contains("squat", excludedByGenerator);
        Assert.All(entries.Where(e => declared.Contains(e.ExerciseId)), e => { Assert.NotNull(e.DiscardedBy); Assert.Null(e.Rank); });
        Assert.Contains(entries, e => e.ExerciseId == "leg-press" && e.Rank is not null); // not declared, not excluded
    }

    [Fact]
    public void ChangingOneConstraintChangesExactlyThatDeclarationAndWhatTheGeneratorDoes()
    {
        var (planA, a) = Observed(Profile(excluded: ["leg-press"]));
        var (planB, b) = Observed(Profile(excluded: ["leg-press", "hack-squat"]));

        Assert.Equal(["leg-press"], Declared(a).Select(d => d.ExerciseId));
        Assert.Equal(["hack-squat", "leg-press"], Declared(b).Select(d => d.ExerciseId));
        Assert.NotEqual(Header(a).InputFingerprint, Header(b).InputFingerprint); // the fingerprint follows what the generator receives
        var excludedB = b.Events.OfType<PatternPoolObserved>().SelectMany(e => e.Entries).Where(e => e.DiscardedBy == "Excluded").Select(e => e.ExerciseId).ToHashSet();
        Assert.Contains("hack-squat", excludedB);
        Assert.DoesNotContain("hack-squat", a.Events.OfType<PatternPoolObserved>().SelectMany(e => e.Entries).Where(e => e.DiscardedBy == "Excluded").Select(e => e.ExerciseId));
        Assert.True(planA.Succeeded && planB.Succeeded);
    }

    [Fact]
    public void DeclaringConstraintsNeverEntersTheInputFingerprint()
    {
        // Same inputs; one run declares nothing extra, the other adds a caller-side label. The generator received the same thing.
        var profile = Profile(excluded: ["squat"]);
        var (_, plain) = Observed(profile);
        var (_, labelled) = Observed(profile, context: new SelectionRunContext("corr-1", null,
            [new InheritedConstraint(InheritedConstraintKind.ExcludedByUser, "squat", InheritedConstraintOrigin.User, "profile-exclusion")]));

        Assert.Equal(Header(plain).InputFingerprint, Header(labelled).InputFingerprint);
        Assert.Equal("corr-1", Header(labelled).RunId);
    }

    // ======================================================================= tolerance (an upstream step that changes priorities)

    private static IReadOnlyList<TrainingExerciseCandidate> Deprioritised(params string[] ids) =>
        ExerciseTolerance.Deprioritise(Catalog.ToArray(), new HashSet<string>(ids, StringComparer.OrdinalIgnoreCase));

    [Fact]
    public void AToleranceStepIsDeclaredWithTheOriginalAndTheEffectivePriorityTheGeneratorWillRead()
    {
        var before = Catalog.ToArray();
        var after = Deprioritised("squat", "pause-squat", "goblet-squat");

        var changes = InheritedConstraints.PriorityChanges(before, after);

        // literals from the real catalog (85, 60, 96) and the product's penalty of 30
        Assert.Equal(
            [("goblet-squat", 96, 66), ("pause-squat", 60, 30), ("squat", 85, 55)],
            changes.Select(c => (c.ExerciseId, c.OriginalPriority!.Value, c.EffectivePriority!.Value)));
        Assert.All(changes, c =>
        {
            Assert.Equal(InheritedConstraintKind.PriorityAdjusted, c.Kind);
            Assert.Equal(InheritedConstraintOrigin.Tolerance, c.Origin);
            Assert.Equal("tolerance", c.AppliedBy);
            Assert.True(c.IsConsistent);
        });
    }

    [Fact]
    public void ADeprioritisedExerciseThatDidNotChangeIsNotDeclaredAndAnUntouchedCatalogDeclaresNothing()
    {
        var before = Catalog.ToArray();
        Assert.Empty(InheritedConstraints.PriorityChanges(before, Deprioritised()));
        Assert.Empty(InheritedConstraints.PriorityChanges(before, Deprioritised("no-such-exercise")));
        // a priority already at the floor does not move: nothing changed for the generator
        var floor = before.Select(c => c.ExerciseId == "squat" ? c with { SelectionPriority = 10 } : c).ToArray();
        var lowered = ExerciseTolerance.Deprioritise(floor, new HashSet<string> { "squat" });
        var change = Assert.Single(InheritedConstraints.PriorityChanges(floor, lowered));
        Assert.Equal((10, 0), (change.OriginalPriority, change.EffectivePriority));
        var zero = floor.Select(c => c.ExerciseId == "squat" ? c with { SelectionPriority = 0 } : c).ToArray();
        Assert.Empty(InheritedConstraints.PriorityChanges(zero, ExerciseTolerance.Deprioritise(zero, new HashSet<string> { "squat" })));
    }

    [Fact]
    public void ADifferentCatalogShapeIsRejectedInsteadOfGuessingWhichExerciseChanged()
    {
        var before = Catalog.ToArray();
        Assert.Throws<ArgumentException>(() => InheritedConstraints.PriorityChanges(before, before.Skip(1).ToArray()));
        Assert.Throws<ArgumentException>(() => InheritedConstraints.PriorityChanges(before, before.Reverse().ToArray()));
    }

    [Fact]
    public void UpstreamConstraintsArriveAfterTheOnesTheCallerAppliedAndTheGeneratorGetsTheLoweredCatalog()
    {
        var profile = Profile(excluded: ["leg-press"]);
        var lowered = Deprioritised("squat");
        var tolerance = InheritedConstraints.PriorityChanges(Catalog.ToArray(), lowered);

        var (observedPlan, recorder) = Observed(profile, lowered, upstream: tolerance);

        Assert.Equal([InheritedConstraintKind.ExcludedByUser, InheritedConstraintKind.PriorityAdjusted], Declared(recorder).Select(d => d.Kind));
        var adjusted = Declared(recorder)[1];
        Assert.Equal(("squat", 85, 55), (adjusted.ExerciseId, adjusted.OriginalPriority, adjusted.EffectivePriority));
        // what the declaration says is what the generator read: the pool score of squat is the lowered one, not the catalog's
        var score = recorder.Events.OfType<PatternPoolObserved>().SelectMany(e => e.Entries).First(e => e.ExerciseId == "squat" && e.Score is not null).Score;
        var original = Observed(profile).Recorder.Events.OfType<PatternPoolObserved>().SelectMany(e => e.Entries).First(e => e.ExerciseId == "squat" && e.Score is not null).Score;
        Assert.Equal(original - 30, score);
        // and the plan is exactly the one a caller without any observer gets from the same lowered catalog
        Assert.Equal(Plan(MesocycleGenerator.Generate(profile, 7, Slot, lowered)), Plan(observedPlan));
    }

    [Fact]
    public void AContradictoryUpstreamConstraintIsNotDeclaredAndIsCounted()
    {
        var bad = new InheritedConstraint(InheritedConstraintKind.PriorityAdjusted, "squat", InheritedConstraintOrigin.User, "tolerance", 85, 55);
        var (result, recorder) = Observed(Profile(), upstream: [bad]);

        Assert.Empty(Declared(recorder));
        Assert.Equal(1, Summary(recorder).EventConstructionFaults);
        Assert.Equal(Plan(MesocycleGenerator.Generate(Profile(), 7, Slot, Catalog)), Plan(result));
    }

    // ======================================================================= the context of the observer

    [Fact]
    public void TheObserversOwnContextSurvivesAndItsConstraintsComeFirst()
    {
        var own = new InheritedConstraint(InheritedConstraintKind.ExcludedByUser, "front-squat", InheritedConstraintOrigin.User, "outer-caller");
        var stamp = new SelectionStamp(1, 2, 3, 4, "hash", "exact");
        var (_, recorder) = Observed(Profile(excluded: ["squat"]), context: new SelectionRunContext("corr-9", stamp, [own]));

        Assert.Equal("corr-9", Header(recorder).RunId);
        Assert.Equal(stamp, Header(recorder).Stamp);
        Assert.Equal([("front-squat", "outer-caller"), ("squat", "profile-exclusion")], Declared(recorder).Select(d => (d.ExerciseId, d.AppliedBy)));
    }

    [Fact]
    public void ABrokenInnerContextDeclaresNothingIsCountedAndChangesNeitherPlanNorEvents()
    {
        var profile = Profile(excluded: ["squat"]);
        var broken = new BrokenContext();
        var result = MesocycleGenerator.Generate(profile, 7, Slot, Catalog, observer: broken);

        Assert.Equal(Plan(MesocycleGenerator.Generate(profile, 7, Slot, Catalog)), Plan(result));
        Assert.Empty(broken.Events.OfType<InheritedConstraintDeclared>());
        Assert.False(broken.Events.OfType<RunDeclared>().Single().ConstraintsDeclared);
        Assert.Equal(1, broken.Events.OfType<RunSummary>().Single().ObserverFaults);
    }

    [Fact]
    public void TheSequenceOfAnObservedRunKeepsDeclarationsRightAfterTheHeaderAndBeforeAnyBuild()
    {
        var (_, recorder) = Observed(Profile(excluded: ["squat", "leg-press"], limitations: ["Knee"]));
        var events = recorder.Events;

        Assert.Equal(Enumerable.Range(1, events.Count), events.Select(e => e.Seq));
        Assert.IsType<RunDeclared>(events[0]);
        var count = Declared(recorder).Length;
        Assert.Equal(KneeExclusions.Length + 2, count);
        Assert.All(events.Skip(1).Take(count), e => Assert.IsType<InheritedConstraintDeclared>(e));
        Assert.IsType<BuildStarted>(events[count + 1]);
        Assert.Single(events.OfType<RunDeclared>());
    }

    // ======================================================================= non-interference

    [Theory]
    [InlineData(new string[0], new string[0])]
    [InlineData(new[] { "squat", "leg-press" }, new string[0])]
    [InlineData(new string[0], new[] { "Knee" })]
    [InlineData(new[] { "reverse-lunge" }, new[] { "Knee", "Shoulder" })]
    public void ObservingNeverChangesThePlanTheErrorsOrTheInputs(string[] excluded, string[] limitations)
    {
        var profile = Profile(excluded, limitations);
        var catalogBefore = Catalog.ToArray();
        var excludedBefore = profile.ExcludedExerciseIds.ToArray();
        var limitationsBefore = profile.Limitations.ToArray();
        var plain = Plan(MesocycleGenerator.Generate(profile, 7, Slot, Catalog));

        var (observed, _) = Observed(profile);
        var tolerance = InheritedConstraints.PriorityChanges(Catalog.ToArray(), Deprioritised("squat"));
        var upstreamBefore = tolerance.ToArray();
        var (withUpstream, _) = Observed(profile, upstream: tolerance);
        var throwing = MesocycleGenerator.Generate(profile, 7, Slot, Catalog, observer: new ThrowingObserver());

        Assert.Equal(plain, Plan(observed));
        Assert.Equal(plain, Plan(withUpstream)); // the upstream list is a label: it must not change the plan of the unchanged catalog
        Assert.Equal(plain, Plan(throwing));
        Assert.Equal(catalogBefore, Catalog.ToArray());
        Assert.Equal(excludedBefore, profile.ExcludedExerciseIds.ToArray());
        Assert.Equal(limitationsBefore, profile.Limitations.ToArray());
        Assert.Equal(upstreamBefore, tolerance.ToArray());
    }

    private sealed class ThrowingObserver : ISelectionObserver
    {
        public void Observe(SelectionEvent selectionEvent) => throw new InvalidOperationException("observer failure");
    }

    [Fact]
    public void AnObserverThatThrowsAtAnyPositionLeavesTheDeclarationsAndThePlanIntact()
    {
        var profile = Profile(excluded: ["squat"], limitations: ["Knee"]);
        var plain = Plan(MesocycleGenerator.Generate(profile, 7, Slot, Catalog));
        var total = Observed(profile).Recorder.Events.Count;

        foreach (var position in new[] { 1, 2, 5, 9, 10, 11, 30, total - 1 })
        {
            var thrower = new ThrowAtPosition(position);
            var result = MesocycleGenerator.Generate(profile, 7, Slot, Catalog, observer: thrower);
            Assert.Equal(plain, Plan(result));
            Assert.Equal(total, thrower.Events.Count);
            Assert.Equal(KneeExclusions.Length + 1, thrower.Events.OfType<InheritedConstraintDeclared>().Count());
        }
    }

    private sealed class ThrowAtPosition(int position) : ISelectionObserver
    {
        public List<SelectionEvent> Events { get; } = [];
        public void Observe(SelectionEvent selectionEvent)
        {
            Events.Add(selectionEvent);
            if (Events.Count == position) throw new InvalidOperationException("observer failure");
        }
    }

    [Fact]
    public void ConcurrentRunsEachCarryOnlyTheirOwnConstraints()
    {
        var exclusions = new[] { "squat", "leg-press", "hack-squat", "goblet-squat", "front-squat", "db-squat", "pause-squat", "zercher-squat" };
        var results = new (string Excluded, string[] Declared, string Plan)[exclusions.Length];
        Parallel.For(0, exclusions.Length, new ParallelOptions { MaxDegreeOfParallelism = 8 }, i =>
        {
            var (result, recorder) = Observed(Profile(excluded: [exclusions[i]], limitations: i % 2 == 0 ? ["Knee"] : []));
            results[i] = (exclusions[i], Declared(recorder).Select(d => d.ExerciseId).ToArray(), Plan(result));
        });

        for (var i = 0; i < exclusions.Length; i++)
        {
            var expected = i % 2 == 0 ? new[] { exclusions[i] }.Concat(KneeExclusions).ToArray() : [exclusions[i]];
            Assert.Equal(expected, results[i].Declared);
            Assert.Equal(Plan(MesocycleGenerator.Generate(Profile(excluded: [exclusions[i]], limitations: i % 2 == 0 ? ["Knee"] : []), 7, Slot, Catalog)), results[i].Plan);
        }
    }

    [Fact]
    public void ReentrantGenerationFromInsideTheObserverKeepsEachRunsConstraints()
    {
        var innerRecorder = new Recorder();
        var outerProfile = Profile(excluded: ["squat"]);
        var innerProfile = Profile(excluded: ["leg-press"], limitations: ["Knee"]);
        var done = false;
        var outer = new ReentrantObserver(() =>
        {
            if (done) return;
            done = true;
            MesocycleGenerator.Generate(innerProfile, 7, Slot, Catalog, observer: innerRecorder);
        });

        var result = MesocycleGenerator.Generate(outerProfile, 7, Slot, Catalog, observer: outer);

        Assert.Equal(["squat"], outer.Events.OfType<InheritedConstraintDeclared>().Select(d => d.ExerciseId));
        Assert.Equal(["leg-press", .. KneeExclusions], innerRecorder.Events.OfType<InheritedConstraintDeclared>().Select(d => d.ExerciseId));
        Assert.Equal(Plan(MesocycleGenerator.Generate(outerProfile, 7, Slot, Catalog)), Plan(result));
        Assert.Equal(Enumerable.Range(1, outer.Events.Count), outer.Events.Select(e => e.Seq));
        Assert.Equal(Enumerable.Range(1, innerRecorder.Events.Count), innerRecorder.Events.Select(e => e.Seq));
    }

    private sealed class ReentrantObserver(Action once) : ISelectionObserver
    {
        public List<SelectionEvent> Events { get; } = [];
        public void Observe(SelectionEvent selectionEvent) { Events.Add(selectionEvent); once(); }
    }

    [Fact]
    public void TheSameRunTwiceDeclaresTheSameThingTwice()
    {
        var profile = Profile(excluded: ["squat", "leg-press"], limitations: ["Knee"]);
        string Text(Recorder r) => string.Join("|", r.Events.Select(e => $"{e.Seq}:{e.GetType().Name}:" + (e is InheritedConstraintDeclared d ? $"{d.Kind}/{d.ExerciseId}/{d.AppliedBy}" : "")));

        Assert.Equal(Text(Observed(profile).Recorder), Text(Observed(profile).Recorder));
    }
}
