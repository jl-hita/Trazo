using System.Text.Json;
using System.Text.Json.Nodes;
using Trazo.Application.Planning;
using Trazo.Training;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>
/// F13.3. A decision about a prescription is stored once with its author, what it replaced and how far it reached; later decisions point back at it and never edit it;
/// an engine reason stops applying the moment someone else decides; the volume after a swap is read from the exercise really prescribed; and the explanation contract
/// carries only what a stored decision proves.
/// </summary>
public sealed class DecisionAuthorshipTests
{
    private static readonly IReadOnlyCollection<TrainingExerciseCandidate> Real = RealCatalog.Candidates();
    private static readonly string[] Chest = [.. Real.Where(c => c.PrimaryMuscleGroups.Contains(TrainingMuscleGroup.Chest) && c.MovementPattern != TrainingMovementPattern.Accessory)
        .Select(c => c.ExerciseId).Order(StringComparer.Ordinal).Take(3)];
    private static readonly Guid Session = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid Block = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly DateTimeOffset T0 = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    private static TrainingExerciseCandidate C(string id) => Real.Single(c => c.ExerciseId == id);

    private static string Prescribe(params string[] ids) => PrescriptionJson.Serialize(ids.Select((id, i) =>
        new TrainingExercisePrescription(id, C(id).CatalogVersion, C(id).Name, i + 1, 3, 8, 12, 2m, 120, TrainingProgressionRule.DoubleProgression, "test",
            C(id).PrimaryMuscleGroups, C(id).SecondaryMuscleGroups, EffectiveSecondaryMuscleGroups: C(id).EffectiveSecondaryMuscleGroups ?? [], MuscleContributions: C(id).MuscleContributions)));

    private static AlternativeComparison Said(string similarity) => new("direct", similarity, ["Triceps"], [], true, false);

    /// <summary>One swap exactly as the service stores it: the trace with the exact prescriptions, then the decision.</summary>
    private sealed record Swapped(StoredDecision Row, string After, DecisionRecord Decision);

    private Swapped Swap(string before, string from, string to, DateTimeOffset at, IReadOnlyList<StoredDecision> prior, string similarity = "similar")
    {
        Assert.True(TrainingAdaptationPrescriptionAdjuster.TrySwapExercise(before, from, C(to), out var after, out _));
        var slot = DecisionHistory.Resolve(Session, from, PrescriptionJson.SwappedFrom(before, from), prior);
        var decision = DecisionAuthorship.ForUserSwap(from, to, PrescriptionChangeTrace.SessionScope, at, Block, 1, [slot], Said(similarity));
        var trace = PrescriptionChangeTrace.Serialize([new SessionChange(PrescriptionChangeTrace.Modified, Session, Block, 1, 1, before, after)], PrescriptionChangeTrace.SessionScope);
        var json = DecisionAuthorship.Attach(trace, decision);
        return new Swapped(new StoredDecision(Guid.NewGuid(), at, json), after, decision);
    }

    // ------------------------------------------------------------------ storage

    [Fact]
    public void ADecisionIsStoredNextToTheTraceAndReadsBackExactly()
    {
        var swap = Swap(Prescribe(Chest[0]), Chest[0], Chest[1], T0, []);
        var read = DecisionAuthorship.Read(swap.Row.ChangesJson);
        Assert.Equal(DecisionReadState.Valid, read.State);
        Assert.Equal(JsonSerializer.Serialize(swap.Decision), JsonSerializer.Serialize(read.Record));
        Assert.Equal("user", read.Record!.Author); Assert.Equal(Chest[0], read.Record.OriginalExerciseId); Assert.Equal(Chest[1], read.Record.ReplacementExerciseId);
        Assert.Equal(PrescriptionChangeTrace.SessionScope, read.Record.Scope); Assert.Equal(DecisionStatuses.Applied, read.Record.Status); Assert.Equal(DecisionReasons.UserChoice, read.Record.Reason);
        Assert.Equal(Block, read.Record.MesocycleId); Assert.Equal(T0, read.Record.DecidedAt);
        // The trace readers that predate the decision still read the same row.
        Assert.Single(PrescriptionChangeTrace.Read(swap.Row.ChangesJson!));
        Assert.Equal(PrescriptionChangeTrace.SessionScope, PrescriptionChangeTrace.ReadScope(swap.Row.ChangesJson));
        Assert.Equal(PrescriptionChangeTrace.SchemaVersion, (int)JsonNode.Parse(swap.Row.ChangesJson!)!["schemaVersion"]!);
    }

