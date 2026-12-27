namespace Trazo.Application.EngineConfig;

// F5.7: the content of the candidate set. Compact on purpose: one line per exercise, a rationale KEY per line, the sentences in one table.
// Letters: tier A=High M=Medium B=Low N=NotEvaluated; basis D=direct evidence I=indirect (biomechanics/physiology) R=reasonable inference H=programming
// heuristic P=pattern default; confidence L=low M=moderate. Everything is a PROPOSAL: nothing here is validated by a professional, and "High" means
// "this is how we would rank it with what is known", never "demonstrated". Surface EMG is NOT used as a basis (Vigotsky et al. 2022).

public static class PriorityCandidateData
{
    /// <summary>The keys whose text carries a citation of a study that tested the thing directly. Only these may back a DirectEvidence cell.</summary>
    public static readonly IReadOnlySet<string> CitedKeys = new HashSet<string>(StringComparer.Ordinal) { "LONG-TRI", "LONG-HAM", "GLUTE-EQUIV", "SEATED-CALF" };

    public static readonly IReadOnlyDictionary<string, string> Rationales = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["LONG-TRI"] = "Triceps trained with the arm overhead (long head stretched) grew more than with the arm neutral in one MRI trial (Maeo et al., Eur J Sport Sci 2023;23:1240-1250, 21 untrained adults, one exercise): direct but single-study.",
        ["LONG-HAM"] = "Seated leg curl (hip flexed, hamstrings long) grew the hamstrings more than prone leg curl (Maeo et al., Med Sci Sports Exerc 2021;53:825-837): direct for this contrast; the prone curl also grew them, so it is Medium, not Low.",
        ["SEATED-CALF"] = "Seated calf raise (knee flexed 90 degrees, gastrocnemius shortened) against standing calf raise (knee extended), same machine load and volume, one leg each, 12 weeks, MRI muscle volume, 14 untrained adults (Kinoshita et al., Front Physiol 2023;14:1272106): the whole triceps surae grew less seated (2.1 %) than standing (5.6 %), the gastrocnemius much less (lateral 1.7 % against 12.4 %, medial 0.6 % against 9.2 %, seated gain not significant) and the soleus about the same (2.9 % against 2.1 %). Direct for this exercise and this contrast, single small trial; it supports ranking the seated machine raise below the standing one, not discarding it (soleus).",
        ["GLUTE-EQUIV"] = "Hip thrust and back squat produced similar gluteal growth over a training block (Plotkin et al., Front Physiol 2023;14:1279170, n=34 untrained): direct, but it shows equivalence, not superiority; both are High on that basis alone.",
        ["REGION-BICEPS"] = "Incline and preacher biceps curls: the only trial that compared them (Kassiano et al., Int J Sports Med 2025, PMID 39809454; 63 young women, preacher n=30 and incline n=33, twice a week for 8 weeks; read from the abstract only) reports small regional differences, 0.08 cm more proximal thickness for the incline curl and 0.10 cm more distal thickness for the preacher curl, more strength on the exercise each group trained, and no overall difference among the results reported. It compared the two curls with each other and with no other exercise, and it does not extrapolate to men or to trained people, so it does not show that either is better than the curls ranked Medium. The incline curl stays High provisionally on its physiological rationale (loaded at long muscle lengths) with low confidence, not on that trial. The preacher curl is ranked Medium out of prudence: its regional result alone does not justify High and no global advantage over the other Medium curls has been shown; this is a programming-heuristic choice of prudence that a professional should review, not a finding that it is inferior or ineffective.",
        ["STRETCH-LOADABLE"] = "Loadable with progressive overload, repeatable execution and a position that loads the target muscle at a long length; indirect: range-of-motion reviews find full range slightly ahead or lengthened partials equal or ahead (Wolf et al. 2023; Kassiano et al., J Strength Cond Res 2023;37:1746-1753, gastrocnemius).",
        ["STABLE-LOADABLE"] = "Loadable, stable and repeatable through a full range; no known advantage or disadvantage in muscle length or resistance profile, so it is graded on tension and overload potential only (reasoned inference).",
        ["OVERHEAD-ANALOGY"] = "Dumbbell triceps extension with the arm overhead and the back supported. The only trial on this position compared cable extensions overhead and neutral (Maeo et al., Eur J Sport Sci 2023) and found more triceps growth overhead; it did not test a seated dumbbell version, so the evidence is indirect and applies to the shoulder position, not to this exercise. Ranked Medium out of prudence, as a provisional owner-authorised addition; no direct trial of the seated dumbbell variant is known (indirect evidence, low confidence).",
        ["PAIR-FLY"] = "Same tier as the dumbbell fly (decision D-43, F9.6): both are single-joint horizontal shoulder adduction for the pectoralis major, so nothing demonstrated separates their hypertrophy potential. The cable keeps tension near the long length and the dumbbell does not (a difference in resistance profile); that is recorded as biomechanical information, not as a proven difference. No trial compares the two for hypertrophy (reasoned inference, equivalence of function and of mechanism, NOT of demonstrated hypertrophy).",
        ["PAIR-LATERAL"] = "Same tier as the dumbbell lateral raise (decision D-43, F9.6): both abduct the arm against resistance and train the lateral deltoid directly. One within-participant trial found similar lateral-deltoid growth with cable and dumbbell (Larsen et al., Front Physiol 2025;16:1611468, 24 resistance-trained adults, 8 weeks), so a higher tier for the cable is not supported; the cable's flatter resistance profile is recorded as biomechanical information. One small trial: similar, not proven identical (reasoned inference with one supporting trial).",
        ["ISOLATION"] = "Single-joint exercise that places the target muscle under tension with a stable, repeatable execution; the resistance profile is the main thing that varies and is not graded here (reasoned inference).",
        ["SHORT-LENGTH"] = "Emphasises the target muscle at a short length or with the resistance peaking where the muscle is shortest; the long-versus-short contrasts that exist favour long (Maeo 2021, hamstrings), so it is ranked below its long-length counterparts (indirect).",
        ["PARTIAL-SHORT"] = "Reduced range at the shortened end or a lockout-only movement; partial range at short lengths is the weakest case in the range-of-motion reviews (indirect).",
        ["BW-LIMITED"] = "Bodyweight movement whose load cannot be raised progressively without changing the exercise: overload potential limited by design (reasoned inference). It is an intrinsic statement about the exercise, not about the person.",
        ["BAND-LIMITED"] = "Elastic resistance: tension rises toward the shortened end and falls at the long end, and the load is hard to progress (reasoned inference).",
        ["MOMENTUM"] = "Leg drive or momentum lowers the tension on the target muscle compared with the strict version (reasoned inference).",
        ["UNSTABLE"] = "Stability or balance limits the load the target muscle can be taken to compared with a supported version (reasoned inference).",
        ["CORE-NOT-EVALUATED"] = "Isometric or trunk-stability exercise: hypertrophy of the muscle group is not what the exercise is known for and no basis was found to grade it. NotEvaluated, not Low.",
        ["SMALL-NOT-EVALUATED"] = "Small or stabilising muscle (rotator cuff, tibialis, forearm, erector spinae, hip abductors/adductors): no basis was found to grade the hypertrophy utility. NotEvaluated, not Low.",
        ["COMPOUND-SHARED"] = "Compound whose primary groups share the load: each group graded from the position it is loaded in; none of them is graded from the contribution coefficient (contribution is not priority).",
        ["LIFT-COMPETITION"] = "The competition exercise of the lift: Competition by definition (product decision).",
        ["LIFT-SPECIFIC"] = "Same movement and bar path with a modification of range, grip, stance or pause that keeps the sticking points: High specificity, Direct transfer (specificity principle, Young, Int J Sports Physiol Perform 2006;1:74-83; the grading of each variant is reasoned inference).",
        ["LIFT-COMPONENT"] = "Trains a phase or position of the lift or the same movement on a fixed path or with another implement: Medium or Low specificity with Component transfer (reasoned inference).",
        ["LIFT-MUSCULATURE"] = "Trains a muscle that supports the lift without reproducing a phase of it: Accessory. Sharing a muscle or a pattern is not, by itself, transfer (reasoned inference).",
        ["LIFT-NOT-RATED"] = "Same pattern as the lift but never rated: NotEvaluated, neutral and declared provisional. Unknown is not \"no transfer\".",
        ["LIFT-NONE-PATTERN"] = "A different movement pattern with no phase or position in common with the lift: no relevant transfer by default for its pattern (pattern default, to be reviewed by a professional)."
    };

    private const string Hypertrophy = """
ball-leg-curl|B|I|L|SHORT-LENGTH
band-lateral-raise|B|R|L|BAND-LIMITED
band-pull-apart|B|R|L|BAND-LIMITED
band-straight-arm-pulldown|B|R|L|BAND-LIMITED
banded-standing-curl|B|R|L|BAND-LIMITED
barbell-curl|M|R|L|ISOLATION
barbell-standing-calf-raise|A|I|L|STRETCH-LOADABLE
bodyweight-calf-raise|B|R|L|BW-LIMITED
cable-curl|M|R|L|ISOLATION
cable-external-rotation|N|R|L|SMALL-NOT-EVALUATED
cable-fly|M|R|L|PAIR-FLY
cable-front-raise|M|R|L|ISOLATION
cable-lateral-raise|M|R|L|PAIR-LATERAL
cable-overhead-tricep-extension|A|D|M|LONG-TRI
cable-reverse-fly|M|R|L|ISOLATION
db-fly|M|R|L|ISOLATION
dumbbell-curl|M|R|L|ISOLATION
dumbbell-front-raise|M|R|L|ISOLATION
dumbbell-reverse-fly|M|R|L|ISOLATION
dumbbell-shrug|M|R|L|ISOLATION
dumbbell-single-leg-calf-raise|A|I|L|STRETCH-LOADABLE
face-pull|M|R|L|ISOLATION
hammer-curl|M|R|L|ISOLATION
hip-abduction|N|R|L|SMALL-NOT-EVALUATED
hip-adduction|N|R|L|SMALL-NOT-EVALUATED
incline-bench-y-raise|B|R|L|BW-LIMITED
incline-db-curl|A|I|L|REGION-BICEPS
kettlebell-tibialis-raise|N|R|L|SMALL-NOT-EVALUATED
lateral-raise|M|R|L|ISOLATION
leg-curl|M|D|M|LONG-HAM
leg-extension|A|I|L|STRETCH-LOADABLE
leg-press-calf-raise|M|R|L|ISOLATION
machine-bicep-curl|M|R|L|ISOLATION
machine-calf-raise|A|I|L|STRETCH-LOADABLE
machine-chest-fly|M|R|L|ISOLATION
machine-reverse-fly|M|R|L|ISOLATION
nordic-hamstring-curl|M|R|L|BW-LIMITED
overhead-tricep-extension|A|D|M|LONG-TRI
pec-deck|M|R|L|ISOLATION
preacher-curl|M|H|L|REGION-BICEPS
reverse-nordic-curl|M|R|L|BW-LIMITED
seated-calf-raise|M|D|L|SEATED-CALF
seated-dumbbell-calf-raise|M|I|L|SHORT-LENGTH
seated-dumbbell-lateral-raise|M|R|L|ISOLATION
seated-dumbbell-overhead-tricep-extension|M|I|L|OVERHEAD-ANALOGY
seated-leg-curl|A|D|M|LONG-HAM
shrug|M|R|L|ISOLATION
side-lying-hip-abduction|N|R|L|SMALL-NOT-EVALUATED
side-lying-hip-adduction|N|R|L|SMALL-NOT-EVALUATED
single-arm-plate-loaded-lateral-raise|M|R|L|ISOLATION
skull-crusher|M|R|L|ISOLATION
sliding-leg-curl|B|I|L|SHORT-LENGTH
smith-machine-calf-raise|A|I|L|STRETCH-LOADABLE
standing-hip-abduction|N|R|L|SMALL-NOT-EVALUATED
straight-arm-pulldown|M|R|L|ISOLATION
tricep-pushdown|M|D|M|LONG-TRI
trx-hamstring-curl|B|I|L|SHORT-LENGTH
ab-wheel-rollout|N|R|L|CORE-NOT-EVALUATED
cable-crunch|M|R|L|ISOLATION
cable-pallof-press|N|R|L|CORE-NOT-EVALUATED
captains-chair-knee-raise|N|R|L|CORE-NOT-EVALUATED
dead-bug|N|R|L|CORE-NOT-EVALUATED
dragon-flag|N|R|L|CORE-NOT-EVALUATED
dumbbell-farmers-walk|N|R|L|SMALL-NOT-EVALUATED
hanging-knee-raise|N|R|L|CORE-NOT-EVALUATED
hanging-leg-raise|N|R|L|CORE-NOT-EVALUATED
lying-leg-raise|N|R|L|CORE-NOT-EVALUATED
machine-seated-crunch|M|R|L|ISOLATION
plank|N|R|L|CORE-NOT-EVALUATED
side-plank|N|R|L|CORE-NOT-EVALUATED
standing-ab-wheel-rollout|N|R|L|CORE-NOT-EVALUATED
barbell-glute-bridge|M|R|L|PARTIAL-SHORT
deadlift|M|R|L|COMPOUND-SHARED
deficit-deadlift|M|R|L|COMPOUND-SHARED
dumbbell-romanian-deadlift|Glutes=M,Hamstrings=A|I|L|STRETCH-LOADABLE
glute-bridge|B|R|L|BW-LIMITED
good-morning|M|R|L|UNSTABLE
hex-bar-deadlift|M|R|L|COMPOUND-SHARED
hip-thrust|A|D|L|GLUTE-EQUIV
machine-back-extension|N|R|L|SMALL-NOT-EVALUATED
plate-loaded-glute-drive|A|I|L|STRETCH-LOADABLE
rack-pull|B|I|L|PARTIAL-SHORT
romanian-deadlift|Glutes=M,Hamstrings=A|I|L|STRETCH-LOADABLE
single-leg-glute-bridge|B|R|L|BW-LIMITED
sumo-deadlift|M|R|L|COMPOUND-SHARED
band-row|B|R|L|BAND-LIMITED
barbell-row|M|R|L|STABLE-LOADABLE
bent-knee-inverted-row|M|R|L|BW-LIMITED
chest-supported-db-row|Lats=M,UpperBack=A|R|L|STABLE-LOADABLE
chest-supported-kettlebell-row|Lats=M,UpperBack=A|R|L|STABLE-LOADABLE
chest-supported-machine-row|Lats=M,UpperBack=A|R|L|STABLE-LOADABLE
chest-supported-t-bar-row|Lats=M,UpperBack=A|R|L|STABLE-LOADABLE
dumbbell-bent-over-row|M|R|L|STABLE-LOADABLE
inverted-row|M|R|L|BW-LIMITED
kneeling-cable-row|M|R|L|STABLE-LOADABLE
one-arm-seated-cable-row|A|I|L|STRETCH-LOADABLE
pendlay-row|M|R|L|STABLE-LOADABLE
seated-cable-row|Lats=M,UpperBack=A|R|L|STABLE-LOADABLE
single-arm-db-row|Lats=A,UpperBack=M|I|L|STRETCH-LOADABLE
t-bar-row|M|R|L|STABLE-LOADABLE
wide-grip-seated-cable-row|A|R|L|STABLE-LOADABLE
bench-press|A|R|L|STABLE-LOADABLE
chest-press-machine|A|R|L|STABLE-LOADABLE
close-grip-bench-press|M|R|L|COMPOUND-SHARED
db-bench-press|A|I|L|STRETCH-LOADABLE
incline-bench-press|A|I|L|STRETCH-LOADABLE
incline-db-press|A|I|L|STRETCH-LOADABLE
incline-push-ups|B|R|L|BW-LIMITED
knee-push-ups|B|R|L|BW-LIMITED
parallel-bar-dips|M|R|L|COMPOUND-SHARED
paused-bench-press|M|R|L|STABLE-LOADABLE
push-up|M|R|L|BW-LIMITED
smith-machine-bench-press|A|R|L|STABLE-LOADABLE
smith-machine-incline-bench-press|A|R|L|STABLE-LOADABLE
weighted-dip|Chest=A,Triceps=M|I|L|COMPOUND-SHARED
barbell-bulgarian-split-squat|A|I|L|STRETCH-LOADABLE
bodyweight-reverse-lunge|B|R|L|BW-LIMITED
bulgarian-split-squat|A|I|L|STRETCH-LOADABLE
pistol-squat|M|R|L|BW-LIMITED
reverse-lunge|M|R|L|STABLE-LOADABLE
step-ups|M|R|L|STABLE-LOADABLE
walking-lunge|M|R|L|STABLE-LOADABLE
bodyweight-squat|B|R|L|BW-LIMITED
db-squat|M|R|L|STABLE-LOADABLE
front-squat|Quadriceps=A,Glutes=M|R|L|COMPOUND-SHARED
goblet-squat|M|R|L|STABLE-LOADABLE
hack-squat|Quadriceps=A,Glutes=M|R|L|COMPOUND-SHARED
horizontal-leg-press|Quadriceps=A,Glutes=M|R|L|COMPOUND-SHARED
leg-press|Quadriceps=A,Glutes=M|R|L|COMPOUND-SHARED
pause-squat|M|R|L|STABLE-LOADABLE
smith-machine-squat|Quadriceps=A,Glutes=M|R|L|COMPOUND-SHARED
squat|Quadriceps=A,Glutes=A|D|L|GLUTE-EQUIV
zercher-squat|M|R|L|UNSTABLE
assisted-pull-ups|M|R|L|STABLE-LOADABLE
band-lat-pulldown|B|R|L|BAND-LIMITED
chin-ups|A|I|L|STRETCH-LOADABLE
lat-pulldown|A|I|L|STRETCH-LOADABLE
negative-pull-up|M|R|L|BW-LIMITED
pull-up|A|I|L|STRETCH-LOADABLE
v-bar-lat-pulldown|A|I|L|STRETCH-LOADABLE
weighted-pull-up|A|I|L|STRETCH-LOADABLE
arnold-press|M|R|L|STABLE-LOADABLE
band-shoulder-press|B|R|L|BAND-LIMITED
dumbbell-shoulder-press|A|R|L|STABLE-LOADABLE
elevated-pike-push-up|M|R|L|BW-LIMITED
handstand-push-up|M|R|L|BW-LIMITED
machine-shoulder-press|A|R|L|STABLE-LOADABLE
ohp|A|R|L|STABLE-LOADABLE
pike-push-up|M|R|L|BW-LIMITED
push-press|B|R|L|MOMENTUM
seated-barbell-overhead-press|A|R|L|STABLE-LOADABLE
z-press|M|R|L|STABLE-LOADABLE
""";

    // Lift lines: exercise|lift|specificity|transfer|basis|confidence|key. Specificity C=competition H=high M=medium L=low X=none ?=not evaluated;
    // transfer letters D=direct C=component M=musculature G=general, "-" for none. Anything of the four lifts' own pattern that is NOT listed is
    // NotEvaluated; anything of another pattern that is not listed is "no relevant transfer" by pattern default.
    private const string Lifts = """
squat|squat|C|-|P|M|LIFT-COMPETITION
front-squat|squat|H|D|R|L|LIFT-SPECIFIC
pause-squat|squat|H|D|R|L|LIFT-SPECIFIC
zercher-squat|squat|M|C|R|L|LIFT-COMPONENT
smith-machine-squat|squat|M|C|R|L|LIFT-COMPONENT
hack-squat|squat|L|M|R|L|LIFT-MUSCULATURE
leg-press|squat|L|M|R|L|LIFT-MUSCULATURE
horizontal-leg-press|squat|L|M|R|L|LIFT-MUSCULATURE
goblet-squat|squat|L|M|R|L|LIFT-MUSCULATURE
db-squat|squat|L|M|R|L|LIFT-MUSCULATURE
bodyweight-squat|squat|L|M|R|L|LIFT-MUSCULATURE
bulgarian-split-squat|squat|L|M|R|L|LIFT-MUSCULATURE
barbell-bulgarian-split-squat|squat|L|M|R|L|LIFT-MUSCULATURE
reverse-lunge|squat|L|M|R|L|LIFT-MUSCULATURE
walking-lunge|squat|L|M|R|L|LIFT-MUSCULATURE
step-ups|squat|L|M|R|L|LIFT-MUSCULATURE
pistol-squat|squat|L|M|R|L|LIFT-MUSCULATURE
bodyweight-reverse-lunge|squat|L|M|R|L|LIFT-MUSCULATURE
deadlift|deadlift|C|-|P|M|LIFT-COMPETITION
sumo-deadlift|deadlift|H|D|R|L|LIFT-SPECIFIC
deficit-deadlift|deadlift|H|D|R|L|LIFT-SPECIFIC
hex-bar-deadlift|deadlift|M|C|R|L|LIFT-COMPONENT
romanian-deadlift|deadlift|M|C|R|L|LIFT-COMPONENT
dumbbell-romanian-deadlift|deadlift|M|C|R|L|LIFT-COMPONENT
rack-pull|deadlift|M|C|R|L|LIFT-COMPONENT
good-morning|deadlift|L|M|R|L|LIFT-MUSCULATURE
hip-thrust|deadlift|L|M|R|L|LIFT-MUSCULATURE
barbell-glute-bridge|deadlift|L|M|R|L|LIFT-MUSCULATURE
plate-loaded-glute-drive|deadlift|L|M|R|L|LIFT-MUSCULATURE
glute-bridge|deadlift|L|M|R|L|LIFT-MUSCULATURE
single-leg-glute-bridge|deadlift|L|M|R|L|LIFT-MUSCULATURE
machine-back-extension|deadlift|L|M|R|L|LIFT-MUSCULATURE
bench-press|bench|C|-|P|M|LIFT-COMPETITION
paused-bench-press|bench|H|D|R|L|LIFT-SPECIFIC
close-grip-bench-press|bench|M|C|R|L|LIFT-COMPONENT
incline-bench-press|bench|M|C|R|L|LIFT-COMPONENT
smith-machine-bench-press|bench|M|C|R|L|LIFT-COMPONENT
db-bench-press|bench|M|C|R|L|LIFT-COMPONENT
incline-db-press|bench|L|C|R|L|LIFT-COMPONENT
smith-machine-incline-bench-press|bench|L|C|R|L|LIFT-COMPONENT
weighted-dip|bench|L|C|R|L|LIFT-COMPONENT
parallel-bar-dips|bench|L|M|R|L|LIFT-MUSCULATURE
chest-press-machine|bench|L|M|R|L|LIFT-MUSCULATURE
push-up|bench|L|M|R|L|LIFT-MUSCULATURE
incline-push-ups|bench|L|M|R|L|LIFT-MUSCULATURE
knee-push-ups|bench|L|M|R|L|LIFT-MUSCULATURE
tricep-pushdown|bench|L|M|R|L|LIFT-MUSCULATURE
skull-crusher|bench|L|M|R|L|LIFT-MUSCULATURE
cable-overhead-tricep-extension|bench|L|M|R|L|LIFT-MUSCULATURE
seated-dumbbell-overhead-tricep-extension|bench|L|M|R|L|LIFT-MUSCULATURE
overhead-tricep-extension|bench|L|M|R|L|LIFT-MUSCULATURE
ohp|ohp|C|-|P|M|LIFT-COMPETITION
seated-barbell-overhead-press|ohp|H|D|R|L|LIFT-SPECIFIC
z-press|ohp|H|D|R|L|LIFT-SPECIFIC
push-press|ohp|M|C|R|L|LIFT-COMPONENT
dumbbell-shoulder-press|ohp|M|C|R|L|LIFT-COMPONENT
arnold-press|ohp|L|C|R|L|LIFT-COMPONENT
handstand-push-up|ohp|M|C|R|L|LIFT-COMPONENT
pike-push-up|ohp|L|C|R|L|LIFT-COMPONENT
machine-shoulder-press|ohp|L|M|R|L|LIFT-MUSCULATURE
band-shoulder-press|ohp|L|M|R|L|LIFT-MUSCULATURE
elevated-pike-push-up|ohp|L|M|R|L|LIFT-MUSCULATURE
tricep-pushdown|ohp|L|M|R|L|LIFT-MUSCULATURE
skull-crusher|ohp|L|M|R|L|LIFT-MUSCULATURE
cable-overhead-tricep-extension|ohp|L|M|R|L|LIFT-MUSCULATURE
seated-dumbbell-overhead-tricep-extension|ohp|L|M|R|L|LIFT-MUSCULATURE
overhead-tricep-extension|ohp|L|M|R|L|LIFT-MUSCULATURE
""";

    private static readonly IReadOnlyDictionary<char, HypertrophyTier> Tiers = new Dictionary<char, HypertrophyTier>
    { ['A'] = HypertrophyTier.High, ['M'] = HypertrophyTier.Medium, ['B'] = HypertrophyTier.Low, ['N'] = HypertrophyTier.NotEvaluated };
    private static readonly IReadOnlyDictionary<char, EvidenceBasis> Bases = new Dictionary<char, EvidenceBasis>
    { ['D'] = EvidenceBasis.DirectEvidence, ['I'] = EvidenceBasis.IndirectEvidence, ['R'] = EvidenceBasis.ReasonableInference, ['H'] = EvidenceBasis.ProgrammingHeuristic, ['P'] = EvidenceBasis.PatternDefault };
    private static readonly IReadOnlyDictionary<char, LiftSpecificityLevel> Specs = new Dictionary<char, LiftSpecificityLevel>
    { ['C'] = LiftSpecificityLevel.Competition, ['H'] = LiftSpecificityLevel.High, ['M'] = LiftSpecificityLevel.Medium, ['L'] = LiftSpecificityLevel.Low, ['X'] = LiftSpecificityLevel.None, ['?'] = LiftSpecificityLevel.NotEvaluated };

    private static CellConfidence Confidence(string code) => code == "M" ? CellConfidence.Moderate : CellConfidence.Low;

    /// <summary>The 205 hypertrophy cells. <paramref name="primaryGroups"/> gives, per exercise, the groups whose contribution is 1 (a one-letter spec applies to all of them).</summary>
    public static IReadOnlyList<HypertrophyCell> HypertrophyCells(IReadOnlyDictionary<string, IReadOnlyList<string>> primaryGroups)
    {
        var cells = new List<HypertrophyCell>();
        foreach (var line in Hypertrophy.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var f = line.Split('|');
            var id = f[0];
            var groups = primaryGroups.GetValueOrDefault(id) ?? [];
            if (f[1].Contains('='))
                foreach (var pair in f[1].Split(','))
                {
                    var kv = pair.Split('=');
                    cells.Add(new(id, kv[0], Tiers[kv[1][0]], Bases[f[2][0]], Confidence(f[3]), f[4]));
                }
            else
                foreach (var g in groups) cells.Add(new(id, g, Tiers[f[1][0]], Bases[f[2][0]], Confidence(f[3]), f[4]));
        }
        return cells;
    }

    /// <summary>
    /// The lift cells. Every (exercise, lift) pair of the catalog gets one: listed pairs as written; the others NotEvaluated when the exercise is of the
    /// lift's own pattern (unknown is not "no transfer"), and "no relevant transfer" by pattern default when it is of another pattern.
    /// </summary>
    public static IReadOnlyList<LiftCell> LiftCells(IReadOnlyDictionary<string, string> patternOf)
    {
        var listed = new Dictionary<(string, string), LiftCell>();
        foreach (var line in Lifts.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var f = line.Split('|');
            var transfer = f[3] == "-" ? TransferPaths.None : f[3].Aggregate(TransferPaths.None, (t, c) => t | c switch { 'D' => TransferPaths.Direct, 'C' => TransferPaths.Component, 'M' => TransferPaths.Musculature, _ => TransferPaths.General });
            listed[(f[0], f[1])] = new(f[0], f[1], Specs[f[2][0]], transfer, Bases[f[4][0]], Confidence(f[5]), f[6]);
        }
        var cells = new List<LiftCell>();
        foreach (var (id, pattern) in patternOf)
            foreach (var (lift, liftPattern) in PriorityLifts.All)
            {
                if (listed.TryGetValue((id, lift), out var cell)) cells.Add(cell);
                else if (string.Equals(pattern, liftPattern, StringComparison.OrdinalIgnoreCase)) cells.Add(new(id, lift, LiftSpecificityLevel.NotEvaluated, TransferPaths.None, EvidenceBasis.PatternDefault, CellConfidence.Low, "LIFT-NOT-RATED"));
                else cells.Add(new(id, lift, LiftSpecificityLevel.None, TransferPaths.None, EvidenceBasis.PatternDefault, CellConfidence.Low, "LIFT-NONE-PATTERN"));
            }
        return cells;
    }
}
