using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Trazo.Application.EngineConfig;
using Trazo.Domain.Engine;
using Trazo.Training;

namespace Trazo.Infrastructure.EngineConfig;

/// <summary>
/// What a catalog addition publication asks for. The three hashes are the person's evidence: the configuration that is in force must be the one they reviewed
/// (<see cref="ExpectedParentSetHash"/> and <see cref="ExpectedParentModelHash"/>, compared with the capture made in the target environment), and the manifest that would be
/// written must be the one they read. Publishing with a missing hash is refused.
/// </summary>
public sealed record CatalogAdditionRequest(string AdditionId, string? ExpectedParentSetHash, string? ExpectedParentModelHash, string? ExpectedManifestHash);

// A catalog addition: a configuration that adds exercises to the one in force and changes nothing that exists (docs/catalog-addition.md). Publishing writes the new
// contribution set, the new priority model and the manifest in ONE transaction under the same lock as every other operation; it activates nothing. Who may do it is
// decided exactly as for the other operations (TargetAsync): only an authenticated superadmin through the administration endpoint, or a disposable rehearsal database.
public sealed partial class EngineConfigOperations
{
    private static readonly Regex AdditionIdPattern = new("^[a-z0-9][a-z0-9-]{0,59}$", RegexOptions.Compiled);

    /// <summary>Where the reviewed declarations are shipped. The id picks a file by name; it never is a path.</summary>
    public static string DeclarationPath(string additionId) => Path.Combine(AppContext.BaseDirectory, "Seeds", $"engine-addition-{additionId}.json");

    private sealed record AdditionPlan(EngineOperationReport Report, CatalogAdditionBuild? Build, CatalogAdditionDeclaration? Declaration, EngineConfigRow? Existing, int NextSet, int NextModel);

    /// <summary>What publishing would write and whether it is acceptable. Writes nothing.</summary>
    public async Task<EngineOperationReport> ValidateCatalogAdditionAsync(string additionId, CancellationToken ct = default) =>
        (await PlanAdditionAsync("validate-catalog-addition", additionId, null, null, ct)).Report;

    public async Task<EngineOperationReport> PublishCatalogAdditionAsync(
        CatalogAdditionRequest request, bool execute, CancellationToken ct = default, EngineOperationActor? actor = null)
    {
        var target = await TargetAsync(actor, ct);
        if (!target.Allowed) return Blocked("publish-catalog-addition", target);
        if (execute && (string.IsNullOrWhiteSpace(request.ExpectedParentSetHash) || string.IsNullOrWhiteSpace(request.ExpectedParentModelHash) || string.IsNullOrWhiteSpace(request.ExpectedManifestHash)))
            return Refuse("publish-catalog-addition", "V-X07 the hashes of the parent set, the parent model and the manifest that were reviewed are required to publish");
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (db.Database.IsNpgsql()) await db.Database.ExecuteSqlRawAsync(AdvisoryLockKey, ct);
        var plan = await PlanAdditionAsync("publish-catalog-addition", request.AdditionId, request.ExpectedParentSetHash, request.ExpectedParentModelHash, ct);
        if (!plan.Report.Accepted || plan.Build is null || plan.Declaration is null) return plan.Report;
        if (request.ExpectedManifestHash is not null && !string.Equals(request.ExpectedManifestHash, plan.Report.ManifestHash, StringComparison.OrdinalIgnoreCase))
            return plan.Report with { Accepted = false, Findings = [.. plan.Report.Findings, $"V-X02 the manifest that would be published is {plan.Report.ManifestHash}, not the one expected"] };
        if (plan.Existing is not null)
            return plan.Report with { Executed = false, Findings = [.. plan.Report.Findings, "already published: nothing was written"], Details = Merge(plan.Report.Details, "existingConfigId", plan.Existing.ConfigId.ToString()) };
        if (!execute) return plan.Report;

        var now = clock.GetUtcNow();
        var manifest = plan.Report.Manifest!;
        var parentRow = await store.GetConfigAsync(manifest.ParentConfigId!.Value, ct);
        db.EngineContributionSets.Add(new EngineContributionSet
        {
            Version = manifest.ContributionSet, ContentJson = plan.Build.Set.ToCanonicalJson(), ContentHash = plan.Build.Set.Hash(), ParentVersion = parentRow!.ContributionSet,
            Basis = "catalog_addition", PublishedAt = now, Note = $"Catalog addition {plan.Declaration.AdditionId}: adds {string.Join(", ", plan.Declaration.Entries.Select(e => e.Id).Order(StringComparer.Ordinal))}; nothing that existed changed.",
            ProvenanceJson = $"{{\"declarationHash\":\"{plan.Declaration.Hash()}\",\"parentSetHash\":\"{request.ExpectedParentSetHash}\"}}"
        });
        db.EnginePriorityModels.Add(new EnginePriorityModel
        {
            Version = manifest.PriorityModel, ContentJson = plan.Build.Model.ToCanonicalJson(), ContentHash = plan.Build.Model.Hash(), ParentVersion = parentRow.PriorityModel, Basis = "catalog_addition",
            PublishedAt = now, Note = $"Catalog addition {plan.Declaration.AdditionId}: the priorities and lift specificities of the added exercises; the rest is the parent's, unchanged."
        });
        db.EngineConfigs.Add(new EngineConfigRow
        {
            ConfigId = manifest.ConfigId, SchemaVersion = manifest.SchemaVersion, ContributionSet = manifest.ContributionSet, PriorityModel = manifest.PriorityModel,
            SelectionRule = manifest.SelectionRule, EngineMin = manifest.EngineMin, ParentConfigId = manifest.ParentConfigId, ChangeKind = manifest.ChangeKind,
            ConfigHash = plan.Report.ManifestHash!, CreatedAt = now, AuthorRole = ActorRoleOf(actor),
            Note = actor is null ? "Published, not activated." : $"Published, not activated. Author {actor.AuditActorId}; proof {actor.Proof}; declaration {plan.Declaration.Hash()}."
        });
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        var findings = new List<string>();
        try { await service.VerifyConfigurationAsync(manifest.ConfigId, ct); }
        catch (EngineConfigurationUnavailableException failure) { findings.Add("V-X03 the published configuration does not resolve: " + failure.Message); }
        logger.LogInformation("Engine configuration {ConfigId} (catalog addition {Addition}) published, not activated. Manifest {Hash}.", manifest.ConfigId, plan.Declaration.AdditionId, plan.Report.ManifestHash);
        return plan.Report with { Accepted = findings.Count == 0, Executed = true, Findings = [.. plan.Report.Findings, .. findings] };
    }

