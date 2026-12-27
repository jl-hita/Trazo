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
    /// <summary>The user rewrote their own plan (a manual plan): the exercises of the sessions it created are the user's, never the engine's.</summary>
    public const string ManualPlanEdit = "manualPlanEdit";
    /// <summary>A lasting user change re-applied to a later block.</summary>
    public const string DurableReapplied = "durableReapplied";
    public const string LimitationChange = "limitationChange";
    public const string DaysChange = "daysChange";
    public const string SessionTime = "sessionTime";
    public const string VolumeAdjustment = "volumeAdjustment";
    public const string LoadChange = "loadChange";
    /// <summary>The engine reorganised the sessions of the plan (a frequency reorganisation).</summary>
    public const string Regeneration = "regeneration";
    /// <summary>An automatic adaptation by the engine.</summary>
    public const string Adaptation = "adaptation";
    public static readonly IReadOnlyList<string> All =
        [Swap, Addition, Edit, ManualPlanEdit, DurableReapplied, LimitationChange, DaysChange, SessionTime, VolumeAdjustment, LoadChange, Regeneration, Adaptation];

    /// <summary>
    /// The kind of decision a stored adaptation row stands for, from the row's own kind and source. Null when the row is not a decision about the prescription
    /// (a skipped session, a review): such a row has nothing to record, which is "not applicable", not "not recorded".
    /// </summary>
    public static string? FromAdaptationKind(string rowKind, string source) => rowKind switch
    {
        "user_swap_exercise" => Swap,
        "user_add_exercise" => Addition,
        "user_edit" => Edit,
        "user_manual_plan_edit" => ManualPlanEdit,
        "user_edit_reapplied" => DurableReapplied,
        "user_limitations" => LimitationChange,
        "training_days" => DaysChange,
        "session_duration" => SessionTime,
        "muscle_priorities" => VolumeAdjustment,
        "load_update" or "load_carry" or "user_accepted_load" => LoadChange,
        "frequency_reorganization" => Regeneration,
        _ => source == VolumeAuthors.Engine ? Adaptation : null
    };

    /// <summary>Kinds whose sessions carry exercises chosen by the user, not by the engine.</summary>
    public static bool AuthorsExercises(string kind) => kind is ManualPlanEdit or Edit or DurableReapplied;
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
    Guid MesocycleId, Guid? OriginWorkoutLogId, AlternativeComparison? Comparison)
{
    /// <summary>Pending sessions this decision removed: the decisions made on them stop applying. They stay in the history.</summary>
    public IReadOnlyList<Guid> EndedSessions { get; init; } = [];
    /// <summary>Sessions this decision created (a regeneration, a days change, a manual plan).</summary>
    public IReadOnlyList<Guid> CreatedSessions { get; init; } = [];
    /// <summary>Exercises swapped as a consequence of the decision (a limitation, an adaptation), each with who chose the replacement.</summary>
    public IReadOnlyList<ExerciseReplacement> Replacements { get; init; } = [];
}

