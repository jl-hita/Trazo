using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Trazo.Training;

namespace Trazo.Application.Planning;

/// <summary>What kind of decision a record describes.</summary>
public static class DecisionKinds
{
    public const string Swap = "swap";
    public const string Addition = "addition";
    public const string Edit = "edit";
    public static readonly IReadOnlyList<string> All = [Swap, Addition, Edit];
}

/// <summary>
/// Whether the decision reached everything it was meant to reach, as it was at the moment it was made. It is never rewritten: a later decision that
/// replaces this one is another record that points back at it, and "superseded" is read from that link, not stored here.
/// </summary>
public static class DecisionStatuses
{
    public const string Applied = "applied";
    public const string PartiallyApplied = "partiallyApplied";
    public const string NotApplied = "notApplied";
    public static readonly IReadOnlyList<string> All = [Applied, PartiallyApplied, NotApplied];
}

/// <summary>Why the decision was made, as a code the decision itself can prove. There is no free text: a reason that was not recorded stays absent.</summary>
public static class DecisionReasons
{
    /// <summary>The user chose it. Nothing about the choice is judged.</summary>
    public const string UserChoice = "userChoice";
    public static readonly IReadOnlyList<string> All = [UserChoice];
}

/// <summary>What a decision replaced in one session.</summary>
public static class SupersedesBasis
{
    /// <summary>The engine chose the exercise when it generated the block, and no recorded decision touched it since.</summary>
    public const string EngineSelection = "engineSelection";
    /// <summary>A recorded decision (<see cref="SlotSupersession.AdaptationId"/>) put the exercise there.</summary>
    public const string Adaptation = "adaptation";
    /// <summary>The exercise carries a swap mark but no record says who made it (rows written before decisions were recorded). It is never guessed.</summary>
    public const string UnrecordedChange = "unrecordedChange";
    /// <summary>The decision replaced nothing (an exercise that was added).</summary>
    public const string Nothing = "none";
    public static readonly IReadOnlyList<string> All = [EngineSelection, Adaptation, UnrecordedChange, Nothing];
}

/// <summary>What the decision replaced in one session it reached.</summary>
public sealed record SlotSupersession(Guid SessionId, string Basis, Guid? AdaptationId);

/// <summary>What the alternatives finder said about the pair at the moment of the swap (its statement, kept as it was: similar is never upgraded to equivalent).</summary>
public sealed record AlternativeComparison(
    string MatchLevel, string? Similarity, IReadOnlyList<string> LostMuscles, IReadOnlyList<string> LostFunctions, bool LessLoadable, bool InRotationPool);

/// <summary>
/// One decision about a prescription: who made it, what it replaced, how far it reached and what it was linked to. It is stored once, next to the exact
/// prescriptions before and after (<see cref="PrescriptionChangeTrace"/>), and never edited: the earlier decision it replaces stays as it was.
/// </summary>
public sealed record DecisionRecord(
    string Author, string Kind, string? Scope, string Status, string? Reason,
    string? OriginalExerciseId, string? ReplacementExerciseId,
    IReadOnlyList<SlotSupersession> Slots, DateTimeOffset DecidedAt, int SessionsRequested, int SessionsApplied,
    Guid MesocycleId, Guid? OriginWorkoutLogId, AlternativeComparison? Comparison);

/// <summary>How a stored decision reads: absent (a row written before decisions were recorded), valid, or unreadable (present but not understood: never ignored).</summary>
public enum DecisionReadState { Absent, Valid, Unreadable }

public sealed record DecisionReading(DecisionReadState State, DecisionRecord? Record, string? Problem);

/// <summary>
/// Writes and reads the decision record inside <c>PlanAdaptation.ChangesJson</c> as an optional root object <c>decision</c> (schema
/// <see cref="Schema"/>). The row keeps its layout version: a reader that does not know the object ignores it, and a row without it reads as
/// <see cref="DecisionReadState.Absent"/>. A present object that cannot be read fails closed (<see cref="DecisionReadState.Unreadable"/>), it is never skipped or repaired.
/// </summary>
public static class DecisionAuthorship
{
    public const string Schema = "decision-authorship/1";
    private const string Key = "decision";

