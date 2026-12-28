using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Trazo.Application.EngineConfig;
using Trazo.Domain.Engine;
using Trazo.Infrastructure.Persistence;
using Trazo.Training;

namespace Trazo.Infrastructure.EngineConfig;

// F9.3: the operations that take the per-objective priority candidate from "code that exists" to "a configuration that can be in force": validate, publish,
// activate, roll back and report the status. They are the ONLY route that appends a non-legacy line to the activation log, and nothing calls them on its own:
// the surface is the command line of the API assembly (see Program.cs), run by a person on the host, never an HTTP endpoint.
//
// WHO MAY WRITE. The command line cannot authenticate anyone, so no role, actor or authorization reference typed on it is believed. Publishing, activating and rolling
// back are refused unless the database they would write to is proven, from its own properties, to be a disposable rehearsal database (EngineOperationTarget); the check
// is made here, on the connection that writes, so calling these methods directly changes nothing. Status and validation only read and work anywhere. Real operations on a
// real database need an authenticated path that does not exist yet.
//
// Publishing writes rows that are sealed by the database itself (the five tables refuse UPDATE and DELETE) and changes nothing the engine does. Activating is a
// separate act: it needs the hash of the manifest that was reviewed, a reference (a note: recorded, never checked), and the configuration that is in force now,
// so a stale or different request is refused instead of applied. Rolling back is an activation of an earlier configuration: a new line, never an edit.

public sealed record EngineOperationReport(
    string Operation, bool Accepted, bool Executed, IReadOnlyList<string> Findings, EngineConfigManifest? Manifest, string? ManifestHash,
    IReadOnlyDictionary<string, string> Details)
{
    public string ToJson() => JsonSerializer.Serialize(new { operation = Operation, accepted = Accepted, executed = Executed, findings = Findings, manifest = Manifest, manifestHash = ManifestHash, details = Details },
        new JsonSerializerOptions { WriteIndented = true });
}

/// <summary>
/// What an activation or a rollback asks for. Every field is required: there is no default that could make it mean something else. <c>Reference</c> is a note the
/// person typed (a ticket, a decision id): it is recorded in the log and never taken as proof of anything. There is deliberately no role and no actor.
/// </summary>
/// <summary>
/// An identity that the web application has ALREADY authenticated for this one operation (a superadmin whose password or Google proof and second factor were just verified).
/// It exists only so the operations can record who did it; it is built in one place, the administration endpoint, and nowhere else (a source test guards it). The command
/// line never builds one, which is why it still cannot write outside a disposable rehearsal database.
/// </summary>
/// <summary><c>UserId</c> is the account (used to write the audit event); <c>AuditActorId</c> is the pseudonym, the only identifier that may be written into a sealed note, an activation line or a log.</summary>
public sealed record EngineOperationActor(Guid UserId, string AuditActorId, string Role, string Proof);

public sealed record EngineActivationRequest(
    int ConfigId, string ManifestHash, string Reference, string ActivationId, int ExpectedActiveConfigId, string Reason, bool Execute,
    string Scope = EngineConfigResolver.Global);

