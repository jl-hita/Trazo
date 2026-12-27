# F5.13 - Body position and joint set-up of exercises (INC-130)

Status: research and a decision. **No attribute was added to the catalog**, no coefficient, priority, rule, configuration or engine version changed, nothing was published, activated or deployed. The pullover stays inactive and without a selection cell; `KeepsDirectRearWork` is not used; the F5.7 candidate stays inert.

## 1. In plain words

INC-130 said the catalog cannot tell a lying leg curl from a seated one, nor a calf raise with the knee straight from one with the knee bent, and that a new attribute might be needed. Looking at the catalog, the premise is out of date: **both contrasts are already in the catalog, as separate exercises with their own name, instructions, equipment and candidate cell.** `leg-curl` is the *Lying Leg Curl* ("Curl de Piernas Tumbado"), `seated-leg-curl` the seated one, and the candidate cells already rank them in the order the trials found (seated `High`, lying `Medium`). The seated calf raises are `Medium` and the knee-extended ones `High`.

What is true is smaller: the *descriptive* judgement used by the evaluation reports (not the product) calls the lying and the seated curl "very close variants", because it reads only pattern, mechanic, primary muscles and stated functions. That label changes no selection. A new catalog attribute would only correct a label in a test report, so none is added.

## 2. Evidence

| Contrast | Source | Kind | What it says |
|---|---|---|---|
| Leg curl, hip position | Maeo et al., *Med Sci Sports Exerc* 2021;53:825-837 (abstract read, not the full text) | Direct: 12-week, within-person, 20 adults | Seated (hip flexed, hamstrings long) grew the whole hamstrings more than prone (about 14 % against 9 %); the prone curl also grew them. The advantage was in the biarticular muscles, not the monoarticular one. |
| Calf raise, knee position | Kinoshita et al., *Front Physiol* 2023;14:1272106 (abstract read, not the full text) | Direct: 12-week, within-person, 14 untrained adults | Standing grew the gastrocnemius more than seated (lateral 12.4 % against 1.7 %, medial 9.2 % against 0.6 %); soleus similar (2.1 % against 2.9 %). The authors attribute it to muscle length. |

Both are single small trials in untrained people. Surface EMG is not used as a basis (Vigotsky et al. 2022, already cited in the candidate data). Reading both as "position matters" is an inference; reading them as "the longer-length position is better for every muscle" is not supported (the soleus did not differ).

## 3. Survey of the catalog

The descriptive judgement labels 357 pairs of the 153 active exercises as very close variants. Of them, 207 differ in a position word of their name; 142 already have different cells and 65 have the same cell. The 65 were read one by one (`pares-variante-muy-cercana.txt`):

| Finding | Class |
|---|---|
| Lying/seated leg curl (hip position) | 2 Already represented (identity and cell). The descriptive label is coarse. |
| Knee-extended/knee-flexed calf raise | 2 Already represented. The judgement already calls these pairs partial overlap because the functions are not stated. |
| Lateral/front raise | 2 Already represented (the lateral raises carry the lateral-deltoid emphasis). |
| One-leg/two-leg variants (glute bridge, calf raise) | 2 Already represented (`IsUnilateral`). |
| Triceps overhead/neutral | 2 Already represented (separate exercises, `LONG-TRI` cell). |
| Flat/incline bench and press variants (same cell, `High`) | 3 Not important enough for the product: a portion of the chest, and no decision of the product depends on the chest portion (the same reason as INC-131 for the deltoid). The trials I know are mostly EMG, which is not used. A search was not made. |
| Supported/unsupported rows, seated/standing presses, front/hack squat/leg press | 3 Support and stability change the demand, not the target function the product counts. |
| Knee push-up/incline push-up | 3 A regression ladder, not a different function. |
| Lying/standing hip abduction | 4 Not grounded: the cells are `NotEvaluated` and no trial was found. |
| Nordic curl at the same cell (`Medium`) as the lying curl | 4 Not grounded with the evidence available: a different mechanism, held by an inference. |
| Position of the fixed machine, bench angle, grip width, torso angle in the rows | 4 Not grounded for hypertrophy with the evidence available. |

Class 1 (relevant difference not represented): **none that a decision of the product uses.**

## 4. Design options

| Option | Information | Consumer | Unknown value | Verdict |
|---|---|---|---|---|
| A. No attribute | none new; position stays in the exercise identity and its cell | existing | n/a | **Chosen** |
| B. One general body-position attribute | a closed list (lying, seated, standing...) | would only relabel the descriptive judgement | a value `unknown` | Rejected: it mixes different things (hip position of a curl, knee position of a calf raise, back support of a row) and has no consumer in selection |
| C. Specific joint attributes (hip angle, knee angle, shoulder angle) | one per joint | same | `unknown` | Rejected: needs a source for every exercise; only two contrasts have one; D-33 already refuses resistance profile, range and muscle length without source and consumer, and these attributes are muscle length by another name |
| D. A structured variant or initial position | a variant key per family | same | `unknown` | Rejected: reproduces what the separate exercises already are |

The consumer test is the one that decides. The two product consumers are: the candidate rule (already ranks per exercise) and the exchange of exercises (it ranks by pattern, shared muscles and priority; the seated curl, priority 66, already goes before the lying one, 58). The only thing that would read a new attribute is the redundancy label of the evaluation reports.

## 5. What it would change (descriptive only)

With a test-only table of positions for the two contrasts (never read by `src`; guarded by a test), on the 134 scenarios of the F5.9 battery walked through four chained blocks (402 steps):

* 13 pairs have a known, different position; 1 is judged a very close variant today (lying/seated curl); the 12 calf pairs are already partial overlap.
* In 207 steps an accessory is replaced by one of a position-different pair (mostly the calf rotation); in 72 of them the pair is the curl pair, which today counts as a repetition of a very close variant.
* Nothing is selected differently: the table is not an input of the generator. It would turn 72 steps from "very close" to "different variant" in a report. That is a change of label, not of behavior, and it is not claimed as a physiological improvement.

Report `efecto-etiqueta-posicion.txt`, SHA-256 `aa6a95edd0aee52d44a6c180ed4eff28dbc81afd4e195bd14bbe380bc8dae426`, identical in two separate processes (hash of the text as written on Windows).

## 6. Decisions

* INC-130 is resolved as: premise corrected, no attribute justified. It reopens if a consumer appears (for example a rule that prefers a variant with a different position as the second exercise of a muscle in a week) together with a source for the exercises it would cover.
* Left to the owner, not done: upgrading the basis of the seated-calf cell from indirect to direct, now that a direct trial of knee position exists (a change to the candidate set and to its hash); and refining the descriptive judgement to read the cell tier.

## 7. Limits

Both trials were read at abstract level. The survey is by name and by cell, so a difference that is in neither is not seen. No search was made for chest-angle or hip-abduction trials. Translations of the two D-35 exercises still await native review.

## 8. Maintenance

`PositionSurveyTests` pins that the lying curl is named lying, that the seated curl is ranked above it and the knee-extended calf raise above the knee-flexed ones, and that no file under `src` reads the evaluation's position table. If a rule starts to need position, add the attribute then, with a closed list, `unknown` as an explicit value, a validator and a source.
