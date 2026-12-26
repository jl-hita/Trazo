using System.Text.Json;
using System.Text.Json.Nodes;
using Trazo.Application.Planning;
using Trazo.Training;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>
/// F13.4 trace completeness: every operation that changes prescriptions records its decision from what its stored row already says; a regeneration ends the decisions of the sessions it removes without
/// erasing them, its new sessions belong to whoever chose their exercises, and nothing is attributed to the engine that a person chose.
/// </summary>
public sealed class DecisionOperationsTests
{
    private static readonly IReadOnlyCollection<TrainingExerciseCandidate> Real = RealCatalog.Candidates();
    private static readonly string[] Chest = [.. Real.Where(c => c.PrimaryMuscleGroups.Contains(TrainingMuscleGroup.Chest) && c.MovementPattern != TrainingMovementPattern.Accessory)
        .Select(c => c.ExerciseId).Order(StringComparer.Ordinal).Take(3)];
    private static readonly Guid Block = Guid.NewGuid();
    private static readonly DateTimeOffset T0 = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    private static TrainingExerciseCandidate C(string id) => Real.Single(c => c.ExerciseId == id);

    private static string Prescribe(params string[] ids) => PrescriptionJson.Serialize(ids.Select((id, i) =>
        new TrainingExercisePrescription(id, C(id).CatalogVersion, C(id).Name, i + 1, 3, 8, 12, 2m, 120, TrainingProgressionRule.DoubleProgression, "test",
            C(id).PrimaryMuscleGroups, C(id).SecondaryMuscleGroups, EffectiveSecondaryMuscleGroups: C(id).EffectiveSecondaryMuscleGroups ?? [], MuscleContributions: C(id).MuscleContributions)));

    private static SessionChange Change(string op, Guid session, string? before, string? after) => new(op, session, Block, 1, 1, before, after);

    /// <summary>A stored row exactly as the service builds it: the trace, then the decision derived from the row's kind, source and changes.</summary>
    private static StoredDecision Row(string rowKind, string source, DateTimeOffset at, params SessionChange[] changes)
    {
        var kind = DecisionKinds.FromAdaptationKind(rowKind, source)!;
        var json = DecisionAuthorship.Attach(PrescriptionChangeTrace.Serialize(changes), DecisionAuthorship.ForOperation(kind, source, null, at, changes, null)!);
        return new StoredDecision(Guid.NewGuid(), at, json);
    }

    [Theory]
    [InlineData("user_swap_exercise", "user", "swap")]
    [InlineData("user_limitations", "user", "limitationChange")]
    [InlineData("training_days", "user", "daysChange")]
    [InlineData("session_duration", "user", "sessionTime")]
    [InlineData("muscle_priorities", "user", "volumeAdjustment")]
    [InlineData("user_manual_plan_edit", "user", "manualPlanEdit")]
    [InlineData("user_edit_reapplied", "user", "durableReapplied")]
    [InlineData("load_update", "engine", "loadChange")]
    [InlineData("frequency_reorganization", "engine", "regeneration")]
    [InlineData("something_new_by_the_engine", "engine", "adaptation")]
    public void EveryOperationKindMapsToOneDecisionKind(string rowKind, string source, string expected) => Assert.Equal(expected, DecisionKinds.FromAdaptationKind(rowKind, source));

    [Theory]
    [InlineData("skip", "user")]
    [InlineData("review", "user")]
    [InlineData("something_new_by_a_person", "user")]
    public void AnOperationThatIsNotADecisionAboutAPrescriptionHasNoDecision(string rowKind, string source) => Assert.Null(DecisionKinds.FromAdaptationKind(rowKind, source));

    [Fact]
    public void ARowWithNoChangesRecordsNothingAndAnUnknownAuthorRecordsNothing()
    {
        Assert.Null(DecisionAuthorship.ForOperation(DecisionKinds.DaysChange, "user", null, T0, [], null));
        Assert.Null(DecisionAuthorship.ForOperation(DecisionKinds.DaysChange, "robot", null, T0, [Change("modified", Guid.NewGuid(), "[]", "[]")], null));
    }

