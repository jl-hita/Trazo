using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Trazo.Application.EngineConfig;
using Trazo.Domain.Engine;
using Trazo.Infrastructure.Persistence;

namespace Trazo.Infrastructure.EngineConfig;

/// <summary>What the signed-in superadmin can do from the panel, with the reason when not. It is advice for the screen only: every operation re-checks all of it on the server.</summary>
public sealed record OperatorCapabilities(bool OperationsEnabled, bool TwoFactorEnabled, IReadOnlyList<string> Blockers)
{
    public bool CanOperate => Blockers.Count == 0;
}

public sealed record ConfigSummary(
    int ConfigId, string ChangeKind, string State, int? ParentConfigId, int ContributionSet, int PriorityModel, int SelectionRule, string ConfigHash,
    DateTimeOffset CreatedAt, string AuthorRole, string Note, int ActivationCount, DateTimeOffset? LastActivatedAt);

public sealed record ComponentVersion(int Version, string ContentHash, int? ParentVersion, string Basis, DateTimeOffset PublishedAt, string Note, string? Provenance);

public sealed record IntegrityCheck(string Name, string Stored, string Recomputed, bool Ok);

public sealed record ActivationView(string ActivationId, string Scope, DateTimeOffset ActivatedAt, string ActorRole, string Reason, bool Shadow);

public sealed record AuditEventView(
    string EventId, DateTimeOffset OccurredAt, string Operation, string Component, Guid? ActorUserId, string? ActorEmail, string ActorRole, string ProofKind, int? ConfigId,
    int? PreviousConfigId, IReadOnlyDictionary<string, string> Hashes, string Outcome, string RejectionReason, string Reference, string CorrelationId);

public sealed record ConfigDetail(
    ConfigSummary Summary, string RelationToActive, ComponentVersion ContributionSet, ComponentVersion PriorityModel, ComponentVersion SelectionRule,
    IReadOnlyList<IntegrityCheck> Integrity, bool ResolvesInEngine, string? ResolutionFailure, IReadOnlyList<ActivationView> Activations, IReadOnlyList<AuditEventView> Audit,
    IReadOnlyList<string> Limitations);

public sealed record ExerciseDelta(string Id, string From, string To);

public sealed record ComponentComparison(
    string Component, int FromVersion, int ToVersion, string FromHash, string ToHash, bool Identical, IReadOnlyList<string> Added, IReadOnlyList<string> Removed,
    IReadOnlyList<ExerciseDelta> Changed, int UnchangedCount, bool Truncated);

public sealed record ConfigComparison(
    ConfigSummary From, ConfigSummary To, ComponentComparison ContributionSet, ComponentComparison PriorityModel, ComponentComparison LiftSpecificity, bool ObjectiveSectionChanged,
    bool SelectionRuleChanged, IReadOnlyList<ExerciseDelta> RuleParameterChanges, IReadOnlyList<string> Invariants, IReadOnlyList<string> Limitations);

public sealed record ProposalExercise(string Id, bool IsActive, int Priority, string LiftSpecificity, IReadOnlyDictionary<string, string> Contributions);

public sealed record ProposalView(
    string AdditionId, string DeclarationHash, string Basis, string State, int? ConfigId, string? ConfigState, IReadOnlyList<ProposalExercise> Entries, string? LastOutcome,
    DateTimeOffset? LastOutcomeAt, IReadOnlyList<string> Blockers);

public sealed record ComponentOverview(string Component, int? ActiveVersion, int LatestVersion, int Versions, string Lifecycle);

public sealed record EngineOverview(
    int? ActiveConfigId, string Source, DateTimeOffset? ActivatedAt, string? ActivatedByRole, Guid? ActivatedByUserId, string? ActivatedByEmail, string? ActivationReason,
    IReadOnlyList<ComponentOverview> Components, int CatalogItems, int CatalogActive, int ActiveCovered, IReadOnlyList<string> ActiveNotCovered, int ConfigCount,
    int SealedNotActivated, OperatorCapabilities Capabilities, IReadOnlyList<string> Findings);

public sealed record AuditPage(int Total, int Page, int PageSize, IReadOnlyList<AuditEventView> Items);

public sealed record AuditFilter(Guid? Actor, DateTimeOffset? From, DateTimeOffset? To, string? Operation, string? Component, int? ConfigId, string? Outcome, int Page = 1, int PageSize = 25);