public sealed partial class EngineConfigOperations(
    TrazoDbContext db, EngineConfigStore store, EngineConfigService service, TimeProvider clock, ILogger<EngineConfigOperations> logger)
{
    public const string AdvisoryLockKey = "SELECT pg_advisory_xact_lock(731904222)";
    public static readonly EngineConfigPolicy Policy = EngineConfigPolicy.F9;

    /// <summary>What the log and the rows say about who wrote them: never a person, because none was authenticated.</summary>
    public const string RehearsalActor = "rehearsal";

    private async Task<TargetVerdict> TargetAsync(EngineOperationActor? actor, CancellationToken ct) =>
        actor is { Role: "superadmin" } ? new TargetVerdict(true, $"authenticated superadmin {actor.AuditActorId}", null) : await EngineOperationTarget.InspectAsync(db, ct);

    private static string Clip(string text, int length) => text.Length <= length ? text : text[..length];

    private static string ActorRoleOf(EngineOperationActor? actor) => actor?.Role ?? RehearsalActor;

    private static EngineOperationReport Blocked(string operation, TargetVerdict target) =>
        new(operation, false, false, [$"V-X06 {operation} is only allowed on a disposable rehearsal database, and this target is not one: {target.Reason}"], null, null,
            new Dictionary<string, string> { ["target"] = target.Description, ["targetAllowed"] = "False" });

    // ------------------------------------------------------------------------------------------------------------------------------ validate / publish

    /// <summary>What publishing would write, and whether it is acceptable. Writes nothing.</summary>
    public async Task<EngineOperationReport> ValidateAsync(CancellationToken ct = default) => (await PlanAsync("validate", ct)).Report;

    /// <summary>
    /// Publishes the candidate as a new priority model, a new selection rule and a new manifest that extends the configuration in force and keeps its contribution set.
    /// Idempotent: a second call finds the same content and answers with the rows already there. Without <paramref name="execute"/> it only says what it would do.
    /// Never touches the activation log.
    /// </summary>
    public async Task<EngineOperationReport> PublishAsync(bool execute, string? expectedManifestHash, CancellationToken ct = default, EngineOperationActor? actor = null)
    {
        var target = await TargetAsync(actor, ct);
        if (!target.Allowed) return Blocked("publish", target);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (db.Database.IsNpgsql()) await db.Database.ExecuteSqlRawAsync(AdvisoryLockKey, ct);
        var plan = await PlanAsync("publish", ct);
        if (!plan.Report.Accepted || plan.Build is null) return plan.Report;
        if (expectedManifestHash is not null && !string.Equals(expectedManifestHash, plan.Report.ManifestHash, StringComparison.OrdinalIgnoreCase))
            return plan.Report with { Accepted = false, Findings = [.. plan.Report.Findings, $"V-X02 the manifest that would be published is {plan.Report.ManifestHash}, not the one expected"] };
        if (plan.Existing is not null)
            return plan.Report with { Executed = false, Findings = [.. plan.Report.Findings, "already published: nothing was written"], Details = Merge(plan.Report.Details, "existingConfigId", plan.Existing.ConfigId.ToString()) };
        if (!execute) return plan.Report;

        var now = clock.GetUtcNow();
        var manifest = plan.Report.Manifest!;
        var model = plan.Build.Model;
        var rule = plan.Build.Rule;
        db.EnginePriorityModels.Add(new EnginePriorityModel
        {
            Version = manifest.PriorityModel, ContentJson = model.ToCanonicalJson(), ContentHash = model.Hash(), ParentVersion = plan.ParentModelVersion, Basis = "proposal", PublishedAt = now,
            Note = $"Objective priorities {PriorityCandidateRules.RuleVersion}: every cell is a proposal, none is professionally validated."
        });
        db.EngineSelectionRules.Add(new EngineSelectionRule
        {
            Version = manifest.SelectionRule, ContentJson = rule.ToCanonicalJson(), ContentHash = rule.Hash(), PublishedAt = now,
            Note = $"Hierarchical selection by objective ({PriorityCandidateRules.RuleVersion})."
        });
        db.EngineConfigs.Add(new EngineConfigRow
        {
            ConfigId = manifest.ConfigId, SchemaVersion = manifest.SchemaVersion, ContributionSet = manifest.ContributionSet, PriorityModel = manifest.PriorityModel,
            SelectionRule = manifest.SelectionRule, EngineMin = manifest.EngineMin, ParentConfigId = manifest.ParentConfigId, ChangeKind = manifest.ChangeKind,
            ConfigHash = plan.Report.ManifestHash!, CreatedAt = now, AuthorRole = ActorRoleOf(actor), Note = actor is null ? "Published, not activated." : $"Published, not activated. Author {actor.AuditActorId}; proof {actor.Proof}."
        });
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        // What was written is read back through the code that resolves a configuration in force: a row that does not resolve is reported, never hidden.
        var findings = new List<string>();
        try { await service.VerifyConfigurationAsync(manifest.ConfigId, ct); }
        catch (EngineConfigurationUnavailableException failure) { findings.Add("V-X03 the published configuration does not resolve: " + failure.Message); }
        logger.LogInformation("Engine configuration {ConfigId} published (not activated), manifest {Hash}.", manifest.ConfigId, plan.Report.ManifestHash);
        return plan.Report with { Accepted = findings.Count == 0, Executed = true, Findings = [.. plan.Report.Findings, .. findings] };
    }

    private sealed record Planned(EngineOperationReport Report, ObjectiveCandidateBuild? Build, EngineConfigRow? Existing, int ParentModelVersion);

    private async Task<Planned> PlanAsync(string operation, CancellationToken ct)
    {
        var findings = new List<string>();
        var current = await service.CurrentAsync(ct: ct);
        if (current.Manifest is not { } parent) return Fail("V-X04 the configuration in force cannot be read");
        if (parent.ChangeKind is not ("legacy" or "priorities" or "selection" or EngineConfigManifest.CatalogAdditionKind)) return Fail($"V-X04 the configuration in force is a {parent.ChangeKind} one");
        var parentSet = await store.GetContributionSetAsync(parent.ContributionSet, ct);
        var parentModel = await store.GetPriorityModelAsync(parent.PriorityModel, ct);
        if (parentSet is null || parentModel is null) return Fail("V-X04 the configuration in force has no sealed content");
        if (parentModel.Objective is not null) return Fail("V-X05 the configuration in force already carries objective priorities");

        var catalog = await store.CatalogEntriesAsync(ct);
        var build = ObjectiveCandidateBuilder.Build(parentModel, parentSet, catalog, TrainingProgramGenerator.EngineVersion);
        findings.AddRange(build.Issues.Select(i => $"{i.Code} {i.Message}"));
        findings.AddRange(EngineConfigValidator.ObjectiveModelKeepsParent(parentModel, build.Model).Select(i => $"{i.Code} {i.Message}"));

        // Identical content already published: the rows that hold it (never a second copy).
        var existingModel = await db.EnginePriorityModels.AsNoTracking().SingleOrDefaultAsync(m => m.ContentHash == build.Model.Hash(), ct);
        var existingRule = await db.EngineSelectionRules.AsNoTracking().SingleOrDefaultAsync(r => r.ContentHash == build.Rule.Hash(), ct);
        EngineConfigRow? existing = null;
        if (existingModel is not null && existingRule is not null)
            existing = await db.EngineConfigs.AsNoTracking().FirstOrDefaultAsync(
                c => c.PriorityModel == existingModel.Version && c.SelectionRule == existingRule.Version && c.ContributionSet == parent.ContributionSet, ct);

        var nextModel = existingModel?.Version ?? (await db.EnginePriorityModels.AsNoTracking().Select(m => (int?)m.Version).MaxAsync(ct) ?? -1) + 1;
        var nextRule = existingRule?.Version ?? (await db.EngineSelectionRules.AsNoTracking().Select(r => (int?)r.Version).MaxAsync(ct) ?? -1) + 1;
        var nextConfig = existing?.ConfigId ?? (await db.EngineConfigs.AsNoTracking().Select(c => (int?)c.ConfigId).MaxAsync(ct) ?? 0) + 1;
        var manifest = new EngineConfigManifest(nextConfig, EngineConfigManifest.CurrentSchemaVersion, parent.ContributionSet, nextModel, nextRule, TrainingProgramGenerator.EngineVersion, parent.ConfigId, "priorities");
        var manifestHash = manifest.Hash();
        var sets = (await db.EngineContributionSets.AsNoTracking().Select(s => s.Version).ToListAsync(ct)).ToHashSet();
        var models = (await db.EnginePriorityModels.AsNoTracking().Select(s => s.Version).ToListAsync(ct)).ToHashSet();
        var rules = (await db.EngineSelectionRules.AsNoTracking().Select(s => s.Version).ToListAsync(ct)).ToHashSet();
        if (existing is null) { models.Add(nextModel); rules.Add(nextRule); }
        findings.AddRange(EngineConfigValidator.Manifest(manifest, manifestHash, sets, models, rules, parent).Select(i => $"{i.Code} {i.Message}"));
        if (!Policy.ChangeKinds.Contains(manifest.ChangeKind)) findings.Add("V-E11 the change kind is not allowed in this stage");
        if (manifest.ContributionSet != parent.ContributionSet) findings.Add("V-E12 the contribution set would change");

        var details = new Dictionary<string, string>
        {
            ["parentConfigId"] = parent.ConfigId.ToString(), ["contributionSet"] = manifest.ContributionSet.ToString(), ["priorityModel"] = nextModel.ToString(), ["selectionRule"] = nextRule.ToString(),
            ["modelHash"] = build.Model.Hash(), ["ruleHash"] = build.Rule.Hash(), ["candidateSetId"] = build.Model.Objective!.SetId, ["candidateRule"] = build.Model.Objective.RuleVersion,
            ["candidateSetHash"] = build.Model.Objective.SetHash, ["contributionSetHash"] = build.Model.Objective.ContributionSetHash, ["catalogHash"] = build.Model.Objective.CatalogHash,
            ["hypertrophyCells"] = build.Set.Hypertrophy.Count.ToString(), ["liftCells"] = build.Set.Lifts.Count.ToString(), ["alreadyPublished"] = (existing is not null).ToString()
        };
        var report = new EngineOperationReport(operation, findings.Count == 0, false, findings, manifest, manifestHash, details);
        return new Planned(report, build, existing, parent.PriorityModel);

        Planned Fail(string finding) => new(new EngineOperationReport(operation, false, false, [finding], null, null, new Dictionary<string, string>()), null, null, 0);
    }

    // ------------------------------------------------------------------------------------------------------------------------------ activate / roll back

    /// <summary>
    /// Appends one line to the activation log, or says exactly why it will not. Everything is checked inside one transaction under the same lock the legacy capture
    /// uses, against the log as it is at that moment: two operators who ask at once cannot both succeed, because the second one's "configuration in force now" is stale.
    /// Without <c>Execute</c> it runs every check and writes nothing.
    /// </summary>
    public Task<EngineOperationReport> ActivateAsync(EngineActivationRequest request, CancellationToken ct = default, EngineOperationActor? actor = null) => ApplyAsync("activate", request, actor, ct);

    /// <summary>
    /// Returns to an earlier published configuration by appending a new line that points at it. <paramref name="targetConfigId"/> must be one that was in force before
    /// (or the legacy one); with null it is the configuration that was in force just before the current one. The history is not edited.
    /// </summary>
    public async Task<EngineOperationReport> RollbackAsync(EngineActivationRequest request, bool targetIsPrevious, CancellationToken ct = default, EngineOperationActor? actor = null)
    {
        var target = await TargetAsync(actor, ct);
        if (!target.Allowed) return Blocked("rollback", target);
        if (targetIsPrevious)
        {
            var log = await store.LoadLogAsync(ct);
            var previous = PreviousConfiguration(log, request.Scope);
            if (previous is null) return Refuse("rollback", "V-X10 there is no earlier configuration to return to");
            request = request with { ConfigId = previous.Value };
        }
        return await ApplyAsync("rollback", request, actor, ct);
    }

    private static int? PreviousConfiguration(IReadOnlyList<ActivationRecord> log, string scope)
    {
        var lines = log.Where(l => !l.Shadow && l.Scope == scope).OrderBy(l => l.ActivatedAt).ThenBy(l => l.Id).ToList();
        if (lines.Count == 0) return null;
        var last = lines[^1].ConfigId;
        for (var i = lines.Count - 2; i >= 0; i--)
            if (lines[i].ConfigId != last) return lines[i].ConfigId;
        return last == EngineConfigManifest.LegacyConfigId ? null : EngineConfigManifest.LegacyConfigId;
    }

    private async Task<EngineOperationReport> ApplyAsync(string operation, EngineActivationRequest request, EngineOperationActor? actor, CancellationToken ct)
    {
        var target = await TargetAsync(actor, ct);
        if (!target.Allowed) return Blocked(operation, target);
        var findings = new List<string>();
        if (string.IsNullOrWhiteSpace(request.ManifestHash)) findings.Add("V-X07 the hash of the manifest that was reviewed is required");
        if (string.IsNullOrWhiteSpace(request.Reference) || request.Reference.Length > 100) findings.Add("V-X07 a reference (a note, up to 100 characters) is required");
        if (string.IsNullOrWhiteSpace(request.ActivationId)) findings.Add("V-X07 an activation id is required (it is what makes a repeated request recognisable)");
        if (string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Length > 200) findings.Add("V-X07 a reason (up to 200 characters) is required");
        if (findings.Count > 0) return new(operation, false, false, findings, null, null, new Dictionary<string, string>());

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (db.Database.IsNpgsql()) await db.Database.ExecuteSqlRawAsync(AdvisoryLockKey, ct);

        var log = await store.LoadLogAsync(ct);
        var known = await store.ConfigIdsAsync(ct);
        var now = clock.GetUtcNow();
        var inForce = EngineConfigResolver.At(log, request.Scope, now, known);
        var details = new Dictionary<string, string> { ["configInForce"] = inForce.ConfigId?.ToString() ?? "none", ["target"] = request.ConfigId.ToString(), ["scope"] = request.Scope, ["target"] = target.Description, ["targetAllowed"] = "True" };

        // A request that was already carried out is recognised, not repeated.
        var repeated = log.FirstOrDefault(l => string.Equals(l.ActivationId, request.ActivationId, StringComparison.Ordinal));
        if (repeated is not null)
            return new(operation, false, false,
                [repeated.ConfigId == request.ConfigId ? "V-X08 this request was already carried out: nothing was written" : "V-X08 this activation id was used for another configuration"], null, null, details);

        var row = await store.GetConfigAsync(request.ConfigId, ct);
        if (row is null) return new(operation, false, false, [$"V-X09 configuration {request.ConfigId} has not been published"], null, null, details);
        var manifest = new EngineConfigManifest(row.ConfigId, row.SchemaVersion, row.ContributionSet, row.PriorityModel, row.SelectionRule, row.EngineMin, row.ParentConfigId, row.ChangeKind);
        var manifestHash = manifest.Hash();
        details["manifestHash"] = manifestHash;

        if (!string.Equals(request.ManifestHash, manifestHash, StringComparison.OrdinalIgnoreCase))
            findings.Add($"V-X11 the authorization names manifest {request.ManifestHash} and configuration {request.ConfigId} is {manifestHash}");
        if (row.ConfigHash != manifestHash) findings.Add("V-X11 the stored manifest does not match its own hash");
        if (inForce.ConfigId != request.ExpectedActiveConfigId)
            findings.Add($"V-X12 the configuration in force is {inForce.ConfigId?.ToString() ?? "none"}, not {request.ExpectedActiveConfigId}: the request is stale");
        if (inForce.ConfigId == request.ConfigId) findings.Add("V-X13 that configuration is already in force");
        if (!Policy.Scopes.Contains(request.Scope)) findings.Add($"V-E11 scope {request.Scope} is not allowed in this stage");
        if (!Policy.ChangeKinds.Contains(row.ChangeKind)) findings.Add($"V-E11 a {row.ChangeKind} configuration cannot be activated in this stage");
        if (operation == "rollback" && row.ConfigId != EngineConfigManifest.LegacyConfigId && !log.Any(l => !l.Shadow && l.ConfigId == row.ConfigId))
            findings.Add("V-X10 a rollback returns to a configuration that was in force before; this one never was");

        // The integrity of the target right now: every hash, both sealed sets, the rule, the catalog identity and the engine it needs.
        try { await service.VerifyConfigurationAsync(request.ConfigId, ct); }
        catch (EngineConfigurationUnavailableException failure) { findings.Add($"V-X14 the configuration does not resolve ({failure.Failure}): {failure.Message}"); }

        // A catalog addition is proven again on its stored content at the moment it would take effect, not only when it was published: nothing that existed may differ from its parent.
        if (row.ChangeKind == EngineConfigManifest.CatalogAdditionKind && row.ParentConfigId is { } parentId && await store.GetConfigAsync(parentId, ct) is { } parentRow)
        {
            var parentSet = await store.GetContributionSetAsync(parentRow.ContributionSet, ct);
            var parentModel = await store.GetPriorityModelAsync(parentRow.PriorityModel, ct);
            var ownSet = await store.GetContributionSetAsync(row.ContributionSet, ct);
            var ownModel = await store.GetPriorityModelAsync(row.PriorityModel, ct);
            if (parentSet is null || parentModel is null || ownSet is null || ownModel is null) findings.Add("V-A50 the content of a catalog addition or of its parent is missing");
            else
            {
                var added = ownSet.Exercises.Keys.Except(parentSet.Exercises.Keys, StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();
                var declaration = new CatalogAdditionDeclaration("stored", "stored content", [.. added.Select(id => new CatalogAdditionEntry(id, true, ownSet.Exercises[id].ToDictionary(p => p.Key, p => p.Value),
                    ownModel.LegacyPriority.TryGetValue(id, out var pr) ? pr : -1, ownModel.LiftSpecificity.TryGetValue(id, out var l) ? l : "none"))]);
                findings.AddRange(CatalogAdditionValidator.Check(parentSet, parentModel, ownSet, ownModel, declaration).Select(i => $"{i.Code} {i.Message}"));
                if (added.Count == 0) findings.Add("V-A51 a catalog addition adds at least one exercise");
                if (row.SelectionRule != parentRow.SelectionRule) findings.Add("V-A52 a catalog addition never changes the selection rule");
            }
        }

        // The log as it would be, against the validators of the stage: order, policy, independence of the muscle model.
        var line = new ActivationRecord(log.Count == 0 ? 1 : log.Max(l => l.Id) + 1, request.ActivationId, request.ConfigId, request.Scope, now, false);
        var kinds = await db.EngineConfigs.AsNoTracking().ToDictionaryAsync(c => c.ConfigId, c => c.ChangeKind, ct);
        var sets = await db.EngineConfigs.AsNoTracking().ToDictionaryAsync(c => c.ConfigId, c => c.ContributionSet, ct);
        findings.AddRange(EngineConfigValidator.ActivationLog([.. log, line], log, known, Policy, kinds, sets, await ParentsAsync(ct)).Select(i => $"{i.Code} {i.Message}"));

        if (findings.Count > 0 || !request.Execute)
        {
            details["dryRun"] = (!request.Execute).ToString();
            return new(operation, findings.Count == 0, false, findings, manifest, manifestHash, details);
        }

        db.EngineActivations.Add(new EngineActivation
        {
            ActivationId = request.ActivationId, ConfigId = request.ConfigId, Scope = request.Scope, ActivatedAt = now, ActorRole = ActorRoleOf(actor),
            Reason = Clip(actor is null
                ? $"{EngineFreeText.Redact(request.Reason)} [{operation}; manifest {manifestHash}; reference (a note, not checked) {EngineFreeText.Redact(request.Reference)}; replaces {inForce.ConfigId}]"
                : $"{EngineFreeText.Redact(request.Reason)} [{operation}; manifest {manifestHash}; actor {actor.AuditActorId}; proof {actor.Proof}; reference {EngineFreeText.Redact(request.Reference)}; replaces {inForce.ConfigId}]", 500),
            Shadow = false
        });
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        logger.LogWarning("Engine configuration {ConfigId} is now in force ({Operation}); it replaced {Previous}. Reference {Reference}.", request.ConfigId, operation, inForce.ConfigId, EngineFreeText.Redact(request.Reference));
        return new(operation, true, true, [], manifest, manifestHash, details);
    }

    // ------------------------------------------------------------------------------------------------------------------------------ status

    public async Task<EngineOperationReport> StatusAsync(CancellationToken ct = default)
    {
        var log = await store.LoadLogAsync(ct);
        var known = await store.ConfigIdsAsync(ct);
        var inForce = EngineConfigResolver.At(log, EngineConfigResolver.Global, clock.GetUtcNow(), known);
        var details = new Dictionary<string, string>
        {
            ["configInForce"] = inForce.ConfigId?.ToString() ?? "none", ["source"] = inForce.Source.ToString(), ["publishedConfigs"] = string.Join(",", known.Order()),
            ["logLines"] = log.Count.ToString(), ["lastLine"] = log.Count == 0 ? "none" : $"{log[^1].ActivationId}->{log[^1].ConfigId}"
        };
        var verdict = await TargetAsync(null, ct);
        details["target"] = verdict.Description;
        details["writesAllowed"] = verdict.Allowed.ToString();
        var findings = new List<string>();
        EngineConfigManifest? manifest = null;
        string? hash = null;
        try
        {
            var snapshot = await service.SnapshotAsync(ct: ct);
            hash = snapshot.Stamp.ManifestHash;
            manifest = (await service.CurrentAsync(ct: ct)).Manifest;
            details["objectiveRule"] = snapshot.Context.Objective?.RuleVersion ?? "legacy";
        }
        catch (EngineConfigurationUnavailableException failure) { findings.Add($"the configuration in force does not resolve ({failure.Failure}): {failure.Message}"); }
        var kinds = await db.EngineConfigs.AsNoTracking().ToDictionaryAsync(c => c.ConfigId, c => c.ChangeKind, ct);
        var sets = await db.EngineConfigs.AsNoTracking().ToDictionaryAsync(c => c.ConfigId, c => c.ContributionSet, ct);
        findings.AddRange(EngineConfigValidator.ActivationLog(log, null, known, Policy, kinds, sets, await ParentsAsync(ct)).Select(i => $"{i.Code} {i.Message}"));
        return new("status", findings.Count == 0, false, findings, manifest, hash, details);
    }

    private async Task<IReadOnlyDictionary<int, int?>> ParentsAsync(CancellationToken ct) =>
        await db.EngineConfigs.AsNoTracking().ToDictionaryAsync(c => c.ConfigId, c => c.ParentConfigId, ct);

    private static EngineOperationReport Refuse(string operation, string finding) => new(operation, false, false, [finding], null, null, new Dictionary<string, string>());

    private static IReadOnlyDictionary<string, string> Merge(IReadOnlyDictionary<string, string> details, string key, string value) =>
        new Dictionary<string, string>(details) { [key] = value };
}