    [Fact]
    public void ARowWrittenBeforeDecisionsWereRecordedReadsAsAbsentAndNeverAsAnEngineDecision()
    {
        var legacy = """{"schemaVersion":2,"scope":"session","sessions":[]}""";
        Assert.Equal(DecisionReadState.Absent, DecisionAuthorship.Read(legacy).State);
        Assert.Equal(DecisionReadState.Absent, DecisionAuthorship.Read(null).State);
        Assert.Equal(DecisionReadState.Absent, DecisionAuthorship.Read("""{"schemaVersion":1,"sessions":[]}""").State);
        // A swapped exercise whose swap has no record is an unrecorded change: no author, and no engine reason.
        var before = Prescribe(Chest[0]);
        Assert.True(TrainingAdaptationPrescriptionAdjuster.TrySwapExercise(before, Chest[0], C(Chest[1]), out var after, out _));
        var slot = DecisionHistory.Of(Session, Chest[1], PrescriptionJson.SwappedFrom(after, Chest[1]), [new StoredDecision(Guid.NewGuid(), T0, legacy)]);
        Assert.Null(slot.Author); Assert.False(slot.EngineReasonApplies); Assert.Equal(SupersedesBasis.UnrecordedChange, slot.Basis); Assert.Empty(slot.Chain);
    }

    [Theory]
    [InlineData("author", "robot")]
    [InlineData("status", "maybe")]
    [InlineData("kind", "teleport")]
    [InlineData("schema", "decision-authorship/9")]
    [InlineData("reason", "because")]
    [InlineData("scope", "forever")]
    public void APresentButUnreadableDecisionFailsClosedInsteadOfBeingIgnored(string field, string value)
    {
        var swap = Swap(Prescribe(Chest[0]), Chest[0], Chest[1], T0, []);
        var root = JsonNode.Parse(swap.Row.ChangesJson!)!.AsObject(); root["decision"]![field] = value;
        var read = DecisionAuthorship.Read(root.ToJsonString());
        Assert.Equal(DecisionReadState.Unreadable, read.State); Assert.Null(read.Record); Assert.NotNull(read.Problem);
        // An unknown field is not skipped either.
        root = JsonNode.Parse(swap.Row.ChangesJson!)!.AsObject(); root["decision"]!["surprise"] = 1;
        Assert.Equal(DecisionReadState.Unreadable, DecisionAuthorship.Read(root.ToJsonString()).State);
        // And an exercise that has an unreadable decision on the plan is not claimed as the engine's own.
        var slot = DecisionHistory.Of(Session, Chest[2], null, [new StoredDecision(Guid.NewGuid(), T0, root.ToJsonString())]);
        Assert.False(slot.EngineReasonApplies);
    }

    [Fact]
    public void ADecisionIsWrittenOnceAndAttachingAnotherIsRefused()
    {
        var swap = Swap(Prescribe(Chest[0]), Chest[0], Chest[1], T0, []);
        Assert.Throws<InvalidOperationException>(() => DecisionAuthorship.Attach(swap.Row.ChangesJson!, swap.Decision));
    }

    [Fact]
    public void AppendingMoreSessionsToATraceKeepsTheDecisionAsItWas()
    {
        var swap = Swap(Prescribe(Chest[0]), Chest[0], Chest[1], T0, []);
        var more = PrescriptionChangeTrace.Append(swap.Row.ChangesJson, [new SessionChange(PrescriptionChangeTrace.Modified, Guid.NewGuid(), Block, 1, 2, "[]", "[]")]);
        Assert.Equal(JsonSerializer.Serialize(swap.Decision), JsonSerializer.Serialize(DecisionAuthorship.Read(more).Record));
    }

    // ------------------------------------------------------------------ successive decisions

