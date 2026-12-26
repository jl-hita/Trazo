using System.Text.Json;
using Trazo.Application.EngineConfig;
using Trazo.Application.Planning;
using Trazo.Infrastructure.EngineConfig;
using Trazo.Training;
using Xunit;

namespace Trazo.UnitTests.EngineConfig.F9;

/// <summary>F13.5: the explanation recorder watches the same run as the objective steering, through a composite that gives it no say in steering, context or errors.</summary>
public sealed class ComposedObserverTests : F9Base
{
    private static IReadOnlyList<(string Name, PlanProfile Profile, int Seed)> Scenarios() =>
        Sequential.SeqRunner.Battery().Where(s => s.Family is "ref-grid" or "ref-extra-seed" or "ref-declared-lifts").Take(16).Select(s => (s.Name, s.Profile, s.Seed)).ToArray();

    private async Task<(EngineSnapshot Candidate, IReadOnlyCollection<TrainingExerciseCandidate> Catalog)> CandidateAsync()
    {
        await LegacyReadyAsync();
        var report = await PublishAsync();
        Assert.True(report.Accepted, string.Join("; ", report.Findings));
        var candidate = await WithToolsAsync((_, service, _, _) => service.VerifyConfigurationAsync(2));
        using var db = Fixture.NewContext();
        var catalog = ExerciseCandidateMapper.Map(await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ToListAsync(
            Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.AsNoTracking(db.ExerciseCatalog)), candidate.Context).Candidates;
        return (candidate, catalog);
    }

    private static string Plan(MesocycleGeneration g) => F9Json.WithoutSeedingMinute(JsonSerializer.Serialize(g with { Recorder = null }));

    [Fact]
    public async Task WithTheObjectiveRuleTheRecorderChangesNeitherThePlanNorTheSteeringOutcomes()
    {
        var (candidate, catalog) = await CandidateAsync();
        var recordedSomething = 0;
        foreach (var (name, profile, seed) in Scenarios())
        {
            var slot = new MesocycleSlot(1, 1, "accumulation", 1, 4);
            var plainSteering = candidate.Context.Objective!.Steering(profile.Goal.ToString(), seed, catalog, null, null);
            var plain = MesocycleGenerator.Generate(profile, seed, slot, catalog, observer: plainSteering);
            var recorder = new DecisionRecorder();
            var composedSteering = candidate.Context.Objective!.Steering(profile.Goal.ToString(), seed, catalog, null, null);
            var composed = MesocycleGenerator.Generate(profile, seed, slot, catalog, observer: composedSteering, recorder: recorder);
            Assert.True(plain.Succeeded && composed.Succeeded, name);
            Assert.Equal(Plan(plain), Plan(composed));
            Assert.Equal(plainSteering.Outcomes.Select(o => (o.GapId, o.Selected, o.Axis)), composedSteering.Outcomes.Select(o => (o.GapId, o.Selected, o.Axis)));
            Assert.Same(recorder, composed.Recorder);
            Assert.False(recorder.Truncated, name);
            if (recorder.Placed().Count > 0) recordedSomething++;
        }
        Assert.True(recordedSomething > 0, "the recorder saw nothing in any scenario of the battery");
    }

    [Fact]
    public async Task WithTheLegacyRuleAndNoObserverTheRecorderAloneChangesNothing()
    {
        await LegacyReadyAsync();
        var snapshot = await SnapshotAsync();
        Assert.Null(snapshot.Context.Objective);
        using var db = Fixture.NewContext();
        var catalog = ExerciseCandidateMapper.Map(await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ToListAsync(
            Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.AsNoTracking(db.ExerciseCatalog)), snapshot.Context).Candidates;
        foreach (var (name, profile, seed) in Scenarios())
        {
            var slot = new MesocycleSlot(1, 1, "accumulation", 1, 4);
            var plain = MesocycleGenerator.Generate(profile, seed, slot, catalog);
            var recorded = MesocycleGenerator.Generate(profile, seed, slot, catalog, recorder: new DecisionRecorder());
            Assert.Equal(Plan(plain), Plan(recorded));
            Assert.Null(plain.Recorder);
            Assert.NotNull(recorded.Recorder);
            Assert.False(recorded.Recorder!.Truncated, name);
        }
    }

    private sealed class Throwing(List<SelectionEvent> seen) : ISelectionObserver, ISelectionSteering
    {
        public SelectionRunContext? Context => new("corr", null, []);
        public void Observe(SelectionEvent selectionEvent) { seen.Add(selectionEvent); throw new InvalidOperationException("primary fault"); }
        public string? Prefer(SteeringPoint point) => "steered";
    }

    [Fact]
    public void ThePrimaryKeepsSteeringAndContextAndItsFaultStillSurfacesAfterTheRecorderSawTheEvent()
    {
        var seen = new List<SelectionEvent>();
        var recorder = new DecisionRecorder();
        var composite = new CompositeSelectionObserver(new Throwing(seen), recorder);
        Assert.Equal("corr", composite.Context!.CorrelationId);
        Assert.Equal("steered", composite.Prefer(null!));
        var started = new BuildStarted(1, false, false, 1, "Hypertrophy", "Intermediate") { Seq = 1 };
        Assert.Throws<InvalidOperationException>(() => composite.Observe(started));
        Assert.Single(seen);                  // the primary saw it
    }

    private sealed class Quiet : ISelectionObserver
    {
        public int Count;
        public void Observe(SelectionEvent selectionEvent) => Count++;
    }

    [Fact]
    public void ARecorderThatFaultsNeverReachesThePrimaryAndMarksItsOwnRecordAsCut()
    {
        var quiet = new Quiet();
        var recorder = new DecisionRecorder();
        var composite = new CompositeSelectionObserver(quiet, recorder);
        recorder.MarkFaulted();
        composite.Observe(new BuildStarted(1, false, false, 1, "Hypertrophy", "Intermediate"));
        Assert.Equal(1, quiet.Count);
        Assert.True(recorder.Truncated);
        Assert.Null((new Quiet() as ISelectionObserver).Context);
        Assert.Null(new CompositeSelectionObserver(quiet, recorder).Prefer(null!));      // a primary that does not steer answers nothing
    }

    [Fact]
    public void ComposeReturnsTheCallersObserverUntouchedWhenThereIsNoRecorderAndTheRecorderAloneWhenThereIsNoObserver()
    {
        var quiet = new Quiet();
        var recorder = new DecisionRecorder();
        Assert.Same(quiet, CompositeSelectionObserver.Compose(quiet, null));
        Assert.Same(recorder, CompositeSelectionObserver.Compose(null, recorder));
        Assert.Null(CompositeSelectionObserver.Compose(null, null));
        Assert.IsType<CompositeSelectionObserver>(CompositeSelectionObserver.Compose(quiet, recorder));
    }
}
