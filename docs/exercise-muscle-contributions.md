# Muscle contributions and repetition ranges of the exercise catalog

Why each exercise of `Seeds/exercise-catalog.json` counts what it counts, and where its hypertrophy repetitions start. The table at
the end is checked against the seed by `ExerciseSeedAuditTests`: a change to one needs the same change to the other.

## What the coefficients are

`muscleContributions` says how much **one working set** counts toward the **weekly effective volume** of each muscle the exercise
lists. They are counting conventions. They are **not** percentages of activation, EMG amplitude or growth, and no source gives a
value per exercise.

| Value | Meaning |
|---|---|
| 1 | Primary muscle: a direct set |
| 0.5 | Secondary muscle with a dynamic, loaded contribution: an indirect set |
| 0 | Listed because it takes part, but not counted: stabiliser, isometric or incidental work, or no reason to expect growth |
| 0.25, 0.75 | Admitted by the validator for later reviews; **not used** by this catalog, because nothing found justifies telling them apart |

Rules:

- A primary muscle always counts 1 (except cardio, which counts nothing: it is not hypertrophy volume).
- A secondary muscle counts less than 1. When the evidence cannot separate two levels, the lower one is used.
- Warm-up (approach) sets never count.
- An exercise nobody has graded (custom or imported) counts 1 for its primary muscles and 0.5 for those in
  `effectiveSecondaryMuscles`. Prescriptions stored before the coefficients are read the same way.

## Evidence and its limits

| Question | Source | What it supports | What it does not |
|---|---|---|---|
| Should indirect sets count, and how much? | Pelland, Remmert, Robinson, Hinson, Zourdos, *Sports Med* 2026, DOI 10.1007/s40279-025-02344-w | Counting indirect sets as half ("fractional") fitted hypertrophy and strength better than counting them whole or not at all | 0.5 is one of three schemes compared, not an estimated coefficient; it says nothing about a particular exercise; mostly young adults |
| Squats and hamstrings, adductors | Kubo et al. 2019, *Eur J Appl Physiol*, DOI 10.1007/s00421-019-04181-y; Plotkin et al. 2023, *Front Physiol*, DOI 10.3389/fphys.2023.1279170 | Squat training did not enlarge the hamstrings; adductors and glutes grew | Untrained people, barbell squats; applying it to light variants is an extrapolation |
| Elbow flexors in rows versus curls | Mannarino et al. 2019, *J Strength Cond Res* (rows gave about half the growth of curls) | A pull counts for the biceps, less than a curl | Ten untrained men, one comparison |
| Triceps in presses | Brandão et al. 2020, *J Strength Cond Res* | Presses and extensions are not interchangeable for the triceps | Regional results differ between heads; one muscle group here |
| Per-session dose | Remmert et al. 2025 (SportRxiv **preprint**): returns become hard to detect near 11 fractional sets | The engine's limit of 12 effective sets per muscle and session is of that order | A preprint; not a physiological ceiling |

Sources were read from abstracts and search extracts, not from every full text. No EMG study was used to set a value.

Known weak points, to review first:

1. **Deadlifts** (hamstrings and lower back 0.5): no study found that measures hamstring growth from the conventional deadlift.
2. **Deltoids**: the set count of the group does not separate its parts, so presses and rows count 0 for it. That under-counts
   the front and rear delts on purpose; which part is trained is stated by the functions below, without adding sets.
4. **Lower back**: deadlifts and the rack pull count 0.5 while Romanian deadlifts and good mornings count 0, although their
   isometric demand is at least similar. No evidence found to decide which side is right; left for professional review.
5. **Trap-bar versus sumo deadlift**: the trap bar counts 0.5 for the hamstrings and the sumo deadlift 0. No training study of
   either; left as it was.
3. **Single-leg squats** count nothing for the adductors, though they probably train them.
4. **Isometric exercises** (planks, carries) are counted in "repetitions" by convention.

## Basis codes

- **P0** — Principal: el músculo es el motor del movimiento (serie directa).
- **P1** — Press horizontal/inclinado: la extensión de codo es dinámica y con carga; el tríceps crece menos que con extensiones directas. El deltoides queda en 0: el grupo «Deltoids» no separa porción anterior de lateral y posterior, y contarlo ocultaría el trabajo que estas dos necesitan.
- **P2** — Press vertical: extensión de codo dinámica. Trapecio y serrato, sin evidencia de crecimiento contable: 0.
- **B1** — Tirón: flexión de codo dinámica y con carga. Con la evidencia disponible no se distingue entre variantes de agarre. Deltoides posterior en 0 por la misma razón de grupo que en los presses.
- **B2** — Remo ancho: la espalda alta es el objetivo; dorsal y flexores del codo participan de forma dinámica.
- **R1** — Aperturas inversas: la retracción escapular mueve carga junto al deltoides posterior.
- **S1** — Sentadilla y prensa bilaterales: los aductores crecen con la sentadilla (Kubo 2019; Plotkin 2023) y la prensa. Para variantes ligeras es una extrapolación. Isquiotibiales en 0: no crecen con la sentadilla (Kubo 2019; Plotkin 2023).
- **H1** — Peso muerto: la rodilla se extiende mientras la cadera se extiende, así que el isquiotibial cambia poco de longitud; sin estudios que midan su crecimiento con este levantamiento, medio punto. Lumbares (solo en barra): trabajo isométrico intenso, medio punto. Es la asignación más incierta del catálogo.
- **H2** — Rack pull: recorrido corto de cadera; espalda alta y lumbares sostienen la carga casi en isométrico. Isquiotibiales en 0.
- **C1** — Paseo del granjero: sostén isométrico del trapecio.
- **Z** — Cardio: no cuenta series de hipertrofia.