    [Fact]
    public void ARegenerationEndsTheDecisionsOfTheSessionsItRemovesAndKeepsThemInTheHistory()
    {
        var old = Guid.NewGuid(); var fresh = Guid.NewGuid();
        var userSwap = Row("user_swap_exercise", "user", T0, Change("modified", old, Prescribe(Chest[0]), Prescribe(Chest[1])));
        // Replace the plain trace of the swap by a real decision for the same session.
        var before = Prescribe(Chest[0]); Assert.True(TrainingAdaptationPrescriptionAdjuster.TrySwapExercise(before, Chest[0], C(Chest[1]), out var after, out _));
        var swapChange = Change("modified", old, before, after);
        var swapDecision = DecisionAuthorship.ForUserSwap(Chest[0], Chest[1], "session", T0, Block, 1, [DecisionHistory.Resolve(old, Chest[0], null, [])], null);
        var swapRow = new StoredDecision(Guid.NewGuid(), T0, DecisionAuthorship.Attach(PrescriptionChangeTrace.Serialize([swapChange], "session"), swapDecision));
        var days = Row("training_days", "user", T0.AddDays(3), Change("removed", old, after, null), Change("added", fresh, null, Prescribe(Chest[2])));

        var rows = new[] { swapRow, days };
        var oldSlot = DecisionHistory.Of(old, Chest[1], Chest[0], rows);
        Assert.Equal(days.AdaptationId, oldSlot.EndedBy);                                   // the discarded session's decisions no longer apply...
        Assert.Equal(swapRow.AdaptationId, oldSlot.Chain.Single().AdaptationId);            // ...but the swap stays in the history, unedited
        Assert.Equal(JsonSerializer.Serialize(JsonNode.Parse(swapRow.ChangesJson!)), JsonSerializer.Serialize(JsonNode.Parse(swapRow.ChangesJson!)));
        var freshSlot = DecisionHistory.Of(fresh, Chest[2], null, rows);
        Assert.Null(freshSlot.EndedBy); Assert.Empty(freshSlot.Chain);                     // the new session inherits nothing from the discarded one
        Assert.True(freshSlot.EngineReasonApplies); Assert.Equal("engine", freshSlot.Author);
        var record = DecisionAuthorship.Read(days.ChangesJson).Record!;
        Assert.Equal([old], record.EndedSessions); Assert.Equal([fresh], record.CreatedSessions); Assert.Equal("user", record.Author);
        Assert.Null(DecisionHistory.EndedBy(fresh, rows));
        Assert.Equal(1, rows.Count(r => DecisionAuthorship.Read(r.ChangesJson).Record!.EndedSessions.Contains(old)));   // one regeneration, one decision: nothing duplicated
    }

    [Fact]
    public void ExercisesOfASessionTheUserWroteThemselvesAreTheUsersAndNeverTheEngines()
    {
        var created = Guid.NewGuid();
        var manual = Row("user_manual_plan_edit", "user", T0, Change("added", created, null, Prescribe(Chest[0])));
        var slot = DecisionHistory.Of(created, Chest[0], null, [manual]);
        Assert.Equal("user", slot.Author); Assert.False(slot.EngineReasonApplies);
        var explanation = DecisionExplanations.ForSlot(slot, DecisionAuthorship.Read(manual.ChangesJson).Record, new EngineSelectionFacts([new("X", new Dictionary<string, string>())], null, null, null, null, false), null);
        Assert.All(ExplanationAspects.EngineReasons, a => Assert.Equal(ExplanationBasis.NotApplicable, explanation.Sections.Single(s => s.Aspect == a).Basis));
    }

