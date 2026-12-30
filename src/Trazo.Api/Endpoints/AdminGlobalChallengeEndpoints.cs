using Microsoft.EntityFrameworkCore;
using Trazo.Api.Support;
using Trazo.Domain.Community;
using Trazo.Infrastructure.Community;
using Trazo.Infrastructure.Persistence;

namespace Trazo.Api.Endpoints;

public sealed record GlobalChallengeRequest(
    string? TitleEs, string? TitleEn, string? TextEs, string? TextEn, string? Icon, string? Color, string? Metric, int? MinPerWeek,
    DateOnly StartsOn, DateOnly EndsOn, int[]? Targets);

/// <summary>
/// The challenges for everyone (docs/community.md). Administrators see them with aggregate figures only; publishing, changing and deleting
/// is for the superadmin. Once somebody has joined, what is measured and when can no longer change; a challenge that gave a badge stays.
/// </summary>
public static class AdminGlobalChallengeEndpoints
{
    public static IEndpointRouteBuilder MapAdminGlobalChallengeEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var admin = endpoints.MapGroup("/api/v1/admin/community/challenges").WithTags("Community administration")
            .RequireAuthorization(SetupEndpoints.StaffPolicy);

        admin.MapGet("", async (TrazoDbContext db, CancellationToken ct) =>
        {
            var counts = await db.CommunityGlobalEntries.GroupBy(e => e.ChallengeId)
                .Select(g => new { g.Key, Joined = g.Count(), Earned = g.Count(e => e.Level > 0) }).ToDictionaryAsync(g => g.Key, ct);
            var rows = await db.CommunityGlobalChallenges.AsNoTracking().OrderByDescending(c => c.StartsOn).ThenBy(c => c.TitleEs).ToListAsync(ct);
            return Results.Ok(rows.Select(c => new
            {
                c.Id, c.TitleEs, c.TitleEn, c.TextEs, c.TextEn, c.Icon, c.Color, c.Metric, c.MinPerWeek, c.StartsOn, c.EndsOn,
                Targets = GlobalChallengeRules.Targets(c),
                Participants = counts.TryGetValue(c.Id, out var n) ? n.Joined : 0, Badges = counts.TryGetValue(c.Id, out var b) ? b.Earned : 0
            }));
        });

        admin.MapPost("", async (GlobalChallengeRequest r, TrazoDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            var challenge = new CommunityGlobalChallenge
                { Id = Guid.NewGuid(), TitleEs = "", TitleEn = "", Icon = "", Color = "", Metric = "", CreatedAt = clock.GetUtcNow() };
            if (Apply(challenge, r) is { } problem) return Invalid(problem);
            if (challenge.EndsOn < DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime)) return Invalid("El reto ya habría terminado.");
            db.CommunityGlobalChallenges.Add(challenge);
            await db.SaveChangesAsync(ct);
            return Results.Ok(new { challenge.Id });
        }).RequireAuthorization(SetupEndpoints.SuperadminPolicy);

        admin.MapPut("/{id:guid}", async (Guid id, GlobalChallengeRequest r, TrazoDbContext db, CancellationToken ct) =>
        {
            var challenge = await db.CommunityGlobalChallenges.FirstOrDefaultAsync(c => c.Id == id, ct);
            if (challenge is null) return NotFound();
            var before = Measure(challenge);
            if (Apply(challenge, r) is { } problem) return Invalid(problem);
            if (before != Measure(challenge) && await db.CommunityGlobalEntries.AnyAsync(e => e.ChallengeId == id, ct))
                return ErrorResults.Problem(409, "community_challenge_started", "Ya hay personas apuntadas: solo se pueden cambiar los textos y la insignia.");
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).RequireAuthorization(SetupEndpoints.SuperadminPolicy);

        admin.MapDelete("/{id:guid}", async (Guid id, TrazoDbContext db, CancellationToken ct) =>
        {
            if (await db.CommunityGlobalEntries.AnyAsync(e => e.ChallengeId == id && e.Level > 0, ct))
                return ErrorResults.Problem(409, "community_challenge_earned", "Ya hay insignias conseguidas: el reto no se puede borrar.");
            await db.CommunityGlobalEntries.Where(e => e.ChallengeId == id).ExecuteDeleteAsync(ct);
            return await db.CommunityGlobalChallenges.Where(c => c.Id == id).ExecuteDeleteAsync(ct) == 0 ? NotFound() : Results.NoContent();
        }).RequireAuthorization(SetupEndpoints.SuperadminPolicy);
        return endpoints;
    }

    private static string Measure(CommunityGlobalChallenge c) =>
        $"{c.Metric}|{c.MinPerWeek}|{c.StartsOn:O}|{c.EndsOn:O}|{string.Join(',', GlobalChallengeRules.Targets(c))}";

    private static IResult NotFound() => ErrorResults.Problem(404, "community_not_found", "No se ha encontrado.");
    private static IResult Invalid(string text) => ErrorResults.Problem(400, "community_invalid_challenge", text);

    /// <summary>Validates a request and writes it into the challenge. Returns what is wrong, or null.</summary>
    private static string? Apply(CommunityGlobalChallenge c, GlobalChallengeRequest r)
    {
        var titleEs = r.TitleEs?.Trim() ?? "";
        var titleEn = r.TitleEn?.Trim() ?? "";
        var textEs = r.TextEs?.Trim() ?? "";
        var textEn = r.TextEn?.Trim() ?? "";
        if (titleEs.Length is < 3 or > 60 || titleEn.Length is < 3 or > 60) return "El nombre, en español y en inglés, debe tener de 3 a 60 caracteres.";
        if (textEs.Length is 0 or > 300 || textEn.Length is 0 or > 300) return "La descripción, en español y en inglés, es obligatoria (hasta 300 caracteres).";
        if (!GlobalChallengeRules.Icons.Contains(r.Icon) || !GlobalChallengeRules.Colors.Contains(r.Color)) return "Elige un motivo y un color.";
        if (!GlobalChallengeRules.Metrics.Contains(r.Metric)) return "Elige qué se mide.";
        var minPerWeek = r.Metric == GlobalChallengeRules.ActiveWeeks ? r.MinPerWeek ?? 1 : 1;
        if (minPerWeek is < 1 or > 5) return "Los días por semana van de 1 a 5.";
        if (r.EndsOn < r.StartsOn || r.EndsOn.DayNumber - r.StartsOn.DayNumber >= GlobalChallengeRules.MaxDays) return "Revisa las fechas (como máximo un año).";
        var targets = r.Targets ?? [];
        if (targets.Length is < 1 or > 3 || targets[0] < 1 || targets.Zip(targets.Skip(1)).Any(p => p.Second <= p.First))
            return "De uno a tres objetivos, de menor a mayor.";
        var ceiling = GlobalChallengeRules.Ceiling(r.Metric!, minPerWeek, r.StartsOn, r.EndsOn);
        if (targets[^1] > ceiling) return $"El objetivo mayor no cabe en esas fechas (máximo {ceiling}).";
        (c.TitleEs, c.TitleEn, c.TextEs, c.TextEn) = (titleEs, titleEn, textEs, textEn);
        (c.Icon, c.Color, c.Metric, c.MinPerWeek) = (r.Icon!, r.Color!, r.Metric!, minPerWeek);
        (c.StartsOn, c.EndsOn) = (r.StartsOn, r.EndsOn);
        (c.Target1, c.Target2, c.Target3) = (targets[0], targets.Length > 1 ? targets[1] : null, targets.Length > 2 ? targets[2] : null);
        return null;
    }
}
