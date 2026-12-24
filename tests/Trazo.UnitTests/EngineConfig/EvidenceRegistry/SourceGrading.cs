using System.Text;
using System.Text.Json;

namespace Trazo.UnitTests.EngineConfig.EvidenceRegistry;

// Source grading: methodological quality and applicability of a SOURCE, derived only from what the register states about it. It is kept apart from two other things:
// (1) how much of the document was read (accessibility), and (2) the foundation of an inference (that is judged on the whole body of evidence, not on one source).

public sealed record SourceGrade(string SourceId, string DesignClass, string MeasurementClass, string PopulationClass, string QualityTier, string Applicability,
    string DocumentLimit, string GradingConfidence, List<string> NotRecorded, string? PendingReason);

public static class SourceGrading
{
    public static string Design(string? type)
    {
        var t = (type ?? "").ToLowerInvariant();
        if (t.Contains("metaanálisis") || t.Contains("metaanalisis") || t.Contains("revisión sistemática")) return "SystematicReview";
        if (t.Contains("ensayo") && t.Contains("aleatoriz")) return "RandomizedTrial";
        if (t.Contains("intraindividuo")) return "WithinParticipantTrial";
        if (t.Contains("ensayo")) return "Trial";
        if (t.Contains("emg") || t.Contains("transversal") || t.Contains("cruzado") || t.Contains("medidas repetidas")) return "ObservationalMeasurement";
        if (t.Contains("model")) return "Modelling";
        if (t.Contains("revisión") || t.Contains("comentario")) return "NarrativeOrCommentary";
        return "Unclassified";
    }

    public static string Measurement(IEnumerable<string> dims)
    {
        var d = dims.ToList();
        if (d.Contains("LongitudinalHypertrophy")) return "HypertrophyOutcome";
        if (d.Contains("Emg")) return "MuscleActivation";
        if (d.Contains("Biomechanics")) return "MechanicsOrModel";
        if (d.Contains("AnatomyFunction")) return "AnatomyOrArchitecture";
        return "ContextOnly";
    }

    public static string Population(string? pop)
    {
        var p = (pop ?? "").ToLowerInvariant();
        if (p.Length == 0) return "NotRecorded";
        var trained = p.Contains("entrenad") || p.Contains("experiencia") ? "Trained" : p.Contains("sin experiencia") || p.Contains("no entrenad") ? "Untrained" : "TrainingStatusNotStated";
        var sex = p.Contains("mujeres") && p.Contains("varones") ? "Mixed" : p.Contains("mujeres") ? "Women" : p.Contains("varones") || p.Contains("hombres") ? "Men" : "SexNotStated";
        return $"{trained}/{sex}";
    }

    public static SourceGrade Grade(RegistrySource s)
    {
        var design = Design(s.StudyType); var meas = Measurement(s.Dimensions); var pop = Population(s.Population);
        // Quality tier from design and measurement only. The document read never changes it.
        var tier = (design, meas) switch
        {
            ("SystematicReview", "HypertrophyOutcome") => "High",
            ("SystematicReview", _) => "Moderate",
            // A single trial is at most Moderate: sample size is not recorded, so nothing here can earn High.
            ("RandomizedTrial", "HypertrophyOutcome") or ("WithinParticipantTrial", "HypertrophyOutcome") or ("Trial", "HypertrophyOutcome") => "Moderate",
            ("RandomizedTrial", _) or ("WithinParticipantTrial", _) or ("Trial", _) => "Moderate",
            ("ObservationalMeasurement", "MuscleActivation") => "Low",
            ("ObservationalMeasurement", _) => "Low",
            ("Modelling", _) => "Low",
            ("NarrativeOrCommentary", _) => "Low",
            _ => "NotAssessable"
        };
        // What the source can speak to: muscle activation and mechanics do not speak to long-term growth.
        var applic = meas switch { "HypertrophyOutcome" => "GrowthQuestions", "MuscleActivation" => "ActivationQuestionsOnly", "MechanicsOrModel" => "MechanicsQuestionsOnly", "AnatomyOrArchitecture" => "AnatomicalQuestions", _ => "ContextOnly" };
        var notRecorded = new List<string> { "Duration", "SampleSize" };   // not held in the register's normalised fields; never guessed
        if (pop == "NotRecorded") notRecorded.Add("Population");
        var (limit, confidence) = s.TextAccess switch
        {
            "FullText" => ("None", "Full"),
            "PartialText" => ("OnlySectionsReadAreAssessed", "Limited"),
            "AbstractOnly" => ("MethodsBeyondTheAbstractNotAssessed", "Limited"),
            "Secondary" => ("SecondaryAccountOnly", "Limited"),
            _ => ("NotAssessable", "None")
        };
        string? pending = tier == "NotAssessable" ? (s.Identification == "Unverified" ? "Source cannot be identified (no DOI or PMID)" : "Design not recognised from the register entry") : null;
        if (confidence == "None") pending ??= $"Only {s.TextAccess} was read; nothing can be graded";
        return new SourceGrade(s.Id, design, meas, pop, tier, applic, limit, confidence, notRecorded, pending);
    }

    public static string ToJson(EvidenceRegistryData reg) => JsonSerializer.Serialize(new
    {
        schemaVersion = 1, gradingVersion = 1, registryVersion = reg.Manifest.RegistryVersion, sourcesHash = reg.Manifest.Files["sources.json"],
        rule = "Quality tier comes from design and measurement; the document read sets only the confidence of the grade; neither is the foundation of an inference.",
        grades = reg.Sources.OrderBy(s => s.Id, StringComparer.Ordinal).Select(Grade).ToList()
    }, new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }).ReplaceLineEndings("\n") + "\n";

    public static string Markdown(EvidenceRegistryData reg)
    {
        var g = reg.Sources.Select(Grade).ToList();
        var sb = new StringBuilder();
        sb.AppendLine("# Source grading").AppendLine().AppendLine("Generated by `ProposalTests` from `sources.json`. Do not edit: run with `TRAZO_F123_WRITE=1`.").AppendLine();
        sb.AppendLine("Quality is judged from design and measurement; the document read only sets the confidence of the grade. A source read as abstract is graded, with limited confidence, and is never presented as methodologically audited.").AppendLine();
        void T(string title, IEnumerable<(string, int)> rows) { sb.AppendLine($"### {title}").AppendLine().AppendLine("| Value | Count |").AppendLine("|---|---|"); foreach (var (k, n) in rows) sb.AppendLine($"| {k} | {n} |"); sb.AppendLine(); }
        T("Quality tier", g.GroupBy(x => x.QualityTier).OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => (x.Key, x.Count())));
        T("Grading confidence", g.GroupBy(x => x.GradingConfidence).OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => (x.Key, x.Count())));
        T("Design", g.GroupBy(x => x.DesignClass).OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => (x.Key, x.Count())));
        T("What the source can speak to", g.GroupBy(x => x.Applicability).OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => (x.Key, x.Count())));
        sb.AppendLine("### Pending, with the reason").AppendLine();
        foreach (var x in g.Where(x => x.PendingReason is not null).OrderBy(x => x.SourceId, StringComparer.Ordinal)) sb.AppendLine($"* {x.SourceId}: {x.PendingReason}");
        sb.AppendLine().AppendLine("Duration and sample size are not recorded in the register's normalised fields and are listed as not recorded for every source; they must be read from the source, not guessed.");
        return sb.ToString().ReplaceLineEndings("\n");
    }
}