/// <summary>One exercise taking the place of another in one session as a consequence of a decision, and who chose the replacement.</summary>
public sealed record ExerciseReplacement(Guid SessionId, string From, string To, string ChosenBy);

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
            ["endedSessions"] = Ids(r.EndedSessions), ["createdSessions"] = Ids(r.CreatedSessions),
            ["replacements"] = new JsonArray(r.Replacements.Select(x => (JsonNode)new JsonObject { ["sessionId"] = x.SessionId, ["from"] = x.From, ["to"] = x.To, ["chosenBy"] = x.ChosenBy }).ToArray()),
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

    private static JsonArray Ids(IEnumerable<Guid> ids) => new(ids.Select(id => (JsonNode)JsonValue.Create(id)!).ToArray());

    private static DecisionReading Bad(string why) => new(DecisionReadState.Unreadable, null, why);

    private static DecisionReading FromNode(JsonNode node)
    {
        if (node is not JsonObject o) return Bad("the decision is not an object");
        var allowed = new HashSet<string>(StringComparer.Ordinal)
        {
            "schema", "author", "kind", "scope", "status", "reason", "originalExerciseId", "replacementExerciseId", "decidedAt", "sessionsRequested",
            "sessionsApplied", "mesocycleId", "originWorkoutLogId", "slots", "comparison", "endedSessions", "createdSessions", "replacements"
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
            var replacements = new List<ExerciseReplacement>();
            if (o["replacements"] is JsonArray reps)
                foreach (var x in reps)
                {
                    if (x is not JsonObject ro) return Bad("a replacement is not an object");
                    var chosenBy = Str(ro, "chosenBy");
                    if (chosenBy is not (VolumeAuthors.Engine or VolumeAuthors.User or VolumeAuthors.Administrator)) return Bad("unknown replacement author");
                    replacements.Add(new ExerciseReplacement(Guid.Parse(Str(ro, "sessionId")!), Str(ro, "from")!, Str(ro, "to")!, chosenBy));
                }
            var record = new DecisionRecord(
                author, kind, scope, status, reason, Str(o, "originalExerciseId"), Str(o, "replacementExerciseId"), slots,
                DateTimeOffset.Parse(Str(o, "decidedAt")!, CultureInfo.InvariantCulture), o["sessionsRequested"]!.GetValue<int>(), o["sessionsApplied"]!.GetValue<int>(),
                Guid.Parse(Str(o, "mesocycleId")!), o["originWorkoutLogId"] is JsonValue w ? Guid.Parse(w.GetValue<string>()) : null, comparison)
            { EndedSessions = GuidList(o, "endedSessions"), CreatedSessions = GuidList(o, "createdSessions"), Replacements = replacements };
            return new(DecisionReadState.Valid, record, null);
        }
        catch (Exception e) when (e is FormatException or InvalidOperationException or NullReferenceException or ArgumentException or KeyNotFoundException)
        {
            return Bad("a field is missing or of the wrong type");
        }
    }

    private static string? Str(JsonObject o, string name) => o[name] is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;

    private static IReadOnlyList<Guid> GuidList(JsonObject o, string name) =>
        o[name] is JsonArray a ? a.Select(x => Guid.Parse(x!.GetValue<string>())).ToList() : [];

    private static IReadOnlyList<string> Strings(JsonObject o, string name) =>
        o[name] is JsonArray a ? a.Select(x => x!.GetValue<string>()).ToList() : throw new FormatException(name);

    /// <summary>The decision for a swap the user made, from what the swap itself produced. The comparison is the finder's statement about the pair, kept as said.</summary>
    public static DecisionRecord ForUserSwap(
        string original, string replacement, string scope, DateTimeOffset decidedAt, Guid mesocycleId, int sessionsRequested,
        IReadOnlyList<SlotSupersession> slots, AlternativeComparison? comparison) =>
        new(VolumeAuthors.User, DecisionKinds.Swap, scope, slots.Count == sessionsRequested ? DecisionStatuses.Applied : DecisionStatuses.PartiallyApplied,
            DecisionReasons.UserChoice, original, replacement, slots, decidedAt, sessionsRequested, slots.Count, mesocycleId, null, comparison);

    /// <summary>
    /// The decision for any other operation that changed prescriptions, derived only from what the stored row and its trace already say: who made it (the row's
    /// source), which sessions it removed and created, and which exercises took another's place as a consequence. <paramref name="reason"/> is the user's choice
    /// for a user operation and absent for an engine one (the recorder fills the engine's reasons).
    /// </summary>
    public static DecisionRecord? ForOperation(
        string kind, string source, string? scope, DateTimeOffset decidedAt, IReadOnlyCollection<SessionChange> changes, Guid? originWorkoutLogId)
    {
        if (changes.Count == 0 || !DecisionKinds.All.Contains(kind) || source is not (VolumeAuthors.Engine or VolumeAuthors.User or VolumeAuthors.Administrator)) return null;
        var touched = changes.Select(c => c.SessionId).Distinct().ToList();
        var replacements = new List<ExerciseReplacement>();
        var chosenBy = DecisionKinds.AuthorsExercises(kind) ? source : VolumeAuthors.Engine;
        foreach (var change in changes.Where(c => c.After is not null))
        {
            var before = change.Before is null ? [] : PrescriptionJson.Read(change.Before).Select(e => e.ExerciseId).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var afterIds = PrescriptionJson.Read(change.After!).Select(e => e.ExerciseId).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var left = before.Where(id => !afterIds.Contains(id)).ToList();
            foreach (var e in PrescriptionJson.Read(change.After!))
                if (PrescriptionJson.SwappedFrom(change.After!, e.ExerciseId) is { Length: > 0 } original && !before.Contains(e.ExerciseId))
                    // The exercise that really left the session (a swap of a swap keeps the first exercise as its mark); the mark only when the session does not say.
                    replacements.Add(new ExerciseReplacement(change.SessionId, left.Count == 1 ? left[0] : original, e.ExerciseId, chosenBy));
        }
        var slots = touched.Select(id => new SlotSupersession(id, SupersedesBasis.Nothing, null)).ToList();
        return new DecisionRecord(source, kind, scope, DecisionStatuses.Applied, source == VolumeAuthors.User ? DecisionReasons.UserChoice : null, null, null,
            slots, decidedAt, touched.Count, touched.Count, changes.First().MesocycleId, originWorkoutLogId, null)
        {
            EndedSessions = changes.Where(c => c.Operation == PrescriptionChangeTrace.Removed).Select(c => c.SessionId).Distinct().ToList(),
            CreatedSessions = changes.Where(c => c.Operation == PrescriptionChangeTrace.Added).Select(c => c.SessionId).Distinct().ToList(),
            Replacements = replacements
        };
    }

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
/// <see cref="EndedBy"/> is the decision that removed the session (a regeneration, a days change, a manual rewrite): what was decided there stays in the
/// history but no longer applies.
/// </summary>
public sealed record SlotAuthorship(string ExerciseId, string? Author, bool EngineReasonApplies, string Basis, IReadOnlyList<DecisionLink> Chain, Guid? EndedBy = null);