## Repetition ranges

`hypertrophyPreferredRepRange` is where a hypertrophy prescription starts; `hypertrophyAllowedRepRange` is the wider range the
engine keeps it in. Both are **programming preferences**, not demonstrated optima.

- Load across a wide span produces similar hypertrophy when sets are taken close to failure (Schoenfeld et al. 2017, DOI
  10.1519/JSC.0000000000002200; Lopez et al. 2021, DOI 10.1249/MSS.0000000000002585; Schoenfeld et al. 2021, DOI
  10.3390/sports9020032). Very light loads (about 20 % of the one-repetition maximum) did worse (Lasevicius et al. 2018), and
  strength favours heavy loads.
- No evidence found supports different ranges **by muscle**. The one muscle-specific test found (calves: soleus and
  gastrocnemius, Schoenfeld et al. 2020, DOI 10.14814/phy2.14427) saw no difference between heavy and light loads. The ranges
  here therefore follow the **exercise**: stability, technical and systemic cost, how easily it is loaded and progressed, and
  whether breathing or balance would end a long set before the muscle does.
- Proximity to failure is a separate variable (target RIR). Estimates of repetitions in reserve get worse as sets get longer
  (Halperin et al., meta-analysis; Russo et al. 2025 review), one more reason for the upper limits.

How the engine uses them:

| Goal | Range |
|---|---|
| Hypertrophy | Preferred. A beginner starts no lower than 8 repetitions, inside the allowed range |
| General fitness | The goal's range, cut to what the exercise allows |
| Strength | Its own ranges (main lift 3-6 or 4-6, others 5-8, accessories 8-15): the catalog's hypertrophy ranges do not bind it |
| No ranges stated | The ranges used before the catalog had them (8-12 compounds, 10-15 accessories, 12-20 small isolation) |
| Written by a person (manual plans, edits, added exercises with a range) | Always theirs; the catalog never replaces it |
| Swap in a generated hypertrophy plan | Kept if the replacement allows it, otherwise the replacement's preferred range |

The engine does not yet move an exercise inside its allowed range from performance or fatigue: no rule for doing so had enough
reason behind it.

- **G1** (6-10, allowed 5-15) — Compuesto pesado con carga axial o técnica exigente: la fatiga sistémica y la pérdida de técnica pesan más en series largas.
- **G2** (6-12, allowed 5-20) — Compuesto estable que admite carga y series algo más largas.
- **G3** (8-15, allowed 6-25) — Pierna en máquina guiada: sin límite de equilibrio; muy por encima de 25 manda la fatiga cardiorrespiratoria.
- **G4** (8-15, allowed 6-20) — Pierna con peso libre ligero o a una pierna: equilibrio, agarre y respiración limitan las series muy largas.
- **G5** (5-10, allowed 4-15) — Peso corporal exigente o lastrado: la carga mínima ya es alta y las repeticiones posibles son pocas.
- **G6** (3-8, allowed 3-12) — Solo fase negativa: pocas repeticiones lentas y controladas.
- **G7** (6-12, allowed 5-20) — Tirón asistido: la ayuda se ajusta como una carga.
- **G8** (8-20, allowed 6-30) — Peso corporal ligero: la carga no se elige, así que manda la capacidad de la persona.
- **G9** (6-15, allowed 5-25) — Peso corporal intermedio.
- **G10** (8-15, allowed 6-25) — Curl femoral con inestabilidad.
- **G11** (10-20, allowed 8-30) — Banda elástica: la resistencia es baja al inicio del recorrido y difícil de cuantificar.
- **G12** (8-15, allowed 6-30) — Aislamiento estable: poca fatiga general y progresión sencilla en un rango amplio.
- **G13** (8-15, allowed 6-20) — Aislamiento con la articulación muy cargada en estiramiento: se evitan los extremos por comodidad articular (criterio de producto).
- **G14** (10-20, allowed 8-30) — Aislamiento pequeño con brazo de palanca largo: las cargas altas degradan la técnica.
- **G15** (12-20, allowed 10-30) — Rotadores externos: músculo pequeño; cargas ligeras.
- **G16** (8-15, allowed 6-25) — Encogimientos: recorrido corto con mucha carga.
- **G17** (8-20, allowed 6-30) — Gemelos: sin diferencias de hipertrofia entre cargas altas y bajas (Schoenfeld 2020).
- **G18** (8-20, allowed 6-30) — Zona media: valores amplios y conservadores; en las planchas y el paseo del granjero la «repetición» es una convención.
- **G19** (6-15, allowed 5-20) — Zona media exigente.
- **G20** (4-10, allowed 3-15) — Zona media avanzada.
- **G21** (10-20, allowed 6-30) — Cardio: solo por completar el catálogo; el generador no lo programa como fuerza.

