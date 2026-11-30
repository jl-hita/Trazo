using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Trazo.Application.Localization;
using Trazo.Application.Planning;
using Trazo.Training;
using Xunit;
using Xunit.Abstractions;

namespace Trazo.UnitTests.Planning;

/// <summary>The programs over the real catalog: every one generates with a full gym, stays in its time and does what it says.</summary>
public sealed class ProgramLibraryTests(ITestOutputHelper output)
{
    private static readonly string[] Gym = ["barbell", "bench", "squat-rack", "dumbbell", "cable", "machine", "pull-up-bar"];

    private static MesocycleGeneration Generate(ProgramRecipe recipe, string[] equipment)
    {
        var (request, problem) = ProgramLibrary.Request(recipe, new PlanProfileInput(
            null, null, null, null, null, null, equipment, null, null, null, null, null));
        Assert.Null(problem);
        var parsed = PlanProfileParser.Parse(request, new DateOnly(2026, 11, 30), recipe.Strategy);
        Assert.True(parsed.Succeeded, string.Join(" | ", parsed.Errors.SelectMany(e => e.Value)));
        return MesocycleGenerator.Generate(parsed.Profile!, 1, new MesocycleSlot(1, 1, "accumulation", 1, 4), RealCatalog.Candidates());
    }

    [Fact]
    public void ThereAreThirteenProgramsWithTheirOwnIds() =>
        Assert.Equal(13, ProgramLibrary.All.Select(p => p.Id).Distinct().Count());

    [Fact]
    public void EveryProgramGenerates_InItsTime_WithItsSessions()
    {
        foreach (var recipe in ProgramLibrary.All)
        {
            var generation = Generate(recipe, Gym);
            Assert.True(generation.Succeeded, $"{recipe.Id}: {string.Join(" | ", generation.Errors)}");
            // The third week: the first two are introductory and one set short.
            var week = generation.Sessions.Where(s => s.WeekNumber == 3).ToList();
            Assert.Equal(recipe.SessionsPerWeek, week.Count);
            Assert.All(generation.Sessions, s => Assert.True(s.EstimatedDurationMinutes <= recipe.SessionMinutes, $"{recipe.Id}: {s.EstimatedDurationMinutes}"));
            var sets = TrainingStimulus.Volume(week.SelectMany(s => PrescriptionJson.Read(s.PrescriptionJson)));
            output.WriteLine($"{recipe.Id}: {string.Join(", ", sets.OrderByDescending(s => s.Value).Select(s => $"{s.Key} {s.Value}"))}");
            var minimumEffectiveSets = recipe.Id == "low-volume-2" ? 2m : 4m;
            foreach (var muscle in new[] { TrainingMuscleGroup.Chest, TrainingMuscleGroup.Lats, TrainingMuscleGroup.Quadriceps, TrainingMuscleGroup.Hamstrings })
                Assert.True(sets.GetValueOrDefault(muscle) >= minimumEffectiveSets,
                    $"{recipe.Id}: {muscle} {sets.GetValueOrDefault(muscle)} (minimum {minimumEffectiveSets})");
        }
    }

    [Theory]
    [InlineData("full-body-3", "dumbbell,bench,pull-up-bar,resistance-band")]
    [InlineData("upper-lower-4", "chest-press-machine,lat-pulldown-machine,seated-row-machine,leg-press-machine,leg-curl-machine,leg-extension-machine,shoulder-press-machine,cable")]
    public void ProgramsGenerateWithRealisticLimitedEquipment(string id, string equipmentCsv)
    {
        var recipe = ProgramLibrary.Find(id)!;
        var equipment = equipmentCsv.Split(',', StringSplitOptions.RemoveEmptyEntries);
        var generation = Generate(recipe, equipment);
        Assert.True(generation.Succeeded, $"{id} [{equipmentCsv}]: {string.Join(" | ", generation.Errors)}");
        Assert.Equal(recipe.SessionsPerWeek, generation.Sessions.Count(s => s.WeekNumber == 3));
        Assert.All(generation.Sessions, s => Assert.True(s.EstimatedDurationMinutes <= recipe.SessionMinutes,
            $"{id}: {s.EstimatedDurationMinutes} minutes with {equipmentCsv}"));
    }