/// <summary>
/// Read side of the engine governance panel. It reads the sealed tables and the audit and recomputes what can be recomputed (hashes, differences, resolution);
/// it stores nothing and decides nothing: a state shown here is derived from the activation log and the audit, never from a flag the panel could set.
/// </summary>
public sealed class EngineGovernanceReader(TrazoDbContext db, EngineConfigStore store, EngineConfigService service, TimeProvider clock)
{
    public const int MaxChanges = 200;
    public const int MaxPageSize = 100;

    private static readonly string[] LimitationsText =
    [
        "Test results are not stored with a configuration: the unit and PostgreSQL tests run in the continuous integration of the code, not per configuration.",
        "The impact figures come from an offline execution over a synthetic grid of profiles; they are not an observation of users' plans."
    ];

    // --------------------------------------------------------------------------------------------------------------- state

    private sealed record Situation(IReadOnlyList<ActivationRecord> Log, int? InForce, IReadOnlySet<int> Known);

    private async Task<Situation> SituationAsync(CancellationToken ct)
    {
        var log = await store.LoadLogAsync(ct);
        var known = await store.ConfigIdsAsync(ct);
        var inForce = EngineConfigResolver.At(log, EngineConfigResolver.Global, clock.GetUtcNow(), known);
        return new(log, inForce.ConfigId, known);
    }

    /// <summary>active: in force now · historical: was in force and was replaced · sealed: published and never activated. (There is no "draft" here: a proposal is not a configuration until it is published.)</summary>
    private static string StateOf(int configId, Situation s)
    {
        if (s.InForce == configId) return "active";
        return s.Log.Any(l => l.ConfigId == configId && !l.Shadow) ? "historical" : "sealed";
    }

    // --------------------------------------------------------------------------------------------------------------- configurations

    public async Task<IReadOnlyList<ConfigSummary>> ConfigsAsync(CancellationToken ct = default)
    {
        var s = await SituationAsync(ct);
        var rows = await db.EngineConfigs.AsNoTracking().OrderBy(c => c.ConfigId).ToListAsync(ct);
        return rows.Select(r => Summary(r, s)).ToList();
    }

    private static ConfigSummary Summary(EngineConfigRow r, Situation s)
    {
        var lines = s.Log.Where(l => l.ConfigId == r.ConfigId && !l.Shadow).ToList();
        return new(r.ConfigId, r.ChangeKind, StateOf(r.ConfigId, s), r.ParentConfigId, r.ContributionSet, r.PriorityModel, r.SelectionRule, r.ConfigHash, r.CreatedAt, r.AuthorRole,
            r.Note, lines.Count, lines.Count == 0 ? null : lines.Max(l => l.ActivatedAt));
    }

    public async Task<ConfigDetail?> DetailAsync(int configId, CancellationToken ct = default)
    {
        var s = await SituationAsync(ct);
        var row = await store.GetConfigAsync(configId, ct);
        if (row is null) return null;
        var set = await db.EngineContributionSets.AsNoTracking().SingleAsync(x => x.Version == row.ContributionSet, ct);
        var model = await db.EnginePriorityModels.AsNoTracking().SingleAsync(x => x.Version == row.PriorityModel, ct);
        var rule = await db.EngineSelectionRules.AsNoTracking().SingleAsync(x => x.Version == row.SelectionRule, ct);

        var manifest = new EngineConfigManifest(row.ConfigId, row.SchemaVersion, row.ContributionSet, row.PriorityModel, row.SelectionRule, row.EngineMin, row.ParentConfigId, row.ChangeKind);
        var integrity = new List<IntegrityCheck>
        {
            Check("manifest", row.ConfigHash, manifest.Hash()),
            Check("contribution set", set.ContentHash, SafeHash(() => ContributionSetContent.Parse(set.ContentJson, out _).Hash())),
            Check("priority model", model.ContentHash, SafeHash(() => PriorityModelContent.Parse(model.ContentJson).Hash())),
            Check("selection rule", rule.ContentHash, SafeHash(() => SelectionRuleContent.Parse(rule.ContentJson).Hash()))
        };
        string? failure = null;
        try { await service.VerifyConfigurationAsync(configId, ct); }
        catch (EngineConfigurationUnavailableException e) { failure = e.Message; }

        var activations = await db.EngineActivations.AsNoTracking().Where(a => a.ConfigId == configId).OrderBy(a => a.Id).ToListAsync(ct);
        var audit = await AuditAsync(new AuditFilter(null, null, null, null, null, configId, null, 1, 20), ct);
        return new(Summary(row, s), Relation(configId, s, await ParentsAsync(ct)), Version(set.Version, set.ContentHash, set.ParentVersion, set.Basis, set.PublishedAt, set.Note, set.ProvenanceJson),
            Version(model.Version, model.ContentHash, model.ParentVersion, model.Basis, model.PublishedAt, model.Note, model.ProvenanceJson),
            Version(rule.Version, rule.ContentHash, null, "rule", rule.PublishedAt, rule.Note, null), integrity, failure is null, failure,
            activations.Select(a => new ActivationView(a.ActivationId, a.Scope, a.ActivatedAt, a.ActorRole, a.Reason, a.Shadow)).ToList(), audit.Items, LimitationsText);
    }