## Functions

The set count of a muscle group does not say which part or action of it was trained. `muscleFunctions` answers that for three groups,
as a yes/no question of coverage: **it has no coefficient and never adds sets** to the group.

| Function | Group | Direct | Partial | Level of evidence |
|---|---|---|---|---|
| AnteriorDeltoid | Deltoids | Overhead presses, front raises | Horizontal and inclined presses, dips, push-ups | Bench press training enlarged the anterior deltoid, less than the pectoral (Lanza et al. 2024, *J Bodyw Mov Ther*, DOI 10.1016/j.jbmt.2024.07.054; MRI, 24 untrained men). The other presses are an extrapolation; "direct" for overhead presses is biomechanics |
| LateralDeltoid | Deltoids | Lateral raises | Overhead presses | Lateral raise training enlarged it (Larsen et al. 2025, DOI 10.3389/fphys.2025.1611468; no control group). The bench press did **not** (Lanza 2024). "Partial" for overhead presses is an inference: no training study found |
| PosteriorDeltoid | Deltoids | Reverse flies, face pull, band pull-apart | Horizontal rows | **Biomechanics only.** No training study found measuring it for rows or flies |
| GluteHipExtension | Glutes | Squats, hinges, bridges, thrusts, single-leg work | — | Squats and hip thrusts grew the gluteus maximus similarly (Plotkin et al. 2023); deep squats grew it (Kubo et al. 2019). Other members of the families are an extrapolation |
| HipAbduction | Abductors | Hip abductions | — | Anatomy. Kept apart so that abductions are not read as hip extension |
| HamstringHipExtension | Hamstrings | Romanian deadlift, good morning | Deadlift, deficit deadlift, trap-bar deadlift | Stiff-leg and Romanian deadlifts and 45° hip extensions enlarge hamstrings (Bourne et al. 2017, DOI 10.1136/bjsports-2016-096130; Morin et al. 2025, DOI 10.1152/japplphysiol.00237.2025). No study found for deadlifts that also extend the knee, so they stay partial; the good morning is an inference |
| KneeFlexion | Hamstrings | Leg curls, Nordic curl | — | Trains the short head of the biceps femoris too, which hip extension cannot (anatomy) |

Squats and hip thrusts grow little or no hamstring (Kubo 2019; Plotkin 2023) and state no hamstring function. Stabilising and
incidental work states none. Vertical pulls, chest flies and straight-arm work state no deltoid function: nothing found justifies it.

How coverage is read (`TrainingMuscleFunctions.Cover`): direct and partial sets are reported apart and never added together. A function
with only partial sets is not covered. An exercise nobody has graded (custom or imported) is **not assessed**, which is not the same as
missing. The plan's quality report carries it; no plan is generated differently because of it yet.

Sources were read from abstracts, not full texts.