public static class DecisionHistory
{
    private sealed record Hit(StoredDecision Row, DecisionRecord Record, string Author, string Basis, Guid? Previous, string? Original, string? ReplacedExercise);

    /// <summary>
    /// What the next decision about <paramref name="exerciseId"/> in <paramref name="sessionId"/> replaces: the newest recorded decision that put the
    /// exercise there, else the engine's own selection, else (a swap mark with no record) an unrecorded change.
    /// </summary>
    public static SlotSupersession Resolve(Guid sessionId, string exerciseId, string? swappedFrom, IEnumerable<StoredDecision> prior)
    {
        var rows = prior.ToList();
        var hit = Newest(sessionId, exerciseId, rows, null);
        if (hit is not null) return new SlotSupersession(sessionId, SupersedesBasis.Adaptation, hit.Row.AdaptationId);
        return new SlotSupersession(sessionId, ChainEndsAtEngine(swappedFrom, rows) ? SupersedesBasis.EngineSelection : SupersedesBasis.UnrecordedChange, null);
    }

    /// <summary>The chain of decisions behind the exercise in the session, newest first, following each record's link back until the engine's selection (or an unrecorded change) is reached.</summary>
    public static SlotAuthorship Of(Guid sessionId, string exerciseId, string? swappedFrom, IReadOnlyCollection<StoredDecision> all)
    {
        var chain = new List<DecisionLink>();
        var seen = new HashSet<Guid>();
        var hit = Newest(sessionId, exerciseId, all, null);
        string basis = ChainEndsAtEngine(swappedFrom, all) ? SupersedesBasis.EngineSelection : SupersedesBasis.UnrecordedChange;
        while (hit is not null && seen.Add(hit.Row.AdaptationId))
        {
            Hit? next = hit.Basis != SupersedesBasis.Adaptation ? null
                : hit.Previous is { } previous ? ById(previous, sessionId, all)
                : hit.ReplacedExercise is { } from ? Newest(sessionId, from, all, hit.Row) : null;
            // A consequence-swap with nothing older behind it replaced what the engine had chosen.
            var linkBasis = hit.Basis == SupersedesBasis.Adaptation && hit.Previous is null && next is null ? SupersedesBasis.EngineSelection : hit.Basis;
            chain.Add(new DecisionLink(hit.Row.AdaptationId, hit.Author, hit.Record.Kind, hit.Original ?? hit.Record.OriginalExerciseId, hit.Record.ReplacementExerciseId ?? exerciseId, hit.Record.DecidedAt, linkBasis));
            basis = linkBasis;
            hit = next;
        }
        var author = chain.Count > 0 ? chain[0].Author : basis == SupersedesBasis.EngineSelection ? VolumeAuthors.Engine : null;
        return new SlotAuthorship(exerciseId, author, chain.Count == 0 && basis == SupersedesBasis.EngineSelection, basis, chain, EndedBy(sessionId, all));
    }

