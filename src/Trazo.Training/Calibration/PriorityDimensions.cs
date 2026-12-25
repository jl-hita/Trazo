namespace Trazo.Training.Calibration;

// Intrinsic potential and programmatic need are two dimensions of one exercise-muscle pair. They are kept as two fields and never combined into a score: a High potential can sit with a Low need in one
// plan and a Medium potential with a High need in another. Inert like the rest of the namespace.

/// <summary>How much a plan needs a muscle to be worked by one exercise. It is read from the plan, never from the exercise.</summary>
public enum ProgrammaticNeed { High, Medium, Low, NotApplicable }

/// <summary>What a plan says about one muscle at the moment an exercise is looked at.</summary>
public sealed record ProgrammaticContext(string Muscle, decimal WeeklyTarget, decimal VolumeWithoutExercise, int OtherExercisesForMuscle, bool Available);

/// <summary>The two dimensions side by side. There is no field that holds both.</summary>
public sealed record ExerciseAssessment(
    string ExerciseId, string Muscle, PotentialLevel Intrinsic, string IntrinsicConfidence, MagnitudeResolution Resolution, ProgrammaticNeed Need, string NeedReason, int Redundancy);

public static class ProgrammaticPriority
{
    /// <summary>
    /// High: without the exercise at least half of the weekly target is missing (it fills a needed gap). Medium: some of the target is missing. Low: the target is already met without it.
    /// NotApplicable: the muscle has no target in the plan or the exercise is not available. Redundancy (other exercises for the muscle) is reported apart and does not move the need.
    /// </summary>
    public static (ProgrammaticNeed Need, string Reason) NeedOf(ProgrammaticContext c)
    {
        if (!c.Available) return (ProgrammaticNeed.NotApplicable, "the exercise is not available in this context");
        if (c.WeeklyTarget <= 0m) return (ProgrammaticNeed.NotApplicable, "the muscle has no weekly target in this plan");
        var gap = c.WeeklyTarget - c.VolumeWithoutExercise;
        if (gap <= 0m) return (ProgrammaticNeed.Low, "the weekly target is met without the exercise");
        return gap >= c.WeeklyTarget / 2m ? (ProgrammaticNeed.High, "at least half of the weekly target is missing without the exercise") : (ProgrammaticNeed.Medium, "part of the weekly target is missing without the exercise");
    }

    public static ExerciseAssessment Assess(string exerciseId, PotentialDecision intrinsic, string confidence, MagnitudeResolution resolution, ProgrammaticContext context)
    {
        var (need, reason) = NeedOf(context);
        return new(exerciseId, context.Muscle, intrinsic.Level, confidence, resolution, need, reason, context.OtherExercisesForMuscle);
    }
}
