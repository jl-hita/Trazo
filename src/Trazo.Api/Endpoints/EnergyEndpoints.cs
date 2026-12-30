using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Trazo.Application.Energy;
using Trazo.Application.Planning;
using Trazo.Domain.Energy;
using Trazo.Domain.Planning;
using Trazo.Infrastructure.Persistence;
using Trazo.Infrastructure.Planning;

namespace Trazo.Api.Endpoints;

/// <summary>
/// Optional body data, runs/walks/rides/swims, and the estimated energy of those and of the strength sessions. Estimates are
/// worked out when asked and never stored, so correcting or undoing a workout is reflected at once. Without body data there are none.
/// </summary>
public static class EnergyEndpoints
{
    public const string RateLimitPolicy = "energy";

    public sealed record BodyDataRequest(decimal? WeightKg, int? HeightCm, string? Sex, int? BirthYear);
    public sealed record BodyDataView(decimal? WeightKg, int? HeightCm, string? Sex, int? BirthYear);
    public sealed record ActivityRequest(
        DateOnly? Date, string? Kind, int? Minutes, int? DistanceMeters, int? AverageWatts, string? Stroke, bool Hard, Guid? ClientRequestId, string? BikeType = null, double? AverageSpeedKmh = null);
    public sealed record ActivityView(
        Guid Id, DateOnly Date, string Kind, int Minutes, int? DistanceMeters, int? AverageWatts, string? Stroke, bool Hard, string? BikeType, double? AverageSpeedKmh, EnergyEstimate? Energy);
    /// <summary>Null when there is no body data, or nothing to estimate from. Planned: from the prescription, not from what was done.</summary>
    public sealed record SessionEnergyView(EnergyEstimate? Energy, bool Planned, string Method);
    public sealed record EnergyWeekView(DateOnly WeekStart, int Kcal, int LowKcal, int HighKcal, int StrengthKcal, int CardioKcal);
    public sealed record EnergySummaryView(bool HasBodyData, IReadOnlyList<EnergyWeekView> Weeks, string Method);

    private static readonly string[] Kinds = ["run", "walk", "bike", "swim"];
    private static readonly string[] Strokes = ["crawl", "breaststroke", "backstroke", "butterfly"];
    private static readonly string[] BikeTypes = ["road", "mountain", "urban", "electric", "stationary"];