| Exercise | Direct | Partial |
|---|---|---|
| arnold-press | AnteriorDeltoid | LateralDeltoid |
| ball-leg-curl | KneeFlexion | — |
| sliding-leg-curl | KneeFlexion | — |
| band-pull-apart | PosteriorDeltoid | — |
| band-row | — | PosteriorDeltoid |
| band-shoulder-press | AnteriorDeltoid | LateralDeltoid |
| banded-standing-curl | KneeFlexion | — |
| barbell-bulgarian-split-squat | GluteHipExtension | — |
| barbell-glute-bridge | GluteHipExtension | — |
| barbell-row | — | PosteriorDeltoid |
| bench-press | — | AnteriorDeltoid |
| bent-knee-inverted-row | — | PosteriorDeltoid |
| bodyweight-reverse-lunge | GluteHipExtension | — |
| bodyweight-squat | GluteHipExtension | — |
| bulgarian-split-squat | GluteHipExtension | — |
| cable-front-raise | AnteriorDeltoid | — |
| band-lateral-raise | LateralDeltoid | — |
| cable-lateral-raise | LateralDeltoid | — |
| cable-reverse-fly | PosteriorDeltoid | — |
| chest-press-machine | — | AnteriorDeltoid |
| chest-supported-db-row | — | PosteriorDeltoid |
| chest-supported-kettlebell-row | — | PosteriorDeltoid |
| chest-supported-machine-row | — | PosteriorDeltoid |
| chest-supported-t-bar-row | — | PosteriorDeltoid |
| close-grip-bench-press | — | AnteriorDeltoid |
| db-bench-press | — | AnteriorDeltoid |
| db-squat | GluteHipExtension | — |
| deadlift | GluteHipExtension | HamstringHipExtension |
| deficit-deadlift | GluteHipExtension | HamstringHipExtension |
| dumbbell-bent-over-row | — | PosteriorDeltoid |
| dumbbell-front-raise | AnteriorDeltoid | — |
| dumbbell-reverse-fly | PosteriorDeltoid | — |
| dumbbell-romanian-deadlift | GluteHipExtension, HamstringHipExtension | — |
| dumbbell-shoulder-press | AnteriorDeltoid | LateralDeltoid |
| elevated-pike-push-up | AnteriorDeltoid | LateralDeltoid |
| face-pull | PosteriorDeltoid | — |
| front-squat | GluteHipExtension | — |
| glute-bridge | GluteHipExtension | — |
| goblet-squat | GluteHipExtension | — |
| good-morning | GluteHipExtension, HamstringHipExtension | — |
| hack-squat | GluteHipExtension | — |
| handstand-push-up | AnteriorDeltoid | LateralDeltoid |
| hex-bar-deadlift | GluteHipExtension | HamstringHipExtension |
| hip-abduction | HipAbduction | — |
| hip-thrust | GluteHipExtension | — |
| horizontal-leg-press | GluteHipExtension | — |
| incline-bench-press | — | AnteriorDeltoid |
| incline-db-press | — | AnteriorDeltoid |
| incline-push-ups | — | AnteriorDeltoid |
| inverted-row | — | PosteriorDeltoid |
| knee-push-ups | — | AnteriorDeltoid |
| kneeling-cable-row | — | PosteriorDeltoid |
| lateral-raise | LateralDeltoid | — |
| leg-curl | KneeFlexion | — |
| leg-press | GluteHipExtension | — |
| machine-reverse-fly | PosteriorDeltoid | — |
| machine-shoulder-press | AnteriorDeltoid | LateralDeltoid |
| nordic-hamstring-curl | KneeFlexion | — |
| ohp | AnteriorDeltoid | LateralDeltoid |
| one-arm-seated-cable-row | — | PosteriorDeltoid |
| parallel-bar-dips | — | AnteriorDeltoid |
| pause-squat | GluteHipExtension | — |
| paused-bench-press | — | AnteriorDeltoid |
| pendlay-row | — | PosteriorDeltoid |
| pike-push-up | AnteriorDeltoid | LateralDeltoid |
| pistol-squat | GluteHipExtension | — |
| plate-loaded-glute-drive | GluteHipExtension | — |
| push-press | AnteriorDeltoid | LateralDeltoid |
| push-up | — | AnteriorDeltoid |
| rack-pull | GluteHipExtension | — |
| reverse-lunge | GluteHipExtension | — |
| romanian-deadlift | GluteHipExtension, HamstringHipExtension | — |
| seated-barbell-overhead-press | AnteriorDeltoid | LateralDeltoid |
| seated-cable-row | — | PosteriorDeltoid |
| seated-dumbbell-lateral-raise | LateralDeltoid | — |
| seated-leg-curl | KneeFlexion | — |
| side-lying-hip-abduction | HipAbduction | — |
| single-arm-db-row | — | PosteriorDeltoid |
| single-arm-plate-loaded-lateral-raise | LateralDeltoid | — |
| single-leg-glute-bridge | GluteHipExtension | — |
| smith-machine-bench-press | — | AnteriorDeltoid |
| smith-machine-incline-bench-press | — | AnteriorDeltoid |
| smith-machine-squat | GluteHipExtension | — |
| squat | GluteHipExtension | — |
| standing-hip-abduction | HipAbduction | — |
| step-ups | GluteHipExtension | — |
| sumo-deadlift | GluteHipExtension | — |
| t-bar-row | — | PosteriorDeltoid |
| trx-hamstring-curl | KneeFlexion | — |
| walking-lunge | GluteHipExtension | — |
| weighted-dip | — | AnteriorDeltoid |
| wide-grip-seated-cable-row | — | PosteriorDeltoid |
| z-press | AnteriorDeltoid | LateralDeltoid |
| zercher-squat | GluteHipExtension | — |

## Catalog

