using System.Net;
using System.Net.Http.Json;
using Trazo.Application.Localization;
using Trazo.Application.Planning;
using Trazo.Training;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>
/// «Densidad avanzada · 3 días» over the real catalog: not only that it generates, but what the sessions look like, with a full
/// gym, with little material and with limitations.
/// </summary>
public sealed class DensityProgramTests
{
    private const string Id = "advanced-density-3";
    private static readonly DateOnly Start = new(2026, 11, 30);
    private static readonly MesocycleSlot Block = new(1, 1, "accumulation", 1, 5);

    private static readonly string[] Machines =
    [
        "barbell", "bench", "squat-rack", "dumbbell", "cable", "pull-up-bar", "chest-press-machine", "shoulder-press-machine",
        "lat-pulldown-machine", "seated-row-machine", "leg-press-machine", "leg-curl-machine", "leg-extension-machine",
        "standing-calf-raise-machine"
    ];

    private static readonly string[][] Gyms =
    [
        Machines,
        ["barbell", "bench", "squat-rack", "dumbbell", "cable", "machine", "pull-up-bar"],
        ["chest-press-machine", "shoulder-press-machine", "lat-pulldown-machine", "seated-row-machine", "leg-press-machine",
            "leg-curl-machine", "leg-extension-machine", "cable"],
        ["dumbbell", "bench"],
        ["dumbbell", "bench", "pull-up-bar", "resistance-band"],
        ["barbell", "bench", "squat-rack"]
    ];

    private static readonly string[] NoLimitation = [];
    private static readonly string[][] Limitations = [NoLimitation, ["shoulder"], ["knee"], ["lower-back"]];

    private static IReadOnlyCollection<TrainingExerciseCandidate> Catalog => RealCatalog.Candidates();

    private static readonly Dictionary<string, TrainingExerciseCandidate> ById =
        RealCatalog.Candidates().ToDictionary(c => c.ExerciseId);

    private static ProgramRecipe Recipe => ProgramLibrary.Find(Id)!;

    private static PlanProfile Profile(
        string[] equipment, int? minutes = null, string[]? limitations = null, string[]? excluded = null,
        Dictionary<string, string>? priorities = null)
    {
        var (request, problem) = ProgramLibrary.Request(Recipe, new PlanProfileInput(
            null, null, null, null, null, minutes, equipment, excluded, limitations, null, null, null));
        Assert.Null(problem);
        if (priorities is not null) request = request with { MusclePriorities = priorities };
        var parsed = PlanProfileParser.Parse(request, Start, Recipe.Strategy);
        Assert.True(parsed.Succeeded, string.Join(" | ", parsed.Errors.SelectMany(e => e.Value)));
        return parsed.Profile!;
    }

    private static MesocycleGeneration Generate(
        PlanProfile profile, int seed = 1, TrainingDensityRequest? density = null, MesocycleSlot? slot = null,
        bool rulesBeforeRoles = false)
    {
        var generation = MesocycleGenerator.Generate(
            profile, seed, slot ?? Block, Catalog, techniques: TechniqueAllowance.NoPain, density: density,
            rulesBeforeRoles: rulesBeforeRoles);
        Assert.True(generation.Succeeded, string.Join(" | ", generation.Errors));
        return generation;
    }

    /// <summary><paramref name="Planned"/> is the same session with the rests it was decided with (the rules before roles write them).</summary>
    private sealed record Generated(string Context, PlanProfile Profile, GeneratedSession Session, GeneratedSession Planned)
    {
        public IReadOnlyList<TrainingExercisePrescription> Exercises { get; } =
            PrescriptionJson.Read(Session.PrescriptionJson).OrderBy(e => e.Order).ToList();
        public IReadOnlyList<TrainingSupersetPrescription> Supersets { get; } = PrescriptionJson.Supersets(Session.PrescriptionJson);
        public string? Group(string id) => PrescriptionJson.SupersetGroup(Session.PrescriptionJson, id);
        public IReadOnlyList<TrainingExercisePrescription> Members(string group) =>
            Exercises.Where(e => Group(e.ExerciseId) == group).ToList();
    }

