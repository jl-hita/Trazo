# Evidence dossier: muscle contributions and equivalent sets in TRAZO

Date: 29 December 2026. Status: **research document only**. It changes no coefficient, no rule, no active configuration and no active exercise, and it does not activate or evaluate the two D-35 exercises for release. Where a conclusion below sounds like a recommendation, it is a proposal for a later decision (section 8), not something that was done.

How this was produced, honestly: every reference below was resolved against Crossref (title, authors, journal, year, DOI) and, for each study whose result is used, the abstract was read from Europe PMC. **No full text was read in this pass.** Anything that needs a full text to be sure (sample details, exact subgroup results) is marked as such. A reference that could not be located is not cited as evidence (section 3.3).

---

## 1. Executive summary

1. **The model is defensible as a counting convention, not as physiology.** TRAZO adds up weekly *equivalent sets* per muscle: a direct set counts 1, an indirect (secondary) set 0.5, a stabiliser or incidental set 0. The best direct support for counting indirect sets as *half* is a 67-study meta-regression (Pelland et al.): of three schemes (indirect sets count 1, 0.5 or 0) the 0.5 scheme fitted hypertrophy and strength best. That supports the *scheme* on average, in young adults, with study-level classification of direct/indirect. It does not support any particular value for any particular exercise.
2. **A weekly count of sets per muscle is a reasonable proxy for dose, with diminishing returns.** Volume has a graded dose-response relationship with hypertrophy (Schoenfeld 2017; Pelland), but the curve flattens, effects differ between muscles (Baz-Valle 2022), and one trained-men trial found a smaller or no extra benefit from very high volume in some arms (Heaselgrave 2019). A set count is not a measure of stimulus: load, proximity to failure, range of motion and muscle length also matter.
3. **The discrete scale 0 / 0.5 / 1 is more defensible than a graded 0 / 0.25 / 0.5 / 0.75 / 1.** No study found estimates a per-exercise, per-muscle coefficient; the evidence resolves "does the muscle grow substantially from this exercise" roughly into *clearly yes*, *partly*, *probably not*. Finer steps would claim more precision than the evidence has (section 5.4). The catalog already uses only 0, 0.5 and 1 and says why.
4. **Direct evidence exists for only a minority of the relations** (squat → quadriceps/adductors/glutes, not hamstrings; row vs curl for elbow flexors; leg curl position; overhead triceps extension; calf range). For most chest/back/shoulder secondary credits the only support is biomechanical plausibility and the Pelland scheme. Electromyography (EMG) was not used to set any value and should not be (Vigotsky 2018).
5. **Three things the model cannot represent**, and should say so: (a) muscle length and range of motion change the stimulus per set (Maeo 2021/2023, Kassiano 2023, Pedrosa 2022); (b) proximity to failure is not captured by a set (Robinson 2024); (c) regions inside a muscle and parts of a group (anterior/lateral/posterior deltoid, heads of the triceps) are not separable by a single group counter.
6. **Worth the complexity:** document the confidence of each relation (done here, section 6); show the uncertainty to the person instead of a false decimal; keep 0/0.5/1; resolve known weak points (deadlift hamstrings, deltoid parts, lower back asymmetry) only with better evidence. **Not worth it now:** graded coefficients, individual anthropometric tuning, a length-weighted set value, an EMG-derived table (section 9).

Answers to the five questions the brief asks:

| Question | Answer |
|---|---|
| Is the current model defensible? | Yes, as an explicit counting convention with a stated half-credit rule. Not as a measure of stimulus or activation. |
| Its limitations | Section 7. Most important: coefficients are conventions, not estimates; only a few relations have direct longitudinal evidence; length, failure proximity and regions are outside the model. |
| Is evolving the coefficients worthwhile? | Not into a graded scale. Worth revisiting individual relations when a longitudinal study measures them, and worth adding a confidence label (never a number) per relation. |
| Which concrete changes could be justified | Section 8: confidence labels; deltoid-part display only through functions (already so); revisit deadlift/hamstrings if evidence appears; no change to 0.5. |
| What stays unquantified | Per-exercise contribution values; individual variation; the effect of muscle length on the credit of a set; the shape of the curve for each muscle in women and older adults (samples are mostly young men). |

---

## 2. Research questions