    /// <summary>Adds the record to a serialised trace. An existing record is kept as it is: a decision is written once.</summary>
    public static string Attach(string changesJson, DecisionRecord record)
    {
        var root = JsonNode.Parse(changesJson)!.AsObject();
        if (root[Key] is not null) throw new InvalidOperationException("A decision is written once and never replaced.");
        root[Key] = ToNode(record);
        return root.ToJsonString(new JsonSerializerOptions(JsonSerializerDefaults.Web));
    }

    public static DecisionReading Read(string? changesJson)
    {
        if (string.IsNullOrWhiteSpace(changesJson)) return new(DecisionReadState.Absent, null, null);
        JsonNode? node;
        try { node = JsonNode.Parse(changesJson); }
        catch (JsonException) { return new(DecisionReadState.Absent, null, null); } // the trace itself is unreadable: its own readers say so
        if (node is not JsonObject root || !root.TryGetPropertyValue(Key, out var decision) || decision is null) return new(DecisionReadState.Absent, null, null);
        return FromNode(decision);
    }

    private static JsonObject ToNode(DecisionRecord r)
    {
        var node = new JsonObject
        {
            ["schema"] = Schema, ["author"] = r.Author, ["kind"] = r.Kind, ["scope"] = r.Scope, ["status"] = r.Status, ["reason"] = r.Reason,
            ["originalExerciseId"] = r.OriginalExerciseId, ["replacementExerciseId"] = r.ReplacementExerciseId,
            ["decidedAt"] = r.DecidedAt.ToString("O", CultureInfo.InvariantCulture), ["sessionsRequested"] = r.SessionsRequested, ["sessionsApplied"] = r.SessionsApplied,
            ["mesocycleId"] = r.MesocycleId, ["originWorkoutLogId"] = r.OriginWorkoutLogId,
            ["slots"] = new JsonArray(r.Slots.Select(s => (JsonNode)new JsonObject { ["sessionId"] = s.SessionId, ["basis"] = s.Basis, ["adaptationId"] = s.AdaptationId }).ToArray())
        };
        if (r.Comparison is { } c)
            node["comparison"] = new JsonObject
            {
                ["matchLevel"] = c.MatchLevel, ["similarity"] = c.Similarity, ["lessLoadable"] = c.LessLoadable, ["inRotationPool"] = c.InRotationPool,
                ["lostMuscles"] = new JsonArray(c.LostMuscles.Select(m => (JsonNode)JsonValue.Create(m)!).ToArray()),
                ["lostFunctions"] = new JsonArray(c.LostFunctions.Select(m => (JsonNode)JsonValue.Create(m)!).ToArray())
            };
        return node;
    }

    private static DecisionReading Bad(string why) => new(DecisionReadState.Unreadable, null, why);