| Exercise | 1.0 | 0.5 | 0 (listed, not counted) | Basis | Preferred | Allowed | Range class |
|---|---|---|---|---|---|---|---|
| ab-wheel-rollout | Abdominals | — | Deltoids, Lats, Obliques, Serratus | P0 | 6-15 | 5-20 | G19 |
| arnold-press | Deltoids | Triceps | UpperBack | P0 P2 | 6-12 | 5-20 | G2 |
| assisted-pull-ups | Lats | Biceps | Forearms, Deltoids, UpperBack | P0 B1 | 6-12 | 5-20 | G7 |
| ball-leg-curl | Hamstrings | — | Calves, Glutes | P0 | 8-15 | 6-25 | G10 |
| banded-standing-curl | Hamstrings | — | Calves | P0 | 10-20 | 8-30 | G11 |
| band-straight-arm-pulldown | Lats | — | Deltoids, Triceps | P0 | 10-20 | 8-30 | G14 |
| band-lateral-raise | Deltoids | — | — | P0 | 10-20 | 8-30 | G14 |
| band-lat-pulldown | Lats | Biceps | UpperBack | P0 B1 | 10-20 | 8-30 | G11 |
| band-pull-apart | UpperBack, Deltoids | — | RotatorCuff | P0 | 10-20 | 8-30 | G11 |
| band-row | UpperBack, Lats | Biceps | Deltoids | P0 B1 | 10-20 | 8-30 | G11 |
| band-shoulder-press | Deltoids | Triceps | UpperBack | P0 P2 | 10-20 | 8-30 | G11 |
| barbell-bulgarian-split-squat | Glutes, Quadriceps | — | Hamstrings | P0 | 6-10 | 5-15 | G1 |
| barbell-curl | Biceps | — | Forearms | P0 | 8-15 | 6-20 | G13 |
| barbell-glute-bridge | Glutes | — | Hamstrings | P0 | 6-12 | 5-20 | G2 |
| barbell-row | Lats, UpperBack | Biceps | Deltoids, ErectorSpinae | P0 B1 | 6-10 | 5-15 | G1 |
| barbell-standing-calf-raise | Calves | — | — | P0 | 8-20 | 6-30 | G17 |
| bench-press | Chest | Triceps | Deltoids | P0 P1 | 6-12 | 5-20 | G2 |
| bent-knee-inverted-row | Lats, UpperBack | Biceps | Deltoids | P0 B1 | 8-20 | 6-30 | G8 |
| bodyweight-calf-raise | Calves | — | — | P0 | 8-20 | 6-30 | G8 |
| bodyweight-reverse-lunge | Glutes, Quadriceps | — | Hamstrings | P0 | 8-20 | 6-30 | G8 |
| bodyweight-squat | Glutes, Quadriceps | Adductors | Hamstrings, ErectorSpinae | P0 S1 | 8-20 | 6-30 | G8 |
| bulgarian-split-squat | Glutes, Quadriceps | — | Hamstrings | P0 | 8-15 | 6-20 | G4 |
| cable-crunch | Abdominals | — | Obliques | P0 | 8-20 | 6-30 | G18 |
| cable-curl | Biceps | — | — | P0 | 8-15 | 6-30 | G12 |
| cable-external-rotation | RotatorCuff | — | Deltoids | P0 | 12-20 | 10-30 | G15 |
| cable-fly | Chest | — | Deltoids | P0 | 8-15 | 6-30 | G12 |
| cable-front-raise | Deltoids | — | — | P0 | 10-20 | 8-30 | G14 |
| cable-lateral-raise | Deltoids | — | UpperBack | P0 | 10-20 | 8-30 | G14 |
| cable-overhead-tricep-extension | Triceps | — | Deltoids | P0 | 8-15 | 6-20 | G13 |
| cable-pallof-press | Obliques, Abdominals | — | Deltoids, ErectorSpinae, Glutes | P0 | 8-20 | 6-30 | G18 |
| cable-reverse-fly | Deltoids | UpperBack | — | P0 R1 | 10-20 | 8-30 | G14 |
| captains-chair-knee-raise | HipFlexors, Abdominals | — | Obliques | P0 | 8-20 | 6-30 | G18 |
| chest-press-machine | Chest | Triceps | Deltoids | P0 P1 | 6-12 | 5-20 | G2 |
| chest-supported-db-row | Lats, UpperBack | Biceps | Deltoids | P0 B1 | 6-12 | 5-20 | G2 |
| chest-supported-kettlebell-row | Lats, UpperBack | Biceps | Deltoids | P0 B1 | 6-12 | 5-20 | G2 |
| chest-supported-machine-row | Lats, UpperBack | Biceps | Deltoids | P0 B1 | 6-12 | 5-20 | G2 |
| chest-supported-t-bar-row | Lats, UpperBack | Biceps | Deltoids | P0 B1 | 6-12 | 5-20 | G2 |
| chin-ups | Lats | Biceps | UpperBack | P0 B1 | 5-10 | 4-15 | G5 |
| close-grip-bench-press | Triceps, Chest | — | Deltoids | P0 | 6-12 | 5-20 | G2 |
| db-bench-press | Chest | Triceps | Deltoids | P0 P1 | 6-12 | 5-20 | G2 |
| db-fly | Chest | — | Deltoids | P0 | 8-15 | 6-20 | G13 |
| db-squat | Glutes, Quadriceps | Adductors | Hamstrings | P0 S1 | 8-15 | 6-20 | G4 |
| dead-bug | Abdominals | — | HipFlexors | P0 | 8-20 | 6-30 | G18 |
| deadlift | Glutes | ErectorSpinae, Hamstrings | Quadriceps, UpperBack | P0 H1 | 6-10 | 5-15 | G1 |
| deficit-deadlift | Glutes | ErectorSpinae, Hamstrings | Quadriceps, UpperBack | P0 H1 | 6-10 | 5-15 | G1 |
| dragon-flag | Abdominals | — | Obliques, HipFlexors, Lats | P0 | 4-10 | 3-15 | G20 |
| dumbbell-bent-over-row | Lats, UpperBack | Biceps | Deltoids | P0 B1 | 6-12 | 5-20 | G2 |
| dumbbell-curl | Biceps | — | Forearms | P0 | 8-15 | 6-30 | G12 |
| dumbbell-farmers-walk | Forearms | UpperBack | Glutes, Obliques, Quadriceps, Abdominals | P0 C1 | 8-20 | 6-30 | G18 |
| dumbbell-front-raise | Deltoids | — | — | P0 | 10-20 | 8-30 | G14 |
| dumbbell-pullover | Lats | — | Chest, Triceps | P0 | 10-20 | 8-30 | G14 |
| dumbbell-reverse-fly | Deltoids | UpperBack | — | P0 R1 | 10-20 | 8-30 | G14 |
| dumbbell-romanian-deadlift | Glutes, Hamstrings | — | ErectorSpinae, Forearms | P0 | 6-12 | 5-20 | G2 |
| dumbbell-shoulder-press | Deltoids | Triceps | UpperBack | P0 P2 | 6-12 | 5-20 | G2 |
| dumbbell-shrug | UpperBack | — | Forearms | P0 | 8-15 | 6-25 | G16 |
| dumbbell-single-leg-calf-raise | Calves | — | — | P0 | 8-20 | 6-30 | G17 |
| elevated-pike-push-up | Deltoids | Triceps | UpperBack | P0 P2 | 6-15 | 5-25 | G9 |
| face-pull | Deltoids, UpperBack | — | — | P0 | 10-20 | 8-30 | G14 |
| front-squat | Glutes, Quadriceps | Adductors | ErectorSpinae, Hamstrings | P0 S1 | 6-10 | 5-15 | G1 |
| glute-bridge | Glutes | — | Hamstrings | P0 | 8-20 | 6-30 | G8 |
| goblet-squat | Glutes, Quadriceps | Adductors | Hamstrings | P0 S1 | 8-15 | 6-20 | G4 |
| good-morning | Glutes, Hamstrings | — | ErectorSpinae | P0 | 6-10 | 5-15 | G1 |
| hack-squat | Glutes, Quadriceps | Adductors | Calves, Hamstrings | P0 S1 | 8-15 | 6-25 | G3 |
| hammer-curl | Biceps | — | Forearms | P0 | 8-15 | 6-30 | G12 |
| handstand-push-up | Deltoids | Triceps | UpperBack | P0 P2 | 5-10 | 4-15 | G5 |
| hanging-knee-raise | HipFlexors, Abdominals | — | Forearms, Obliques | P0 | 8-20 | 6-30 | G18 |
| hanging-leg-raise | HipFlexors, Abdominals | — | Forearms, Obliques | P0 | 6-15 | 5-20 | G19 |
| hex-bar-deadlift | Glutes, Quadriceps | Hamstrings | ErectorSpinae, Forearms, UpperBack | P0 H1 | 6-10 | 5-15 | G1 |
| hip-abduction | Glutes, Abductors | — | — | P0 | 8-15 | 6-30 | G12 |
| hip-adduction | Adductors | — | — | P0 | 8-15 | 6-30 | G12 |
| hip-thrust | Glutes | — | Hamstrings | P0 | 6-12 | 5-20 | G2 |
| horizontal-leg-press | Glutes, Quadriceps | Adductors | Hamstrings | P0 S1 | 8-15 | 6-25 | G3 |
| incline-bench-press | Chest | Triceps | Deltoids | P0 P1 | 6-12 | 5-20 | G2 |
| incline-bench-y-raise | UpperBack | — | Deltoids | P0 | 10-20 | 8-30 | G14 |
| incline-db-curl | Biceps | — | — | P0 | 8-15 | 6-30 | G12 |
| incline-db-press | Chest | Triceps | Deltoids | P0 P1 | 6-12 | 5-20 | G2 |
| incline-push-ups | Chest | Triceps | Deltoids | P0 P1 | 8-20 | 6-30 | G8 |
| inverted-row | Lats, UpperBack | Biceps | Deltoids, Abdominals | P0 B1 | 8-20 | 6-30 | G8 |
| kettlebell-tibialis-raise | TibialisAnterior | — | — | P0 | 10-20 | 8-30 | G14 |
| kneeling-cable-row | Lats, UpperBack | Biceps | Deltoids | P0 B1 | 6-12 | 5-20 | G2 |
| knee-push-ups | Chest | Triceps | Deltoids, Abdominals | P0 P1 | 8-20 | 6-30 | G8 |
| lateral-raise | Deltoids | — | — | P0 | 10-20 | 8-30 | G14 |
| lat-pulldown | Lats | Biceps | Deltoids, UpperBack | P0 B1 | 6-12 | 5-20 | G2 |
| leg-curl | Hamstrings | — | Calves | P0 | 8-15 | 6-30 | G12 |
| leg-extension | Quadriceps | — | — | P0 | 8-15 | 6-30 | G12 |
| leg-press | Glutes, Quadriceps | Adductors | Hamstrings | P0 S1 | 8-15 | 6-25 | G3 |
| leg-press-calf-raise | Calves | — | — | P0 | 8-20 | 6-30 | G17 |
| lying-leg-raise | Abdominals, HipFlexors | — | Obliques | P0 | 8-20 | 6-30 | G18 |
| machine-back-extension | ErectorSpinae | — | Glutes, Hamstrings | P0 | 8-15 | 6-30 | G12 |
| machine-bicep-curl | Biceps | — | — | P0 | 8-15 | 6-30 | G12 |
| machine-calf-raise | Calves | — | — | P0 | 8-20 | 6-30 | G17 |
| machine-chest-fly | Chest | — | Deltoids, Serratus | P0 | 8-15 | 6-30 | G12 |
| machine-reverse-fly | Deltoids | UpperBack | — | P0 R1 | 10-20 | 8-30 | G14 |
| machine-seated-crunch | Abdominals | — | Obliques | P0 | 8-20 | 6-30 | G18 |
| machine-shoulder-press | Deltoids | Triceps | UpperBack | P0 P2 | 6-12 | 5-20 | G2 |
| negative-pull-up | Lats | Biceps | Deltoids, UpperBack | P0 B1 | 3-8 | 3-12 | G6 |
| nordic-hamstring-curl | Hamstrings | — | Calves, Glutes | P0 | 5-10 | 4-15 | G5 |
| ohp | Deltoids | Triceps | UpperBack | P0 P2 | 6-10 | 5-15 | G1 |
| one-arm-seated-cable-row | Lats, UpperBack | Biceps | Deltoids | P0 B1 | 6-12 | 5-20 | G2 |
| overhead-tricep-extension | Triceps | — | — | P0 | 8-15 | 6-20 | G13 |
| parallel-bar-dips | Chest, Triceps | — | Deltoids | P0 | 5-10 | 4-15 | G5 |
| paused-bench-press | Chest | Triceps | Deltoids | P0 P1 | 6-10 | 5-15 | G1 |
| pause-squat | Glutes, Quadriceps | Adductors | ErectorSpinae, Hamstrings | P0 S1 | 6-10 | 5-15 | G1 |
| pec-deck | Chest | — | Deltoids, Serratus | P0 | 8-15 | 6-30 | G12 |
| pendlay-row | Lats, UpperBack | Biceps | ErectorSpinae, Forearms | P0 B1 | 6-10 | 5-15 | G1 |
| pike-push-up | Deltoids | Triceps | UpperBack | P0 P2 | 6-15 | 5-25 | G9 |
| pistol-squat | Glutes, Quadriceps | — | Hamstrings, Abdominals | P0 | 5-10 | 4-15 | G5 |
| plank | Abdominals | — | Obliques, ErectorSpinae, Glutes, Deltoids | P0 | 8-20 | 6-30 | G18 |
| plate-loaded-glute-drive | Glutes | — | Hamstrings, Quadriceps | P0 | 6-12 | 5-20 | G2 |
| preacher-curl | Biceps | — | — | P0 | 8-15 | 6-30 | G12 |
| pull-up | Lats | Biceps | Deltoids, UpperBack | P0 B1 | 5-10 | 4-15 | G5 |
| push-press | Deltoids | Triceps | Quadriceps, UpperBack | P0 P2 | 6-10 | 5-15 | G1 |
| push-up | Chest | Triceps | Deltoids | P0 P1 | 8-20 | 6-30 | G8 |
| rack-pull | Glutes | UpperBack, ErectorSpinae | Hamstrings, Forearms, Lats | P0 H2 | 6-10 | 5-15 | G1 |
| reverse-lunge | Glutes, Quadriceps | — | Hamstrings | P0 | 8-15 | 6-20 | G4 |
| reverse-nordic-curl | Quadriceps | — | HipFlexors, Abdominals | P0 | 6-15 | 5-25 | G9 |
| romanian-deadlift | Glutes, Hamstrings | — | ErectorSpinae | P0 | 6-10 | 5-15 | G1 |
| rowing-machine | — | — | Lats, Quadriceps, Biceps, ErectorSpinae, Glutes, Hamstrings, UpperBack | Z | 10-20 | 6-30 | G21 |
| seated-barbell-overhead-press | Deltoids | Triceps | UpperBack | P0 P2 | 6-10 | 5-15 | G1 |
| seated-cable-row | Lats, UpperBack | Biceps | ErectorSpinae, Deltoids | P0 B1 | 6-12 | 5-20 | G2 |
| seated-calf-raise | Calves | — | — | P0 | 8-20 | 6-30 | G17 |
| seated-dumbbell-calf-raise | Calves | — | — | P0 | 8-20 | 6-30 | G17 |
| seated-dumbbell-lateral-raise | Deltoids | — | UpperBack | P0 | 10-20 | 8-30 | G14 |
| seated-dumbbell-overhead-tricep-extension | Triceps | — | — | P0 | 8-15 | 6-20 | G13 |
| seated-leg-curl | Hamstrings | — | Calves | P0 | 8-15 | 6-30 | G12 |
| shrug | UpperBack | — | — | P0 | 8-15 | 6-25 | G16 |
| side-lying-hip-abduction | Abductors, Glutes | — | — | P0 | 8-20 | 6-30 | G8 |
| side-lying-hip-adduction | Adductors | — | — | P0 | 8-20 | 6-30 | G8 |
| side-plank | Obliques, Abdominals | — | Glutes | P0 | 8-20 | 6-30 | G18 |
| single-arm-db-row | Lats, UpperBack | Biceps | Deltoids | P0 B1 | 6-12 | 5-20 | G2 |
| single-arm-plate-loaded-lateral-raise | Deltoids | — | UpperBack | P0 | 10-20 | 8-30 | G14 |
| single-leg-glute-bridge | Glutes | — | Hamstrings | P0 | 8-20 | 6-30 | G8 |
| skull-crusher | Triceps | — | — | P0 | 8-15 | 6-20 | G13 |
| smith-machine-bench-press | Chest | Triceps | Deltoids | P0 P1 | 6-12 | 5-20 | G2 |
| smith-machine-calf-raise | Calves | — | — | P0 | 8-20 | 6-30 | G17 |
| smith-machine-incline-bench-press | Chest | Triceps | Deltoids | P0 P1 | 6-12 | 5-20 | G2 |
| smith-machine-squat | Glutes, Quadriceps | Adductors | Hamstrings | P0 S1 | 6-12 | 5-20 | G2 |
| squat | Glutes, Quadriceps | Adductors | ErectorSpinae, Hamstrings | P0 S1 | 6-10 | 5-15 | G1 |
| standing-ab-wheel-rollout | Abdominals | — | Deltoids, Lats, Obliques, Serratus | P0 | 6-15 | 5-20 | G19 |
| standing-calf-raise | Calves | — | — | P0 | 8-20 | 6-30 | G17 |
| standing-hip-abduction | Abductors, Glutes | — | ErectorSpinae | P0 | 8-20 | 6-30 | G8 |
| step-ups | Glutes, Quadriceps | — | Calves, Hamstrings | P0 | 8-15 | 6-20 | G4 |
| sliding-leg-curl | Hamstrings | — | Calves, Glutes | P0 | 8-15 | 6-25 | G10 |
| straight-arm-pulldown | Lats | — | Deltoids, Triceps | P0 | 10-20 | 8-30 | G14 |
| sumo-deadlift | Glutes, Quadriceps, Adductors | — | Hamstrings, ErectorSpinae, UpperBack, Forearms | P0 | 6-10 | 5-15 | G1 |
| t-bar-row | Lats, UpperBack | Biceps | ErectorSpinae | P0 B1 | 6-12 | 5-20 | G2 |
| tricep-pushdown | Triceps | — | — | P0 | 8-15 | 6-30 | G12 |
| trx-hamstring-curl | Hamstrings | — | Calves, Glutes | P0 | 8-15 | 6-25 | G10 |
| v-bar-lat-pulldown | Lats | Biceps | UpperBack | P0 B1 | 6-12 | 5-20 | G2 |
| walking-lunge | Quadriceps, Glutes | — | Hamstrings, Calves | P0 | 8-15 | 6-20 | G4 |
| weighted-dip | Chest, Triceps | — | Deltoids | P0 | 5-10 | 4-15 | G5 |
| weighted-pull-up | Lats | Biceps | Deltoids, UpperBack | P0 B1 | 5-10 | 4-15 | G5 |
| wide-grip-seated-cable-row | UpperBack | Lats, Biceps | Deltoids | P0 B2 | 6-12 | 5-20 | G2 |
| zercher-squat | Glutes, Quadriceps | Adductors | ErectorSpinae, Abdominals | P0 S1 | 6-10 | 5-15 | G1 |
| z-press | Deltoids | Triceps | Abdominals, UpperBack | P0 P2 | 6-10 | 5-15 | G1 |