* **A.** What does "effective set" mean in the literature, what is the evidence that weekly sets per muscle track hypertrophy, where does the curve flatten, and is weekly volume or its per-session distribution what matters?
* **B.** How are agonist, synergist and stabiliser contributions established, when is an indirect contribution relevant for growth, and does the evidence support a discrete 0/0.5/1 scale or a graded one?
* **C.** Which variables change the stimulus of an exercise beyond the set count (proximity to failure, range of motion, muscle length, technique, resistance profile, load, anthropometry, apparently equivalent exercises)?
* **D.** Case by case (quadriceps, glutes, hamstrings, adductors, pectoral, lats, deltoids, biceps/triceps): is the secondary credit TRAZO gives over-, under- or well estimated?
* **E.** What does this mean for TRAZO: what is supported, what is a reasonable approximation, what is a convention, what is unjustifiable, what data would settle it, and what to tell the person?

## 3. Method and selection criteria

3.1 **Sources accepted:** systematic reviews and meta-analyses, randomised and within-subject trials with a hypertrophy outcome measured by imaging (MRI, ultrasound) or equivalent, biomechanical or mechanistic reviews, and methodological papers on electromyography. **Not used:** blogs, popular articles, coach publications, textbooks as evidence.

3.2 **Evidence classes used in the tables:**

* **D** — direct longitudinal evidence: a training study measured growth of that muscle from that exercise.
* **I** — indirect evidence: a meta-analysis or a study of a related exercise or muscle.
* **B** — biomechanical plausibility: the muscle is loaded dynamically in the movement, no growth data.
* **X** — insufficient evidence.

3.3 **Acute EMG is not longitudinal growth.** EMG amplitude differs by electrode placement, muscle, load and contraction type and cannot be compared across muscles or exercises as a measure of stimulus; inferring hypertrophy from it is "frequently unsubstantiated and unwarranted" (Vigotsky et al. 2018). EMG studies are cited only to say *what they cannot show* (Contreras 2015 against Plotkin 2023, in 4.4).

3.4 **References that could not be located** by title/author/DOI search and are therefore **not used as evidence**: the Brandão et al. 2020 triceps study cited in `docs/exercise-muscle-contributions.md` (no Crossref or Europe PMC match for it was found; the claim "presses and extensions are not interchangeable for the triceps" is retained there as plausible but **unverified**), and the DOI first guessed for a Refalo 2023 paper and for a Kassiano 2023 paper (they pointed to unrelated articles; corrected below by search). Two corrections to that same document: Mannarino et al. is *J Strength Cond Res* **2021** (the existing text says 2019); Pelland et al. appeared online in 2025 and in print in 2026 (*Sports Med*, pp. 481–505).

3.5 **Limitations of this pass:** abstract-level reading; no full-text appraisal of risk of bias; one reader. The numbers quoted are the abstract's.

## 4. Evidence by area

### 4.1 Sets and volume (question A)

**Effective set.** The literature has no single definition. Reviews count sets taken close to failure, performed with sufficient load; the TRAZO convention (a working set counts, warm-ups never count, a technique set adds a fixed fraction) is operational, not an empirical definition.

| Claim | Study | Type | Result relevant here | Limits | Use in TRAZO |
|---|---|---|---|---|---|
| More weekly sets → more growth, graded | Schoenfeld, Ogborn, Krieger 2017, *J Sports Sci*, DOI 10.1080/02640414.2016.1210197 | Systematic review + meta-regression, 15 studies, 34 groups | Each extra weekly set was associated with ES +0.023 (about +0.37 % gain); higher vs lower volume ≈ +3.9 %; graded dose-response | Mixed training status, mostly direct-muscle studies; sets per muscle, weekly | Supports using weekly sets as the volume unit |
| Same, larger and more recent | Pelland, Remmert, Robinson, Hinson, Zourdos, *Sports Med* 2026 (online 2025), DOI 10.1007/s40279-025-02344-w | Multilevel meta-regression, 67 studies, 2,058 people (79 % male, mean age 25) | Volume increases growth with **diminishing returns**; classifying indirect sets as *fractional (0.5)* fitted best of three schemes | Study-level classification of direct/indirect; young adults; one of three schemes, not an estimated coefficient | Direct support for the 0.5 rule as a scheme |
| 12–20 sets/week/muscle as a standard | Baz-Valle, Balsalobre-Fernández, Alix-Fages, Santos-Concejero 2022, *J Hum Kinet*, DOI 10.2478/hukin-2022-0017 | Systematic review + meta-analysis, 7 RCTs, trained men 18–35 | No difference moderate vs high volume for quadriceps and biceps; high better for triceps | Six studies in the meta-analysis; men only; muscle-specific differences may be noise | Shows the optimum is not the same for every muscle; do not over-read |
| Randomised trial in trained men | Schoenfeld, Contreras, Krieger, Grgic, et al. 2019, *Med Sci Sports Exerc*, DOI 10.1249/MSS.0000000000001764 | RCT, 34 trained men, 8 wk, 1 vs 3 vs 5 sets/exercise/session (3×/wk) | Higher volume favoured the elbow flexors and the thigh sites | 8 weeks; men; per-exercise sets | Supports the dose-response in trained people |
| Volume beyond ~9–18 sets may not add | Heaselgrave, Blacker, Smeuninx, McKendry, Breen 2019, *Int J Sports Physiol Perform*, DOI 10.1123/ijspp.2018-0427 | RCT, 49 trained men, biceps only, 9/18/27 sets/wk for 6 wk | Thickness rose in all groups; 9 sets/wk already sufficient to increase thickness, more sets gave larger strength gains | One muscle, 6 weeks | Illustrates the flattening and the interindividual noise |
| Prescription variables compared | Currier, Mcleod, Banfield, Beyene, Welton, D'Souza et al. 2023, *Br J Sports Med*, DOI 10.1136/bjsports-2023-106807 | Systematic review + network meta-analysis, hypertrophy network 119 studies | All prescriptions beat control; for hypertrophy "all prescriptions comparably promoted" growth; the top-ranked was higher-load multiset twice-weekly | Many prescriptions differ little; healthy adults | Shows how much margin there is: many designs work |