    [Fact]
    public void SuccessiveSwapsEachPointBackAtTheDecisionTheyReplaceAndNoneIsRewritten()
    {
        var one = Swap(Prescribe(Chest[0]), Chest[0], Chest[1], T0, []);
        var firstStored = one.Row.ChangesJson;
        var two = Swap(one.After, Chest[1], Chest[2], T0.AddDays(1), [one.Row]);
        var back = Swap(two.After, Chest[2], Chest[0], T0.AddDays(2), [one.Row, two.Row]);

        Assert.Equal(SupersedesBasis.EngineSelection, one.Decision.Slots.Single().Basis);                 // the first swap replaced the engine's own choice
        Assert.Equal(SupersedesBasis.Adaptation, two.Decision.Slots.Single().Basis);
        Assert.Equal(one.Row.AdaptationId, two.Decision.Slots.Single().AdaptationId);                     // the second replaced the first
        Assert.Equal(two.Row.AdaptationId, back.Decision.Slots.Single().AdaptationId);
        Assert.Equal(firstStored, one.Row.ChangesJson);                                                    // the original decision is exactly as it was written

        var all = new[] { one.Row, two.Row, back.Row };
        var slot = DecisionHistory.Of(Session, Chest[0], PrescriptionJson.SwappedFrom(back.After, Chest[0]), all);
        Assert.Equal("user", slot.Author); Assert.False(slot.EngineReasonApplies);                         // back to the engine's first choice, but now by the user's decision
        Assert.Equal([back.Row.AdaptationId, two.Row.AdaptationId, one.Row.AdaptationId], slot.Chain.Select(l => l.AdaptationId));
        Assert.Equal(SupersedesBasis.EngineSelection, slot.Chain[^1].Basis);
    }

    [Fact]
    public void AnExerciseNobodyChangedStillBelongsToTheEngineAndKeepsItsReason()
    {
        var untouched = DecisionHistory.Of(Session, Chest[2], null, []);
        Assert.Equal("engine", untouched.Author); Assert.True(untouched.EngineReasonApplies); Assert.Equal(SupersedesBasis.EngineSelection, untouched.Basis);
        var one = Swap(Prescribe(Chest[0], Chest[2]), Chest[0], Chest[1], T0, []);
        Assert.True(DecisionHistory.Of(Session, Chest[2], null, [one.Row]).EngineReasonApplies);          // a decision about another slot does not touch it
        Assert.False(DecisionHistory.Of(Session, Chest[1], null, [one.Row]).EngineReasonApplies);
    }

    [Fact]
    public void ABlockScopedSwapRecordsWhatItReplacedInEachSessionItReached()
    {
        var s2 = Guid.NewGuid();
        var prior = Swap(Prescribe(Chest[0]), Chest[0], Chest[1], T0, []);          // session 1 already had its own earlier swap Chest0 -> Chest1
        var slots = new[]
        {
            DecisionHistory.Resolve(Session, Chest[1], PrescriptionJson.SwappedFrom(prior.After, Chest[1]), [prior.Row]),
            DecisionHistory.Resolve(s2, Chest[1], null, [prior.Row])
        };
        Assert.Equal(SupersedesBasis.Adaptation, slots[0].Basis); Assert.Equal(prior.Row.AdaptationId, slots[0].AdaptationId);
        Assert.Equal(SupersedesBasis.EngineSelection, slots[1].Basis); Assert.Null(slots[1].AdaptationId);
        var decision = DecisionAuthorship.ForUserSwap(Chest[1], Chest[2], PrescriptionChangeTrace.BlockScope, T0.AddDays(1), Block, 3, slots, null);
        Assert.Equal(DecisionStatuses.PartiallyApplied, decision.Status);                                  // asked for three sessions, reached two
        Assert.Equal(2, decision.SessionsApplied); Assert.Equal(3, decision.SessionsRequested);
    }

    // ------------------------------------------------------------------ what the user's choice does to explanations and volume