    private static ComponentVersion Version(int version, string hash, int? parent, string basis, DateTimeOffset at, string note, string? provenance) => new(version, hash, parent, basis, at, note, provenance);

    private static IntegrityCheck Check(string name, string stored, string recomputed) => new(name, stored, recomputed, string.Equals(stored, recomputed, StringComparison.Ordinal));

    private static string SafeHash(Func<string> compute)
    {
        try { return compute(); }
        catch (Exception e) when (e is FormatException or JsonException or InvalidOperationException or KeyNotFoundException) { return "unreadable"; }
    }

    private async Task<Dictionary<int, int?>> ParentsAsync(CancellationToken ct) =>
        await db.EngineConfigs.AsNoTracking().ToDictionaryAsync(c => c.ConfigId, c => c.ParentConfigId, ct);

    private static string Relation(int configId, Situation s, IReadOnlyDictionary<int, int?> parents)
    {
        if (s.InForce is null) return "nothing is in force";
        if (s.InForce == configId) return "it is the configuration in force";
        for (var at = parents.GetValueOrDefault(s.InForce.Value); at is { } id; at = parents.GetValueOrDefault(id)) if (id == configId) return "an ancestor of the configuration in force";
        for (var at = parents.GetValueOrDefault(configId); at is { } id; at = parents.GetValueOrDefault(id)) if (id == s.InForce) return "built on the configuration in force";
        return "not in the line of the configuration in force";
    }

    // --------------------------------------------------------------------------------------------------------------- comparison

    public async Task<ConfigComparison?> CompareAsync(int fromId, int toId, CancellationToken ct = default)
    {
        var s = await SituationAsync(ct);
        var a = await store.GetConfigAsync(fromId, ct);
        var b = await store.GetConfigAsync(toId, ct);
        if (a is null || b is null) return null;
        var setA = await db.EngineContributionSets.AsNoTracking().SingleAsync(x => x.Version == a.ContributionSet, ct);
        var setB = await db.EngineContributionSets.AsNoTracking().SingleAsync(x => x.Version == b.ContributionSet, ct);
        var modelA = await db.EnginePriorityModels.AsNoTracking().SingleAsync(x => x.Version == a.PriorityModel, ct);
        var modelB = await db.EnginePriorityModels.AsNoTracking().SingleAsync(x => x.Version == b.PriorityModel, ct);
        var ruleA = await db.EngineSelectionRules.AsNoTracking().SingleAsync(x => x.Version == a.SelectionRule, ct);
        var ruleB = await db.EngineSelectionRules.AsNoTracking().SingleAsync(x => x.Version == b.SelectionRule, ct);

        var contentA = ContributionSetContent.Parse(setA.ContentJson, out _);
        var contentB = ContributionSetContent.Parse(setB.ContentJson, out _);
        var pa = PriorityModelContent.Parse(modelA.ContentJson);
        var pb = PriorityModelContent.Parse(modelB.ContentJson);

        var contributions = Compare("contribution set", a.ContributionSet, b.ContributionSet, setA.ContentHash, setB.ContentHash,
            Flatten(contentA), Flatten(contentB));
        var priorities = Compare("priority model", a.PriorityModel, b.PriorityModel, modelA.ContentHash, modelB.ContentHash,
            pa.LegacyPriority.ToDictionary(x => x.Key, x => x.Value.ToString()), pb.LegacyPriority.ToDictionary(x => x.Key, x => x.Value.ToString()));
        var lifts = Compare("lift specificity", a.PriorityModel, b.PriorityModel, modelA.ContentHash, modelB.ContentHash,
            pa.LiftSpecificity.ToDictionary(x => x.Key, x => x.Value), pb.LiftSpecificity.ToDictionary(x => x.Key, x => x.Value));
        var objectiveChanged = !string.Equals(pa.Objective is null ? "" : pa.ToCanonicalJson(), pb.Objective is null ? "" : pb.ToCanonicalJson(), StringComparison.Ordinal)
            && (pa.Objective is not null || pb.Objective is not null) && !ObjectiveEqual(pa, pb);
        var ruleParams = RuleChanges(SelectionRuleContent.Parse(ruleA.ContentJson), SelectionRuleContent.Parse(ruleB.ContentJson));

        var invariants = new List<string>();
        if (contributions.Removed.Count == 0 && contributions.Changed.Count == 0) invariants.Add($"every one of the {contributions.UnchangedCount} contribution entries of {fromId} is identical in {toId}");
        if (priorities.Removed.Count == 0 && priorities.Changed.Count == 0) invariants.Add("no existing priority changed");
        if (lifts.Removed.Count == 0 && lifts.Changed.Count == 0) invariants.Add("no existing lift specificity changed");
        if (!objectiveChanged) invariants.Add("the objective priority section is the same");
        if (ruleParams.Count == 0 && a.SelectionRule == b.SelectionRule) invariants.Add("the selection rule is the same");
        return new(Summary(a, s), Summary(b, s), contributions, priorities, lifts, objectiveChanged, ruleParams.Count > 0 || a.SelectionRule != b.SelectionRule, ruleParams, invariants, LimitationsText);
    }