    [Fact]
    public void ExpressProgramHasARealTwentyFiveMinuteFloorAndKeepsSecondaryMusclesAtMaintenance()
    {
        var recipe = ProgramLibrary.Find("express-hypertrophy-3")!;
        Assert.Equal(25, recipe.SessionMinutes);
        Assert.Equal(25, recipe.MinimumSessionMinutes);
        Assert.Equal(3, recipe.SessionsPerWeek);
        Assert.Equal(TrainingProgramSplit.FullBody, recipe.Split);

        var (request, problem) = ProgramLibrary.Request(recipe, new PlanProfileInput(
            null, null, null, null, null, null, Gym, null, null, null, null, null));
        Assert.Null(problem);
        var parsed = PlanProfileParser.Parse(request, new DateOnly(2026, 11, 30), recipe.Strategy);
        Assert.True(parsed.Succeeded, string.Join(" | ", parsed.Errors.SelectMany(e => e.Value)));
        var profile = parsed.Profile!;
        Assert.Equal(25, profile.MaxSessionMinutes);
        var priorities = profile.MusclePriorities!;
        foreach (var muscle in new[] { TrainingMuscleGroup.Biceps, TrainingMuscleGroup.Triceps, TrainingMuscleGroup.Deltoids, TrainingMuscleGroup.Calves })
            Assert.Equal(TrainingMusclePriority.Maintain, priorities[muscle]);
        Assert.DoesNotContain(TrainingMuscleGroup.Chest, priorities.Keys);

        var ordinary = PlanProfileParser.Parse(request, new DateOnly(2026, 11, 30));
        Assert.False(ordinary.Succeeded);
        Assert.Contains("maxSessionMinutes", ordinary.Errors.Keys);
    }

    [Fact]
    public void LowVolumeProgramMaintainsEveryConfigurableMuscleAndFitsTwoSessions()
    {
        var recipe = ProgramLibrary.Find("low-volume-2")!;
        Assert.Equal(2, recipe.SessionsPerWeek);
        Assert.Equal(45, recipe.SessionMinutes);
        var (request, problem) = ProgramLibrary.Request(recipe, new PlanProfileInput(
            null, null, null, null, null, null, Gym, null, null, null, null, null));
        Assert.Null(problem);
        var parsed = PlanProfileParser.Parse(request, new DateOnly(2026, 11, 30), recipe.Strategy);
        Assert.True(parsed.Succeeded, string.Join(" | ", parsed.Errors.SelectMany(e => e.Value)));
        var priorities = parsed.Profile!.MusclePriorities!;
        Assert.Equal(TrainingMusclePriorityPlanner.Configurable.Count, priorities.Count);
        Assert.All(priorities.Values, priority => Assert.Equal(TrainingMusclePriority.Maintain, priority));
        var generation = Generate(recipe, Gym);
        Assert.True(generation.Succeeded, string.Join(" | ", generation.Errors));
        Assert.Equal(2, generation.Sessions.Count(s => s.WeekNumber == 3));
        Assert.All(generation.Sessions, s => Assert.True(s.EstimatedDurationMinutes <= 45));
    }

