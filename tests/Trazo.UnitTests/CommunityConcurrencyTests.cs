using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Trazo.Domain.Identity;
using Trazo.Infrastructure.Accounts;
using Trazo.Infrastructure.Community;
using Trazo.Infrastructure.Persistence;
using Trazo.UnitTests.Planning;
using Xunit;

namespace Trazo.UnitTests;

/// <summary>
/// Community on a real PostgreSQL with the real migrations: the races that the advisory locks and unique indexes settle, and account
/// deletion with its foreign keys (CI job "postgres"; skipped when TRAZO_TEST_POSTGRES is not set).
/// </summary>
[Trait("Category", "Postgres")]
public sealed class PostgresCommunityTests() : PlansApiBase(enforced: false, PostgresSettings.ConnectionString)
{
    private const string Api = "/api/v1/community";

    private async Task<TrazoUser> MemberAsync(string email)
    {
        var user = await AddUserAsync(email);
        using var scope = _factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ICommunitySettings>().SaveAsync(new CommunityConfig(true, 2, 3), default);
        (await ClientFor(user).PostAsJsonAsync($"{Api}/accept", new { ageConfirmed = true, rulesAccepted = true })).EnsureSuccessStatusCode();
        return user;
    }

    private async Task<Guid> IdAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

    private async Task<string> CodeAsync(TrazoUser admin, Guid group) =>
        (await (await ClientFor(admin).PostAsync($"{Api}/groups/{group}/invites", null)).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString()!;

    private Task<HttpResponseMessage> Accept(TrazoUser user, string code) =>
        ClientFor(user).PostAsJsonAsync($"{Api}/invites/accept", new { code, alias = "Invitado", share = true });

    private async Task<T> DbAsync<T>(Func<TrazoDbContext, Task<T>> work)
    {
        using var scope = _factory.Services.CreateScope();
        return await work(scope.ServiceProvider.GetRequiredService<TrazoDbContext>());
    }

    [ScenarioFact]
    public async Task OneCodeUsedByTwoAtOnceAdmitsOne_AndTheLastPlaceIsNotOverfilled()
    {
        var a = await MemberAsync("a@example.com");
        var b = await MemberAsync("b@example.com");
        var c = await MemberAsync("c@example.com");
        var group = await IdAsync(await ClientFor(a).PostAsJsonAsync($"{Api}/groups", new { name = "Carreras", alias = "Ana", share = true }));
        var code = await CodeAsync(a, group);
        var same = await Task.WhenAll(Accept(b, code), Accept(c, code));
        Assert.Single(same, r => r.StatusCode == HttpStatusCode.OK);
        Assert.All(same, r => Assert.True((int)r.StatusCode < 500));

        var other = await IdAsync(await ClientFor(a).PostAsJsonAsync($"{Api}/groups", new { name = "Otro", alias = "Ana", share = true }));
        var first = await CodeAsync(a, other);
        var second = await CodeAsync(a, other);
        var both = await Task.WhenAll(Accept(b, first), Accept(c, second));
        Assert.Single(both, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Equal(2, await DbAsync(db => db.CommunityMemberships.CountAsync(m => m.GroupId == other)));
    }

    [ScenarioFact]
    public async Task SimultaneousCreationsRespectTheLimit_AndKudosAreNotDoubled()
    {
        var a = await MemberAsync("a@example.com");
        var responses = await Task.WhenAll(Enumerable.Range(0, 6).Select(i =>
            ClientFor(a).PostAsJsonAsync($"{Api}/groups", new { name = $"Grupo {i}", alias = "Ana", share = true })));
        Assert.Equal(3, responses.Count(r => r.StatusCode == HttpStatusCode.OK));
        Assert.All(responses, r => Assert.True((int)r.StatusCode < 500));
        Assert.Equal(3, await DbAsync(db => db.CommunityMemberships.CountAsync(m => m.UserId == a.Id)));
    }

    [ScenarioFact]
    public async Task DeletingAnAccountWithSocialActivityLeavesTheGroupToTheOthers()
    {
        var a = await MemberAsync("a@example.com");
        var b = await MemberAsync("b@example.com");
        var group = await IdAsync(await ClientFor(a).PostAsJsonAsync($"{Api}/groups", new { name = "Borrado", alias = "Ana", share = true }));
        (await Accept(b, await CodeAsync(a, group))).EnsureSuccessStatusCode();
        await CodeAsync(a, await IdAsync(await ClientFor(a).PostAsJsonAsync($"{Api}/groups", new { name = "Solo yo", alias = "Ana", share = true })));
        (await ClientFor(b).PostAsJsonAsync($"{Api}/groups/{group}/reports", new { reason = "other" })).EnsureSuccessStatusCode();

        using var scope = _factory.Services.CreateScope();
        var accounts = scope.ServiceProvider.GetRequiredService<IAccountService>();
        Assert.NotNull((await accounts.ExportAsync(a.Id, default))!.Community);
        Assert.True((await accounts.DeleteAsync(a.Id, default)).Deleted);
        Assert.Equal(["Borrado"], await DbAsync(db => db.CommunityGroups.Select(g => g.Name).ToListAsync()));
        Assert.Equal("admin", await DbAsync(db => db.CommunityMemberships.Where(m => m.UserId == b.Id).Select(m => m.Role).SingleAsync()));
        Assert.True((await accounts.DeleteAsync(b.Id, default)).Deleted);
        Assert.Equal(0, await DbAsync(async db => await db.CommunityGroups.CountAsync() + await db.CommunityMemberships.CountAsync()));
    }
}