**Per-session distribution and frequency.** Pelland found the frequency effect on hypertrophy weaker than the volume effect (posterior probability below 100 % in the abstract). The existing engine limit of 12 effective sets per muscle per session rests on a preprint (Remmert et al. 2025, SportRxiv, not peer reviewed; its quantity is not used in this dossier as evidence). **Limit of equivalent sets:** the arithmetic sum treats a set of any exercise as interchangeable once credited; nothing here shows that a half-credit set behaves as half a set in the same session.

**Volume versus stimulus.** Mechanical tension is the leading candidate hypertrophy stimulus; metabolic stress and damage are considered less certain (Wackerhage et al. 2019, *J Appl Physiol*, DOI 10.1152/japplphysiol.00685.2018, narrative review; Schoenfeld 2010, *J Strength Cond Res*, DOI 10.1519/JSC.0b013e3181e840f3, narrative review). Hence kilograms lifted (tonnage) are not hypertrophic stimulus either, which is why `totalLoadKg` and `volumeKg` are kept apart from the muscle counter.

**Load and repetitions.** Low-load (≤60 % 1RM) and high-load training taken to failure can produce similar hypertrophy (Schoenfeld, Grgic, Ogborn, Krieger 2017, *J Strength Cond Res*, DOI 10.1519/jsc.0000000000002200; Schoenfeld et al. 2021 reviews the "repetition continuum", *Sports* 9:32, DOI 10.3390/sports9020032). The abstract of the 2017 meta-analysis is truncated in the extract used here, so only the hypertrophy comparison is relied on in the frame of "wide range of loads works when sets are hard".

### 4.2 Contributions: agonist, synergist, stabiliser (question B)

**How a contribution is estimated.** There are four routes, with different strength:

1. *Longitudinal imaging after training with one exercise* (best; rare): it shows growth of that muscle and gives a ratio against another exercise. Examples: Kubo 2019, Plotkin 2023, Mannarino 2021, Maeo 2021/2023.
2. *Meta-analysis of studies of indirect work*: it gives a scheme, not a coefficient (Pelland).
3. *Biomechanics*: lever arms, moment arms, whether the muscle shortens or lengthens under load; gives plausibility only.
4. *EMG*: acute and non-comparable across muscles; not a substitute for 1 (Vigotsky 2018; Contreras 2015 versus Plotkin 2023).

**When an indirect contribution matters.** Evidence on adding single-joint exercises to multi-joint training is mixed and small. In untrained men, adding single-joint work gave no extra elbow-flexor thickness (Gentil et al. 2013, *Appl Physiol Nutr Metab*, DOI 10.1139/apnm-2012-0176) and no extra strength or skinfold benefit, only a larger arm circumference (Barbalho et al. 2018, *Eur J Transl Myol*, DOI 10.4081/ejtm.2018.7827), which suggests the secondary muscle already receives a useful stimulus from compound lifts in beginners. In a within-subject trial, a biceps curl produced more elbow-flexor thickness than a dumbbell row (11.1 % versus 5.2 %; Mannarino et al. 2021, *J Strength Cond Res*, DOI 10.1519/jsc.0000000000003234; ten untrained men, one arm each). The row did build the elbow flexors, about half as much as the curl for the same sets — **consistent with a half credit and compatible with the lower and upper ends of plausible values**.