    private static DecisionReading FromNode(JsonNode node)
    {
        if (node is not JsonObject o) return Bad("the decision is not an object");
        var allowed = new HashSet<string>(StringComparer.Ordinal)
        {
            "schema", "author", "kind", "scope", "status", "reason", "originalExerciseId", "replacementExerciseId", "decidedAt", "sessionsRequested",
            "sessionsApplied", "mesocycleId", "originWorkoutLogId", "slots", "comparison"
        };
        foreach (var (name, _) in o) if (!allowed.Contains(name)) return Bad($"unknown field '{name}'");
        try
        {
            if (Str(o, "schema") != Schema) return Bad("unknown schema");
            var author = Str(o, "author");
            if (author is not (VolumeAuthors.Engine or VolumeAuthors.User or VolumeAuthors.Administrator)) return Bad("unknown author");
            var kind = Str(o, "kind");
            if (kind is null || !DecisionKinds.All.Contains(kind)) return Bad("unknown kind");
            var status = Str(o, "status");
            if (status is null || !DecisionStatuses.All.Contains(status)) return Bad("unknown status");
            var scope = Str(o, "scope");
            if (scope is not null && scope is not (PrescriptionChangeTrace.SessionScope or PrescriptionChangeTrace.BlockScope)) return Bad("unknown scope");
            var reason = Str(o, "reason");
            if (reason is not null && !DecisionReasons.All.Contains(reason)) return Bad("unknown reason");
            if (o["slots"] is not JsonArray slotsNode) return Bad("slots missing");
            var slots = new List<SlotSupersession>();
            foreach (var s in slotsNode.OfType<JsonObject>())
            {
                var basis = Str(s, "basis");
                if (basis is null || !SupersedesBasis.All.Contains(basis)) return Bad("unknown supersedes basis");
                var adaptation = s["adaptationId"] is JsonValue av ? Guid.Parse(av.GetValue<string>()) : (Guid?)null;
                if ((basis == SupersedesBasis.Adaptation) != adaptation.HasValue) return Bad("adaptation id and basis disagree");
                slots.Add(new SlotSupersession(Guid.Parse(Str(s, "sessionId")!), basis, adaptation));
            }
            if (slots.Count != slotsNode.Count) return Bad("a slot is not an object");
            AlternativeComparison? comparison = null;
            if (o["comparison"] is JsonObject c)
                comparison = new AlternativeComparison(Str(c, "matchLevel")!, Str(c, "similarity"), Strings(c, "lostMuscles"), Strings(c, "lostFunctions"),
                    c["lessLoadable"]!.GetValue<bool>(), c["inRotationPool"]!.GetValue<bool>());
            var record = new DecisionRecord(
                author, kind, scope, status, reason, Str(o, "originalExerciseId"), Str(o, "replacementExerciseId"), slots,
                DateTimeOffset.Parse(Str(o, "decidedAt")!, CultureInfo.InvariantCulture), o["sessionsRequested"]!.GetValue<int>(), o["sessionsApplied"]!.GetValue<int>(),
                Guid.Parse(Str(o, "mesocycleId")!), o["originWorkoutLogId"] is JsonValue w ? Guid.Parse(w.GetValue<string>()) : null, comparison);
            return new(DecisionReadState.Valid, record, null);
        }
        catch (Exception e) when (e is FormatException or InvalidOperationException or NullReferenceException or ArgumentException or KeyNotFoundException)
        {
            return Bad("a field is missing or of the wrong type");
        }
    }

    private static string? Str(JsonObject o, string name) => o[name] is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;

    private static IReadOnlyList<string> Strings(JsonObject o, string name) =>
        o[name] is JsonArray a ? a.Select(x => x!.GetValue<string>()).ToList() : throw new FormatException(name);

    /// <summary>The decision for a swap the user made, from what the swap itself produced. The comparison is the finder's statement about the pair, kept as said.</summary>
    public static DecisionRecord ForUserSwap(
        string original, string replacement, string scope, DateTimeOffset decidedAt, Guid mesocycleId, int sessionsRequested,
        IReadOnlyList<SlotSupersession> slots, AlternativeComparison? comparison) =>
        new(VolumeAuthors.User, DecisionKinds.Swap, scope, slots.Count == sessionsRequested ? DecisionStatuses.Applied : DecisionStatuses.PartiallyApplied,
            DecisionReasons.UserChoice, original, replacement, slots, decidedAt, sessionsRequested, slots.Count, mesocycleId, null, comparison);

    /// <summary>The decision for an exercise the user added to one session. It replaced nothing and reaches that session only.</summary>
    public static DecisionRecord ForUserAddition(string added, DateTimeOffset decidedAt, Guid mesocycleId, Guid sessionId) =>
        new(VolumeAuthors.User, DecisionKinds.Addition, PrescriptionChangeTrace.SessionScope, DecisionStatuses.Applied, DecisionReasons.UserChoice,
            null, added, [new SlotSupersession(sessionId, SupersedesBasis.Nothing, null)], decidedAt, 1, 1, mesocycleId, null, null);
}

/// <summary>A stored decision row as the history sees it: the row id, when it applied and its stored trace.</summary>
public sealed record StoredDecision(Guid AdaptationId, DateTimeOffset AppliedAt, string? ChangesJson);

/// <summary>One link of the chain of decisions behind an exercise in a session, newest first.</summary>
public sealed record DecisionLink(Guid AdaptationId, string Author, string Kind, string? OriginalExerciseId, string? ReplacementExerciseId, DateTimeOffset DecidedAt, string Basis);