    /// <summary>Every session of a first block for each material, duration, limitation and a few seeds.</summary>
    private static readonly Lazy<IReadOnlyList<Generated>> Sweep = new(() =>
    {
        var result = new List<Generated>();
        for (var gym = 0; gym < Gyms.Length; gym++)
            foreach (var minutes in new[] { 30, 35 })
                foreach (var limitation in Limitations)
                    foreach (var emphasised in new[] { false, true })
                        for (var seed = 1; seed <= 3; seed++)
                        {
                            var profile = Profile(Gyms[gym], minutes, limitation, priorities: emphasised
                                ? new() { ["Biceps"] = "emphasize", ["Deltoids"] = "emphasize" } : null);
                            var context = $"gym {gym}, {minutes} min, [{string.Join(',', limitation)}], emphasis {emphasised}, seed {seed}";
                            result.AddRange(Generate(profile, seed).Sessions.Zip(Generate(profile, seed, rulesBeforeRoles: true).Sessions,
                                (written, planned) => new Generated(context, profile, written, planned)));
                        }
        return result;
    });

    [Fact]
    public void TheProgramIsInTheLibraryForAdvancedLiftersOnly()
    {
        Assert.Equal("Densidad avanzada · 3 días", Recipe.Name);
        Assert.Equal(TrainingExperience.Advanced, Recipe.MinimumExperience);
        Assert.Equal(TrainingProgramSplit.FullBody, Recipe.Split);
        Assert.Equal((3, 35, 30), (Recipe.SessionsPerWeek, Recipe.SessionMinutes, Recipe.MinimumSessionMinutes));
        Assert.Equal(new ProgramStrategy(Id, 1, 30, Density: true, PreferPairableExercises: true), Recipe.Strategy);
        Assert.Equal(2, ProgramLibrary.All.Count(p => p.Density));
        foreach (var level in new[] { "Beginner", "Intermediate" })
        {
            var (_, problem) = ProgramLibrary.Request(Recipe, new PlanProfileInput(
                null, level, null, null, null, null, Machines, null, null, null, null, null));
            Assert.Equal("experience", problem?.Field);
        }
        Assert.NotEqual(Recipe.Name, Localizer.Translate(Recipe.Name, AppLanguage.En));
        Assert.NotEqual(Recipe.Description, Localizer.Translate(Recipe.Description, AppLanguage.En));
    }

    [Fact]
    public void IntermediateDensityDoesNotBiasCompoundExerciseSelection()
    {
        var recipe = ProgramLibrary.Find("intermediate-density-3")!;
        Assert.Equal(TrainingExperience.Intermediate, recipe.MinimumExperience);
        Assert.Equal((3, 45, 40), (recipe.SessionsPerWeek, recipe.SessionMinutes, recipe.MinimumSessionMinutes));
        Assert.False(recipe.Strategy.UsesPairableExercisePreference);

        var (input, problem) = ProgramLibrary.Request(recipe, new PlanProfileInput(
            null, null, null, null, null, null, Machines, null, null, null, null, null));
        Assert.Null(problem);
        var parsed = PlanProfileParser.Parse(input, Start, recipe.Strategy);
        Assert.True(parsed.Succeeded, string.Join(" | ", parsed.Errors.SelectMany(e => e.Value)));
        var profile = parsed.Profile!;
        var dense = MesocycleGenerator.Generate(profile, 17, Block, Catalog, techniques: TechniqueAllowance.NoPain);
        var plain = MesocycleGenerator.Generate(profile with { Strategy = null }, 17, Block, Catalog);
        Assert.True(dense.Succeeded, string.Join(" | ", dense.Errors));
        Assert.True(plain.Succeeded, string.Join(" | ", plain.Errors));

        // The intermediate strategy may pair compatible exercises, but must not steer compound selection toward pairable variants.
        foreach (var (denseSession, plainSession) in dense.Sessions.Zip(plain.Sessions))
        {
            var denseCompounds = PrescriptionJson.Read(denseSession.PrescriptionJson)
                .Where(e => ById[e.ExerciseId].MovementPattern != TrainingMovementPattern.Accessory)
                .Select(e => e.ExerciseId).Order(StringComparer.Ordinal).ToArray();
            var plainCompounds = PrescriptionJson.Read(plainSession.PrescriptionJson)
                .Where(e => ById[e.ExerciseId].MovementPattern != TrainingMovementPattern.Accessory)
                .Select(e => e.ExerciseId).Order(StringComparer.Ordinal).ToArray();
            Assert.Equal(plainCompounds, denseCompounds);
            Assert.InRange(denseSession.PlanningMinutes, 1, 45);
        }
        Assert.Contains(dense.Sessions, s => PrescriptionJson.Supersets(s.PrescriptionJson).Count > 0);
    }