    private async Task<AdditionPlan> PlanAdditionAsync(string operation, string additionId, string? expectedParentSetHash, string? expectedParentModelHash, CancellationToken ct)
    {
        EngineOperationReport Fail(string finding) => new(operation, false, false, [finding], null, null, new Dictionary<string, string>());
        AdditionPlan Stop(string finding) => new(Fail(finding), null, null, null, 0, 0);

        if (!AdditionIdPattern.IsMatch(additionId ?? "")) return Stop("V-A00 the addition id is not valid");
        var path = DeclarationPath(additionId!);
        if (!File.Exists(path)) return Stop($"V-A00 there is no reviewed declaration named {additionId}");
        var (declaration, parseIssues) = CatalogAdditionDeclaration.Parse(await File.ReadAllTextAsync(path, ct));
        if (declaration is null) return new(Fail(string.Join("; ", parseIssues.Select(i => $"{i.Code} {i.Message}"))), null, null, null, 0, 0);
        if (!string.Equals(declaration.AdditionId, additionId, StringComparison.Ordinal)) return Stop("V-A00 the declaration names another addition than its file");

        var current = await service.CurrentAsync(ct: ct);
        if (current.Manifest is not { } parent) return Stop("V-X04 the configuration in force cannot be read");
        var parentSet = await store.GetContributionSetAsync(parent.ContributionSet, ct);
        var parentModel = await store.GetPriorityModelAsync(parent.PriorityModel, ct);
        if (parentSet is null || parentModel is null) return Stop("V-X04 the configuration in force has no sealed content");
        if (parentModel.Objective is not null) return Stop("V-X05 the configuration in force carries objective priorities; a catalog addition on top of them is not supported yet (publish the addition first)");

        var findings = new List<string>();
        if (expectedParentSetHash is not null && !string.Equals(expectedParentSetHash, parentSet.Hash(), StringComparison.OrdinalIgnoreCase))
            findings.Add($"V-X15 the contribution set in force has hash {parentSet.Hash()}, not the {expectedParentSetHash} that was reviewed");
        if (expectedParentModelHash is not null && !string.Equals(expectedParentModelHash, parentModel.Hash(), StringComparison.OrdinalIgnoreCase))
            findings.Add($"V-X15 the priority model in force has hash {parentModel.Hash()}, not the {expectedParentModelHash} that was reviewed");

        var build = CatalogAdditionBuilder.Build(parentSet, parentModel, declaration);
        findings.AddRange(build.Issues.Select(i => $"{i.Code} {i.Message}"));
        findings.AddRange(CatalogAdditionValidator.Check(parentSet, parentModel, build.Set, build.Model, declaration).Select(i => $"{i.Code} {i.Message}"));

        // The declaration against the catalog the engine would run beside: every declared exercise exists and says the same thing there, and the active ones are all covered.
        var rows = await EngineConfigPublisher.CatalogRowsAsync(db, ct);
        var live = EngineLegacyCapture.From(rows);
        var byId = rows.ToDictionary(r => r.Id, StringComparer.Ordinal);
        foreach (var e in declaration.Entries)
        {
            if (!byId.TryGetValue(e.Id, out var row)) { findings.Add($"V-A40 {e.Id}: the exercise is not in the catalog"); continue; }
            // The seeder brings an exercise the configuration in force does not cover in INACTIVE (ExerciseCatalogSeeder), so a reviewed declaration of an active exercise meets an
            // inactive row until this very addition is in force. That one difference is expected; every other one (the row active where the declaration says inactive, or an
            // inactive row for an exercise the parent already covers) is still refused.
            var heldByTheSeeder = !row.IsActive && e.IsActive && !parentSet.Knows(e.Id);
            if (row.IsActive != e.IsActive && !heldByTheSeeder) findings.Add($"V-A41 {e.Id}: the catalog says active={row.IsActive}, the declaration {e.IsActive}");
            if (!live.Model.LegacyPriority.TryGetValue(e.Id, out var priority) || priority != e.Priority) findings.Add($"V-A42 {e.Id}: the catalog priority is not the declared {e.Priority}");
            var lift = live.Model.LiftSpecificity.TryGetValue(e.Id, out var l) ? l : "none";
            if (lift != e.LiftSpecificity) findings.Add($"V-A43 {e.Id}: the catalog lift specificity is {lift}, the declaration {e.LiftSpecificity}");
            var values = live.Set.Exercises.TryGetValue(e.Id, out var v) ? v : new Dictionary<string, decimal>();
            if (!(values.Count == e.Contributions.Count && values.All(c => e.Contributions.TryGetValue(c.Key, out var d) && d == c.Value))) findings.Add($"V-A44 {e.Id}: the catalog contributions are not the declared ones");
        }
        var uncovered = rows.Where(r => r.IsActive && !build.Set.Knows(r.Id)).Select(r => r.Id).Order(StringComparer.Ordinal).ToList();
        if (uncovered.Count > 0) findings.Add($"V-A45 active exercises still not covered by the new set: {string.Join(", ", uncovered)}");

        var setHash = build.Set.Hash();
        var modelHash = build.Model.Hash();
        var existingSet = await db.EngineContributionSets.AsNoTracking().SingleOrDefaultAsync(s => s.ContentHash == setHash, ct);
        var existingModel = await db.EnginePriorityModels.AsNoTracking().SingleOrDefaultAsync(m => m.ContentHash == modelHash, ct);
        EngineConfigRow? existing = null;
        if (existingSet is not null && existingModel is not null)
            existing = await db.EngineConfigs.AsNoTracking().FirstOrDefaultAsync(c => c.ContributionSet == existingSet.Version && c.PriorityModel == existingModel.Version && c.SelectionRule == parent.SelectionRule, ct);
        var nextSet = existingSet?.Version ?? (await db.EngineContributionSets.AsNoTracking().Select(s => (int?)s.Version).MaxAsync(ct) ?? 0) + 1;
        var nextModel = existingModel?.Version ?? (await db.EnginePriorityModels.AsNoTracking().Select(m => (int?)m.Version).MaxAsync(ct) ?? -1) + 1;
        var nextConfig = existing?.ConfigId ?? (await db.EngineConfigs.AsNoTracking().Select(c => (int?)c.ConfigId).MaxAsync(ct) ?? 0) + 1;
        var manifest = new EngineConfigManifest(nextConfig, EngineConfigManifest.CurrentSchemaVersion, nextSet, nextModel, parent.SelectionRule, TrainingProgramGenerator.EngineVersion, parent.ConfigId, EngineConfigManifest.CatalogAdditionKind);
        var manifestHash = manifest.Hash();
        var sets = (await db.EngineContributionSets.AsNoTracking().Select(s => s.Version).ToListAsync(ct)).ToHashSet();
        var models = (await db.EnginePriorityModels.AsNoTracking().Select(s => s.Version).ToListAsync(ct)).ToHashSet();
        var rules = (await db.EngineSelectionRules.AsNoTracking().Select(s => s.Version).ToListAsync(ct)).ToHashSet();
        if (existing is null) { sets.Add(nextSet); models.Add(nextModel); }
        findings.AddRange(EngineConfigValidator.Manifest(manifest, manifestHash, sets, models, rules, parent).Select(i => $"{i.Code} {i.Message}"));
        if (!Policy.ChangeKinds.Contains(manifest.ChangeKind)) findings.Add("V-E11 the change kind is not allowed in this stage");

        var details = new Dictionary<string, string>
        {
            ["parentConfigId"] = parent.ConfigId.ToString(), ["parentSetHash"] = parentSet.Hash(), ["parentModelHash"] = parentModel.Hash(),
            ["contributionSet"] = nextSet.ToString(), ["priorityModel"] = nextModel.ToString(), ["selectionRule"] = parent.SelectionRule.ToString(),
            ["setHash"] = setHash, ["modelHash"] = modelHash, ["declarationHash"] = declaration.Hash(), ["added"] = string.Join(",", declaration.Entries.Select(e => e.Id).Order(StringComparer.Ordinal)),
            ["alreadyPublished"] = (existing is not null).ToString()
        };
        return new(new EngineOperationReport(operation, findings.Count == 0, false, findings, manifest, manifestHash, details), build, declaration, existing, nextSet, nextModel);
    }
}