/// <summary>
/// Who stands behind an exercise in a session. <see cref="EngineReasonApplies"/> is true only when the exercise is still the engine's own selection
/// from generation: after any recorded decision, and after a swap whose author cannot be told, the engine's reason for the original does not describe it.
/// </summary>
public sealed record SlotAuthorship(string ExerciseId, string? Author, bool EngineReasonApplies, string Basis, IReadOnlyList<DecisionLink> Chain);

public static class DecisionHistory
{
    /// <summary>
    /// What the next decision about <paramref name="exerciseId"/> in <paramref name="sessionId"/> replaces: the newest recorded decision that put the
    /// exercise there, else the engine's own selection, else (a swap mark with no record) an unrecorded change.
    /// </summary>
    public static SlotSupersession Resolve(Guid sessionId, string exerciseId, string? swappedFrom, IEnumerable<StoredDecision> prior)
    {
        var rows = prior.ToList();
        var link = Newest(sessionId, exerciseId, rows);
        if (link is not null) return new SlotSupersession(sessionId, SupersedesBasis.Adaptation, link.Value.Row.AdaptationId);
        return new SlotSupersession(sessionId, ChainEndsAtEngine(swappedFrom, rows) ? SupersedesBasis.EngineSelection : SupersedesBasis.UnrecordedChange, null);
    }

    /// <summary>The chain of decisions behind the exercise in the session, newest first, following each record's link back until the engine's selection (or an unrecorded change) is reached.</summary>
    public static SlotAuthorship Of(Guid sessionId, string exerciseId, string? swappedFrom, IReadOnlyCollection<StoredDecision> all)
    {
        var chain = new List<DecisionLink>();
        var seen = new HashSet<Guid>();
        var current = Newest(sessionId, exerciseId, all);
        string basis = ChainEndsAtEngine(swappedFrom, all) ? SupersedesBasis.EngineSelection : SupersedesBasis.UnrecordedChange;
        while (current is { } hit && seen.Add(hit.Row.AdaptationId))
        {
            var slot = hit.Record.Slots.FirstOrDefault(s => s.SessionId == sessionId);
            chain.Add(new DecisionLink(hit.Row.AdaptationId, hit.Record.Author, hit.Record.Kind, hit.Record.OriginalExerciseId, hit.Record.ReplacementExerciseId, hit.Record.DecidedAt, slot?.Basis ?? SupersedesBasis.Nothing));
            basis = slot?.Basis ?? SupersedesBasis.Nothing;
            if (slot is not { Basis: SupersedesBasis.Adaptation, AdaptationId: { } previous }) break;
            var row = all.FirstOrDefault(r => r.AdaptationId == previous);
            var reading = row is null ? null : DecisionAuthorship.Read(row.ChangesJson);
            current = reading is { State: DecisionReadState.Valid, Record: { } rec } ? (row!, rec) : null;
        }
        var author = chain.Count > 0 ? chain[0].Author : basis == SupersedesBasis.EngineSelection ? VolumeAuthors.Engine : null;
        return new SlotAuthorship(exerciseId, author, chain.Count == 0 && basis == SupersedesBasis.EngineSelection, basis, chain);
    }

    /// <summary>
    /// The engine's own selection is claimed only when nothing says otherwise: no swap mark, and no stored decision that cannot be read (an unreadable record
    /// might be the one that changed this exercise, so the claim fails closed).
    /// </summary>
    private static bool ChainEndsAtEngine(string? swappedFrom, IEnumerable<StoredDecision> rows) =>
        string.IsNullOrEmpty(swappedFrom) && rows.All(r => DecisionAuthorship.Read(r.ChangesJson).State != DecisionReadState.Unreadable);

    private static (StoredDecision Row, DecisionRecord Record)? Newest(Guid sessionId, string exerciseId, IEnumerable<StoredDecision> rows)
    {
        (StoredDecision, DecisionRecord)? best = null;
        foreach (var row in rows.OrderBy(r => r.AppliedAt).ThenBy(r => r.AdaptationId))
        {
            var reading = DecisionAuthorship.Read(row.ChangesJson);
            if (reading is not { State: DecisionReadState.Valid, Record: { } rec }) continue;
            if (!string.Equals(rec.ReplacementExerciseId, exerciseId, StringComparison.OrdinalIgnoreCase)) continue;
            if (rec.Slots.All(s => s.SessionId != sessionId)) continue;
            best = (row, rec);
        }
        return best;
    }
}