    [Theory]
    [InlineData("chest-focus", TrainingMuscleGroup.Chest)]
    [InlineData("back-focus", TrainingMuscleGroup.Lats)]
    [InlineData("back-focus", TrainingMuscleGroup.UpperBack)]
    [InlineData("arms-shoulders-focus", TrainingMuscleGroup.Biceps)]
    [InlineData("arms-shoulders-focus", TrainingMuscleGroup.Triceps)]
    [InlineData("arms-shoulders-focus", TrainingMuscleGroup.Deltoids)]
    public void AFocusProgramGivesEveryAdvertisedMuscleMoreThanThePlainSplit(string id, TrainingMuscleGroup muscle)
    {
        var focus = ProgramLibrary.Find(id)!;
        int Sets(ProgramRecipe recipe) => Generate(recipe, Gym).Sessions.Where(s => s.WeekNumber == 3)
            .SelectMany(s => PrescriptionJson.Read(s.PrescriptionJson))
            .Where(e => e.StimulatedMuscles().Contains(muscle)).Sum(e => e.Sets);
        var focusedSets = Sets(focus);
        var plainSets = Sets(focus with { Emphasised = [] });
        Assert.True(focusedSets > plainSets, $"{id}/{muscle}: {focusedSets} / {plainSets}");
    }

    [Fact]
    public void TheNamesAndDescriptionsAreTranslated()
    {
        foreach (var recipe in ProgramLibrary.All)
        {
            Assert.NotEqual(recipe.Name, Localizer.Translate(recipe.Name, AppLanguage.En));
            Assert.NotEqual(recipe.Description, Localizer.Translate(recipe.Description, AppLanguage.En));
        }
    }

    [Fact]
    public void NoProgramFallsBackToEnglishInAnyOtherLanguage()
    {
        var texts = ProgramLibrary.All.SelectMany(recipe => new[] { recipe.Name, recipe.Description })
            .Concat(ProgramLibrary.All.Select(recipe => PlanProfileParser.SessionMinutesMessage(recipe.MinimumSessionMinutes)))
            .Distinct().ToList();
        foreach (var language in Enum.GetValues<AppLanguage>().Where(l => l is not (AppLanguage.Es or AppLanguage.En)))
            Assert.All(texts, text => Assert.True(
                Localizer.Translate(text, language) != Localizer.Translate(text, AppLanguage.En), $"{language}: {text}"));
    }
}

public sealed class ProgramApiTests() : PlansApiBase(enforced: false)
{
    [Fact]
    public async Task ExpressProgramCanBePreviewedAndStartedAtTwentyFiveMinutes()
    {
        var client = ClientFor(await AddUserAsync("express-program@example.com"));
        var sheetResponse = await client.PostAsJsonAsync("/api/v1/plans/programs/express-hypertrophy-3/sheet", new { });
        Assert.True(sheetResponse.IsSuccessStatusCode, await sheetResponse.Content.ReadAsStringAsync());
        var sheet = await JsonAsync(sheetResponse);
        Assert.Equal(25, sheet.GetProperty("program").GetProperty("sessionMinutes").GetInt32());
        Assert.Equal(25, sheet.GetProperty("program").GetProperty("minimumSessionMinutes").GetInt32());
        Assert.InRange(sheet.GetProperty("sampleSession").GetProperty("estimatedDurationMinutes").GetInt32(), 1, 25);

        var adjustedSheetResponse = await client.PostAsJsonAsync(
            "/api/v1/plans/programs/express-hypertrophy-3/sheet", new { maxSessionMinutes = 40 });
        Assert.True(adjustedSheetResponse.IsSuccessStatusCode, await adjustedSheetResponse.Content.ReadAsStringAsync());
        var adjustedSheet = await JsonAsync(adjustedSheetResponse);
        Assert.Equal(40, adjustedSheet.GetProperty("program").GetProperty("sessionMinutes").GetInt32());
        Assert.Equal(25, adjustedSheet.GetProperty("program").GetProperty("minimumSessionMinutes").GetInt32());
        Assert.InRange(adjustedSheet.GetProperty("sampleSession").GetProperty("estimatedDurationMinutes").GetInt32(), 1, 40);

        var created = await client.PostAsJsonAsync("/api/v1/plans/programs/express-hypertrophy-3", new { });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var plan = await JsonAsync(created);
        Assert.Equal(25, plan.GetProperty("maxSessionMinutes").GetInt32());
    }