    private static bool ObjectiveEqual(PriorityModelContent a, PriorityModelContent b) =>
        (a.Objective is null) == (b.Objective is null) && (a.Objective is null || a.ToCanonicalJson() == b.ToCanonicalJson());

    private static Dictionary<string, string> Flatten(ContributionSetContent content)
    {
        var all = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var id in content.Exercises.Keys.Concat(content.States?.Keys ?? []).Distinct(StringComparer.Ordinal))
        {
            var numbers = content.Exercises.TryGetValue(id, out var values) ? string.Join(", ", values.OrderBy(v => v.Key, StringComparer.Ordinal).Select(v => $"{v.Key}={EngineCanonical.Number(v.Value)}")) : "";
            var states = content.States is not null && content.States.TryGetValue(id, out var declared) && declared.Count > 0
                ? "; " + string.Join(", ", declared.OrderBy(v => v.Key, StringComparer.Ordinal).Select(v => $"{v.Key}:{ContributionDeclarations.Name(v.Value)}")) : "";
            all[id] = numbers + states;
        }
        return all;
    }

    private static ComponentComparison Compare(string name, int fromVersion, int toVersion, string fromHash, string toHash, IReadOnlyDictionary<string, string> from, IReadOnlyDictionary<string, string> to)
    {
        var added = to.Keys.Where(k => !from.ContainsKey(k)).Order(StringComparer.Ordinal).ToList();
        var removed = from.Keys.Where(k => !to.ContainsKey(k)).Order(StringComparer.Ordinal).ToList();
        var changed = from.Where(k => to.TryGetValue(k.Key, out var v) && v != k.Value).OrderBy(k => k.Key, StringComparer.Ordinal).Select(k => new ExerciseDelta(k.Key, k.Value, to[k.Key])).ToList();
        var unchanged = from.Count(k => to.TryGetValue(k.Key, out var v) && v == k.Value);
        return new(name, fromVersion, toVersion, fromHash, toHash, added.Count == 0 && removed.Count == 0 && changed.Count == 0, Cap(added), Cap(removed), Cap(changed), unchanged,
            added.Count > MaxChanges || removed.Count > MaxChanges || changed.Count > MaxChanges);
    }

    private static IReadOnlyList<T> Cap<T>(List<T> list) => list.Count <= MaxChanges ? list : list.Take(MaxChanges).ToList();

    private static List<ExerciseDelta> RuleChanges(SelectionRuleContent a, SelectionRuleContent b)
    {
        var list = new List<ExerciseDelta>();
        if (a.Rule != b.Rule) list.Add(new("rule", a.Rule, b.Rule));
        if (a.EngineVersion != b.EngineVersion) list.Add(new("engineVersion", a.EngineVersion, b.EngineVersion));
        foreach (var key in a.Parameters.Keys.Concat(b.Parameters.Keys).Distinct().Order(StringComparer.Ordinal))
        {
            var left = a.Parameters.GetValueOrDefault(key, "(absent)");
            var right = b.Parameters.GetValueOrDefault(key, "(absent)");
            if (left != right) list.Add(new(key, left, right));
        }
        return list;
    }

    // --------------------------------------------------------------------------------------------------------------- proposals

    /// <summary>The reviewed declarations shipped with the code, with where each one stands. A proposal is not stored as a configuration until it is published.</summary>
    public async Task<IReadOnlyList<ProposalView>> ProposalsAsync(OperatorCapabilities capabilities, CancellationToken ct = default)
    {
        var s = await SituationAsync(ct);
        var folder = Path.Combine(AppContext.BaseDirectory, "Seeds");
        if (!Directory.Exists(folder)) return [];
        var configs = await db.EngineConfigs.AsNoTracking().ToListAsync(ct);
        var sets = await db.EngineContributionSets.AsNoTracking().Select(x => new { x.Version, x.ProvenanceJson }).ToListAsync(ct);
        var result = new List<ProposalView>();
        foreach (var file in Directory.EnumerateFiles(folder, "engine-addition-*.json").Order(StringComparer.Ordinal))
        {
            var (parsed, problems) = CatalogAdditionDeclaration.Parse(await File.ReadAllTextAsync(file, ct));
            if (parsed is null || problems.Count > 0) continue;
            var declaration = parsed;
            var hash = declaration.Hash();
            var setVersion = sets.FirstOrDefault(x => x.ProvenanceJson != null && x.ProvenanceJson.Contains(hash, StringComparison.Ordinal))?.Version;
            var config = setVersion is null ? null : configs.FirstOrDefault(c => c.ContributionSet == setVersion);
            var last = await db.EngineAuditEvents.AsNoTracking().Where(e => e.HashesJson.Contains(hash)).OrderByDescending(e => e.Id).FirstOrDefaultAsync(ct);
            var state = config is not null ? "sealed" : last is null ? "draft" : last.Outcome is "validated" or "rehearsed" ? "validated" : last.Outcome is "not_valid" or "refused" ? "rejected" : "draft";
            var blockers = new List<string>();
            if (config is not null) blockers.Add("it is already published; publishing it again would write nothing");
            else if (!capabilities.CanOperate) blockers.AddRange(capabilities.Blockers);
            result.Add(new(declaration.AdditionId, hash, declaration.Basis, state, config?.ConfigId, config is null ? null : StateOf(config.ConfigId, s),
                declaration.Entries.Select(e => new ProposalExercise(e.Id, e.IsActive, e.Priority, e.LiftSpecificity, e.Contributions.OrderBy(c => c.Key, StringComparer.Ordinal)
                    .ToDictionary(c => c.Key, c => EngineCanonical.Number(c.Value)))).ToList(), last?.Outcome, last?.OccurredAt, blockers));
        }
        return result;
    }

    // --------------------------------------------------------------------------------------------------------------- overview

    public async Task<EngineOverview> OverviewAsync(OperatorCapabilities capabilities, CancellationToken ct = default)
    {
        var s = await SituationAsync(ct);
        var findings = new List<string>();
        var rows = await db.EngineConfigs.AsNoTracking().ToListAsync(ct);
        var active = rows.FirstOrDefault(r => r.ConfigId == s.InForce);
        var line = s.Log.Where(l => !l.Shadow && l.ConfigId == s.InForce).OrderBy(l => l.ActivatedAt).ThenBy(l => l.Id).LastOrDefault();
        var activation = line is null ? null : await db.EngineActivations.AsNoTracking().SingleOrDefaultAsync(a => a.ActivationId == line.ActivationId, ct);
        var activationAudit = line is null ? null : await db.EngineAuditEvents.AsNoTracking()
            .Where(e => e.ConfigId == s.InForce && e.Outcome == "executed" && (e.Operation == "activate" || e.Operation == "rollback")).OrderByDescending(e => e.Id).FirstOrDefaultAsync(ct);
        var email = activationAudit?.ActorUserId is { } actorId ? await db.Users.AsNoTracking().Where(u => u.Id == actorId).Select(u => u.Email).SingleOrDefaultAsync(ct) : null;

        var catalog = await db.ExerciseCatalog.AsNoTracking().Select(c => new { c.Id, c.IsActive }).ToListAsync(ct);
        var covered = new List<string>();
        if (active is not null)
        {
            try
            {
                var content = ContributionSetContent.Parse((await db.EngineContributionSets.AsNoTracking().SingleAsync(x => x.Version == active.ContributionSet, ct)).ContentJson, out _);
                covered = catalog.Where(c => c.IsActive && content.Knows(c.Id)).Select(c => c.Id).ToList();
            }
            catch (FormatException e) { findings.Add("the contribution set in force cannot be read: " + e.Message); }
        }
        var activeCatalog = catalog.Where(c => c.IsActive).Select(c => c.Id).ToList();
        var notCovered = activeCatalog.Except(covered, StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();

        var sealedOnly = rows.Count(r => StateOf(r.ConfigId, s) == "sealed");
        var components = new List<ComponentOverview>
        {
            await ComponentAsync("contribution set", db.EngineContributionSets.AsNoTracking().Select(x => x.Version), active?.ContributionSet, ct),
            await ComponentAsync("priority model", db.EnginePriorityModels.AsNoTracking().Select(x => x.Version), active?.PriorityModel, ct),
            await ComponentAsync("selection rule", db.EngineSelectionRules.AsNoTracking().Select(x => x.Version), active?.SelectionRule, ct)
        };
        return new(s.InForce, active is null ? "none" : "activation log", activation?.ActivatedAt, activation?.ActorRole, activationAudit?.ActorUserId, email, activation?.Reason, components,
            catalog.Count, activeCatalog.Count, covered.Count, notCovered, rows.Count, sealedOnly, capabilities, findings);
    }

    private static async Task<ComponentOverview> ComponentAsync(string name, IQueryable<int> versions, int? active, CancellationToken ct)
    {
        var all = await versions.ToListAsync(ct);
        return new(name, active, all.Count == 0 ? 0 : all.Max(), all.Count, "Each version is published once, sealed and never changed; a configuration chooses one version of each component.");
    }

    // --------------------------------------------------------------------------------------------------------------- audit

    public async Task<AuditPage> AuditAsync(AuditFilter filter, CancellationToken ct = default)
    {
        var page = Math.Max(1, filter.Page);
        var size = Math.Clamp(filter.PageSize, 1, MaxPageSize);
        var query = db.EngineAuditEvents.AsNoTracking().AsQueryable();
        if (filter.Actor is { } actor) query = query.Where(e => e.ActorUserId == actor);
        if (filter.From is { } from) query = query.Where(e => e.OccurredAt >= from);
        if (filter.To is { } to) query = query.Where(e => e.OccurredAt <= to);
        if (!string.IsNullOrWhiteSpace(filter.Operation)) query = query.Where(e => e.Operation == filter.Operation);
        if (!string.IsNullOrWhiteSpace(filter.Component)) query = query.Where(e => e.Component == filter.Component);
        if (filter.ConfigId is { } config) query = query.Where(e => e.ConfigId == config || e.PreviousConfigId == config);
        if (!string.IsNullOrWhiteSpace(filter.Outcome)) query = query.Where(e => e.Outcome == filter.Outcome);
        var total = await query.CountAsync(ct);
        var events = await query.OrderByDescending(e => e.Id).Skip((page - 1) * size).Take(size).ToListAsync(ct);
        return new(total, page, size, await ViewsAsync(events, ct));
    }

    public async Task<AuditEventView?> AuditEventAsync(string eventId, CancellationToken ct = default)
    {
        var found = await db.EngineAuditEvents.AsNoTracking().SingleOrDefaultAsync(e => e.EventId == eventId, ct);
        return found is null ? null : (await ViewsAsync([found], ct))[0];
    }

    private async Task<IReadOnlyList<AuditEventView>> ViewsAsync(List<EngineAuditEvent> events, CancellationToken ct)
    {
        var ids = events.Where(e => e.ActorUserId is not null).Select(e => e.ActorUserId!.Value).Distinct().ToList();
        var emails = ids.Count == 0 ? [] : await db.Users.AsNoTracking().Where(u => ids.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Email, ct);
        return events.Select(e => new AuditEventView(e.EventId, e.OccurredAt, e.Operation, e.Component, e.ActorUserId, e.ActorUserId is { } id && emails.TryGetValue(id, out var email) ? email : null,
            e.ActorRole, e.ProofKind, e.ConfigId, e.PreviousConfigId, ParseHashes(e.HashesJson), e.Outcome, e.RejectionReason, e.Reference, e.CorrelationId)).ToList();
    }

    private static IReadOnlyDictionary<string, string> ParseHashes(string json)
    {
        try { return JsonSerializer.Deserialize<Dictionary<string, string>>(json) ?? []; }
        catch (JsonException) { return new Dictionary<string, string>(); }
    }
}