    public static IEndpointRouteBuilder MapEnergyEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1/energy").WithTags("Energy expenditure").RequireAuthorization().RequireRateLimiting(RateLimitPolicy);
        group.MapGet("/body", GetBodyAsync);
        group.MapPut("/body", PutBodyAsync);
        group.MapDelete("/body", DeleteBodyAsync);
        group.MapGet("/activities", ListActivitiesAsync);
        group.MapPost("/activities", AddActivityAsync);
        group.MapPut("/activities/{id:guid}", UpdateActivityAsync);
        group.MapDelete("/activities/{id:guid}", DeleteActivityAsync);
        group.MapGet("/sessions/{sessionId:guid}", SessionAsync);
        group.MapGet("/summary", SummaryAsync);
        return endpoints;
    }

    private static DateOnly LocalToday(TimeProvider clock, TimeZoneInfo timeZone) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), timeZone).DateTime);

    private static Guid? User(ClaimsPrincipal principal) => SubscriptionEndpoints.UserId(principal);

    private static async Task<IResult> GetBodyAsync(ClaimsPrincipal principal, TrazoDbContext db, CancellationToken ct)
    {
        if (User(principal) is not { } userId) return Results.Unauthorized();
        var body = await db.BodyProfiles.AsNoTracking().FirstOrDefaultAsync(b => b.UserId == userId, ct);
        return Results.Ok(new BodyDataView(body?.WeightKg, body?.HeightCm, body?.Sex, body?.BirthYear));
    }

    private static async Task<IResult> PutBodyAsync(
        BodyDataRequest request, ClaimsPrincipal principal, TrazoDbContext db, TimeProvider clock, CancellationToken ct)
    {
        if (User(principal) is not { } userId) return Results.Unauthorized();
        var errors = new Dictionary<string, string[]>();
        var sex = string.IsNullOrWhiteSpace(request.Sex) ? null : request.Sex.Trim().ToLowerInvariant();
        if (request.WeightKg is not (>= 25 and <= 350)) errors["weightKg"] = ["El peso es necesario y debe estar entre 25 y 350 kg."];
        if (request.HeightCm is < 100 or > 250) errors["heightCm"] = ["La altura debe estar entre 100 y 250 cm."];
        if (sex is not (null or "female" or "male")) errors["sex"] = ["Usa female o male, o déjalo vacío."];
        var year = clock.GetUtcNow().Year;
        if (request.BirthYear is { } born && (born < year - 100 || born > year - 16)) errors["birthYear"] = ["El año de nacimiento no es válido."];
        if (errors.Count > 0) return Results.ValidationProblem(errors);
        if (!await db.Users.AnyAsync(u => u.Id == userId && u.HealthConsentAt != null, ct))
            return Results.Problem(statusCode: StatusCodes.Status403Forbidden, title: "health_consent_required",
                detail: "Para guardar el peso y otros datos corporales necesitas dar tu consentimiento para datos de salud.");

        var body = await db.BodyProfiles.FirstOrDefaultAsync(b => b.UserId == userId, ct);
        if (body is null) db.BodyProfiles.Add(body = new BodyProfile { UserId = userId });
        body.WeightKg = request.WeightKg!.Value;
        body.HeightCm = request.HeightCm;
        body.Sex = sex;
        body.BirthYear = request.BirthYear;
        body.UpdatedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
        return Results.Ok(new BodyDataView(body.WeightKg, body.HeightCm, body.Sex, body.BirthYear));
    }

    private static async Task<IResult> DeleteBodyAsync(ClaimsPrincipal principal, TrazoDbContext db, CancellationToken ct)
    {
        if (User(principal) is not { } userId) return Results.Unauthorized();
        await db.BodyProfiles.Where(b => b.UserId == userId).ExecuteDeleteAsync(ct);
        return Results.NoContent();
    }

    private static async Task<BodyData?> BodyAsync(TrazoDbContext db, Guid userId, TimeProvider clock, CancellationToken ct)
    {
        var body = await db.BodyProfiles.AsNoTracking().FirstOrDefaultAsync(b => b.UserId == userId, ct);
        return body is null ? null : new BodyData(body.WeightKg, body.HeightCm, body.Sex, clock.GetUtcNow().Year - body.BirthYear);
    }

    private static ActivityView View(CardioActivity a, BodyData? body) => new(
        a.Id, a.Date, a.Kind, a.Minutes, a.DistanceMeters, a.AverageWatts, a.Stroke, a.Hard, a.BikeType,
        a.Kind == "bike" && a.DistanceMeters is > 0 ? Math.Round(a.DistanceMeters.Value * 60.0 / (a.Minutes * 1000.0), 1) : null,
        body is null ? null : EnergyCalculator.Cardio(body, a.Kind, a.Minutes, a.DistanceMeters, a.AverageWatts, a.Stroke, a.Hard, a.BikeType));

    private static async Task<IResult> ListActivitiesAsync(
        DateOnly? from, DateOnly? to, ClaimsPrincipal principal, TrazoDbContext db, TimeProvider clock, IUserTimeZone userTimeZone, CancellationToken ct)
    {
        if (User(principal) is not { } userId) return Results.Unauthorized();
        var today = LocalToday(clock, await userTimeZone.ResolveAsync(userId, ct));
        var start = from ?? today.AddDays(-365);
        var end = to ?? today;
        var body = await BodyAsync(db, userId, clock, ct);
        var activities = await db.CardioActivities.AsNoTracking()
            .Where(a => a.UserId == userId && a.Date >= start && a.Date <= end).OrderByDescending(a => a.Date).ThenByDescending(a => a.CreatedAt).ToListAsync(ct);
        return Results.Ok(activities.Select(a => View(a, body)).ToList());
    }

    private static async Task<IResult> AddActivityAsync(
        ActivityRequest request, ClaimsPrincipal principal, TrazoDbContext db, TimeProvider clock, IUserTimeZone userTimeZone, CancellationToken ct)
    {
        if (User(principal) is not { } userId) return Results.Unauthorized();
        var errors = new Dictionary<string, string[]>();
        var today = LocalToday(clock, await userTimeZone.ResolveAsync(userId, ct));
        var kind = request.Kind?.Trim().ToLowerInvariant();
        var bikeType = kind == "bike" ? request.BikeType?.Trim().ToLowerInvariant() ?? "road" : null;
        var stroke = kind == "swim" ? request.Stroke?.Trim().ToLowerInvariant() ?? "crawl" : null;
        if (kind is null || !Kinds.Contains(kind)) errors["kind"] = ["Usa run, walk, bike o swim."];
        if (stroke is not null && !Strokes.Contains(stroke)) errors["stroke"] = ["El estilo no es válido."];
        if (bikeType is not null && !BikeTypes.Contains(bikeType)) errors["bikeType"] = ["La modalidad de bicicleta no es válida."];
        if (request.Date is not { } date || date < today.AddYears(-1) || date > today.AddYears(1)) errors["date"] = ["La fecha no es válida."];
        if (request.Minutes is not (>= 1 and <= 1440)) errors["minutes"] = ["La duración debe estar entre 1 y 1440 minutos."];
        if (request.DistanceMeters is < 0 or > 1_000_000) errors["distanceMeters"] = ["La distancia no es válida."];
        if (request.AverageWatts is < 0 or > 2000) errors["averageWatts"] = ["La potencia no es válida."];
        if (request.AverageSpeedKmh is < 1 or > 80) errors["averageSpeedKmh"] = ["La velocidad media debe estar entre 1 y 80 km/h."];
        // Faster than any person: the distance or the time is a typing mistake.
        var limit = kind switch { "swim" => 150, "walk" => 270, "run" => 420, _ => 1500 };
        if (request.DistanceMeters is { } metres && request.Minutes is > 0 && metres / request.Minutes > limit)
            errors["distanceMeters"] = ["La distancia es demasiado grande para ese tiempo."];
        if (request.ClientRequestId is not { } key || key == Guid.Empty) errors["clientRequestId"] = ["A request id is required."];
        if (errors.Count > 0) return Results.ValidationProblem(errors);

        var activity = await db.CardioActivities.AsNoTracking()
            .FirstOrDefaultAsync(a => a.UserId == userId && a.ClientRequestId == request.ClientRequestId!.Value, ct);
        if (activity is null)
        {
            activity = new CardioActivity
            {
                Id = Guid.NewGuid(), UserId = userId, Date = request.Date!.Value, Kind = kind!, Minutes = request.Minutes!.Value,
                DistanceMeters = request.DistanceMeters is > 0 ? request.DistanceMeters
                    : kind == "bike" && request.AverageSpeedKmh is > 0
                        ? (int)Math.Round(request.AverageSpeedKmh.Value * request.Minutes!.Value * 1000 / 60.0, MidpointRounding.AwayFromZero)
                        : null,
                AverageWatts = kind == "bike" && request.AverageWatts is > 0 ? request.AverageWatts : null,
                Stroke = stroke, Hard = request.Hard, BikeType = bikeType, ClientRequestId = request.ClientRequestId!.Value, CreatedAt = clock.GetUtcNow()
            };
            db.CardioActivities.Add(activity);
            await db.SaveChangesAsync(ct);
        }
        return Results.Ok(View(activity, await BodyAsync(db, userId, clock, ct)));
    }

    private static async Task<IResult> UpdateActivityAsync(
        Guid id, ActivityRequest request, ClaimsPrincipal principal, TrazoDbContext db, TimeProvider clock, IUserTimeZone userTimeZone, CancellationToken ct)
    {
        if (User(principal) is not { } userId) return Results.Unauthorized();
        var kind = request.Kind?.Trim().ToLowerInvariant();
        var stroke = kind == "swim" ? request.Stroke?.Trim().ToLowerInvariant() ?? "crawl" : null;
        var bikeType = kind == "bike" ? request.BikeType?.Trim().ToLowerInvariant() ?? "road" : null;
        var errors = new Dictionary<string, string[]>();
        var today = LocalToday(clock, await userTimeZone.ResolveAsync(userId, ct));
        if (kind is null || !Kinds.Contains(kind)) errors["kind"] = ["Usa run, walk, bike o swim."];
        if (stroke is not null && !Strokes.Contains(stroke)) errors["stroke"] = ["El estilo no es válido."];
        if (bikeType is not null && !BikeTypes.Contains(bikeType)) errors["bikeType"] = ["La modalidad de bicicleta no es válida."];
        if (request.Date is not { } date || date < today.AddYears(-1) || date > today.AddYears(1)) errors["date"] = ["La fecha no es válida."];
        if (request.Minutes is not (>= 1 and <= 1440)) errors["minutes"] = ["La duración debe estar entre 1 y 1440 minutos."];
        if (request.DistanceMeters is < 0 or > 1_000_000) errors["distanceMeters"] = ["La distancia no es válida."];
        if (request.AverageWatts is < 0 or > 2000) errors["averageWatts"] = ["La potencia no es válida."];
        if (request.AverageSpeedKmh is < 1 or > 80) errors["averageSpeedKmh"] = ["La velocidad media debe estar entre 1 y 80 km/h."];
        var distanceLimit = kind switch { "swim" => 150, "walk" => 270, "run" => 420, _ => 1500 };
        if (request.DistanceMeters is { } metres && request.Minutes is > 0 && metres / request.Minutes > distanceLimit)
            errors["distanceMeters"] = ["La distancia es demasiado grande para ese tiempo."];
        if (request.ClientRequestId is not { } key || key == Guid.Empty) errors["clientRequestId"] = ["A request id is required."];
        if (errors.Count > 0) return Results.ValidationProblem(errors);
        var activity = await db.CardioActivities.FirstOrDefaultAsync(a => a.Id == id && a.UserId == userId, ct);
        if (activity is null) return Results.NotFound();
        activity.Date = request.Date!.Value;
        activity.Kind = kind!;
        activity.Minutes = request.Minutes!.Value;
        activity.DistanceMeters = request.DistanceMeters is > 0 ? request.DistanceMeters
            : kind == "bike" && request.AverageSpeedKmh is > 0
                ? (int)Math.Round(request.AverageSpeedKmh.Value * request.Minutes!.Value * 1000 / 60.0, MidpointRounding.AwayFromZero)
                : null;
        activity.AverageWatts = kind == "bike" && request.AverageWatts is > 0 ? request.AverageWatts : null;
        activity.Stroke = stroke;
        activity.BikeType = bikeType;
        activity.Hard = request.Hard;
        await db.SaveChangesAsync(ct);
        return Results.Ok(View(activity, await BodyAsync(db, userId, clock, ct)));
    }

    private static async Task<IResult> DeleteActivityAsync(Guid id, ClaimsPrincipal principal, TrazoDbContext db, CancellationToken ct)
    {
        if (User(principal) is not { } userId) return Results.Unauthorized();
        return await db.CardioActivities.Where(a => a.Id == id && a.UserId == userId).ExecuteDeleteAsync(ct) == 0
            ? Results.NotFound() : Results.NoContent();
    }

    private static async Task<IResult> SessionAsync(
        Guid sessionId, ClaimsPrincipal principal, TrazoDbContext db, TimeProvider clock, CancellationToken ct)
    {
        if (User(principal) is not { } userId) return Results.Unauthorized();
        var session = await (from s in db.PlannedSessions.AsNoTracking()
                             join p in db.TrainingPlans.AsNoTracking() on s.PlanId equals p.Id
                             where s.Id == sessionId && p.UserId == userId
                             select s).FirstOrDefaultAsync(ct);
        if (session is null) return Results.NotFound();
        var log = await db.WorkoutLogs.AsNoTracking().Include(l => l.Sets).FirstOrDefaultAsync(l => l.PlannedSessionId == sessionId, ct);
        var body = await BodyAsync(db, userId, clock, ct);
        var planned = log is null;
        var energy = body is null ? null : Strength(body, session, log, await CatalogAsync(db, [session], ct));
        return Results.Ok(new SessionEnergyView(energy, planned, EnergyCalculator.Method));
    }

    private sealed record Moves(string MovementPattern, bool IsBodyweight, bool IsUnilateral);

    private static async Task<Dictionary<string, Moves>> CatalogAsync(TrazoDbContext db, IReadOnlyList<PlannedSession> sessions, CancellationToken ct)
    {
        var ids = sessions.SelectMany(s => PrescriptionJson.Read(s.PrescriptionJson)).Select(e => e.ExerciseId).Distinct().ToList();
        return await db.ExerciseCatalog.AsNoTracking().Where(x => ids.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => new Moves(x.MovementPattern, x.IsBodyweight, x.IsUnilateral), ct);
    }

    /// <summary>From the sets done when there is a log, else from the prescription.</summary>
    private static EnergyEstimate? Strength(BodyData body, PlannedSession session, WorkoutLog? log, IReadOnlyDictionary<string, Moves> catalog)
    {
        var prescription = PrescriptionJson.Read(session.PrescriptionJson);
        var supersets = PrescriptionJson.Supersets(session.PrescriptionJson) ?? [];
        var work = new List<StrengthWork>();
        var warmups = 0;
        foreach (var exercise in prescription)
        {
            var moves = catalog.GetValueOrDefault(exercise.ExerciseId);
            var group = PrescriptionJson.SupersetGroup(session.PrescriptionJson, exercise.ExerciseId);
            var superset = supersets.FirstOrDefault(s => s.Group == group);
            var members = group is null ? 1 : prescription.Count(e => PrescriptionJson.SupersetGroup(session.PrescriptionJson, e.ExerciseId) == group);
            var rest = superset is null ? exercise.RestSeconds
                : (superset.RestAfterRoundSeconds + superset.RestBetweenSeconds * (members - 1)) / Math.Max(1, members);
            StrengthWork Block(int sets, int reps, int seconds) => new(
                sets, reps, seconds, moves?.MovementPattern, moves?.IsBodyweight ?? false, moves?.IsUnilateral ?? false, group is not null);

            if (log is null)
            {
                work.Add(Block(exercise.Sets, (exercise.MinRepetitions + exercise.MaxRepetitions) / 2, rest));
                warmups += exercise.WarmupSets ?? 0;
                continue;
            }
            var done = log.Sets.Where(s => s.ExerciseId == exercise.ExerciseId && s.Completed).ToList();
            // The follow-up segments of a drop set or rest-pause set hardly rest.
            work.AddRange(done.Select(s => Block(1, s.Repetitions ?? exercise.MinRepetitions, s.SegmentIndex == 0 ? rest : 15)));
            if (done.Count > 0) warmups += exercise.WarmupSets ?? 0;
        }
        return EnergyCalculator.Strength(body, work, warmups);
    }

    private static async Task<IResult> SummaryAsync(
        ClaimsPrincipal principal, TrazoDbContext db, TimeProvider clock, CancellationToken ct, IUserTimeZone userTimeZone, int weeks = 8)
    {
        if (User(principal) is not { } userId) return Results.Unauthorized();
        var body = await BodyAsync(db, userId, clock, ct);
        if (body is null) return Results.Ok(new EnergySummaryView(false, [], EnergyCalculator.Method));

        static DateOnly Monday(DateOnly day) => day.AddDays(-(((int)day.DayOfWeek + 6) % 7));
        var today = LocalToday(clock, await userTimeZone.ResolveAsync(userId, ct));
        var start = Monday(today).AddDays(-7 * (Math.Clamp(weeks, 1, 26) - 1));

        var logs = await db.WorkoutLogs.AsNoTracking().Include(l => l.Sets)
            .Where(l => l.UserId == userId && l.PerformedOn >= start).ToListAsync(ct);
        var sessionIds = logs.Select(l => l.PlannedSessionId).ToList();
        var sessions = await db.PlannedSessions.AsNoTracking().Where(s => sessionIds.Contains(s.Id)).ToListAsync(ct);
        var catalog = await CatalogAsync(db, sessions, ct);
        var activities = await db.CardioActivities.AsNoTracking()
            .Where(a => a.UserId == userId && a.Date >= start && a.Date <= today).ToListAsync(ct);

        var byId = sessions.ToDictionary(s => s.Id);
        var done = logs
            .Where(l => byId.ContainsKey(l.PlannedSessionId))
            .Select(l => (Day: l.PerformedOn, Energy: Strength(body, byId[l.PlannedSessionId], l, catalog), Cardio: false))
            .Concat(activities.Select(a => (Day: a.Date, Energy: View(a, body).Energy, Cardio: true)))
            .Where(x => x.Energy is not null)
            .ToList();
        var result = done.GroupBy(x => Monday(x.Day)).OrderBy(g => g.Key).Select(g => new EnergyWeekView(
            g.Key, g.Sum(x => x.Energy!.Kcal), g.Sum(x => x.Energy!.LowKcal), g.Sum(x => x.Energy!.HighKcal),
            g.Where(x => !x.Cardio).Sum(x => x.Energy!.Kcal), g.Where(x => x.Cardio).Sum(x => x.Energy!.Kcal))).ToList();
        return Results.Ok(new EnergySummaryView(true, result, EnergyCalculator.Method));
    }
}