    [Fact]
    public void EveryWeekHasThreeFullBodySessions()
    {
        var sessions = Generate(Profile(Machines)).Sessions;
        foreach (var week in sessions.GroupBy(s => s.WeekNumber))
        {
            Assert.Equal(["Cuerpo completo A", "Cuerpo completo B", "Cuerpo completo C"], week.Select(s => s.Title));
            Assert.All(week, session =>
            {
                var patterns = PrescriptionJson.Read(session.PrescriptionJson).Select(e => ById[e.ExerciseId].MovementPattern).ToList();
                Assert.Contains(TrainingMovementPattern.Squat, patterns);
                Assert.Contains(patterns, p => p is TrainingMovementPattern.HorizontalPush or TrainingMovementPattern.VerticalPush);
                Assert.Contains(patterns, p => p is TrainingMovementPattern.HorizontalPull or TrainingMovementPattern.VerticalPull);
            });
        }
    }

    [Fact]
    public void MaterialLimitationsAndExclusionsDecideTheExercises()
    {
        Assert.All(Sweep.Value, s =>
        {
            var barred = LimitationRules.ExcludedExerciseIds(s.Profile.Limitations, Catalog).ToHashSet();
            Assert.All(s.Exercises, e =>
            {
                Assert.True(!barred.Contains(e.ExerciseId), $"{s.Context}: {e.ExerciseId} is limited");
                Assert.All(ById[e.ExerciseId].RequiredEquipment,
                    token => Assert.Contains(PlanProfileParser.NormalizeToken(token), s.Profile.AvailableEquipment));
            });
        });

        var excluded = new[] { "chest-press-machine", "barbell-curl", "squat" };
        var generation = Generate(Profile(Machines, excluded: excluded));
        Assert.DoesNotContain(generation.Sessions.SelectMany(s => PrescriptionJson.Read(s.PrescriptionJson)),
            e => excluded.Contains(e.ExerciseId));
    }

    [Fact]
    public void SupersetsJoinOnlyStableExercisesThatDoNotCompete()
    {
        Assert.All(Sweep.Value, s =>
        {
            Assert.Equal(s.Supersets.Count, s.Supersets.Select(x => x.Group).Distinct().Count());
            foreach (var superset in s.Supersets)
            {
                var members = s.Members(superset.Group);
                Assert.Equal(2, members.Count);
                Assert.Equal(1, Math.Abs(members[0].Order - members[1].Order));
                Assert.Empty(TechniqueRules.Validate(superset));
                Assert.Equal(members.Max(m => m.Sets), superset.Rounds);
                Assert.All(members, m =>
                {
                    var candidate = ById[m.ExerciseId];
                    Assert.True(candidate.MovementPattern is not (TrainingMovementPattern.Squat or TrainingMovementPattern.Hinge
                        or TrainingMovementPattern.SingleLeg or TrainingMovementPattern.Core), $"{s.Context}: {m.ExerciseId}");
                    Assert.NotEmpty(candidate.AllowedTechniques!);
                    if (candidate.MovementPattern != TrainingMovementPattern.Accessory)
                    {
                        Assert.Contains(TrainingTechniqueType.DropSet, candidate.AllowedTechniques!);
                        Assert.DoesNotContain("barbell", candidate.RequiredEquipment);
                    }
                    Assert.Null(m.Technique);
                });
                var other = ById[members[1].ExerciseId].Contributions();
                Assert.DoesNotContain(ById[members[0].ExerciseId].Contributions(),
                    c => c.Value >= TrainingStimulus.Indirect && other.GetValueOrDefault(c.Key) >= TrainingStimulus.Indirect);
            }
        });
        // With guided machines supersets are the rule, not something that happens when sets do not fit.
        Assert.All(Sweep.Value.Where(s => s.Context.StartsWith("gym 0,", StringComparison.Ordinal)),
            s => Assert.NotEmpty(s.Supersets));
    }

