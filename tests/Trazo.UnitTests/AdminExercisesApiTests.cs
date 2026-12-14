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
using Trazo.Domain.Identity;
using Trazo.Infrastructure.Persistence;
using Xunit;

namespace Trazo.UnitTests;

/// <summary>HTTP-level behaviour of the exercise library management endpoints.</summary>
public sealed class AdminExercisesApiTests : IDisposable
{
    private readonly SetupFixture _fixture = new();
    private readonly string _keys = Path.Combine(Path.GetTempPath(), $"trazo-keys-{Guid.NewGuid():N}");
    private readonly WebApplicationFactory<Program> _factory;

    public AdminExercisesApiTests()
    {
        using (var db = _fixture.NewContext()) ExerciseTestSchema.Create(db);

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
                services.AddDbContext<TrazoDbContext>(o => o.UseSqlite(_fixture.ConnectionString));
            });
        });
    }

    public void Dispose()
    {
        _factory.Dispose();
        _fixture.Dispose();
        try { Directory.Delete(_keys, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    private async Task<HttpClient> ClientAsync(string? role)
    {
        var client = _factory.CreateClient();
        if (role is null) return client;
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TrazoDbContext>();
        var now = DateTimeOffset.UtcNow;
        var user = new TrazoUser
        {
            Id = Guid.NewGuid(), Email = $"{role}@example.com", NormalizedEmail = $"{role}@example.com".ToUpperInvariant(),
            DisplayName = role, Role = role, EmailVerifiedAt = now, CreatedAt = now, UpdatedAt = now
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", _factory.Services.GetRequiredService<AuthTokenService>().CreateAccessToken(user));
        return client;
    }

    private static object Input(string nameEn = "Press de Banca", string? id = null, string[]? requiredEquipment = null) => new
    {
        id, nameEs = "Press de banca", nameEn, descriptionEs = "Empuje horizontal con barra.",
        instructionsEs = new[] { "Tumbado, sujeta la barra.", "Baja la barra al pecho.", "Empuja hasta extender los codos." },
        tipsEs = new[] { "Escápulas retraídas." }, difficulty = "intermediate", equipment = "barbell", bodyPart = "chest", forceType = "push", mechanic = "compound",
        movementPattern = "HorizontalPush", primaryMuscles = new[] { "Chest" }, secondaryMuscles = new[] { "Triceps" },
        minimumExperience = "Beginner", suitableGoals = new[] { "Strength" }, requiredEquipment = requiredEquipment ?? new[] { "barbell", "bench" },
        selectionPriority = 80
    };

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>())!;

    [Fact]
    public async Task Endpoints_RequireTheSuperadminRole()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await (await ClientAsync(null)).GetAsync("/api/v1/admin/exercises")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await (await ClientAsync("user")).GetAsync("/api/v1/admin/exercises")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await (await ClientAsync("superadmin")).GetAsync("/api/v1/admin/exercises")).StatusCode);
    }

    [Fact]
    public async Task Create_ValidatesDerivesTheIdAndRejectsDuplicates()
    {
        var client = await ClientAsync("superadmin");

        var invalid = await client.PostAsJsonAsync("/api/v1/admin/exercises", new { nameEs = "", primaryMuscles = Array.Empty<string>() });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        var errors = (await JsonAsync(invalid)).GetProperty("errors");
        Assert.True(errors.TryGetProperty("nameEs", out _));
        Assert.True(errors.TryGetProperty("primaryMuscles", out _));
        Assert.True(errors.TryGetProperty("instructionsEs", out _));

        var created = await client.PostAsJsonAsync("/api/v1/admin/exercises", Input("Press de Banca Pausado"));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var detail = await JsonAsync(created);
        Assert.Equal("press-de-banca-pausado", detail.GetProperty("id").GetString());
        Assert.Equal("trazo", detail.GetProperty("source").GetString());
        Assert.True(detail.GetProperty("isActive").GetBoolean());
        Assert.Equal(3, detail.GetProperty("instructionsEs").GetArrayLength());

        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync("/api/v1/admin/exercises", Input("Press de Banca Pausado"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/v1/admin/exercises", Input(id: "Bad Id!"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/v1/admin/exercises", Input(requiredEquipment: ["machine"]))).StatusCode);

        var publicDetail = await (await ClientAsync(null)).GetAsync("/api/v1/exercises/press-de-banca-pausado");
        Assert.Equal(HttpStatusCode.OK, publicDetail.StatusCode);
    }

    [Fact]
    public async Task PublicCompleteCatalog_ReturnsAllActiveExercisesWithRequiredEquipment()
    {
        var admin = await ClientAsync("superadmin");
        Assert.Equal(HttpStatusCode.Created, (await admin.PostAsJsonAsync("/api/v1/admin/exercises", Input("Complete catalog exercise"))).StatusCode);

        var publicClient = await ClientAsync(null);
        var response = await publicClient.GetAsync("/api/v1/exercises/all");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var exercises = await JsonAsync(response);
        Assert.Equal(JsonValueKind.Array, exercises.ValueKind);
        var exercise = exercises.EnumerateArray().Single(x => x.GetProperty("nameEn").GetString() == "Complete catalog exercise");
        Assert.Equal(new[] { "barbell", "bench" },
            exercise.GetProperty("requiredEquipment").EnumerateArray().Select(x => x.GetString()).ToArray());
        Assert.True(exercise.TryGetProperty("instructionsEs", out _));
        Assert.True(exercise.TryGetProperty("suitableGoals", out _));
    }

    [Fact]
    public async Task TheLoadModeIsDerivedStatedKeptAndServedByTheCatalog()
    {
        var client = await ClientAsync("superadmin");
        object Body(string? id, string? loadMode, bool bodyweight = true) => new
        {
            id, nameEs = "Dominadas", nameEn = "Pull-ups", descriptionEs = "Tracción vertical.",
            instructionsEs = new[] { "Cuelga de la barra.", "Tira hacia arriba.", "Baja con control." }, difficulty = "intermediate",
            bodyPart = "back", forceType = "pull", mechanic = "compound", movementPattern = "VerticalPull", primaryMuscles = new[] { "Lats" },
            minimumExperience = "Intermediate", suitableGoals = new[] { "Hypertrophy" }, isBodyweight = bodyweight, loadMode,
            requiredEquipment = bodyweight ? new[] { "pull-up-bar" } : new[] { "assisted-pull-up-machine" }, selectionPriority = 60
        };

        // Nothing said: a bodyweight exercise is Bodyweight.
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/v1/admin/exercises", Body("pull-up-mode", null))).StatusCode);
        Assert.Equal("Bodyweight", (await JsonAsync(await client.GetAsync("/api/v1/admin/exercises/pull-up-mode"))).GetProperty("loadMode").GetString());

        // Stated, and served by the public catalog (detail and list).
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync("/api/v1/admin/exercises/pull-up-mode", Body("pull-up-mode", "BodyweightLoadable"))).StatusCode);
        var publicClient = await ClientAsync(null);
        Assert.Equal("BodyweightLoadable", (await JsonAsync(await publicClient.GetAsync("/api/v1/exercises/pull-up-mode"))).GetProperty("loadMode").GetString());
        var all = await JsonAsync(await publicClient.GetAsync("/api/v1/exercises/all"));
        Assert.Equal("BodyweightLoadable", all.EnumerateArray().Single(e => e.GetProperty("id").GetString() == "pull-up-mode").GetProperty("loadMode").GetString());

        // An editor that does not send it keeps the stored one.
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync("/api/v1/admin/exercises/pull-up-mode", Body("pull-up-mode", null))).StatusCode);
        Assert.Equal("BodyweightLoadable", (await JsonAsync(await client.GetAsync("/api/v1/admin/exercises/pull-up-mode"))).GetProperty("loadMode").GetString());

        // A mode that does not fit the exercise is refused.
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync("/api/v1/admin/exercises/pull-up-mode", Body("pull-up-mode", "Assisted"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/v1/admin/exercises", Body("assisted-mode", "Bodyweight", bodyweight: false))).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/v1/admin/exercises", Body("assisted-mode", "Assisted", bodyweight: false))).StatusCode);
    }

    [Fact]
    public async Task List_FiltersAndOptions()
    {
        var client = await ClientAsync("superadmin");
        await client.PostAsJsonAsync("/api/v1/admin/exercises", Input("Bench Press"));
        await client.PostAsJsonAsync("/api/v1/admin/exercises", new
        {
            nameEs = "Sentadilla", nameEn = "Squat", descriptionEs = "Flexión de rodillas.",
            instructionsEs = new[] { "Coloca los pies.", "Baja con control.", "Sube." }, forceType = "push", mechanic = "compound",
            bodyPart = "upper_legs", isBodyweight = true, difficulty = "beginner", movementPattern = "Squat", primaryMuscles = new[] { "Quadriceps" }, minimumExperience = "Beginner",
            suitableGoals = new[] { "Hypertrophy" }
        });

        Assert.Equal(2, (await JsonAsync(await client.GetAsync("/api/v1/admin/exercises"))).GetProperty("totalCount").GetInt32());
        Assert.Equal(1, (await JsonAsync(await client.GetAsync("/api/v1/admin/exercises?q=SENTA"))).GetProperty("totalCount").GetInt32());
        Assert.Equal(1, (await JsonAsync(await client.GetAsync("/api/v1/admin/exercises?movementPattern=HorizontalPush"))).GetProperty("totalCount").GetInt32());
        Assert.Equal(1, (await JsonAsync(await client.GetAsync("/api/v1/admin/exercises?muscle=Chest"))).GetProperty("totalCount").GetInt32());
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/v1/admin/exercises?status=hidden")).StatusCode);

        var options = await JsonAsync(await client.GetAsync("/api/v1/admin/exercises/options"));
        Assert.Contains("HorizontalPush", options.GetProperty("movementPatterns").EnumerateArray().Select(e => e.GetString()));
        Assert.Contains("Quadriceps", options.GetProperty("muscles").EnumerateArray().Select(e => e.GetString()));
    }

    [Fact]
    public async Task EditingAnImportedExercise_MarksItAsCurated_AndCurationCanBeReleased()
    {
        var client = await ClientAsync("superadmin");
        await client.PostAsJsonAsync("/api/v1/admin/exercises", Input("Imported Press", "imported-press"));
        using (var db = _fixture.NewContext())
            db.Database.ExecuteSqlRaw("INSERT INTO exercise_catalog_import_metadata (exercise_id, source_system, is_locally_curated) VALUES ('imported-press', 'DietoExpress', 0)");

        var before = await JsonAsync(await client.GetAsync("/api/v1/admin/exercises/imported-press"));
        Assert.False(before.GetProperty("locallyCurated").GetBoolean());
        Assert.Equal("DietoExpress", before.GetProperty("importedFrom").GetString());

        var edited = await client.PutAsJsonAsync("/api/v1/admin/exercises/imported-press", Input("Imported Press Edited", "ignored"));
        Assert.Equal(HttpStatusCode.OK, edited.StatusCode);
        var detail = await JsonAsync(edited);
        Assert.True(detail.GetProperty("locallyCurated").GetBoolean());
        Assert.Equal("Imported Press Edited", detail.GetProperty("nameEn").GetString());
        Assert.Equal("imported-press", detail.GetProperty("id").GetString());

        var released = await JsonAsync(await client.PostAsync("/api/v1/admin/exercises/imported-press/release-curation", null));
        Assert.False(released.GetProperty("locallyCurated").GetBoolean());

        await client.PostAsJsonAsync("/api/v1/admin/exercises", Input("Local Only", "local-only"));
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsync("/api/v1/admin/exercises/local-only/release-curation", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsJsonAsync("/api/v1/admin/exercises/missing", Input())).StatusCode);
    }

    [Fact]
    public async Task DeactivatingAnExercise_HidesItFromTheCatalog_UntilItIsActivated()
    {
        var client = await ClientAsync("superadmin");
        var anonymous = await ClientAsync(null);
        await client.PostAsJsonAsync("/api/v1/admin/exercises", Input("Hidden Press", "hidden-press"));
        Assert.Equal(HttpStatusCode.OK, (await anonymous.GetAsync("/api/v1/exercises/hidden-press")).StatusCode);

        var off = await JsonAsync(await client.PostAsync("/api/v1/admin/exercises/hidden-press/deactivate", null));
        Assert.False(off.GetProperty("isActive").GetBoolean());
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync("/api/v1/exercises/hidden-press")).StatusCode);
        Assert.Equal(0, (await JsonAsync(await anonymous.GetAsync("/api/v1/exercises"))).GetProperty("totalCount").GetInt32());
        Assert.Equal(1, (await JsonAsync(await client.GetAsync("/api/v1/admin/exercises?status=inactive"))).GetProperty("totalCount").GetInt32());

        await client.PostAsync("/api/v1/admin/exercises/hidden-press/activate", null);
        Assert.Equal(HttpStatusCode.OK, (await anonymous.GetAsync("/api/v1/exercises/hidden-press")).StatusCode);
    }

    [Fact]
    public async Task PlanningMetadata_IsStoredAndAReviewedExerciseDeclaresItsLimitationAreas()
    {
        var client = await ClientAsync("superadmin");
        object Body(string id, string[]? areas) => new
        {
            id, nameEs = "Elevación", nameEn = id, descriptionEs = "Hombro.", instructionsEs = new[] { "Uno.", "Dos.", "Tres." },
            forceType = "push", mechanic = "isolation", difficulty = "beginner", bodyPart = "shoulders", movementPattern = "Accessory",
            primaryMuscles = new[] { "Deltoids" }, secondaryMuscles = new[] { "UpperBack" }, effectiveSecondaryMuscles = new[] { "UpperBack" },
            emphasis = new[] { "LateralDeltoid" }, limitationAreas = areas, metadataReviewed = true, minimumExperience = "Beginner",
            suitableGoals = new[] { "Hypertrophy" }, requiredEquipment = new[] { "cable" }
        };

        var undeclared = await client.PostAsJsonAsync("/api/v1/admin/exercises", Body("raise-a", null));
        Assert.Equal(HttpStatusCode.BadRequest, undeclared.StatusCode);
        Assert.True((await JsonAsync(undeclared)).GetProperty("errors").TryGetProperty("limitationAreas", out _));

        var created = await client.PostAsJsonAsync("/api/v1/admin/exercises", Body("raise-b", ["Shoulder"]));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var detail = await JsonAsync(created);
        Assert.True(detail.GetProperty("metadataReviewed").GetBoolean());
        Assert.Equal(["Shoulder"], detail.GetProperty("limitationAreas").EnumerateArray().Select(x => x.GetString()!).ToArray());
        Assert.Equal(["LateralDeltoid"], detail.GetProperty("emphasis").EnumerateArray().Select(x => x.GetString()!).ToArray());
        var options = await JsonAsync(await client.GetAsync("/api/v1/admin/exercises/options"));
        Assert.Contains("Shoulder", options.GetProperty("limitationAreas").EnumerateArray().Select(x => x.GetString()));
    }

    [Fact]
    public async Task AnEditorThatSendsNoCoefficientsOrRangesKeepsTheStoredOnes()
    {
        var client = await ClientAsync("superadmin");
        object Body(object? contributions, object? preferred, object? allowed) => new
        {
            id = "graded-press", nameEs = "Press", nameEn = "Graded press", descriptionEs = "Empuje.",
            instructionsEs = new[] { "Uno.", "Dos.", "Tres." }, forceType = "push", mechanic = "compound", difficulty = "beginner",
            bodyPart = "chest", movementPattern = "HorizontalPush", primaryMuscles = new[] { "Chest" },
            secondaryMuscles = new[] { "Triceps", "Deltoids" }, effectiveSecondaryMuscles = new[] { "Triceps" },
            muscleContributions = contributions, hypertrophyPreferredRepRange = preferred, hypertrophyAllowedRepRange = allowed,
            minimumExperience = "Beginner", suitableGoals = new[] { "Hypertrophy" }, requiredEquipment = new[] { "barbell" }
        };

        var created = await client.PostAsJsonAsync("/api/v1/admin/exercises", Body(
            new Dictionary<string, decimal> { ["Triceps"] = 0.25m }, new { min = 6, max = 10 }, new { min = 5, max = 20 }));
        Assert.True(created.StatusCode == HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        var edited = await client.PutAsJsonAsync("/api/v1/admin/exercises/graded-press", Body(null, null, null));
        Assert.True(edited.StatusCode == HttpStatusCode.OK, await edited.Content.ReadAsStringAsync());

        var detail = await JsonAsync(await (await ClientAsync(null)).GetAsync("/api/v1/exercises/graded-press"));
        Assert.Equal(0.25m, detail.GetProperty("muscleContributions").GetProperty("Triceps").GetDecimal());
        Assert.Equal(0m, detail.GetProperty("muscleContributions").GetProperty("Deltoids").GetDecimal());
        Assert.Equal(10, detail.GetProperty("hypertrophyPreferredRepRange").GetProperty("max").GetInt32());
        Assert.Equal(20, detail.GetProperty("hypertrophyAllowedRepRange").GetProperty("max").GetInt32());
    }

    [Fact]
    public async Task TheMuscleFunctionsAreValidatedKeptByAnEditorThatDoesNotSendThemAndDroppedWithTheirMovement()
    {
        var client = await ClientAsync("superadmin");
        object Body(object? functions, string pattern = "HorizontalPush", string primary = "Chest") => new
        {
            id = "function-press", nameEs = "Press", nameEn = "Function press", descriptionEs = "Empuje.",
            instructionsEs = new[] { "Uno.", "Dos.", "Tres." }, forceType = "push", mechanic = "compound", difficulty = "beginner",
            bodyPart = "chest", movementPattern = pattern, primaryMuscles = new[] { primary }, muscleFunctions = functions,
            minimumExperience = "Beginner", suitableGoals = new[] { "Hypertrophy" }, requiredEquipment = new[] { "barbell" }
        };
        async Task<string> Stored()
        {
            var detail = await JsonAsync(await client.GetAsync("/api/v1/admin/exercises/function-press"));
            return detail.GetProperty("muscleFunctions").GetRawText();
        }

        // A direct function of a muscle the exercise does not have as primary is refused.
        var refused = await client.PostAsJsonAsync("/api/v1/admin/exercises", Body(new { AnteriorDeltoid = "Direct" }));
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);

        var created = await client.PostAsJsonAsync("/api/v1/admin/exercises", Body(new { AnteriorDeltoid = "Partial" }));
        Assert.True(created.StatusCode == HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        var edited = await client.PutAsJsonAsync("/api/v1/admin/exercises/function-press", Body(null));
        Assert.True(edited.StatusCode == HttpStatusCode.OK, await edited.Content.ReadAsStringAsync());
        Assert.Equal("""{"AnteriorDeltoid":"Partial"}""", await Stored());

        var moved = await client.PutAsJsonAsync("/api/v1/admin/exercises/function-press", Body(null, "Accessory"));
        Assert.True(moved.StatusCode == HttpStatusCode.OK, await moved.Content.ReadAsStringAsync());
        Assert.Equal("{}", await Stored());
    }

    [Fact]
    public async Task SeedExercises_AreMarkedAndReadOnly_ExceptForTheirImages()
    {
        var client = await ClientAsync("superadmin");
        using (var db = _fixture.NewContext())
        {
            // A row with the id of a seed exercise, as the seeder would leave it.
            var row = Planning.ExerciseCandidateMapperTests.Item("bench-press");
            row.Source = "repdb-free";
            db.ExerciseCatalog.Add(row);
            await db.SaveChangesAsync();
        }
        await client.PostAsJsonAsync("/api/v1/admin/exercises", Input("Own Press", "own-press"));

        var items = (await JsonAsync(await client.GetAsync("/api/v1/admin/exercises"))).GetProperty("items").EnumerateArray()
            .ToDictionary(e => e.GetProperty("id").GetString()!, e => e.GetProperty("fromSeed").GetBoolean());
        Assert.True(items["bench-press"]);
        Assert.False(items["own-press"]);
        Assert.True((await JsonAsync(await client.GetAsync("/api/v1/admin/exercises/bench-press"))).GetProperty("fromSeed").GetBoolean());

        Assert.Equal(HttpStatusCode.Conflict, (await client.PutAsJsonAsync("/api/v1/admin/exercises/bench-press", Input())).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsync("/api/v1/admin/exercises/bench-press/deactivate", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsync("/api/v1/admin/exercises/bench-press/activate", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsync("/api/v1/admin/exercises/bench-press/release-curation", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsync("/api/v1/admin/exercises/bench-press/images/0", Body(Webp()))).StatusCode);
    }

    private static byte[] Webp(int extra = 24, byte fill = 1)
    {
        var bytes = new byte[12 + extra];
        "RIFF"u8.CopyTo(bytes); "WEBP"u8.CopyTo(bytes.AsSpan(8));
        Array.Fill(bytes, fill, 12, extra);
        return bytes;
    }

    private static List<int> Slots(JsonElement detail) =>
        detail.GetProperty("imageSlots").EnumerateArray().Select(e => e.GetInt32()).ToList();

    private static ByteArrayContent Body(byte[] bytes, string type = "image/webp")
    {
        var content = new ByteArrayContent(bytes);
        content.Headers.ContentType = new MediaTypeHeaderValue(type);
        return content;
    }

    [Fact]
    public async Task Images_CanBeUploadedReplacedAndRemoved_WithValidation()
    {
        var client = await ClientAsync("superadmin");
        await client.PostAsJsonAsync("/api/v1/admin/exercises", Input("Image Press", "image-press"));

        var first = await client.PutAsync("/api/v1/admin/exercises/image-press/images/0", Body(Webp()));
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(new List<int> { 0 }, Slots(await JsonAsync(first)));

        var png = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0, 1, 2, 3 };
        var second = await client.PutAsync("/api/v1/admin/exercises/image-press/images/1", Body(png, "image/png"));
        Assert.Equal(new List<int> { 0, 1 }, Slots(await JsonAsync(second)));

        var replaced = await client.PutAsync("/api/v1/admin/exercises/image-press/images/0", Body(Webp(40, 9)));
        Assert.Equal(HttpStatusCode.OK, replaced.StatusCode);
        using (var db = _fixture.NewContext())
        {
            var stored = await db.Database.SqlQuery<int>($"SELECT LENGTH(data) AS \"Value\" FROM exercise_catalog_images WHERE exercise_id = 'image-press' AND slot = 0").SingleAsync();
            Assert.Equal(52, stored);
            var origin = await db.Database.SqlQuery<string>($"SELECT origin_system AS \"Value\" FROM exercise_catalog_images WHERE exercise_id = 'image-press' AND slot = 0").SingleAsync();
            Assert.Equal("TRAZO", origin);
        }

        var removed = await client.DeleteAsync("/api/v1/admin/exercises/image-press/images/0");
        Assert.Equal(new List<int> { 1 }, Slots(await JsonAsync(removed)));

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsync("/api/v1/admin/exercises/image-press/images/0", Body("not an image at all"u8.ToArray(), "image/webp"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsync("/api/v1/admin/exercises/image-press/images/9", Body(Webp()))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsync("/api/v1/admin/exercises/missing/images/0", Body(Webp()))).StatusCode);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, (await client.PutAsync("/api/v1/admin/exercises/image-press/images/2", Body(Webp(1024 * 1024)))).StatusCode);
    }
}