    /// <summary>The decision that removed the session, if any. A removed session keeps its decisions in the history; none of them applies any more.</summary>
    public static Guid? EndedBy(Guid sessionId, IEnumerable<StoredDecision> rows)
    {
        Guid? ended = null;
        foreach (var row in Ordered(rows))
            if (DecisionAuthorship.Read(row.ChangesJson) is { State: DecisionReadState.Valid, Record: { } rec } && rec.EndedSessions.Contains(sessionId)) ended = row.AdaptationId;
        return ended;
    }

    private static IEnumerable<StoredDecision> Ordered(IEnumerable<StoredDecision> rows) => rows.OrderBy(r => r.AppliedAt).ThenBy(r => r.AdaptationId);

    private static Hit? ById(Guid id, Guid sessionId, IEnumerable<StoredDecision> rows)
    {
        var row = rows.FirstOrDefault(r => r.AdaptationId == id);
        if (row is null || DecisionAuthorship.Read(row.ChangesJson) is not { State: DecisionReadState.Valid, Record: { } rec }) return null;
        var slot = rec.Slots.FirstOrDefault(x => x.SessionId == sessionId);
        if (slot is not null && rec.ReplacementExerciseId is not null) return new Hit(row, rec, rec.Author, slot.Basis, slot.AdaptationId, rec.OriginalExerciseId, null);
        if (rec.Replacements.FirstOrDefault(r => r.SessionId == sessionId) is { } replaced) return new Hit(row, rec, replaced.ChosenBy, SupersedesBasis.Adaptation, null, replaced.From, replaced.From);
        return new Hit(row, rec, rec.Author, SupersedesBasis.Nothing, null, null, null);
    }

    /// <summary>
    /// The engine's own selection is claimed only when nothing says otherwise: no swap mark, and no stored decision that cannot be read (an unreadable record
    /// might be the one that changed this exercise, so the claim fails closed).
    /// </summary>
    private static bool ChainEndsAtEngine(string? swappedFrom, IEnumerable<StoredDecision> rows) =>
        string.IsNullOrEmpty(swappedFrom) && rows.All(r => DecisionAuthorship.Read(r.ChangesJson).State != DecisionReadState.Unreadable);

    /// <summary>
    /// The newest decision that put the exercise in the session: one that names it as its replacement there, one whose consequences swapped it in, or one that
    /// created the session with exercises of the user's own. <paramref name="before"/> limits the search to decisions older than that row.
    /// </summary>
    private static Hit? Newest(Guid sessionId, string exerciseId, IEnumerable<StoredDecision> rows, StoredDecision? before)
    {
        Hit? best = null;
        foreach (var row in Ordered(rows))
        {
            if (before is not null && (row.AppliedAt, row.AdaptationId).CompareTo((before.AppliedAt, before.AdaptationId)) >= 0) continue;
            if (DecisionAuthorship.Read(row.ChangesJson) is not { State: DecisionReadState.Valid, Record: { } rec }) continue;
            var slot = rec.Slots.FirstOrDefault(s => s.SessionId == sessionId);
            if (slot is not null && string.Equals(rec.ReplacementExerciseId, exerciseId, StringComparison.OrdinalIgnoreCase))
                best = new Hit(row, rec, rec.Author, slot.Basis, slot.AdaptationId, rec.OriginalExerciseId, null);
            else if (rec.Replacements.FirstOrDefault(r => r.SessionId == sessionId && string.Equals(r.To, exerciseId, StringComparison.OrdinalIgnoreCase)) is { } replaced)
                best = new Hit(row, rec, replaced.ChosenBy, SupersedesBasis.Adaptation, null, replaced.From, replaced.From);
            else if (rec.CreatedSessions.Contains(sessionId) && DecisionKinds.AuthorsExercises(rec.Kind))
                best = new Hit(row, rec, rec.Author, SupersedesBasis.Nothing, null, null, null);
        }
        return best;
    }
}