    [Theory]
    [InlineData("chest-press-machine", "seated-cable-row", 0)]
    [InlineData("barbell-curl", "cable-overhead-tricep-extension", 1)]
    [InlineData("lateral-raise", "machine-calf-raise", 2)]
    [InlineData("seated-cable-row", "machine-calf-raise", 3)]
    [InlineData("bench-press", "seated-cable-row", null)]
    [InlineData("squat", "barbell-curl", null)]
    [InlineData("romanian-deadlift", "machine-calf-raise", null)]
    [InlineData("pull-up", "chest-press-machine", null)]
    [InlineData("chest-press-machine", "machine-shoulder-press", null)]
    [InlineData("chest-press-machine", "tricep-pushdown", null)]
    [InlineData("seated-cable-row", "barbell-curl", null)]
    [InlineData("cable-fly", "pec-deck", null)]
    public void PairingRules(string first, string second, int? rank)
    {
        Assert.Equal(rank, TrainingSupersetPairing.Rank(ById[first], ById[second]));
        Assert.Equal(rank, TrainingSupersetPairing.Rank(ById[second], ById[first]));
    }

    [Fact]
    public void RecentPainKeepsAnExerciseOrEverySupersetOut()
    {
        var profile = Profile(Machines);
        var paired = Generate(profile).Sessions
            .SelectMany(s => PrescriptionJson.Read(s.PrescriptionJson).Where(e => PrescriptionJson.SupersetGroup(s.PrescriptionJson, e.ExerciseId) is not null))
            .Select(e => e.ExerciseId).Distinct().First();

        var withPain = Generate(profile, density: new TrainingDensityRequest(UnpairedExerciseIds: [paired]));
        Assert.All(withPain.Sessions, s => Assert.Null(PrescriptionJson.SupersetGroup(s.PrescriptionJson, paired)));
        Assert.Contains(withPain.Sessions, s => PrescriptionJson.Supersets(s.PrescriptionJson).Count > 0);

        var held = Generate(profile, density: new TrainingDensityRequest(Supersets: false));
        Assert.All(held.Sessions, s =>
        {
            Assert.Empty(PrescriptionJson.Supersets(s.PrescriptionJson));
            Assert.InRange(s.PlanningMinutes, 1, profile.MaxSessionMinutes);
        });
    }

    [Fact]
    public void TechniquesStayOccasionalAndOnAdmittedIsolations()
    {
        Assert.All(Sweep.Value, s =>
        {
            var withTechnique = s.Exercises.Where(e => e.Technique is not null).ToList();
            Assert.True(withTechnique.Count <= TechniquePlanner.MaximumTechniquesPerSession, s.Context);
            Assert.All(withTechnique, e =>
            {
                var candidate = ById[e.ExerciseId];
                Assert.Equal(TrainingMovementPattern.Accessory, candidate.MovementPattern);
                Assert.Contains(e.Technique!.Type, candidate.AllowedTechniques!);
                Assert.NotEqual(TrainingTechniqueType.MyoRepMatch, e.Technique.Type);
                Assert.True(e.Technique.TargetRir is null or >= 1 || e.Technique.Type == TrainingTechniqueType.RestPause);
                Assert.Null(s.Group(e.ExerciseId));
            });
        });
        // They do appear somewhere (the rule above is not vacuous) and in a minority of the exercises.
        var total = Sweep.Value.Sum(s => s.Exercises.Count);
        var techniques = Sweep.Value.Sum(s => s.Exercises.Count(e => e.Technique is not null));
        Assert.InRange(techniques, 1, total / 10);

        var withoutCapability = MesocycleGenerator.Generate(Profile(Machines), 1, Block, Catalog);
        Assert.All(withoutCapability.Sessions, s =>
        {
            Assert.All(PrescriptionJson.Read(s.PrescriptionJson), e => Assert.Null(e.Technique));
            Assert.NotEmpty(PrescriptionJson.Supersets(s.PrescriptionJson));
        });
    }