    [Fact]
    public void AfterTheUsersSwapTheEnginesReasonIsNotApplicableEvenIfItWasRecorded()
    {
        var swap = Swap(Prescribe(Chest[0]), Chest[0], Chest[1], T0, []);
        var slot = DecisionHistory.Of(Session, Chest[1], PrescriptionJson.SwappedFrom(swap.After, Chest[1]), [swap.Row]);
        var engineFacts = new EngineSelectionFacts([new("ROLE.MAIN_PATTERN", new Dictionary<string, string>())], null, null, null, null, false);
        var volume = PrescriptionVolumeChange.Of(swap.Row.ChangesJson!, "user");
        var e = DecisionExplanations.ForSlot(slot, swap.Decision, engineFacts, volume);
        Assert.Equal("user", e.Author); Assert.False(e.EngineReasonApplies);
        Assert.All(ExplanationAspects.EngineReasons, aspect =>
        {
            var section = e.Sections.Single(s => s.Aspect == aspect);
            Assert.Equal(ExplanationBasis.NotApplicable, section.Basis); Assert.Empty(section.Facts);       // the recorded engine facts do not travel to the replacement
        });
        var authorship = e.Sections.Single(s => s.Aspect == ExplanationAspects.Authorship);
        Assert.Contains(authorship.Facts, f => f.Code == "AUTHOR.SWAP" && f.Values["from"] == Chest[0] && f.Values["to"] == Chest[1]);
        Assert.Contains(authorship.Facts, f => f.Code == "AUTHOR.SUPERSEDED" && f.Values["author"] == "engine");
        // The finder's statement is kept in its own category: similar stays similar and nothing says equivalent.
        Assert.Equal("similar", authorship.Facts.Single(f => f.Code == "COMPARISON.FINDER").Values["similarity"]);
        Assert.DoesNotContain("equivalent", JsonSerializer.Serialize(e), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TheVolumeAfterASwapComesFromTheExerciseReallyPrescribedAndNamesTheAuthor()
    {
        var swap = Swap(Prescribe(Chest[0]), Chest[0], Chest[1], T0, []);
        var volume = PrescriptionVolumeChange.Of(swap.Row.ChangesJson!, "user");
        var chest = volume.Muscles.Single(m => m.Muscle == TrainingMuscleGroup.Chest);
        Assert.Contains(chest.Exercises, x => x.ExerciseId == Chest[1] && x.Kind == ExerciseChangeKind.Replaced && x.ReplacedExerciseId == Chest[0]);
        Assert.Contains(chest.Exercises, x => x.ExerciseId == Chest[0] && x.Kind == ExerciseChangeKind.Removed);
        var after = PrescriptionJson.Read(swap.After);
        Assert.Equal(TrainingVolumeBreakdown.Of(after)[TrainingMuscleGroup.Chest].TotalEquivalent, chest.After!.TotalEquivalent);   // the "after" is the stored prescription, not a rerun
        var explanation = DecisionExplanations.ForSlot(DecisionHistory.Of(Session, Chest[1], Chest[0], [swap.Row]), swap.Decision, null, volume);
        var cause = explanation.Sections.Single(s => s.Aspect == ExplanationAspects.VolumeChange).Facts.First(f => f.Code == "VOLUME.CAUSE");
        Assert.Equal("SWAP", cause.Values["cause"]); Assert.Equal("user", cause.Values["author"]);
    }

    // ------------------------------------------------------------------ the explanation does not invent

    [Fact]
    public void AnEngineChoiceWithNothingRecordedSaysNotRecordedAndNeverFillsAReason()
    {
        var slot = DecisionHistory.Of(Session, Chest[0], null, []);
        var e = DecisionExplanations.ForSlot(slot, null, null, null);
        Assert.All(ExplanationAspects.EngineReasons, a => Assert.Equal(ExplanationBasis.NotRecorded, e.Sections.Single(s => s.Aspect == a).Basis));
        Assert.Equal(ExplanationBasis.NotRecorded, e.Sections.Single(s => s.Aspect == ExplanationAspects.VolumeChange).Basis);
        Assert.NotEqual(ExplanationBasis.Demonstrated, e.Basis);
        Assert.Contains(e.Sections.Single(s => s.Aspect == ExplanationAspects.Uncertainty).Facts, f => f.Code == "UNCERTAINTY.NOT_RECORDED" && f.Values["aspect"] == ExplanationAspects.IntrinsicPriority);
    }

    [Fact]
    public void RecordedEngineFactsAreShownOnlyForTheEnginesOwnChoiceAndATruncatedRecordIsPartial()
    {
        var slot = DecisionHistory.Of(Session, Chest[0], null, []);
        ExplanationFact Fact(string code) => new(code, new Dictionary<string, string>());
        var full = new EngineSelectionFacts([Fact("DECISION.CRITERION")], [Fact("NEED.MUSCLE_BELOW_RANGE")], [Fact("DECISION.TIE")], [Fact("CONSTRAINT.EQUIPMENT")], [Fact("CONTINUITY.ROTATION")], false);
        var shown = DecisionExplanations.ForSlot(slot, null, full, null);
        Assert.Equal(ExplanationBasis.Demonstrated, shown.Sections.Single(s => s.Aspect == ExplanationAspects.IntrinsicPriority).Basis);
        Assert.Equal("DECISION.CRITERION", shown.Sections.Single(s => s.Aspect == ExplanationAspects.IntrinsicPriority).Facts.Single().Code);
        var truncated = DecisionExplanations.ForSlot(slot, null, full with { Truncated = true }, null);
        Assert.All(ExplanationAspects.EngineReasons, a => Assert.Equal(ExplanationBasis.Partial, truncated.Sections.Single(s => s.Aspect == a).Basis));
        var missingOne = DecisionExplanations.ForSlot(slot, null, full with { Continuity = null }, null);
        Assert.Equal(ExplanationBasis.NotRecorded, missingOne.Sections.Single(s => s.Aspect == ExplanationAspects.Continuity).Basis);
    }

    [Fact]
    public void ParticipationWithoutMagnitudeIsReportedAsItselfNeverAsAnAmountOfVolume()
    {
        var plank = Real.Single(c => c.ExerciseId == "plank");
        TrainingExercisePrescription Rx(TrainingExerciseCandidate c, IReadOnlyList<TrainingMuscleGroup>? without) => new(c.ExerciseId, c.CatalogVersion, c.Name, 1, 3, 8, 12, 2m, 120, TrainingProgressionRule.DoubleProgression, "test",
            c.PrimaryMuscleGroups, c.SecondaryMuscleGroups, EffectiveSecondaryMuscleGroups: c.EffectiveSecondaryMuscleGroups ?? [], MuscleContributions: c.MuscleContributions?.Where(p => without is null || !without.Contains(p.Key)).ToDictionary(p => p.Key, p => p.Value),
            ParticipatingWithoutMagnitude: without);
        var before = PrescriptionJson.Serialize([Rx(plank, [TrainingMuscleGroup.Abdominals])]);
        var after = PrescriptionJson.Serialize([Rx(plank, [TrainingMuscleGroup.Abdominals]) with { Sets = 5 }]);
        var volume = PrescriptionVolumeChange.Of([new SessionChange(PrescriptionChangeTrace.Modified, Session, Block, 1, 1, before, after)], "user");
        var e = DecisionExplanations.ForSlot(DecisionHistory.Of(Session, "plank", null, []), null, null, volume);
        var participation = e.Sections.Single(s => s.Aspect == ExplanationAspects.Participation);
        var fact = Assert.Single(participation.Facts, f => f.Code == "PARTICIPATION.NOT_ESTIMATED");
        Assert.Equal("3", fact.Values["setsBefore"]); Assert.Equal("5", fact.Values["setsAfter"]);
        // The volume section does not count those sets as an amount of equivalent volume for the muscle.
        Assert.DoesNotContain(e.Sections.Single(s => s.Aspect == ExplanationAspects.VolumeChange).Facts, f => f.Code == "VOLUME.CHANGE" && f.Values["muscle"] == "Abdominals" && f.Values["difference"] != "0");
    }

    // ------------------------------------------------------------------ access

    [Theory]
    [InlineData(true, true, false, ExplanationAccess.Full)]
    [InlineData(true, true, true, ExplanationAccess.ReadOnlyHistory)]
    [InlineData(false, true, true, ExplanationAccess.ReadOnlyHistory)]
    [InlineData(false, true, false, ExplanationAccess.None)]
    [InlineData(true, false, false, ExplanationAccess.None)]
    [InlineData(false, false, false, ExplanationAccess.None)]
    public void OnlyAGeneratedPlanHasExplanationsAndAManualPlanNeverReceivesAny(bool premium, bool generated, bool lapsed, ExplanationAccess expected) =>
        Assert.Equal(expected, ExplanationPolicy.For(premium, generated, lapsed));

    // ------------------------------------------------------------------ determinism

    [Fact]
    public void TheSameStoredDecisionsGiveTheSameExplanationWhateverTheOrderTheRowsComeIn()
    {
        var one = Swap(Prescribe(Chest[0]), Chest[0], Chest[1], T0, []);
        var two = Swap(one.After, Chest[1], Chest[2], T0.AddDays(1), [one.Row]);
        var a = DecisionHistory.Of(Session, Chest[2], Chest[1], [one.Row, two.Row]);
        var b = DecisionHistory.Of(Session, Chest[2], Chest[1], [two.Row, one.Row]);
        Assert.Equal(JsonSerializer.Serialize(a), JsonSerializer.Serialize(b));
        var volume = PrescriptionVolumeChange.Of(two.Row.ChangesJson!, "user");
        Assert.Equal(JsonSerializer.Serialize(DecisionExplanations.ForSlot(a, two.Decision, null, volume)), JsonSerializer.Serialize(DecisionExplanations.ForSlot(b, two.Decision, null, volume)));
    }
}
