using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Trazo.Infrastructure.Persistence;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>The catalog the app keeps to build a plan offline: it is only sent again when it changed.</summary>
public sealed class CompactCatalogApiTests() : PlansApiBase(enforced: false)
{
    private const string Url = "/api/v1/exercises/catalog";

    private static HttpRequestMessage Request(string tag)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, Url);
        request.Headers.TryAddWithoutValidation("If-None-Match", tag);
        return request;
    }

    [Fact]
    public async Task TheCatalogIsSentOnceAndThenOnlyWhenItChanges()
    {
        var client = _factory.CreateClient();
        var first = await client.GetAsync(Url);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var tag = first.Headers.ETag!.Tag;
        var items = await first.Content.ReadFromJsonAsync<JsonElement>();
        var curl = items.EnumerateArray().Single(x => x.GetProperty("id").GetString() == "dumbbell-curl");
        Assert.Equal(JsonValueKind.Array, curl.GetProperty("allowedTechniques").ValueKind);

        Assert.Equal(HttpStatusCode.NotModified, (await client.SendAsync(Request(tag))).StatusCode);
        Assert.Equal(HttpStatusCode.NotModified, (await client.SendAsync(Request("W/" + tag))).StatusCode);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TrazoDbContext>();
            (await db.ExerciseCatalog.SingleAsync(x => x.Id == "dumbbell-curl")).NameEs = "Curl cambiado";
            await db.SaveChangesAsync();
            // As if the minute a built copy lives had passed.
            ((MemoryCache)scope.ServiceProvider.GetRequiredService<IMemoryCache>()).Clear();
        }

        var changed = await client.SendAsync(Request(tag));
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        Assert.NotEqual(tag, changed.Headers.ETag!.Tag);
    }
}