    /// <summary>Both dense programs rest 120 s like the other hypertrophy plans, and the shorter rest adds no work.</summary>
    [Theory]
    [InlineData("advanced-density-3", 30)]
    [InlineData("advanced-density-3", 35)]
    [InlineData("intermediate-density-3", 40)]
    [InlineData("intermediate-density-3", 45)]
    public void ADensePlanRestsAsTheOthersAndAddsNoWork(string program, int minutes)
    {
        var recipe = ProgramLibrary.Find(program)!;
        foreach (var equipment in Gyms)
        {
            var (request, problem) = ProgramLibrary.Request(recipe, new PlanProfileInput(
                null, null, null, null, null, minutes, equipment, null, null, null, null, null));
            Assert.Null(problem);
            var parsed = PlanProfileParser.Parse(request, Start, recipe.Strategy);
            Assert.True(parsed.Succeeded, string.Join(" | ", parsed.Errors.SelectMany(e => e.Value)));
            Assert.True(parsed.Profile!.Dense);
            var now = Generate(parsed.Profile).Sessions;
            var earlier = Generate(parsed.Profile, rulesBeforeRoles: true).Sessions;
            Assert.Equal(earlier.Count, now.Count);

            var rests = now.SelectMany(s => PrescriptionJson.Read(s.PrescriptionJson)).Select(e => e.RestSeconds).ToList();
            Assert.All(rests, rest => Assert.True(rest <= 120, $"{program} {rest}"));
            Assert.Contains(120, rests);
            Assert.All(now.SelectMany(s => PrescriptionJson.Supersets(s.PrescriptionJson)),
                s => Assert.True(s.RestAfterRoundSeconds <= 120));
            // With a barbell the sessions opened with a heavy lift at 150 s: what is checked above is a real change.
            if (equipment.Contains("barbell"))
                Assert.Contains(earlier.SelectMany(s => PrescriptionJson.Read(s.PrescriptionJson)), e => e.RestSeconds == 150);

            foreach (var (old, current) in earlier.Zip(now))
            {
                static object Work(TrainingExercisePrescription e) =>
                    (e.ExerciseId, e.Order, e.Sets, e.MinRepetitions, e.MaxRepetitions, e.TargetRepetitionsInReserve, e.WarmupSets, e.Technique?.Type);
                Assert.Equal(PrescriptionJson.Read(old.PrescriptionJson).Select(Work), PrescriptionJson.Read(current.PrescriptionJson).Select(Work));
                Assert.Equal(PrescriptionJson.Supersets(old.PrescriptionJson), PrescriptionJson.Supersets(current.PrescriptionJson));
                Assert.Equal(old.PlanningMinutes, current.PlanningMinutes);
                Assert.True(current.EstimatedDurationMinutes <= old.EstimatedDurationMinutes);
            }
        }
    }

    [Fact]
    public void SessionsUseTheirThirtyToThirtyFiveMinutes()
    {
        Assert.All(Sweep.Value, s =>
        {
            var minutes = s.Profile.MaxSessionMinutes;
            // The first two weeks of a first block are one set short; the others use the time offered.
            var floor = s.Session.WeekNumber >= 3 ? minutes - 1 : 25;
            Assert.True(s.Session.PlanningMinutes >= floor && s.Session.PlanningMinutes <= minutes,
                $"{s.Context}, week {s.Session.WeekNumber}: {s.Session.EstimatedDurationMinutes} min");
            // Nor is the person told less than the program promises once the weeks use the time offered.
            if (s.Session.WeekNumber >= 3)
                Assert.True(s.Session.EstimatedDurationMinutes >= s.Profile.MinimumSessionMinutes,
                    $"{s.Context}, week {s.Session.WeekNumber}: {s.Session.EstimatedDurationMinutes} min shown");
        });
    }

    [Fact]
    public void TheEstimatedTimeCountsSupersetsAndTechniques()
    {
        Assert.All(Sweep.Value, s =>
        {
            // The estimate is of the session as it was decided; what is written has the same work and no longer rests.
            var planned = PrescriptionJson.Read(s.Planned.PrescriptionJson).OrderBy(e => e.Order).ToList();
            Assert.Equal(
                planned.Select(e => (e.ExerciseId, e.Sets, e.Technique?.Type, TrainingProgramGenerator.WrittenHypertrophyRest(e.RestSeconds))),
                s.Exercises.Select(e => (e.ExerciseId, e.Sets, e.Technique?.Type, e.RestSeconds)));
            Assert.Equal(PrescriptionJson.Supersets(s.Planned.PrescriptionJson), s.Supersets);
            var pairs = s.Supersets.Select(x =>
            {
                var members = s.Members(x.Group);
                return new TrainingSupersetPair(members[0].ExerciseId, members[1].ExerciseId, x.RestBetweenSeconds, x.RestAfterRoundSeconds);
            }).ToList();
            decimal Minutes(IReadOnlyList<TrainingExercisePrescription> exercises) => Math.Ceiling((
                TrainingProgramVolumeAllocator.EstimateDurationSeconds(
                    new TrainingSessionPrescription(1, DayOfWeek.Monday, "-", 1, exercises, pairs))
                + exercises.Sum(e => TechniqueRules.ExtraSeconds(e.Technique, e.Sets))) / 60m);
            Assert.Equal((int)Minutes(planned), s.Session.PlanningMinutes);
            Assert.True(Minutes(s.Exercises) <= s.Session.PlanningMinutes);
        });
    }