**Discrete versus graded.** The data above give *ratios between two exercises in one sample*, with wide intervals and a short, untrained sample. They do not discriminate 0.25 from 0.5 or 0.5 from 0.75. The Pelland comparison tested one value (0.5). No study tested 0.25 or 0.75 as separate schemes. Therefore the evidence supports at most "about half", and the repository's existing position (use 0.25 and 0.75 for nothing) is the one the evidence allows.

### 4.3 Conditioning variables (question C)

| Variable | Evidence | What it permits | Effect on the credit of a set | Applicable to TRAZO now? |
|---|---|---|---|---|
| Proximity to failure | Refalo, Helms, Trexler, Hamilton, Fyfe 2023, *Sports Med*, DOI 10.1007/s40279-022-01784-y (15 studies; failure vs non-failure ES 0.19 (0.00, 0.37) for set failure, 0.12 for momentary failure, no difference); Grgic, Schoenfeld, Orazem, Sabol 2022, *J Sport Health Sci*, DOI 10.1016/j.jshs.2021.01.007 (hypertrophy ES 0.22 (−0.11, 0.55); trained subgroup 0.15 (0.03, 0.26)); Robinson, Pelland, Remmert et al. 2024, *Sports Med*, DOI 10.1007/s40279-024-02069-2 (dose-response of RIR; modest fit; strength slopes null) | Training near failure matters little for growth within a few repetitions; far from failure it probably matters | Not represented in the set count; in the engine, RIR is an input to progression, not to the credit | The engine already prescribes RIR targets; do not add a credit weighting |
| Range of motion | Wolf et al. 2023 (partial vs full ROM systematic review, *Int J Strength Cond*, DOI 10.47206/ijsc.v3i1.182: **abstract not retrieved, result not used**); Pedrosa et al. 2022, *Eur J Sport Sci*, DOI 10.1080/17461391.2021.1927199 (45 untrained women, knee extension; initial partial ROM gave greater regional growth in some sites); Kassiano et al. 2023, *J Strength Cond Res*, DOI 10.1519/jsc.0000000000004460 (42 young women, calf raise; partial ROM at the stretched position gave greater gastrocnemius growth, medial +15.2 % vs 6.7 % full); Bloomquist et al. 2013, *Eur J Appl Physiol*, DOI 10.1007/s00421-013-2642-7 (17 men; deep squat gave larger front-thigh CSA than shallow) | Where the movement loads the muscle matters, not only how many sets | Not represented; it can make two exercises with the same credit differ | Do not change credits; the catalog should avoid claiming a range is superior without a design |
| Muscle length / joint position | Maeo et al. 2021, *Med Sci Sports Exerc*, DOI 10.1249/MSS.0000000000002523 (20 adults, within-subject: seated leg curl, +14 % whole hamstrings, vs prone +9 %); Maeo et al. 2023, *Eur J Sport Sci*, DOI 10.1080/17461391.2022.2100279 (21 adults, within-subject: overhead cable extension, whole triceps +19.9 % vs +13.9 % neutral) | A length position can change growth materially for biarticular muscles | Equal sets can give different growth; the model counts the same | Candidate for the *content* of the exercise (which variant TRAZO prefers), not for the credit |
| Technique, resistance profile | No longitudinal data selected here; Zabaleta-Korta et al. 2020 (*Strength Cond J*, DOI 10.1519/ssc.0000000000000574; regional hypertrophy review; abstract not retrieved, not used for any result) is a pointer only | — | — | No |
| Anthropometry / individual response | No study in this dossier addresses it directly; treat as unquantified | Variability is large (see standard deviations in Heaselgrave 2019) | — | No |
| Apparently equivalent exercises | Plotkin et al. 2023, *Front Physiol*, DOI 10.3389/fphys.2023.1279170 (34 untrained participants, 9 wk, hip thrust vs back squat at equated sets: similar gluteal CSA; quadriceps and adductors grew more with squat; hamstrings little or none in both); against it Contreras et al. 2015, *J Appl Biomech*, DOI 10.1123/jab.2014-0301 (13 trained women, hip thrust had greater EMG in gluteus maximus and biceps femoris, not in vastus lateralis) | Greater EMG did not predict greater hypertrophy; Plotkin says so | — | Reason to give no EMG weight |