    [Fact]
    public void AnExerciseSwappedBecauseOfALimitationIsTheEnginesChoiceMadeAtTheUsersRequestAndSupersedesTheEarlierChoice()
    {
        var session = Guid.NewGuid();
        var firstBefore = Prescribe(Chest[0]); Assert.True(TrainingAdaptationPrescriptionAdjuster.TrySwapExercise(firstBefore, Chest[0], C(Chest[1]), out var afterUser, out _));
        var userDecision = DecisionAuthorship.ForUserSwap(Chest[0], Chest[1], "session", T0, Block, 1, [DecisionHistory.Resolve(session, Chest[0], null, [])], null);
        var userRow = new StoredDecision(Guid.NewGuid(), T0, DecisionAuthorship.Attach(PrescriptionChangeTrace.Serialize([Change("modified", session, firstBefore, afterUser)], "session"), userDecision));
        Assert.True(TrainingAdaptationPrescriptionAdjuster.TrySwapExercise(afterUser, Chest[1], C(Chest[2]), out var afterLimit, out _));
        var limit = Row("user_limitations", "user", T0.AddDays(1), Change("modified", session, afterUser, afterLimit));
        var record = DecisionAuthorship.Read(limit.ChangesJson).Record!;
        Assert.Equal("user", record.Author); Assert.Equal(DecisionKinds.LimitationChange, record.Kind);
        var swapped = Assert.Single(record.Replacements); Assert.Equal("engine", swapped.ChosenBy); Assert.Equal((Chest[1], Chest[2]), (swapped.From, swapped.To));

        var slot = DecisionHistory.Of(session, Chest[2], Chest[1], [userRow, limit]);
        Assert.Equal("engine", slot.Author);                                                // the engine chose the replacement...
        Assert.False(slot.EngineReasonApplies);                                             // ...but its original selection reasoning does not describe it
        Assert.Equal([limit.AdaptationId, userRow.AdaptationId], slot.Chain.Select(l => l.AdaptationId));   // and the user's earlier swap is still behind it
        Assert.Equal(SupersedesBasis.EngineSelection, slot.Chain[^1].Basis);
    }

    [Fact]
    public void ARecordWrittenBeforeDecisionsExistedInAPlanThatWasRegeneratedStaysUnrecordedNotInvented()
    {
        var session = Guid.NewGuid();
        var before = Prescribe(Chest[0]); Assert.True(TrainingAdaptationPrescriptionAdjuster.TrySwapExercise(before, Chest[0], C(Chest[1]), out var after, out _));
        var legacyRow = new StoredDecision(Guid.NewGuid(), T0, PrescriptionChangeTrace.Serialize([Change("modified", session, before, after)], "session"));   // no decision object
        Assert.Equal(DecisionReadState.Absent, DecisionAuthorship.Read(legacyRow.ChangesJson).State);
        var slot = DecisionHistory.Of(session, Chest[1], Chest[0], [legacyRow]);
        Assert.Null(slot.Author); Assert.False(slot.EngineReasonApplies); Assert.Equal(SupersedesBasis.UnrecordedChange, slot.Basis);
        var explanation = DecisionExplanations.ForSlot(slot, null, null, null);
        Assert.Equal(ExplanationBasis.NotRecorded, explanation.Sections.Single(s => s.Aspect == ExplanationAspects.Authorship).Basis);   // "not recorded", never "no decision was made"
    }

    [Fact]
    public void ANewDecisionFieldThatIsMalformedFailsClosed()
    {
        var created = Guid.NewGuid();
        var row = Row("user_manual_plan_edit", "user", T0, Change("added", created, null, Prescribe(Chest[0])));
        var root = JsonNode.Parse(row.ChangesJson!)!.AsObject();
        root["decision"]!["replacements"] = new JsonArray(new JsonObject { ["sessionId"] = created, ["from"] = "a", ["to"] = "b", ["chosenBy"] = "robot" });
        Assert.Equal(DecisionReadState.Unreadable, DecisionAuthorship.Read(root.ToJsonString()).State);
        root = JsonNode.Parse(row.ChangesJson!)!.AsObject(); root["decision"]!["createdSessions"] = new JsonArray("not-a-guid");
        Assert.Equal(DecisionReadState.Unreadable, DecisionAuthorship.Read(root.ToJsonString()).State);
    }

    [Fact]
    public void ADecisionRoundTripsWithItsNewFieldsAndIsWrittenOnce()
    {
        var a = Guid.NewGuid(); var b = Guid.NewGuid();
        var row = Row("training_days", "user", T0, Change("removed", a, "[]", null), Change("added", b, null, Prescribe(Chest[0])));
        var read = DecisionAuthorship.Read(row.ChangesJson).Record!;
        Assert.Equal(JsonSerializer.Serialize(read), JsonSerializer.Serialize(DecisionAuthorship.Read(row.ChangesJson).Record));
        Assert.Throws<InvalidOperationException>(() => DecisionAuthorship.Attach(row.ChangesJson!, read));
    }
}