    [Fact]
    public void WeeklyVolumeStaysReasonableAndSpreadOverTheWeek()
    {
        foreach (var week in Sweep.Value.Where(s => s.Session.WeekNumber == 3).GroupBy(s => s.Context))
        {
            var volume = TrainingStimulus.Volume(week.SelectMany(s => s.Exercises));
            foreach (var muscle in new[] { TrainingMuscleGroup.Chest, TrainingMuscleGroup.Lats, TrainingMuscleGroup.Quadriceps, TrainingMuscleGroup.Glutes })
                Assert.True(volume.GetValueOrDefault(muscle) >= 5m, $"{week.Key}: {muscle} {volume.GetValueOrDefault(muscle)}");
            // A lower back that rules the hinges out, in a gym without a leg curl, leaves the hamstrings with no exercise at all.
            if (!week.First().Profile.Limitations.Contains("LowerBack"))
                Assert.True(volume.GetValueOrDefault(TrainingMuscleGroup.Hamstrings) >= 4m, $"{week.Key}: hamstrings");
            Assert.All(volume, v => Assert.True(v.Value <= 20m, $"{week.Key}: {v.Key} {v.Value}"));
            Assert.All(week, s => Assert.All(TrainingStimulus.Volume(s.Exercises),
                v => Assert.True(v.Value <= TrainingProgramVolumeAllocator.MaximumSessionSetsPerMuscle, $"{s.Context}: {v.Key} {v.Value}")));
            var sets = week.Select(s => s.Exercises.Sum(e => e.Sets)).ToList();
            Assert.True(sets.Max() - sets.Min() <= 5, $"{week.Key}: sets per session {string.Join('/', sets)}");
        }
    }

    [Fact]
    public void DensityNeverTakesHamstringWorkAwayWhenTheBackLimitsTheHinges()
    {
        foreach (var gym in Gyms)
        {
            var profile = Profile(gym, 30, ["lower-back"]);
            decimal Hamstrings(PlanProfile p) => TrainingStimulus.Volume(Generate(p).Sessions.Where(s => s.WeekNumber == 3)
                .SelectMany(s => PrescriptionJson.Read(s.PrescriptionJson))).GetValueOrDefault(TrainingMuscleGroup.Hamstrings);
            Assert.True(Hamstrings(profile) >= Hamstrings(profile with { Strategy = profile.Strategy! with { Density = false } }) - 1m,
                string.Join(',', gym));
        }
    }

    [Theory]
    [InlineData(30)]
    [InlineData(35)]
    public void WithGuidedMachinesDensityGivesMoreWorkInTheSameTime(int minutes)
    {
        var profile = Profile(Machines, minutes);
        decimal Volume(PlanProfile p) => TrainingStimulus.Volume(Generate(p).Sessions.Where(s => s.WeekNumber == 3)
            .SelectMany(s => PrescriptionJson.Read(s.PrescriptionJson))).Values.Sum();

        var dense = Volume(profile);
        var plain = Volume(profile with { Strategy = profile.Strategy! with { Density = false } });

        Assert.True(dense >= plain * 1.08m, $"{dense} / {plain}");
    }

    [Fact]
    public void ThereIsNoDirectAbdominalWorkByDefault() =>
        Assert.All(Sweep.Value, s => Assert.DoesNotContain(s.Exercises,
            e => e.PrimaryMuscleGroups.Any(m => m is TrainingMuscleGroup.Abdominals or TrainingMuscleGroup.Obliques)));

