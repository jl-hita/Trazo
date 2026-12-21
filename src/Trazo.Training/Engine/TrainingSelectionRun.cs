using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using System.Reflection;

namespace Trazo.Training;

/// <summary>
/// The state of ONE observed run: sequence number, counters, the context read once, the limit. It is created per call of <c>Generate</c>
/// (or per <c>Find</c>), referenced only by that call's watches and discarded with it: nothing here is static, shared or reused, so two runs, in
/// the same thread or in several, cannot see each other. It is not synchronised on purpose: one run is driven by one thread, and an observer
/// that calls the generator again gets its own run.
/// </summary>
internal sealed class SelectionRun
{
    private readonly ISelectionObserver observer;
    private int seq;
    private int delivered;
    private int observerFaults;
    private int constructionFaults;

    private SelectionRun(ISelectionObserver observer, SelectionRunContext? context, int initialFaults)
    {
        this.observer = observer;
        Context = context;
        observerFaults = initialFaults;
    }

    public SelectionRunContext? Context { get; }
    public bool Truncated { get; private set; }

    /// <summary>Starts a run, or returns null when nobody observes. Reads the observer's context once; a context that throws is ignored and counted.</summary>
    public static SelectionRun? Start(ISelectionObserver? observer)
    {
        if (observer is null) return null;
        SelectionRunContext? context = null;
        var faults = 0;
        try { context = observer.Context; }
        catch { faults = 1; }
        return new SelectionRun(observer, context, faults);
    }

    /// <summary>
    /// Builds, freezes, numbers and delivers one event. Never throws: a failure to build the event or an observer that throws is counted and
    /// ignored, because observation must not change the plan. Past the limit nothing is built or delivered unless <paramref name="reserved"/> (the summary).
    /// </summary>
    public void Emit(Func<SelectionEvent> build, bool reserved = false)
    {
        if (!reserved && delivered >= SelectionLimits.MaxEventsPerRun) { Truncated = true; return; }
        SelectionEvent built;
        try { built = SelectionEventFreezer.Freeze(build()) with { Seq = seq + 1 }; }
        catch { constructionFaults++; return; }
        seq++;
        delivered++;
        try { observer.Observe(built); }
        catch { observerFaults++; }
    }

    /// <summary>Asks the observer, when it also steers (<see cref="ISelectionSteering"/>), which eligible candidate the hole should take. Null when nobody steers, when it answers null or something not eligible, or when it throws (counted as a fault).</summary>
    public string? Steer(Func<SteeringPoint> build)
    {
        if (observer is not ISelectionSteering steering) return null;
        try
        {
            var point = build();
            var chosen = steering.Prefer(point);
            return chosen is not null && point.Eligible.Contains(chosen, StringComparer.Ordinal) ? chosen : null;
        }
        catch { observerFaults++; return null; }
    }

    /// <summary>The header of a run: its context and the constraints the caller declared. Emitted before any build.</summary>
    public void Declare(TrainingProgramGenerationRequest request, IReadOnlyCollection<TrainingExerciseCandidate> catalog)
    {
        var context = Context;
        Emit(() =>
        {
            var fingerprint = SelectionInputFingerprint.Of(request, catalog);
            var runId = string.IsNullOrWhiteSpace(context?.CorrelationId) ? "input:" + fingerprint[..16] : context.CorrelationId;
            return new RunDeclared(
                SelectionTraceSchema.Current, runId, TrainingProgramGenerator.EngineVersion, request.Goal.ToString(), request.Experience.ToString(),
                request.SelectionSeed, request.Split.ToString(), request.TrainingDays.Select(d => d.ToString()).ToArray(), request.Sequence?.SessionsPerPeriod,
                SelectionInputFingerprint.EquipmentKey(request.AvailableEquipment),
                catalog.Select(c => c.CatalogVersion).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray(),
                fingerprint, context?.Stamp, context?.ConstraintsDeclared == true);
        });
        if (context?.Constraints is not { } constraints) return;
        foreach (var constraint in constraints)
        {
            var c = constraint;
            Emit(() => c is { IsConsistent: true }
                ? new InheritedConstraintDeclared(c.Kind, c.ExerciseId, c.Origin, c.AppliedBy, c.OriginalPriority, c.EffectivePriority)
                : throw new InvalidOperationException("An inherited constraint whose kind and origin contradict each other is not declared."));
        }
    }