    [Fact]
    public async Task LowVolumeProgramCanBePreviewedAndStarted()
    {
        var client = ClientFor(await AddUserAsync("low-volume-program@example.com"));
        var sheetResponse = await client.PostAsJsonAsync("/api/v1/plans/programs/low-volume-2/sheet", new { });
        Assert.True(sheetResponse.IsSuccessStatusCode, await sheetResponse.Content.ReadAsStringAsync());
        var sheet = await JsonAsync(sheetResponse);
        Assert.Equal(45, sheet.GetProperty("program").GetProperty("sessionMinutes").GetInt32());
        Assert.Equal(35, sheet.GetProperty("program").GetProperty("minimumSessionMinutes").GetInt32());
        Assert.InRange(sheet.GetProperty("sampleSession").GetProperty("estimatedDurationMinutes").GetInt32(), 1, 45);

        var created = await client.PostAsJsonAsync("/api/v1/plans/programs/low-volume-2", new { });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var plan = await JsonAsync(created);
        Assert.Equal(45, plan.GetProperty("maxSessionMinutes").GetInt32());
    }

    [Fact]
    public async Task TheListAndASheetCanBeRead_AndAProgramStartsAPlanWithItsName()
    {
        var client = ClientFor(await AddUserAsync("program@example.com"));
        var list = await JsonAsync(await client.GetAsync("/api/v1/plans/programs"));
        Assert.Equal(13, list.GetArrayLength());

        var sheetResponse = await client.PostAsJsonAsync("/api/v1/plans/programs/full-body-3/sheet", new { });
        Assert.True(sheetResponse.IsSuccessStatusCode, await sheetResponse.Content.ReadAsStringAsync());
        var sheet = await JsonAsync(sheetResponse);
        Assert.True(sheet.GetProperty("weeklySets").GetArrayLength() > 0);
        Assert.True(sheet.GetProperty("sampleSession").GetProperty("exercises").GetArrayLength() > 0);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/v1/plans/current")).StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync("/api/v1/plans/programs/nope", new { })).StatusCode);
        var wrongDays = await client.PostAsJsonAsync("/api/v1/plans/programs/full-body-3", new { trainingDays = new[] { "Monday", "Friday" } });
        Assert.Equal(HttpStatusCode.BadRequest, wrongDays.StatusCode);
        var beginner = await client.PostAsJsonAsync("/api/v1/plans/programs/advanced-hybrid-5", new { experience = "Beginner" });
        Assert.Equal(HttpStatusCode.BadRequest, beginner.StatusCode);

        var created = await client.PostAsJsonAsync("/api/v1/plans/programs/full-body-3", new { });
        Assert.True(created.StatusCode == HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        var plan = await JsonAsync(created);
        Assert.Equal("FullBody", plan.GetProperty("split").GetString());
        Assert.Contains("3", plan.GetProperty("macrocycle").GetProperty("name").GetString());
    }
}

public sealed class ProgramSubscriptionTests() : PlansApiBase(enforced: true)
{
    [Fact]
    public async Task WithoutPremiumTheSheetIsReadable_ButTheProgramDoesNotStart()
    {
        var client = ClientFor(await AddUserAsync("free@example.com"));
        var list = await JsonAsync(await client.GetAsync("/api/v1/plans/programs"));
        Assert.All(list.EnumerateArray(), p => Assert.True(p.GetProperty("locked").GetBoolean()));
        Assert.True((await client.PostAsJsonAsync("/api/v1/plans/programs/full-body-3/sheet", new { })).IsSuccessStatusCode);
        var created = await client.PostAsJsonAsync("/api/v1/plans/programs/full-body-3", new { });
        Assert.Equal(HttpStatusCode.PaymentRequired, created.StatusCode);
    }
}