### 4.4 Case notes (question D)

For each: *what the model credits*, *evidence class*, *judgement*. Credits are those in `docs/exercise-muscle-contributions.md` (basis codes P1, B1, S1, H1 and so on).

| Case | Model credit | Evidence | Judgement |
|---|---|---|---|
| **Squat / press → quadriceps** | 1 (primary) | D: Kubo 2019 (17 men, 10 wk: knee-extensor volume +4.9 % full squat); Plotkin 2023; Bloomquist 2013 (CSA front thigh) | Well supported |
| **Squat → glutes** | primary or high secondary | D: Plotkin 2023 (similar gluteal CSA squat vs hip thrust); Kubo 2019 measured gluteus maximus volume and concluded that full-depth squatting is more effective for the lower-limb muscles "excluding the rectus femoris and hamstring" (the glute-specific figure is in the full text, not read here) | Supported; depth appears to matter |
| **Squat → adductors** | 0.5 (S1) | D: Plotkin (adductor +2.5 cm² for squat vs hip thrust); Kubo | Supported; a half credit probably **under-estimates** for deep squats, but one study each |
| **Squat → hamstrings** | 0 | D: Plotkin (hamstrings little to no growth, both groups); Kubo (not enlarged) | Supported |
| **Deadlift → hamstrings** | 0.5 (H1) | X: no study of this relation found | **Weakest relation**; may be over- or under-estimated; no change without data |
| **Leg curl → hamstrings** | 1 | D: Maeo 2021 (growth; larger when seated) | Supported; variant matters |
| **Bench / dips → triceps** | 0.5 (P1) | I: Pelland scheme; Brandão 2020 not verified | Reasonable approximation; unverified for the exact exercise |
| **Triceps extension variant** | 1 | D: Maeo 2023 (overhead better) | Supported; arm position matters |
| **Row → biceps / elbow flexors** | 0.5 (B1) | D: Mannarino 2021 (row ≈ half a curl, n = 10) | Reasonable; consistent |
| **Pulldown, pull-up → lats** | 1 | I: Gentil 2013 (lat pulldown + bench used as the compound base for the elbow-flexor study); no lat-measured outcome selected | Reasonable approximation; no direct longitudinal evidence selected |
| **Presses → anterior deltoid** | 0 (by design, group not split) | X | **Convention**: the deltoid group does not separate heads, so the anterior head is under-counted on purpose; function labels carry it |
| **Rows / pulls → posterior deltoid** | 0 (same reason) | X | Same convention |
| **Presses → pectoral** | 1 | I: none selected here; plausibility B | Reasonable approximation; direct evidence not selected in this pass |

### 4.5 Muscles: confidence notes without a table of coefficients

Muscle groups for which this pass found direct training-study support for the relation credited: quadriceps, adductors, glutes (squat); hamstrings (leg curl; absence from squat); elbow flexors (row vs curl); triceps (overhead variant). For the pectoral, lats, deltoid parts and the lower back, nothing was selected: they are classed B or X in section 6.

---

## 5. Evaluation of the current coefficients

5.1 **What the coefficients are:** counting conventions of a weekly set tally, valued 0, 0.5, 1 (the validator admits 0.25 and 0.75 but no exercise uses them).

5.2 **0.5 for a dynamic, loaded secondary muscle:** supported *as a scheme* by Pelland (fractional beat total and none). It is a good default; it is not an estimate for any single relation.

5.3 **0 for stabiliser and incidental work:** consistent with the evidence that isometric or incidental involvement is not expected to produce growth; there is no direct trial that sets this value either.

5.4 **Precision versus evidence.** The evidence resolves three levels (substantial, partial, none). A five-level scale would add two levels with no study able to separate them, and the individual variability in the trials (large standard deviations of change, for example in Heaselgrave 2019) is larger than the gap between 0.25 steps. **Conclusion: the current precision is already at the limit of the evidence, not below it.**