    [Fact]
    public void ADeloadIsLighterAndShorter()
    {
        var profile = Profile(Machines);
        var normal = Generate(profile);
        var deload = Generate(profile, slot: new MesocycleSlot(2, 1, "deload", 6, 1));

        Assert.All(deload.Sessions, s =>
        {
            Assert.All(PrescriptionJson.Read(s.PrescriptionJson), e => Assert.Null(e.Technique));
            Assert.True(s.PlanningMinutes < 30, $"{s.PlanningMinutes}");
        });
        int WeekSets(MesocycleGeneration g) => g.Sessions.Where(s => s.WeekNumber == g.Sessions.Max(x => x.WeekNumber))
            .Sum(s => PrescriptionJson.Read(s.PrescriptionJson).Sum(e => e.Sets));
        Assert.True(WeekSets(deload) < WeekSets(normal));
    }

    [Fact]
    public void ALearnedLowerTargetStillAppliesToADenseBlock()
    {
        var profile = Profile(Machines);
        var learned = new Dictionary<TrainingMuscleGroup, decimal> { [TrainingMuscleGroup.Chest] = 10m };
        var generation = MesocycleGenerator.Generate(profile, 1, Block, Catalog, learnedTargets: learned);

        Assert.True(generation.Succeeded, string.Join(" | ", generation.Errors));
        Assert.All(generation.Sessions, s =>
        {
            Assert.InRange(s.PlanningMinutes, 1, 35);
            Assert.NotEmpty(PrescriptionJson.Supersets(s.PrescriptionJson));
        });
        var chest = TrainingStimulus.Volume(generation.Sessions.Where(s => s.WeekNumber == 3)
            .SelectMany(s => PrescriptionJson.Read(s.PrescriptionJson))).GetValueOrDefault(TrainingMuscleGroup.Chest);
        Assert.True(chest <= 12m, $"{chest}");
    }
}

public sealed class DensityProgramApiTests() : PlansApiBase(enforced: false)
{
    [Fact]
    public async Task IntermediateDensityIsListedAndEnforcesItsOwnLevelAndMinimumTime()
    {
        var client = ClientFor(await AddUserAsync("intermediate-density-program@example.com"));
        var list = await JsonAsync(await client.GetAsync("/api/v1/plans/programs"));
        var listed = Assert.Single(list.EnumerateArray(), p => p.GetProperty("id").GetString() == "intermediate-density-3");
        Assert.Equal("Intermediate", listed.GetProperty("minimumExperience").GetString());
        Assert.Equal(3, listed.GetProperty("sessionsPerWeek").GetInt32());
        Assert.Equal(45, listed.GetProperty("sessionMinutes").GetInt32());
        Assert.Equal(40, listed.GetProperty("minimumSessionMinutes").GetInt32());

        var tooShort = await client.PostAsJsonAsync("/api/v1/plans/programs/intermediate-density-3", new { maxSessionMinutes = 39 });
        Assert.Equal(HttpStatusCode.BadRequest, tooShort.StatusCode);

        var created = await client.PostAsJsonAsync("/api/v1/plans/programs/intermediate-density-3", new { });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal(45, (await JsonAsync(created)).GetProperty("maxSessionMinutes").GetInt32());
    }