    /// <summary>The last event of a run. Always delivered, even past the limit.</summary>
    public void Finish(bool succeeded, int returnedAttempt) =>
        Emit(() => new RunSummary(delivered + 1, Truncated, observerFaults, constructionFaults, succeeded, returnedAttempt), reserved: true);
}

/// <summary>Guards every call to the observer for one build: the build's number, and the run's rules (numbering, limit, faults). Events are built lazily, only when someone observes.</summary>
internal sealed class SelectionWatch(SelectionRun run, int attempt)
{
    public int Attempt { get; } = attempt;

    /// <summary>A watch on its own run (the alternative finder has no header or summary); null when nobody observes.</summary>
    public static SelectionWatch? For(ISelectionObserver? observer, int attempt) =>
        SelectionRun.Start(observer) is { } run ? new SelectionWatch(run, attempt) : null;

    public void Emit(Func<int, SelectionEvent> build) => run.Emit(() => build(Attempt));

    public string? Steer(Func<int, SteeringPoint> build) => run.Steer(() => build(Attempt));

    public static string[] Ids(IEnumerable<TrainingExerciseCandidate> candidates) => candidates.Select(c => c.ExerciseId).ToArray();
}

/// <summary>
/// Makes an event deeply read-only: every collection property is replaced by a read-only copy the event alone owns, recursively into the records it
/// holds. After this, an observer that downcasts a list to an array or a <c>List</c> finds a wrapper it cannot write through, and no array the generator
/// built is still reachable from the event. Cost is only paid when someone observes.
/// </summary>
internal static class SelectionEventFreezer
{
    private static readonly ConcurrentDictionary<Type, PropertyInfo[]> Collections = new();

    public static T Freeze<T>(T value) where T : class
    {
        FreezeObject(value);
        return value;
    }

    private static void FreezeObject(object value)
    {
        foreach (var property in Collections.GetOrAdd(value.GetType(), CollectionProperties))
        {
            if (property.GetValue(value) is not { } current) continue;
            property.SetValue(value, FreezeCollection(current, property.PropertyType));
        }
    }

    private static PropertyInfo[] CollectionProperties(Type type) =>
        type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.SetMethod is not null && p.GetIndexParameters().Length == 0 && ElementType(p.PropertyType) is not null)
            .ToArray();

    /// <summary>The element type of an IReadOnlyList&lt;T&gt; / IReadOnlyCollection&lt;T&gt; / IEnumerable&lt;T&gt; property, or null for anything else (including string).</summary>
    private static Type? ElementType(Type type)
    {
        if (type == typeof(string) || !type.IsGenericType) return null;
        var definition = type.GetGenericTypeDefinition();
        return definition == typeof(IReadOnlyList<>) || definition == typeof(IReadOnlyCollection<>) || definition == typeof(IEnumerable<>)
            ? type.GetGenericArguments()[0] : null;
    }

    private static object FreezeCollection(object collection, Type propertyType)
    {
        var element = ElementType(propertyType)!;
        var items = ((System.Collections.IEnumerable)collection).Cast<object?>().ToList();
        var array = Array.CreateInstance(element, items.Count);
        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            if (item is not null && element.IsClass && element != typeof(string)) FreezeObject(item);
            array.SetValue(item, i);
        }
        return Activator.CreateInstance(typeof(ReadOnlyCollection<>).MakeGenericType(element), array)!;
    }
}