5.5 **Known weak points** (carried from the existing document, now with this pass's findings): deadlift → hamstrings 0.5 (X); lower-back asymmetry between deadlift and Romanian deadlift (X); deltoid parts (convention); single-leg squats credit nothing to the adductors although a half credit is plausible (B); trap-bar versus sumo hamstring asymmetry (X). None is resolved by the evidence found.

## 6. Confidence matrix

Classes: D direct longitudinal, I indirect, B biomechanical plausibility, X insufficient.

| Muscle / pattern | Relation credited | Class | Confidence | Note |
|---|---|---|---|---|
| Quadriceps ← squat, leg press | 1 | D | High | Kubo 2019; Plotkin 2023; Bloomquist 2013 |
| Glutes ← squat | per catalog | D | Medium–high | Plotkin; Kubo; depth-dependent |
| Glutes ← hip thrust | per catalog | D | Medium | Plotkin 2023 (untrained, equated sets) |
| Adductors ← squat | 0.5 | D | Medium | single trial pair; direction clear, magnitude not |
| Hamstrings ← squat | 0 | D | Medium–high | no growth in two studies |
| Hamstrings ← leg curl | 1 | D | High | Maeo 2021 |
| Hamstrings ← deadlift | 0.5 | X | **Low** | no study |
| Elbow flexors ← row / pulldown | 0.5 | D (row) / I | Medium | Mannarino 2021 n = 10 |
| Elbow flexors ← curl | 1 | D | High | same |
| Triceps ← presses | 0.5 | I | Low–medium | Pelland scheme; direct study unverified |
| Triceps ← extension | 1 | D | High | Maeo 2023 |
| Pectoral ← presses | 1 | B | Medium | plausible, no study selected |
| Lats ← pulldown, row | 1 | B | Medium | plausible, no study selected |
| Deltoids (heads) ← presses and rows | 0 | X (convention) | n/a | not separable by the group counter |
| Lower back ← deadlift family | 0.5 / 0 | X | **Low** | asymmetry unresolved |
| Calves ← calf raises | 1 | D | Medium–high | Kassiano 2023 (range matters) |

## 7. Uncertainties and limitations

* Coefficients are conventions; the confidence matrix is a judgement of this dossier, not a statistical estimate.
* Samples: mostly young men; the best direct studies are untrained, with ≤ 45 participants and 8–12 weeks.
* Within-subject designs control individual variation but have carry-over concerns (one limb vs the other).
* Regional growth inside a muscle (Pedrosa) and head-level growth (Maeo 2023) are not representable by a group counter.
* Imaging measured: MRI volume, ultrasound thickness, circumference. They are not interchangeable.
* Evidence of the effect of volume is mostly on *direct* work; its extension to fractional credit is the Pelland scheme and nothing more.
* The deadlift row, the lower back and the deltoid parts: unresolved.
* Women, older adults and people with limitations are under-represented.

## 8. Concrete recommendations (for a later decision; nothing here was implemented)

1. **Keep 0 / 0.5 / 1.** Do not adopt 0.25 or 0.75 in the catalog.
2. **Add a confidence label per relation** (high / medium / low / convention) shown on the exercise explanation, taken from the matrix above, instead of a decimal. Cheap, honest, no engine change.
3. **Keep the deltoid parts in the exercise functions**, not in the counter. If the heads are ever counted, treat it as a model change with its own validation.
4. **Mark deadlift → hamstrings and lower-back credits as low confidence** and re-evaluate only when a longitudinal study appears. Do not change the value by taste.
5. **Verify or drop the Brandão 2020 reference** in `docs/exercise-muscle-contributions.md`, and correct the Mannarino year (2021) there.
6. **Prefer, when two variants are otherwise equal, the variant with direct evidence of a length advantage** (overhead triceps extension, seated leg curl): this is exercise *selection*, which needs no new coefficient. (The D-35 pair is not part of this recommendation: it stays inactive by the owner's decision.)
7. **Tell the person plainly** that equivalent sets are a counting convention and that the volume shown is an estimate (the app already does so in the volume explanation).

## 9. Changes that are NOT recommended

* A graded 0.25-step scale: precision beyond what any study can support.
* EMG-derived coefficients: not comparable across muscles (Vigotsky 2018); Plotkin 2023 contradicts the inference from Contreras 2015.
* Weighting a set's credit by RIR: no evidence of a practical difference within the usual range (Refalo 2023, Grgic 2022).
* Weighting a set by muscle length: the length evidence compares variants of the *exercise*; use it to choose the variant.
* Individual anthropometric tuning: no evidence base found.
* Converting the tonnage into stimulus: mechanical tension is not kilograms moved.

## 10. Bibliography (all resolved on Crossref; abstracts read on Europe PMC)

1. Schoenfeld BJ, Ogborn D, Krieger JW. Dose-response relationship between weekly resistance training volume and increases in muscle mass: a systematic review and meta-analysis. *J Sports Sci* 2017. DOI 10.1080/02640414.2016.1210197. Systematic review and meta-regression.
2. Pelland JC, Remmert JF, Robinson ZP, Hinson SR, Zourdos MC. The resistance training dose response: meta-regressions exploring the effects of weekly volume and frequency on muscle hypertrophy and strength gain. *Sports Med* 2026 (online 2025). DOI 10.1007/s40279-025-02344-w. Meta-regression.
3. Baz-Valle E, Balsalobre-Fernández C, Alix-Fages C, Santos-Concejero J. A systematic review of the effects of different resistance training volumes on muscle hypertrophy. *J Hum Kinet* 2022. DOI 10.2478/hukin-2022-0017. Systematic review and meta-analysis.
4. Schoenfeld BJ, Contreras B, Krieger J, Grgic J, Delcastillo K, Belliard R, Alto A. Resistance training volume enhances muscle hypertrophy but not strength in trained men. *Med Sci Sports Exerc* 2019. DOI 10.1249/MSS.0000000000001764. RCT.
5. Heaselgrave SR, Blacker J, Smeuninx B, McKendry J, Breen L. Dose-response relationship of weekly resistance-training volume and frequency on muscular adaptations in trained men. *Int J Sports Physiol Perform* 2019. DOI 10.1123/ijspp.2018-0427. RCT.
6. Currier BS, Mcleod JC, Banfield L, Beyene J, Welton NJ, D'Souza AC, et al. Resistance training prescription for muscle strength and hypertrophy in healthy adults: a systematic review and Bayesian network meta-analysis. *Br J Sports Med* 2023. DOI 10.1136/bjsports-2023-106807.
7. Refalo MC, Helms ER, Trexler ET, Hamilton DL, Fyfe JJ. Influence of resistance training proximity-to-failure on skeletal muscle hypertrophy: a systematic review with meta-analysis. *Sports Med* 2023. DOI 10.1007/s40279-022-01784-y.
8. Grgic J, Schoenfeld BJ, Orazem J, Sabol F. Effects of resistance training performed to repetition failure or non-failure on muscular strength and hypertrophy: a systematic review and meta-analysis. *J Sport Health Sci* 2022. DOI 10.1016/j.jshs.2021.01.007.
9. Robinson ZP, Pelland JC, Remmert JF, Refalo MC, Jukic I, Steele J, Zourdos MC. Exploring the dose-response relationship between estimated resistance training proximity to failure, strength gain, and muscle hypertrophy: a series of meta-regressions. *Sports Med* 2024. DOI 10.1007/s40279-024-02069-2.
10. Schoenfeld BJ, Grgic J, Ogborn D, Krieger JW. Strength and hypertrophy adaptations between low- vs. high-load resistance training: a systematic review and meta-analysis. *J Strength Cond Res* 2017. DOI 10.1519/jsc.0000000000002200.
11. Schoenfeld BJ, Grgic J, Van Every DW, Plotkin DL. Loading recommendations for muscle strength, hypertrophy, and local endurance: a re-examination of the repetition continuum. *Sports* 2021;9:32. DOI 10.3390/sports9020032. Narrative review.
12. Wackerhage H, Schoenfeld BJ, Hamilton DL, Lehti M, Hulmi JJ. Stimuli and sensors that initiate skeletal muscle hypertrophy following resistance exercise. *J Appl Physiol* 2019. DOI 10.1152/japplphysiol.00685.2018. Narrative review.
13. Schoenfeld BJ. The mechanisms of muscle hypertrophy and their application to resistance training. *J Strength Cond Res* 2010. DOI 10.1519/JSC.0b013e3181e840f3. Narrative review.
14. Vigotsky AD, Halperin I, Lehman GJ, Trajano GS, Vieira TM. Interpreting signal amplitudes in surface electromyography studies in sport and rehabilitation sciences. *Front Physiol* 2018. DOI 10.3389/fphys.2017.00985. Methodological review.
15. Kubo K, Ikebukuro T, Yata H. Effects of squat training with different depths on lower limb muscle volumes. *Eur J Appl Physiol* 2019. DOI 10.1007/s00421-019-04181-y. RCT, 17 men, MRI.
16. Plotkin DL, Rodas MA, Vigotsky AD, et al. Hip thrust and back squat training elicit similar gluteus muscle hypertrophy and transfer similarly to the deadlift. *Front Physiol* 2023. DOI 10.3389/fphys.2023.1279170. RCT, 34 untrained, MRI.
17. Contreras B, Vigotsky AD, Schoenfeld BJ, Beardsley C, Cronin J. A comparison of gluteus maximus, biceps femoris, and vastus lateralis electromyographic activity in the back squat and barbell hip thrust exercises. *J Appl Biomech* 2015. DOI 10.1123/jab.2014-0301. Acute EMG, 13 trained women.
18. Bloomquist K, Langberg H, Karlsen S, Madsgaard S, Boesen M, Raastad T. Effect of range of motion in heavy load squatting on muscle and tendon adaptations. *Eur J Appl Physiol* 2013. DOI 10.1007/s00421-013-2642-7. RCT, 17 men.
19. Maeo S, Huang M, Wu Y, Sakurai H, Kusagawa Y, Sugiyama T, Kanehisa H, Isaka T. Greater hamstrings muscle hypertrophy but similar damage protection after training at long versus short muscle lengths. *Med Sci Sports Exerc* 2021. DOI 10.1249/MSS.0000000000002523. Within-subject RCT, MRI.
20. Maeo S, Wu Y, Huang M, Sakurai H, Kusagawa Y, Sugiyama T, Kanehisa H, Isaka T. Triceps brachii hypertrophy is substantially greater after elbow extension training performed in the overhead versus neutral arm position. *Eur J Sport Sci* 2023. DOI 10.1080/17461391.2022.2100279. Within-subject, MRI.
21. Kassiano W, Costa B, Kunevaliki G, Soares D, Zacarias G, Manske I, et al. Greater gastrocnemius muscle hypertrophy after partial range of motion training performed at long muscle lengths. *J Strength Cond Res* 2023. DOI 10.1519/jsc.0000000000004460. RCT, 42 young women.
22. Pedrosa GF, Lima FV, Schoenfeld BJ, Lacerda LT, Simões MG, Pereira MR, Diniz RCR, Chagas MH. Partial range of motion training elicits favorable improvements in muscular adaptations when carried out at long muscle lengths. *Eur J Sport Sci* 2022. DOI 10.1080/17461391.2021.1927199. RCT, 45 untrained women.
23. Wolf M, Androulakis-Korakakis P, Fisher J, Schoenfeld B, Steele J. Partial vs full range of motion resistance training: a systematic review and meta-analysis. *Int J Strength Cond* 2023. DOI 10.47206/ijsc.v3i1.182. **Cited as a pointer; its result is not used.**
24. Zabaleta-Korta A, Fernández-Peña E, Santos-Concejero J. Regional hypertrophy, the inhomogeneous muscle growth: a systematic review. *Strength Cond J* 2020. DOI 10.1519/ssc.0000000000000574. **Cited as a pointer; its result is not used.**
25. Gentil P, Soares SRS, Pereira MC, da Cunha RR, Martorelli SS, Martorelli AS, Bottaro M. Effect of adding single-joint exercises to a multi-joint exercise resistance-training program on strength and hypertrophy in untrained subjects. *Appl Physiol Nutr Metab* 2013. DOI 10.1139/apnm-2012-0176. RCT, 29 untrained men.
26. Barbalho M, Coswig VS, Raiol R, Steele J, Fisher JP, Paoli A, Bianco A, Gentil P. Does the addition of single joint exercises to a resistance training program improve changes in performance and anthropometric measures in untrained men? *Eur J Transl Myol* 2018. DOI 10.4081/ejtm.2018.7827. RCT, 20 untrained men.
27. Mannarino P, Matta T, Lima J, Simão R, Freitas de Salles B. Single-joint exercise results in higher hypertrophy of elbow flexors than multijoint exercise. *J Strength Cond Res* 2021. DOI 10.1519/jsc.0000000000003234. Within-subject, 10 untrained men.
28. Ralston GW, Kilgore L, Wyatt FB, Baker JS. The effect of weekly set volume on strength gain: a meta-analysis. *Sports Med* 2017. DOI 10.1007/s40279-017-0762-7. Used only to note that this is a strength, not hypertrophy, meta-analysis and is not a source for the hypertrophy claims above.

Author lists were taken from Crossref; "et al." abbreviates the remainder. The DOI is the authority.

## Appendix: Notes on D-35 (not published, not activated)

The two D-35 exercises (the pullover and the seated dumbbell overhead triceps extension) stay inactive by the owner's decision. Recommendation 6 and the Maeo 2023 result are the only places this dossier touches them: a long-length triceps variant has direct evidence for its *cable* form (Maeo 2023); that is not evidence for the dumbbell version. No credit and no hash was changed.