    [Fact]
    public async Task TheProgramIsListedPreviewedAndStartedByAdvancedLiftersOnly()
    {
        var client = ClientFor(await AddUserAsync("density-program@example.com"));
        var list = await JsonAsync(await client.GetAsync("/api/v1/plans/programs"));
        var listed = Assert.Single(list.EnumerateArray(), p => p.GetProperty("id").GetString() == "advanced-density-3");
        Assert.Equal("Advanced", listed.GetProperty("minimumExperience").GetString());
        Assert.Equal(3, listed.GetProperty("sessionsPerWeek").GetInt32());
        Assert.Equal(35, listed.GetProperty("sessionMinutes").GetInt32());
        Assert.Equal(30, listed.GetProperty("minimumSessionMinutes").GetInt32());

        var sheetResponse = await client.PostAsJsonAsync("/api/v1/plans/programs/advanced-density-3/sheet", new { maxSessionMinutes = 30 });
        Assert.True(sheetResponse.IsSuccessStatusCode, await sheetResponse.Content.ReadAsStringAsync());
        var sheet = await JsonAsync(sheetResponse);
        Assert.InRange(sheet.GetProperty("sampleSession").GetProperty("estimatedDurationMinutes").GetInt32(), 28, 30 + DisplayedExcess.LargestMinutes);

        var intermediate = await client.PostAsJsonAsync("/api/v1/plans/programs/advanced-density-3", new { experience = "Intermediate" });
        Assert.Equal(HttpStatusCode.BadRequest, intermediate.StatusCode);
        var tooShort = await client.PostAsJsonAsync("/api/v1/plans/programs/advanced-density-3", new { maxSessionMinutes = 29 });
        Assert.Equal(HttpStatusCode.BadRequest, tooShort.StatusCode);

        var created = await client.PostAsJsonAsync("/api/v1/plans/programs/advanced-density-3", new { });
        Assert.True(created.StatusCode == HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        Assert.Equal(35, (await JsonAsync(created)).GetProperty("maxSessionMinutes").GetInt32());
    }

    /// <summary>D-P21: the sheet says the estimated length of the sessions, not the maximum they were planned with.</summary>
    [Theory]
    [InlineData("advanced-density-3", 30)]
    [InlineData("advanced-density-3", 35)]
    [InlineData("intermediate-density-3", 40)]
    [InlineData("intermediate-density-3", 45)]
    public async Task TheSheetOfADenseProgramSaysHowLongItsSessionsReallyAre(string program, int maximum)
    {
        var client = ClientFor(await AddUserAsync($"dense-time-{program}-{maximum}@example.com"));
        var sheet = await JsonAsync(await client.PostAsJsonAsync($"/api/v1/plans/programs/{program}/sheet", new { maxSessionMinutes = maximum }));
        var view = sheet.GetProperty("program");

        Assert.True(view.GetProperty("sessionsMayExceedMaximum").GetBoolean());
        // The maximum stays what was chosen, and it is not what the sessions are said to last.
        Assert.Equal(maximum, view.GetProperty("sessionMinutes").GetInt32());
        var longest = sheet.GetProperty("longestSessionMinutes").GetInt32();
        Assert.True(longest > maximum, $"{program}: longest {longest}, maximum {maximum}");

        // The figures are those of the sessions of the plan that is then created, over its whole first block.
        var (request, _) = ProgramLibrary.Request(ProgramLibrary.Find(program)!, new PlanProfileInput(
            null, null, null, null, null, maximum, null, null, null, null, null, null));
        var parsed = PlanProfileParser.Parse(request, new DateOnly(2026, 11, 16), ProgramLibrary.Find(program)!.Strategy);
        var sessions = MesocycleGenerator.Generate(parsed.Profile!, ProgramLibrary.Seed, new MesocycleSlot(1, 1, "accumulation", 1, 4),
            RealCatalog.Candidates(), techniques: null).Sessions;
        Assert.InRange(longest, sessions.Max(s => s.EstimatedDurationMinutes) - 1, sessions.Max(s => s.EstimatedDurationMinutes) + 1);
        // Nothing was taken from them to make the time fit.
        Assert.All(sessions, s => Assert.InRange(s.PlanningMinutes, 1, maximum));
    }

    [Fact]
    public async Task APrefabricatedProgramThatFitsSaysSoAndItsListDoesNotWarn()
    {
        var client = ClientFor(await AddUserAsync("fits-program@example.com"));
        var list = (await JsonAsync(await client.GetAsync("/api/v1/plans/programs"))).EnumerateArray().ToList();
        Assert.All(list, p => Assert.Equal(ProgramLibrary.Find(p.GetProperty("id").GetString()!)!.Density,
            p.GetProperty("sessionsMayExceedMaximum").GetBoolean()));
        foreach (var recipe in ProgramLibrary.All.Where(r => !r.Density && r.MaximumChosenMuscles == 0))
        {
            var response = await client.PostAsJsonAsync($"/api/v1/plans/programs/{recipe.Id}/sheet", new { });
            var sheet = await JsonAsync(response);
            Assert.True(sheet.GetProperty("longestSessionMinutes").GetInt32() <= sheet.GetProperty("program").GetProperty("sessionMinutes").GetInt32(), recipe.Id);
        }
        // No description states a length the sessions of a dense program do not have.
        Assert.All(ProgramLibrary.All.Where(r => r.Density), r => Assert.DoesNotContain("minutos", r.Description, StringComparison.Ordinal));
    }
}
