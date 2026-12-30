using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Trazo.Api.Security;
using Trazo.Domain.Community;
using Trazo.Domain.Identity;
using Trazo.Domain.Planning;
using Trazo.Domain.Training;
using Trazo.Infrastructure.Accounts;
using Trazo.Infrastructure.Community;
using Trazo.Infrastructure.Persistence;
using Trazo.Infrastructure.Push;
using Trazo.UnitTests.Planning;
using Xunit;

namespace Trazo.UnitTests;

/// <summary>TRAZO Community through the HTTP API: groups, invitations, the shared activity, kudos, challenges, privacy and access.</summary>
public sealed class CommunityApiTests : IDisposable
{
    private sealed class MovingClock : TimeProvider
    {
        public DateTimeOffset Now = new(2026, 11, 2, 8, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class RecordingPush : IPushSender
    {
        public readonly List<(Guid[] Users, PushMessage Message)> Sent = [];
        public Task<PushSendResult> SendAsync(IReadOnlyCollection<Guid>? userIds, PushMessage message, CancellationToken ct)
        {
            lock (Sent) Sent.Add((userIds!.ToArray(), message));
            return Task.FromResult(PushSendResult.None);
        }
        public Task CheckConnectionAsync(CancellationToken ct) => Task.CompletedTask;
    }

    private readonly SetupFixture _fixture = new();
    private readonly string _keys = Path.Combine(Path.GetTempPath(), $"trazo-keys-{Guid.NewGuid():N}");
    private readonly MovingClock _clock = new();
    private readonly RecordingPush _push = new();
    private readonly RecordingEmailSender _email = new();
    private readonly WebApplicationFactory<Program> _factory;

    public CommunityApiTests()
    {
        using (var seed = _fixture.NewContext()) ExerciseTestSchema.Create(seed);
        PlanTestSchema.Create(_fixture);
        CreateIdentityTables();
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("ConnectionStrings:Trazo", "Host=unused");
            builder.UseSetting("Authentication:Jwt:Issuer", "TRAZO");
            builder.UseSetting("Authentication:Jwt:Audience", "TRAZO-Clients");
            builder.UseSetting("Authentication:Jwt:SigningKey", new string((char)107, 48));
            builder.UseSetting("DataProtection:KeysPath", _keys);
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<DbContextOptions<TrazoDbContext>>();
                services.RemoveAll(typeof(IDbContextOptionsConfiguration<TrazoDbContext>));
                services.AddDbContext<TrazoDbContext>(o => o.UseSqlite(_fixture.ConnectionString)
                    .ReplaceService<IModelCustomizer, SqliteDateTimeOffsetCustomizer>());
                services.RemoveAll<TimeProvider>();
                services.AddSingleton<TimeProvider>(_clock);
                services.RemoveAll<IPushSender>();
                services.AddSingleton<IPushSender>(_push);
                services.RemoveAll<Trazo.Api.Security.IEmailSender>();
                services.AddSingleton<Trazo.Api.Security.IEmailSender>(_email);
            });
        });
        Enable(true);
    }

    /// <summary>Account deletion and export also read these.</summary>
    private void CreateIdentityTables()
    {
        using var db = new TrazoDbContext(new DbContextOptionsBuilder<TrazoDbContext>().UseSqlite(_fixture.ConnectionString)
            .ReplaceService<IModelCustomizer, SqliteDateTimeOffsetCustomizer>().Options);
        var tables = new[] { "email_action_tokens", "auth_challenges", "auth_recovery_codes" };
        foreach (var statement in db.Database.GenerateCreateScript().Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            if (statement.StartsWith("CREATE", StringComparison.Ordinal)
                && tables.Any(t => statement.StartsWith($"CREATE TABLE \"{t}\"", StringComparison.Ordinal) || statement.Contains($" ON \"{t}\" ", StringComparison.Ordinal)))
                db.Database.ExecuteSqlRaw(statement);
    }

    public void Dispose()
    {
        _factory.Dispose();
        _fixture.Dispose();
        try { Directory.Delete(_keys, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    // ------------------------------------------------------------------ helpers

    private T InScope<T>(Func<TrazoDbContext, IServiceProvider, T> work)
    {
        using var scope = _factory.Services.CreateScope();
        return work(scope.ServiceProvider.GetRequiredService<TrazoDbContext>(), scope.ServiceProvider);
    }

    private void Enable(bool on, int maxMembers = 8) => InScope((_, s) =>
        s.GetRequiredService<ICommunitySettings>().SaveAsync(new CommunityConfig(on, maxMembers, 3), default).GetAwaiter().GetResult());

    private TrazoUser User(string name, string role = "user") => InScope((db, _) =>
    {
        var user = new TrazoUser
        {
            Id = Guid.NewGuid(), Email = $"{name}@example.com", NormalizedEmail = $"{name}@EXAMPLE.COM", DisplayName = $"Real {name}",
            Role = role, TimeZoneId = "UTC", CreatedAt = _clock.Now, UpdatedAt = _clock.Now
        };
        db.Users.Add(user);
        db.SaveChanges();
        return user;
    });

    private HttpClient Client(TrazoUser user)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", _factory.Services.GetRequiredService<AuthTokenService>().CreateAccessToken(user));
        return client;
    }

    private const string Api = "/api/v1/community";

    private static async Task<JsonElement> Json(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static async Task Code(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.Equal(status, response.StatusCode);
        Assert.Contains($"\"{code}\"", body);
    }

    private static async Task NoContent(Task<HttpResponseMessage> call)
    {
        var response = await call;
        Assert.True(response.StatusCode == HttpStatusCode.NoContent, $"{(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
    }

    private async Task<TrazoUser> Member(string name)
    {
        var user = User(name);
        await NoContent(Client(user).PostAsJsonAsync($"{Api}/accept", new { ageConfirmed = true, rulesAccepted = true }));
        return user;
    }

    private const string AdminChallenges = "/api/v1/admin/community/challenges";

    private object Challenge(string metric = "training_days", int[]? targets = null, int days = 20, int minPerWeek = 1) => new
    {
        titleEs = "Enero en marcha", titleEn = "January on the move", textEs = "Entrena con constancia.", textEn = "Train consistently.",
        icon = "flame", color = "orange", metric, minPerWeek,
        startsOn = DateOnly.FromDateTime(_clock.Now.UtcDateTime).ToString("yyyy-MM-dd"),
        endsOn = DateOnly.FromDateTime(_clock.Now.UtcDateTime).AddDays(days).ToString("yyyy-MM-dd"),
        targets = targets ?? [2, 3]
    };

    private async Task<JsonElement> Global(TrazoUser user)
    {
        var client = Client(user);
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("en");
        return await Json(await client.GetAsync($"{Api}/global"));
    }

    [Fact]
    public async Task AGlobalChallengeIsJoinedCountedAndLeavesABadgeThatStays()
    {
        var boss = User("boss", "superadmin");
        var id = (await Json(await Client(boss).PostAsJsonAsync(AdminChallenges, Challenge()))).GetProperty("id").GetGuid();
        var ana = await Member("ana");
        var shown = (await Global(ana)).GetProperty("challenges")[0];
        Assert.False(shown.GetProperty("joined").GetBoolean());
        Assert.Equal("January on the move", shown.GetProperty("title").GetString());

        Train(ana); // before joining, inside the period: it counts
        await NoContent(Client(ana).PostAsync($"{Api}/global/{id}/me", null));
        await NoContent(Client(ana).PostAsync($"{Api}/global/{id}/me", null));
        shown = (await Global(ana)).GetProperty("challenges")[0];
        Assert.Equal(1, shown.GetProperty("progress").GetInt32());
        Assert.Equal(0, shown.GetProperty("level").GetInt32());

        NextDay();
        Train(ana);
        Train(ana); // the same day adds nothing
        Train(ana, completedSet: false);
        var view = await Global(ana);
        Assert.Equal(2, view.GetProperty("challenges")[0].GetProperty("progress").GetInt32());
        Assert.Equal(1, view.GetProperty("badges")[0].GetProperty("level").GetInt32());

        // Leaving does not take a badge away, and the badge outlives the challenge.
        await NoContent(Client(ana).DeleteAsync($"{Api}/global/{id}/me"));
        NextDay(40);
        view = await Global(ana);
        Assert.Empty(view.GetProperty("challenges").EnumerateArray());
        Assert.Equal("flame", view.GetProperty("badges")[0].GetProperty("icon").GetString());

        var listed = (await Json(await Client(boss).GetAsync(AdminChallenges)))[0];
        Assert.Equal(1, listed.GetProperty("participants").GetInt32());
        Assert.Equal(1, listed.GetProperty("badges").GetInt32());
        await Code(await Client(boss).DeleteAsync($"{AdminChallenges}/{id}"), HttpStatusCode.Conflict, "community_challenge_earned");
    }

    [Fact]
    public async Task OnlyTheSuperadminPublishesAndAStartedChallengeKeepsItsMeasure()
    {
        var boss = User("boss", "superadmin");
        var staff = User("staff", "admin");
        var ana = await Member("ana");
        Assert.Equal(HttpStatusCode.Forbidden, (await Client(ana).GetAsync(AdminChallenges)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Client(staff).PostAsJsonAsync(AdminChallenges, Challenge())).StatusCode);
        await Code(await Client(boss).PostAsJsonAsync(AdminChallenges, Challenge(targets: [5, 3])), HttpStatusCode.BadRequest, "community_invalid_challenge");
        await Code(await Client(boss).PostAsJsonAsync(AdminChallenges, Challenge(targets: [99])), HttpStatusCode.BadRequest, "community_invalid_challenge");
        await Code(await Client(boss).PostAsJsonAsync(AdminChallenges, Challenge("kilos")), HttpStatusCode.BadRequest, "community_invalid_challenge");
        var id = (await Json(await Client(boss).PostAsJsonAsync(AdminChallenges, Challenge()))).GetProperty("id").GetGuid();
        await NoContent(Client(boss).PutAsJsonAsync($"{AdminChallenges}/{id}", Challenge(targets: [4])));
        await NoContent(Client(ana).PostAsync($"{Api}/global/{id}/me", null));
        await Code(await Client(boss).PutAsJsonAsync($"{AdminChallenges}/{id}", Challenge(targets: [2])), HttpStatusCode.Conflict, "community_challenge_started");
        await NoContent(Client(boss).PutAsJsonAsync($"{AdminChallenges}/{id}", Challenge(targets: [4])));
        await NoContent(Client(ana).DeleteAsync($"{Api}/global/{id}/me"));
        await NoContent(Client(boss).DeleteAsync($"{AdminChallenges}/{id}"));
    }

    [Fact]
    public void ADayOfCardioCountsUpToACap()
    {
        var day = new DateOnly(2026, 11, 2);
        var cardio = new List<GlobalChallengeRules.Cardio> { new(day, 300, 250_000), new(day.AddDays(1), 30, 5_400) };
        Assert.Equal(150, GlobalChallengeRules.Progress("cardio_minutes", 1, [], cardio));
        Assert.Equal(105, GlobalChallengeRules.Progress("cardio_km", 1, [], cardio));
        Assert.Equal(1, GlobalChallengeRules.Progress("active_weeks", 2, [day, day.AddDays(1), day.AddDays(7)], []));
    }

    private async Task<Guid> Group(TrazoUser owner, string name = "Los de los lunes", bool share = true) =>
        (await Json(await Client(owner).PostAsJsonAsync($"{Api}/groups", new { name, alias = "Owner", share }))).GetProperty("id").GetGuid();

    private async Task<string> Invite(TrazoUser admin, Guid group) =>
        (await Json(await Client(admin).PostAsync($"{Api}/groups/{group}/invites", null))).GetProperty("code").GetString()!;

    private Task<HttpResponseMessage> Accept(TrazoUser user, string code, string alias = "Bea", bool share = true) =>
        Client(user).PostAsJsonAsync($"{Api}/invites/accept", new { code, alias, share });

    private async Task Join(TrazoUser admin, TrazoUser user, Guid group, string alias = "Bea", bool share = true) =>
        await Json(await Accept(user, await Invite(admin, group), alias, share));

    private async Task<JsonElement> Detail(TrazoUser user, Guid group) => await Json(await Client(user).GetAsync($"{Api}/groups/{group}"));

    private async Task<List<JsonElement>> Feed(TrazoUser user, Guid group) =>
        (await Json(await Client(user).GetAsync($"{Api}/groups/{group}/activity?take=50"))).GetProperty("items").EnumerateArray().ToList();

    private async Task<List<JsonElement>> Workouts(TrazoUser user, Guid group) =>
        (await Feed(user, group)).Where(i => i.GetProperty("type").GetString() == "workout").ToList();

    private async Task<Guid> MemberId(TrazoUser viewer, Guid group, string alias) =>
        (await Detail(viewer, group)).GetProperty("members").EnumerateArray().First(m => m.GetProperty("alias").GetString() == alias).GetProperty("memberId").GetGuid();

    /// <summary>A workout in the log, as the training path leaves it, performed now.</summary>
    private void Train(TrazoUser user, WorkoutOutcome outcome = WorkoutOutcome.Completed, bool completedSet = true, DateTimeOffset? at = null, string exercise = "secret-exercise")
    {
        _clock.Now = _clock.Now.AddMinutes(1);
        var when = at ?? _clock.Now;
        InScope((db, _) =>
        {
            db.Database.OpenConnection();
            db.Database.ExecuteSqlRaw("PRAGMA foreign_keys=OFF");
            var log = new WorkoutLog
            {
                Id = Guid.NewGuid(), UserId = user.Id, PlanId = Guid.NewGuid(), PlannedSessionId = Guid.NewGuid(), LoggedAt = when,
                PerformedAt = when, PerformedOn = DateOnly.FromDateTime(when.UtcDateTime), TimeZoneId = "UTC", Outcome = outcome,
                Recovery = "Good", Notes = "secret note", PainReported = true
            };
            log.Sets.Add(new WorkoutSetLog
            {
                Id = Guid.NewGuid(), WorkoutLogId = log.Id, ExerciseId = exercise, SetNumber = 1, WeightKg = 137.5m, Repetitions = 5, Completed = completedSet
            });
            db.WorkoutLogs.Add(log);
            db.SaveChanges();
            return 0;
        });
    }

    private void NextDay(int days = 1) => _clock.Now = _clock.Now.AddDays(days);

    private async Task<bool> PushArrives(string kind, TrazoUser to)
    {
        for (var i = 0; i < 100; i++)
        {
            lock (_push.Sent)
                if (_push.Sent.Any(s => s.Message.Kind == kind && s.Users.Contains(to.Id))) return true;
            await Task.Delay(30);
        }
        return false;
    }

    // ------------------------------------------------------------------ the whole story

    [Fact]
    public async Task The_group_invitation_link_opens_a_public_page_that_says_nothing_about_the_group()
    {
        using var client = _factory.CreateClient();
        var response = await client.GetAsync("/invite/group/abcd234567");
        var html = await response.Content.ReadAsStringAsync();
        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("ABCD234567", html);
        Assert.Contains("frame-ancestors 'none'", response.Headers.GetValues("Content-Security-Policy").Single());
        Assert.DoesNotContain("<script", await client.GetStringAsync("/invite/group/%3Cscript%3E"));
    }

    [Fact]
    public async Task TwoPeopleShareAGroupFromInvitationToLeaving_AndAThirdSeesNothing()
    {
        var a = await Member("ana");
        var b = await Member("bea");
        var c = await Member("carl");
        var group = await Group(a);
        var code = await Invite(a, group);

        var preview = await Json(await Client(b).PostAsJsonAsync($"{Api}/invites/preview", new { code }));
        Assert.Equal("Los de los lunes", preview.GetProperty("groupName").GetString());
        Assert.Equal(1, preview.GetProperty("memberCount").GetInt32());
        Assert.Equal(["groupName", "memberCount", "maxMembers"], preview.EnumerateObject().Select(p => p.Name));
        await Json(await Accept(b, code));
        Assert.True(await PushArrives("community-joined", a));
        Assert.Equal(2, (await Detail(a, group)).GetProperty("members").GetArrayLength());
        Assert.Equal(2, (await Detail(b, group)).GetProperty("members").GetArrayLength());

        Train(b);
        var feed = await Client(a).GetStringAsync($"{Api}/groups/{group}/activity");
        var workout = Assert.Single(await Workouts(a, group));
        Assert.Equal("Bea", workout.GetProperty("alias").GetString());
        // Nothing of the training or of the account leaves: no weights, exercises, notes, pain, names, e-mails or times.
        foreach (var secret in new[] { "137.5", "secret", "Real ", "example.com", b.Id.ToString(), "pain", "08:0" })
            Assert.DoesNotContain(secret, feed);

        var activity = workout.GetProperty("id").GetString();
        var url = $"{Api}/groups/{group}/activity/{activity}/kudos";
        var kudos = await Json(await Client(a).PutAsync(url, null));
        Assert.Equal(1, kudos.GetProperty("kudos").GetInt32());
        Assert.Equal(1, (await Json(await Client(a).PutAsync(url, null))).GetProperty("kudos").GetInt32()); // never twice
        Assert.True(await PushArrives("community-kudos", b));
        Assert.Equal(0, (await Json(await Client(a).DeleteAsync(url))).GetProperty("kudos").GetInt32());
        await Json(await Client(a).PutAsync(url, null));
        await Code(await Client(b).PutAsync(url, null), HttpStatusCode.NotFound, "community_activity_not_found"); // not your own

        var challengeId = (await Json(await Client(a).PostAsJsonAsync($"{Api}/groups/{group}/challenges", new { kind = "team_days", target = 12 }))).GetProperty("id").GetGuid();
        var before = await Json(await Client(a).GetAsync($"{Api}/groups/{group}/challenges/{challengeId}"));
        Assert.Equal(1, before.GetProperty("progress").GetInt32());
        NextDay();
        Train(a);
        Train(a); // twice the same day counts once
        var after = await Json(await Client(b).GetAsync($"{Api}/groups/{group}/challenges/{challengeId}"));
        Assert.Equal(2, after.GetProperty("progress").GetInt32());
        Assert.Equal("active", after.GetProperty("status").GetString());
        Assert.Equal(1, after.GetProperty("myDays").GetInt32());
        Assert.Equal(["Bea", "Owner"], after.GetProperty("participants").EnumerateArray().Select(p => p.GetString()).Order());

        await NoContent(Client(b).PutAsJsonAsync($"{Api}/groups/{group}/me", new { sharing = false }));
        NextDay();
        Train(b);
        Assert.DoesNotContain(await Feed(a, group), i => i.GetProperty("alias").GetString() == "Bea");
        Assert.Equal(1, (await Json(await Client(a).GetAsync($"{Api}/groups/{group}/challenges/{challengeId}"))).GetProperty("progress").GetInt32());
        Assert.Equal(0, InScope((db, _) => db.CommunityKudos.Count()));
        // Turning it on again does not bring the past back.
        _clock.Now = _clock.Now.AddMinutes(1);
        await NoContent(Client(b).PutAsJsonAsync($"{Api}/groups/{group}/me", new { sharing = true }));
        Assert.DoesNotContain(await Workouts(a, group), i => i.GetProperty("alias").GetString() == "Bea");

        await NoContent(Client(b).DeleteAsync($"{Api}/groups/{group}/me"));
        foreach (var outsider in new[] { b, c })
        {
            var client = Client(outsider);
            foreach (var path in new[] { $"groups/{group}", $"groups/{group}/activity", $"groups/{group}/invites", $"groups/{group}/challenges/{challengeId}" })
                await Code(await client.GetAsync($"{Api}/{path}"), HttpStatusCode.NotFound, "community_not_found");
            await Code(await client.PutAsync(url, null), HttpStatusCode.NotFound, "community_not_found");
            await Code(await client.PutAsJsonAsync($"{Api}/groups/{group}", new { name = "Robado" }), HttpStatusCode.NotFound, "community_not_found");
            await Code(await client.DeleteAsync($"{Api}/groups/{group}"), HttpStatusCode.NotFound, "community_not_found");
            await Code(await client.PostAsync($"{Api}/groups/{group}/invites", null), HttpStatusCode.NotFound, "community_not_found");
            await Code(await client.PostAsJsonAsync($"{Api}/groups/{group}/reports", new { reason = "spam" }), HttpStatusCode.NotFound, "community_not_found");
            var overview = await client.GetStringAsync(Api);
            Assert.DoesNotContain("Los de los lunes", overview);
        }
    }

    // ------------------------------------------------------------------ access and invitations

    [Fact]
    public async Task WithoutSessionRulesOrSwitch_NothingIsAvailable()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _factory.CreateClient().GetAsync(Api)).StatusCode);
        var user = User("dan");
        var client = Client(user);
        await Code(await client.PostAsJsonAsync($"{Api}/groups", new { name = "Grupo", alias = "Dan" }), HttpStatusCode.Forbidden, "community_rules_required");
        await Code(await client.PostAsJsonAsync($"{Api}/accept", new { ageConfirmed = false, rulesAccepted = true }), HttpStatusCode.Forbidden, "community_rules_required");
        var a = await Member("ana");
        var group = await Group(a);
        Enable(false);
        var overview = await Json(await Client(a).GetAsync(Api));
        Assert.False(overview.GetProperty("enabled").GetBoolean());
        Assert.Equal(0, overview.GetProperty("groups").GetArrayLength());
        await Code(await Client(a).GetAsync($"{Api}/groups/{group}"), HttpStatusCode.NotFound, "community_disabled");
        await NoContent(Client(a).DeleteAsync($"{Api}/groups/{group}/me")); // leaving always works
    }

    [Fact]
    public async Task AMemberCannotAdminister_AndTheAdminCanRemoveForGood()
    {
        var a = await Member("ana");
        var b = await Member("bea");
        var group = await Group(a);
        await Join(a, b, group);
        var client = Client(b);
        var owner = await MemberId(b, group, "Owner");
        await Code(await client.PostAsync($"{Api}/groups/{group}/invites", null), HttpStatusCode.Forbidden, "community_forbidden");
        await Code(await client.GetAsync($"{Api}/groups/{group}/invites"), HttpStatusCode.Forbidden, "community_forbidden");
        await Code(await client.DeleteAsync($"{Api}/groups/{group}/members/{owner}"), HttpStatusCode.Forbidden, "community_forbidden");
        await Code(await client.DeleteAsync($"{Api}/groups/{group}"), HttpStatusCode.Forbidden, "community_forbidden");
        await Code(await client.PostAsync($"{Api}/groups/{group}/members/{owner}/admin", null), HttpStatusCode.Forbidden, "community_forbidden");
        await Code(await client.PostAsJsonAsync($"{Api}/groups/{group}/challenges", new { kind = "team_days", target = 12 }), HttpStatusCode.Forbidden, "community_forbidden");

        // A member id of another group is not reachable through a group you administer.
        var c = await Member("carl");
        var other = await Group(c, "Otro grupo");
        var stranger = await MemberId(c, other, "Owner");
        await Code(await Client(a).DeleteAsync($"{Api}/groups/{group}/members/{stranger}"), HttpStatusCode.NotFound, "community_not_found");

        var spare = await Invite(a, group);
        await NoContent(Client(a).DeleteAsync($"{Api}/groups/{group}/members/{await MemberId(a, group, "Bea")}"));
        await Code(await client.GetAsync($"{Api}/groups/{group}"), HttpStatusCode.NotFound, "community_not_found");
        await Code(await Accept(b, spare), HttpStatusCode.NotFound, "community_invite_invalid");
    }

    [Fact]
    public async Task AnInvitationWorksOnce_AndExpiredRevokedOrDeclinedAnswerTheSame()
    {
        var a = await Member("ana");
        var b = await Member("bea");
        var c = await Member("carl");
        var group = await Group(a);
        var used = await Invite(a, group);
        await Json(await Accept(b, used));
        await Code(await Accept(c, used), HttpStatusCode.NotFound, "community_invite_invalid");
        // Whoever got in with it is told they are in, on every door; once out of the group it is just a spent code.
        await Code(await Client(b).PostAsJsonAsync($"{Api}/invites/preview", new { code = used }), HttpStatusCode.Conflict, "community_already_member");
        await Code(await Accept(b, used), HttpStatusCode.Conflict, "community_already_member");
        await Code(await Client(b).PostAsJsonAsync($"{Api}/invites/decline", new { code = used }), HttpStatusCode.Conflict, "community_already_member");
        await Code(await Client(c).PostAsJsonAsync($"{Api}/invites/preview", new { code = used }), HttpStatusCode.NotFound, "community_invite_invalid");
        await Code(await Accept(b, await Invite(a, group)), HttpStatusCode.Conflict, "community_already_member");

        var revoked = await Json(await Client(a).PostAsync($"{Api}/groups/{group}/invites", null));
        await NoContent(Client(a).DeleteAsync($"{Api}/groups/{group}/invites/{revoked.GetProperty("id").GetGuid()}"));
        await Code(await Accept(c, revoked.GetProperty("code").GetString()!), HttpStatusCode.NotFound, "community_invite_invalid");

        var declined = await Invite(a, group);
        await NoContent(Client(c).PostAsJsonAsync($"{Api}/invites/decline", new { code = declined }));
        await Code(await Accept(c, declined), HttpStatusCode.NotFound, "community_invite_invalid");

        var expired = await Invite(a, group);
        NextDay(8);
        await Code(await Accept(c, expired), HttpStatusCode.NotFound, "community_invite_invalid");
        await Code(await Accept(c, "ABCDEFGHJK"), HttpStatusCode.NotFound, "community_invite_invalid");

        var states = (await Json(await Client(a).GetAsync($"{Api}/groups/{group}/invites"))).EnumerateArray().Select(i => i.GetProperty("status").GetString()).ToList();
        Assert.Contains("used", states);
        Assert.Contains("revoked", states);
        Assert.Contains("declined", states);
        Assert.Contains("expired", states);
        // Only the hash is stored.
        Assert.False(InScope((db, _) => db.CommunityInvites.Any(i => i.CodeHash == used)));
    }

    [Fact]
    public async Task LimitsOfMembersGroupsAndInvitationsHold()
    {
        Enable(true, maxMembers: 2);
        var a = await Member("ana");
        var b = await Member("bea");
        var c = await Member("carl");
        var group = await Group(a);
        var first = await Invite(a, group);
        var second = await Invite(a, group);
        await Json(await Accept(b, first));
        await Code(await Accept(c, second), HttpStatusCode.Conflict, "community_group_full");
        await Code(await Client(a).PostAsync($"{Api}/groups/{group}/invites", null), HttpStatusCode.Conflict, "community_group_full");

        await Group(a, "Segundo");
        await Group(a, "Tercero");
        await Code(await Client(a).PostAsJsonAsync($"{Api}/groups", new { name = "Cuarto", alias = "Ana" }), HttpStatusCode.Conflict, "community_group_limit");

        var roomy = await Group(c, "Invitaciones");
        for (var i = 0; i < CommunityRules.MaxActiveInvites; i++) await Invite(c, roomy);
        await Code(await Client(c).PostAsync($"{Api}/groups/{roomy}/invites", null), HttpStatusCode.TooManyRequests, "community_invite_limit");
    }

    [Theory]
    [InlineData("ab", "community_invalid_name")]
    [InlineData("visita www.spam.com", "community_invalid_name")]
    [InlineData("escribe a yo@correo.es", "community_invalid_name")]
    [InlineData("un nombre demasiado largo para un grupo privado", "community_invalid_name")]
    [InlineData("invisible‮nombre", "community_invalid_name")]
    public async Task NamesOtherPeopleReadAreValidated(string name, string code)
    {
        var a = await Member("ana");
        await Code(await Client(a).PostAsJsonAsync($"{Api}/groups", new { name, alias = "Ana" }), HttpStatusCode.BadRequest, code);
        await Code(await Client(a).PostAsJsonAsync($"{Api}/groups", new { name = "Grupo", alias = "http://x.io" }), HttpStatusCode.BadRequest, "community_invalid_alias");
    }

    [Fact]
    public async Task WhoDoesNotShare_IsInTheGroupButPublishesNothing()
    {
        var a = await Member("ana");
        var b = await Member("bea");
        var group = await Group(a);
        await Join(a, b, group, share: false);
        Train(b);
        Assert.DoesNotContain(await Feed(a, group), i => i.GetProperty("alias").GetString() == "Bea");
        // Others are not told whether someone shares.
        Assert.DoesNotContain("sharing\":", (await Detail(a, group)).GetProperty("members").GetRawText());
    }

    [Fact]
    public async Task OnlyRealWorkoutsAfterSharingBeganCount()
    {
        var a = await Member("ana");
        Train(a); // before the group exists
        _clock.Now = _clock.Now.AddHours(1);
        var group = await Group(a);
        Train(a, WorkoutOutcome.NotCompleted);
        Train(a, completedSet: false);
        Train(a, at: _clock.Now.AddDays(2)); // in the future
        Assert.Empty(await Workouts(a, group));
        Train(a);
        Assert.Single(await Workouts(a, group));
    }

    // ------------------------------------------------------------------ what was trained

    private void Catalog(string id, string nameEn, string nameEs, string primary, string secondary) => InScope((db, _) =>
    {
        db.ExerciseCatalog.Add(new ExerciseCatalogItem
        {
            Id = id, Source = "test", NameEn = nameEn, NameEs = nameEs, DescriptionEs = "x", ForceType = "x", Mechanic = "x", Difficulty = "x",
            BodyPart = "x", MovementPattern = "x", MinimumExperience = "x", SuitableGoals = [], PrimaryMuscles = [primary],
            SecondaryMuscles = [secondary], EffectiveSecondaryMuscles = [secondary], RequiredEquipment = [], CreatedAt = _clock.Now, UpdatedAt = _clock.Now
        });
        db.SaveChanges();
        return 0;
    });

    private async Task<List<JsonElement>> Trained(TrazoUser viewer, Guid group, string language = "en")
    {
        var client = Client(viewer);
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd(language);
        return (await Json(await client.GetAsync($"{Api}/groups/{group}/activity?take=50"))).GetProperty("items").EnumerateArray()
            .Where(i => i.GetProperty("type").GetString() == "workout" && i.GetProperty("workout").ValueKind == JsonValueKind.Object)
            .Select(i => i.GetProperty("workout")).ToList();
    }

    private Task Show(TrazoUser user, Guid group, object change) => NoContent(Client(user).PutAsJsonAsync($"{Api}/groups/{group}/me", change));

    private static string[] Strings(JsonElement workout, string name) => workout.GetProperty(name).EnumerateArray().Select(e => e.GetString()!).ToArray();

    [Fact]
    public async Task WhatWasTrainedIsShownOnlyWithItsOwnPermission_AndNeverWithFigures()
    {
        Catalog("bench", "Bench press", "Press de banca", "Chest", "Triceps");
        var a = await Member("ana");
        var b = await Member("bea");
        var group = await Group(a);
        await Join(a, b, group);
        Train(b, exercise: "bench");
        // Sharing the days says nothing about what was done, and turning the detail on does not reach back.
        Assert.Empty(await Trained(a, group));
        _clock.Now = _clock.Now.AddMinutes(1);
        await Show(b, group, new { detail = true });
        Assert.Empty(await Trained(a, group));

        NextDay();
        Train(b, exercise: "bench");
        Train(b, exercise: "gone-from-the-catalog");
        var card = Assert.Single(await Trained(a, group));
        Assert.Equal(["Chest"], Strings(card, "primaryMuscles"));
        Assert.Equal(["Triceps"], Strings(card, "secondaryMuscles"));
        Assert.Equal(["Bench press"], Strings(card, "exercises"));
        Assert.Equal(["Press de banca"], Strings(Assert.Single(await Trained(a, group, "es")), "exercises"));
        var whole = string.Join("", (await Feed(a, group)).Select(i => i.GetRawText())) + (await Json(await Client(a).GetAsync(Api))).GetRawText();
        Assert.DoesNotContain("137.5", whole);
        Assert.DoesNotContain("secret note", whole);
        Assert.Contains("Bench press", (await Json(await Client(a).SendAsync(new HttpRequestMessage(HttpMethod.Get, Api) { Headers = { { "Accept-Language", "en" } } }))).GetRawText());

        await Show(b, group, new { detail = false });
        Assert.Empty(await Trained(a, group));

        // Stopping sharing drops the permission too; it cannot be on without it.
        await Show(b, group, new { detail = true });
        await Show(b, group, new { sharing = false });
        await Show(b, group, new { detail = true });
        Assert.False((await Detail(b, group)).GetProperty("me").GetProperty("detail").GetBoolean());
        await Show(b, group, new { sharing = true });
        Assert.False((await Detail(b, group)).GetProperty("me").GetProperty("detail").GetBoolean());
    }

    // ------------------------------------------------------------------ challenges

    [Fact]
    public async Task OnePersonCannotCompleteATeamChallengeAlone_AndAGoalReachedStays()
    {
        var a = await Member("ana");
        var b = await Member("bea");
        var group = await Group(a);
        await Join(a, b, group);
        var id = (await Json(await Client(a).PostAsJsonAsync($"{Api}/groups/{group}/challenges", new { kind = "team_days", target = 20 }))).GetProperty("id").GetGuid();
        for (var day = 0; day < 20; day++) { Train(a); NextDay(); }
        var view = await Json(await Client(a).GetAsync($"{Api}/groups/{group}/challenges/{id}"));
        Assert.Equal(CommunityRules.MemberCapDays, view.GetProperty("progress").GetInt32());
        Assert.Equal("active", view.GetProperty("status").GetString());
        for (var day = 0; day < 4; day++) { Train(b); NextDay(); }
        view = await Json(await Client(b).GetAsync($"{Api}/groups/{group}/challenges/{id}"));
        Assert.Equal("achieved", view.GetProperty("status").GetString());
        await NoContent(Client(b).PutAsJsonAsync($"{Api}/groups/{group}/me", new { sharing = false }));
        view = await Json(await Client(a).GetAsync($"{Api}/groups/{group}/challenges/{id}"));
        Assert.Equal("achieved", view.GetProperty("status").GetString());
        Assert.Contains(await Feed(a, group), i => i.GetProperty("type").GetString() == "challenge");
        await Code(await Client(a).DeleteAsync($"{Api}/groups/{group}/challenges/{id}"), HttpStatusCode.NotFound, "community_not_found");
    }

    [Fact]
    public async Task TheHistoryShowsWholeMonths_ToMembersOnly_AndOldDaysCannotBeRecognised()
    {
        var a = await Member("ana");
        var b = await Member("bea");
        var c = await Member("carl");
        var group = await Group(a);
        await Join(a, b, group);
        var url = $"{Api}/groups/{group}/history";
        Train(b);                            // 2 November
        NextDay(45);                         // 17 December
        Train(b);

        var now = await Json(await Client(a).GetAsync(url));
        Assert.Equal("2026-12", now.GetProperty("month").GetString());
        Assert.Equal("2026-11", now.GetProperty("firstMonth").GetString());
        var recent = Assert.Single(now.GetProperty("items").EnumerateArray(), i => i.GetProperty("type").GetString() == "workout");
        Assert.True(recent.GetProperty("canKudos").GetBoolean());

        var before = await Json(await Client(a).GetAsync($"{url}?month=2026-11"));
        var old = Assert.Single(before.GetProperty("items").EnumerateArray(), i => i.GetProperty("type").GetString() == "workout");
        Assert.Equal("2026-11-02", old.GetProperty("date").GetString());
        Assert.False(old.GetProperty("canKudos").GetBoolean());
        await Code(await Client(a).PutAsync($"{Api}/groups/{group}/activity/{old.GetProperty("id").GetString()}/kudos", null), HttpStatusCode.NotFound, "community_activity_not_found");
        // A month outside the history is brought back inside it.
        Assert.Equal("2026-11", (await Json(await Client(a).GetAsync($"{url}?month=2001-01"))).GetProperty("month").GetString());

        await Code(await Client(c).GetAsync(url), HttpStatusCode.NotFound, "community_not_found");
        await NoContent(Client(b).PutAsJsonAsync($"{Api}/groups/{group}/me", new { sharing = false }));
        before = await Json(await Client(a).GetAsync($"{url}?month=2026-11"));
        Assert.DoesNotContain(before.GetProperty("items").EnumerateArray(), i => i.GetProperty("type").GetString() == "workout");
    }

    private List<CommunityNotice> Due()
    {
        using var scope = _factory.Services.CreateScope();
        return scope.ServiceProvider.GetRequiredService<ICommunityService>().DueNoticesAsync(default).GetAwaiter().GetResult().ToList();
    }

    [Fact]
    public async Task AGoalFirstSeenByAReading_IsStillNotified_AndOnlyOnce()
    {
        var a = await Member("ana");
        var b = await Member("bea");
        var group = await Group(a);
        await Join(a, b, group);
        var id = (await Json(await Client(a).PostAsJsonAsync($"{Api}/groups/{group}/challenges", new { kind = "shared_goal", target = 4 }))).GetProperty("id").GetGuid();
        for (var day = 0; day < 4; day++) { Train(a); Train(b); NextDay(); }
        var view = await Json(await Client(a).GetAsync($"{Api}/groups/{group}/challenges/{id}"));
        Assert.Equal("achieved", view.GetProperty("status").GetString());
        var notice = Assert.Single(Due(), n => n.Kind == "community-goal");
        Assert.Equal(2, notice.UserIds.Count);
        Assert.Empty(Due());
    }

    [Fact]
    public async Task AChallengeAboutToEnd_IsRemindedOnce_AndOnlyWhatCanStillBeReachedIsOffered()
    {
        var a = await Member("ana");
        var b = await Member("bea");
        var group = await Group(a);
        await Join(a, b, group);
        var url = $"{Api}/groups/{group}/challenges";
        await Json(await Client(a).PostAsJsonAsync(url, new { kind = "team_days", target = 12 }));
        Assert.Empty(Due());                 // the start of the month
        for (var day = 0; day < 2; day++) { Train(a); Train(b); NextDay(); }
        NextDay(23);                         // 27 November: four days left, 4 days done and 8 possible
        var notice = Assert.Single(Due());
        Assert.Equal("community-ending", notice.Kind);
        Assert.Empty(Due());

        NextDay(3);                          // 30 November: two days done and one left, four are out of reach
        var templates = (await Detail(a, group)).GetProperty("templates").EnumerateArray().Select(t => t.GetProperty("kind").GetString()).ToList();
        Assert.DoesNotContain("shared_goal", templates);
        await Code(await Client(a).PostAsJsonAsync(url, new { kind = "shared_goal", target = 4 }), HttpStatusCode.BadRequest, "community_invalid_challenge");
    }

    [Fact]
    public async Task ChallengesAreLimited_AndAMissedOneEndsWithItsFigure()
    {
        var a = await Member("ana");
        var b = await Member("bea");
        var group = await Group(a);
        await Code(await Client(a).PostAsJsonAsync($"{Api}/groups/{group}/challenges", new { kind = "shared_goal", target = 4 }), HttpStatusCode.BadRequest, "community_invalid_challenge");
        await Join(a, b, group);
        var url = $"{Api}/groups/{group}/challenges";
        await Code(await Client(a).PostAsJsonAsync(url, new { kind = "team_days", target = 999 }), HttpStatusCode.BadRequest, "community_invalid_challenge");
        var id = (await Json(await Client(a).PostAsJsonAsync(url, new { kind = "shared_goal", target = 4 }))).GetProperty("id").GetGuid();
        await Code(await Client(a).PostAsJsonAsync(url, new { kind = "shared_goal", target = 6 }), HttpStatusCode.Conflict, "community_challenge_exists");
        await Json(await Client(a).PostAsJsonAsync(url, new { kind = "steady_weeks", target = 2 }));
        await Code(await Client(a).PostAsJsonAsync(url, new { kind = "team_days", target = 12 }), HttpStatusCode.Conflict, "community_challenge_limit");
        Train(a);
        NextDay(40);
        var view = await Json(await Client(a).GetAsync($"{url}/{id}"));
        Assert.Equal("ended", view.GetProperty("status").GetString());
        Assert.Equal(0, view.GetProperty("progress").GetInt32());
        Assert.Equal(2, view.GetProperty("goal").GetInt32());
    }

    [Fact]
    public void SteadyWeeksCountsMembersWithThreeDifferentWeeks()
    {
        var monday = new DateOnly(2026, 11, 2);
        IReadOnlyCollection<DateOnly> steady = [monday, monday.AddDays(7), monday.AddDays(14)];
        IReadOnlyCollection<DateOnly> burst = [monday, monday.AddDays(1), monday.AddDays(2), monday.AddDays(3)];
        Assert.Equal((1, 2), CommunityRules.Progress(CommunityChallengeKinds.SteadyWeeks, 2, [steady, burst]));
    }

    [Fact]
    public async Task RegisteringAWorkoutNotifiesAReachedGoalOnce()
    {
        var a = await Member("ana");
        var b = await Member("bea");
        var group = await Group(a);
        await Join(a, b, group);
        await Json(await Client(a).PostAsJsonAsync($"{Api}/groups/{group}/challenges", new { kind = "team_days", target = 12 }));
        for (var day = 0; day < 6; day++) { Train(a); Train(b); NextDay(); }
        var notices = await InScope((_, s) => s.GetRequiredService<ICommunityService>().AfterWorkoutAsync(a.Id, default));
        var notice = Assert.Single(notices);
        Assert.Equal("community-goal", notice.Kind);
        Assert.Equal(2, notice.UserIds.Count);
        Assert.Empty(await InScope((_, s) => s.GetRequiredService<ICommunityService>().AfterWorkoutAsync(a.Id, default)));
    }

    // ------------------------------------------------------------------ blocking, reports, roles and account

    [Fact]
    public async Task ABlockHidesBothWays_AndKeepsTheBlockedOutOfNewGroups()
    {
        var a = await Member("ana");
        var b = await Member("bea");
        var group = await Group(a);
        await Join(a, b, group);
        Train(a);
        Train(b);
        await NoContent(Client(a).PostAsync($"{Api}/groups/{group}/members/{await MemberId(a, group, "Bea")}/block", null));
        Assert.DoesNotContain(await Feed(a, group), i => i.GetProperty("alias").GetString() == "Bea");
        Assert.DoesNotContain(await Feed(b, group), i => i.GetProperty("alias").GetString() == "Owner");
        var second = await Group(a, "Segundo");
        await Code(await Accept(b, await Invite(a, second)), HttpStatusCode.NotFound, "community_invite_invalid");
        var block = (await Json(await Client(a).GetAsync($"{Api}/settings"))).GetProperty("blocks")[0].GetProperty("id").GetGuid();
        await Code(await Client(b).DeleteAsync($"{Api}/blocks/{block}"), HttpStatusCode.NotFound, "community_not_found");
        await NoContent(Client(a).DeleteAsync($"{Api}/blocks/{block}"));
        Assert.Contains(await Feed(a, group), i => i.GetProperty("alias").GetString() == "Bea");
    }

    [Fact]
    public async Task SomeoneRemovedByModeration_CannotComeBackWithAnotherInvitation()
    {
        var a = await Member("ana");
        var b = await Member("bea");
        var admin = User("staff", "admin");
        var group = await Group(a);
        await Join(a, b, group);
        await NoContent(Client(a).PostAsJsonAsync($"{Api}/groups/{group}/reports", new { memberId = await MemberId(a, group, "Bea"), reason = "harassment" }));
        var report = JsonDocument.Parse(await Client(admin).GetStringAsync("/api/v1/admin/community/reports")).RootElement[0].GetProperty("id").GetGuid();
        await NoContent(Client(admin).PostAsJsonAsync($"/api/v1/admin/community/reports/{report}/resolve", new { action = "remove_member" }));
        await Code(await Accept(b, await Invite(a, group)), HttpStatusCode.NotFound, "community_invite_invalid");
    }

    [Fact]
    public async Task ANewReportIsAnnouncedToTheTeamOnce_AndDeletedAfterTwelveMonths()
    {
        var a = await Member("ana");
        var b = await Member("bea");
        var admin = User("staff", "admin");
        InScope((db, _) =>
        {
            db.Users.Single(u => u.Id == admin.Id).EmailVerifiedAt = _clock.Now;
            return db.SaveChanges();
        });
        var group = await Group(a);
        await Join(a, b, group);
        var report = new { memberId = await MemberId(a, group, "Bea"), reason = "harassment" };
        await NoContent(Client(a).PostAsJsonAsync($"{Api}/groups/{group}/reports", report));
        await NoContent(Client(a).PostAsJsonAsync($"{Api}/groups/{group}/reports", report));
        var queue = _factory.Services.GetRequiredService<Trazo.Api.Support.BackgroundWorkQueue>();
        for (var i = 0; i < 200 && queue.InFlight > 0; i++) await Task.Delay(25);

        var mail = Assert.Single(_email.Sent);
        Assert.Equal(admin.Email, mail.To);
        Assert.DoesNotContain("Bea", mail.Body);
        lock (_push.Sent) Assert.Equal(admin.Id, Assert.Single(_push.Sent, p => p.Message.Kind == "community-report").Users.Single());

        var purged = InScope((db, _) => Trazo.Infrastructure.Community.CommunityEraser
            .PurgeReportsAsync(db, _clock.Now.AddDays(364), CancellationToken.None).GetAwaiter().GetResult());
        Assert.Equal(0, purged);
        purged = InScope((db, _) => Trazo.Infrastructure.Community.CommunityEraser
            .PurgeReportsAsync(db, _clock.Now.AddDays(366), CancellationToken.None).GetAwaiter().GetResult());
        Assert.Equal(1, purged);
    }

    [Fact]
    public async Task ReportsReachOnlyStaff_WhoCanSuspend()
    {
        var a = await Member("ana");
        var b = await Member("bea");
        var admin = User("staff", "admin");
        var group = await Group(a);
        await Join(a, b, group);
        var bea = await MemberId(a, group, "Bea");
        await NoContent(Client(a).PostAsJsonAsync($"{Api}/groups/{group}/reports", new { memberId = bea, reason = "harassment" }));
        await NoContent(Client(a).PostAsJsonAsync($"{Api}/groups/{group}/reports", new { memberId = bea, reason = "harassment" }));
        Assert.Equal(HttpStatusCode.Forbidden, (await Client(a).GetAsync("/api/v1/admin/community/reports")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Client(admin).PutAsJsonAsync("/api/v1/admin/community/settings", new { enabled = true, maxMembers = 8, maxGroups = 3 })).StatusCode);
        var body = await Client(admin).GetStringAsync("/api/v1/admin/community/reports");
        Assert.DoesNotContain("example.com", body);
        var report = Assert.Single(JsonDocument.Parse(body).RootElement.EnumerateArray().ToList());
        await NoContent(Client(admin).PostAsJsonAsync($"/api/v1/admin/community/reports/{report.GetProperty("id").GetGuid()}/resolve", new { action = "suspend_member" }));
        await Code(await Client(b).GetAsync($"{Api}/groups/{group}"), HttpStatusCode.Forbidden, "community_suspended");
        await Code(await Client(b).PostAsJsonAsync($"{Api}/groups", new { name = "Nuevo", alias = "Bea" }), HttpStatusCode.Forbidden, "community_suspended");
        Assert.Equal(1, (await Detail(a, group)).GetProperty("members").GetArrayLength());
    }

    [Fact]
    public async Task AdministrationPassesOn_AndAnEmptyGroupDisappears()
    {
        var a = await Member("ana");
        var b = await Member("bea");
        var group = await Group(a);
        await Join(a, b, group);
        await NoContent(Client(a).PostAsync($"{Api}/groups/{group}/members/{await MemberId(a, group, "Bea")}/admin", null));
        Assert.Equal("admin", (await Detail(b, group)).GetProperty("me").GetProperty("role").GetString());
        await NoContent(Client(b).DeleteAsync($"{Api}/groups/{group}/me"));
        Assert.Equal("admin", (await Detail(a, group)).GetProperty("me").GetProperty("role").GetString());
        await NoContent(Client(a).DeleteAsync($"{Api}/groups/{group}/me"));
        Assert.Equal(0, InScope((db, _) => db.CommunityGroups.Count() + db.CommunityInvites.Count() + db.CommunityChallenges.Count()));
    }

    [Fact]
    public async Task TheFeedPagesWithoutRepeating_AndMilestonesAppear()
    {
        var a = await Member("ana");
        var group = await Group(a);
        for (var day = 0; day < 12; day++) { Train(a); NextDay(); }
        var seen = new List<string>();
        string? cursor = null;
        do
        {
            var page = await Json(await Client(a).GetAsync($"{Api}/groups/{group}/activity?take=5{(cursor is null ? "" : "&cursor=" + Uri.EscapeDataString(cursor))}"));
            seen.AddRange(page.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetString()!));
            cursor = page.GetProperty("nextCursor").GetString();
        } while (cursor is not null);
        Assert.Equal(seen.Count, seen.Distinct().Count());
        Assert.Equal(12, seen.Count(i => i.StartsWith("w:")));
        Assert.Contains(seen, i => i.StartsWith("m:") && i.EndsWith(":10"));
    }

    [Fact]
    public async Task DeletingAnAccount_LeavesNothingPersonalBehind()
    {
        var a = await Member("ana");
        var b = await Member("bea");
        var group = await Group(a);
        await Join(a, b, group);
        Train(b);
        var activity = (await Workouts(a, group))[0].GetProperty("id").GetString();
        await Json(await Client(a).PutAsync($"{Api}/groups/{group}/activity/{activity}/kudos", null));
        await NoContent(Client(b).PostAsync($"{Api}/groups/{group}/members/{await MemberId(b, group, "Owner")}/block", null));
        await NoContent(Client(b).PostAsJsonAsync($"{Api}/groups/{group}/reports", new { memberId = await MemberId(b, group, "Owner"), reason = "other" }));

        var export = await InScope((_, s) => s.GetRequiredService<IAccountService>().ExportAsync(b.Id, default));
        Assert.Equal("Los de los lunes", Assert.Single(export!.Community!.Groups).Group);
        Assert.Single(export.Community.Blocks);
        Assert.DoesNotContain(a.Id.ToString(), JsonSerializer.Serialize(export.Community));

        var deletion = await InScope((_, sp) => sp.GetRequiredService<IAccountService>().DeleteAsync(b.Id, default));
        Assert.True(deletion.Deleted);
        InScope((db, _) =>
        {
            Assert.False(db.CommunityProfiles.Any(p => p.UserId == b.Id));
            Assert.False(db.CommunityMemberships.Any(m => m.UserId == b.Id));
            Assert.False(db.CommunityBlocks.Any());
            Assert.False(db.CommunityKudos.Any());
            var report = Assert.Single(db.CommunityReports.ToList());
            Assert.Null(report.ReporterUserId);
            Assert.False(db.CommunityInvites.Any(i => i.UsedByUserId == b.Id));
            return true;
        });
        Assert.Equal(1, (await Detail(a, group)).GetProperty("members").GetArrayLength());
    }
}
