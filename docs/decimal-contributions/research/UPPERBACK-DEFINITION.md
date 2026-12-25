# What `UpperBack` means in TRAZO: audit, options and a proposed definition

Status: **proposal of the researcher (2026-12-25, third round), pending the owner's approval.** Nothing in the catalog, the engine or the registry coefficients was changed by this document. Registry version 6 records the reading as a note, not as a rule.

## 1. What the catalog says today

* The group is the value `UpperBack` of the enum `TrainingMuscleGroup` (shown as "Espalda alta" / "Upper back"). It is one of the six main hypertrophy targets of the planner (with Chest, Lats, Deltoids, Glutes and Quadriceps; each gets the same baseline weekly target), one of the ten groups the user can give a priority to, and one of the "major muscles" of the quality analyzer. Chest and UpperBack are an opposing pair for supersets.
* **No file defines it.** `docs/exercise-muscle-contributions.md` calls it "la espalda alta" in the basis code B2 ("Remo ancho: la espalda alta es el objetivo") and, for the presses (code P2), says "Trapecio y serrato, sin evidencia de crecimiento contable: 0": the trapezius is counted under this group and the serratus anterior has its own group (`Serratus`). The enum, the seed and the docs never name the muscles.
* How the group is used (seed `exercise-catalog.json`, 53 exercises list it):

| Count of UpperBack | Exercises |
|---|---|
| 1.0 (21) | 15 rows that list Lats and UpperBack together (barbell row, Pendlay, T-bar, chest-supported rows, dumbbell and single-arm rows, seated and kneeling cable rows, inverted rows, band row), the wide-grip seated row (UpperBack 1.0, Lats 0.5), **shrug and dumbbell shrug**, **incline bench Y-raise**, **face pull** and **band pull-apart** |
| 0.5 (5) | cable, dumbbell and machine reverse fly (Deltoids is the primary), rack pull, farmer's walk |
| 0 (27) | listed but not counted: presses, pull-ups and pulldowns, deadlifts, lateral raises |

* Three exercises have `UpperBack` as their only counted group: the two shrugs and the Y-raise. The shrug is an exercise of the **upper trapezius** (Ekstrom 2003, EMG). So, **by use**, the catalog already includes the upper trapezius in the group: it has nowhere else to count a shrug.
* A row counts a full set for both Lats and UpperBack (15 exercises, and the wide-grip row counts 1.0 and 0.5); the face pull counts a full set for both Deltoids and UpperBack. These are counting conventions (the catalog says so), not measurements.

## 2. What the anatomy and function allow

| Structure | Action on the scapula | Loaded by | Comment |
|---|---|---|---|
| Upper trapezius | Draws the scapula and clavicle backwards; raises the scapula by rotating the clavicle. Johnson 1994 (dissection): the upper and middle fibres run **transversely**, so they do not elevate the scapula the way textbooks draw it | Shrugs; isometrically in rows and carries | Its own hypertrophy is the target of shrugs |
| Middle trapezius | Retraction | Rows, reverse flies, face pulls, horizontal abduction with external rotation (Ekstrom 2003; Mendez-Rebolledo 2024) | |
| Lower trapezius | Depression, upward rotation, posterior tilt | Overhead prone raises and Y-raises (Ekstrom 2003; Hwang 2025; Adachi 2022) | Rows load it less |
| Rhomboids (major, minor) | Retraction, downward rotation | Rows, prone horizontal abduction (Berckmans 2021: rhomboid major 25-45 % MVIC; Adachi 2022: 35-54 %) | Deep to the trapezius; measured only with fine-wire EMG |
| Levator scapulae | Elevation, downward rotation | Shrugs, rows (Berckmans 2021) | Small; cannot be measured apart in practice |
| Posterior deltoid | Horizontal abduction, extension of the humerus | Reverse flies, face pulls, rows | **Has its own group (`Deltoids`)** and its own function flag (`PosteriorDeltoid`) |
| Latissimus dorsi | Extension and adduction of the humerus | Rows, pulldowns | **Has its own group (`Lats`)** |
| Serratus anterior | Protraction, upward rotation | Presses, push-up plus | **Has its own group (`Serratus`)** |
| Erector spinae | Spine extension | Rows (isometric), deadlifts | **Has its own group** |

Measurability: surface EMG separates the three parts of the trapezius (Padovan 2026; Ekstrom 2003); the rhomboids need fine wire; **growth** of the trapezius has been measured as one whole-programme "upper trapezius area" (Rønnestad 2007) and the trapezius has "not yet been studied" for muscle length in a recent review (Pedrosa 2026). No trial separates the parts of the trapezius or measures the rhomboids after training.

## 3. Options

| | A. Keep the group and write down its composition | B. Trapezius middle/lower and rhomboids only | C. Split into separate groups | D. A plus a "functions" layer (like the deltoid, hamstring and glute functions) |
|---|---|---|---|---|
| What changes | Documentation only | The shrugs and the compound movements lose their group; the upper trapezius needs another home | New enum values (e.g. upper trapezius; mid-lower trapezius and rhomboids), planner targets, priorities, translations, seed, stored prescriptions | Documentation now; later a catalog field stating which parts a row or a raise loads |
| Represents the stimulus | As well as today | Better for rows, **worse for shrugs** (2 exercises left without a group) | Best on paper, but no evidence supports separate coefficients | Better without moving a coefficient |
| Anatomical coherence | Yes: all the structures that retract, depress or elevate the scapula and sit between the head, spine and scapula | Yes for the structures, **not for the usage of the catalog** | Yes | Yes |
| Evidence for it | The same as today | Same | **None**: no trial separates the parts | Same as A; functions are coverage flags with no coefficient |
| Migration | None | Reassign 2 shrugs (and decide a new group for them) | 26 exercises, stored prescriptions keep the old key, a new priority entry, 28 languages, selection and quality code | None now |
| Risk | Imprecision remains | Orphan exercises | Large; the generator would read a new group with no data | Small; mirrors an existing pattern |

## 4. Recommendation

**A, with D as the next documentary step:** keep `UpperBack` as it is and state its composition, because the catalog's own usage (shrugs, rows, Y-raise, face pull, pull-apart) already is that composition, the evidence cannot support more than one group, and a split would cost a migration that buys no measurable difference.

Proposed wording for the catalog documentation:

> **Upper back (`UpperBack`, "Espalda alta")** stands for the **trapezius** (upper, middle and lower parts) **and the rhomboids** (major and minor), with the levator scapulae as a minor associated structure. It does **not** include the latissimus dorsi (`Lats`), the posterior deltoid (`Deltoids`), the serratus anterior (`Serratus`) or the erector spinae (`ErectorSpinae`). A set counts for the group when the exercise loads the scapula against resistance through retraction, depression, elevation or upward rotation. The group does not say which part is loaded; that is a question for a later functions layer.

What this does **not** decide: whether a row should count 1.0 or less for the group, whether a shrug, a row and a Y-raise should weigh the same, or whether the posterior deltoid and the upper back should both count a full set for a face pull. Those are coefficient questions that need evidence and stay with the legacy values.

Consequences of approving A: none in code, seed or tests; a paragraph in `exercise-muscle-contributions.md`. Consequences of rejecting it for B: two exercises (the shrugs) would have no group and the group "Traps" would have to be created, which is option C in disguise. Consequences of C: see the table; and registry relations (53) would need to be assigned to the new groups before any evidence could say anything.

## 5. The five sensitive relations read under this definition

| Exercise (plans moved by 0.1) | Structures that receive a relevant share | Evidence (by dimension) | Class and foundation (registry v6) | Conclusion |
|---|---|---|---|---|
| Seated cable row (62) | Middle and lower trapezius, rhomboids; upper trapezius isometrically; the latissimus (own group) | EMG of the exercise (Padovan 2026, two reports); whole-programme trapezius growth (Rønnestad 2007, upper trapezius only, not attributable); anatomy | Principal / Weak (was Unknown / Insufficient) | Loading is shown, growth of these structures is not; value unchanged |
| Y-raise (52) | Lower trapezius (greatest EMG, Ekstrom 2003), middle trapezius, rhomboids; posterior deltoid and supraspinatus in part | EMG of related movements (Ekstrom 2003, Adachi 2022, Hwang 2025: lower trapezius 46-63 % MVIC); none is the loaded incline bench raise; no growth data | Unknown / Insufficient | Loading plausible; load is light (G14); no basis for a value |
| Barbell row (46) | Middle trapezius and rhomboids; the latissimus (own group); upper trapezius and erectors isometrically | EMG of a "prone barbell row" (Fischer 2025); anatomy | Unknown / Insufficient | As above; the support of the trunk differs between rows and is not measured |
| Single-arm dumbbell row (35) | Middle and lower trapezius, rhomboids (Andersen 2012: lower and middle trapezius over upper) | EMG of a one-arm row, women, implement not named | Unknown / Insufficient | As above |
| Face pull (22) | Middle trapezius, rhomboids, posterior deltoid (own group), external rotators | A musculoskeletal model for the posterior deltoid (Zhu 2025); nothing for the trapezius | Principal / Weak | Anatomy only; the double full count (Deltoids and UpperBack) is a convention |

## 6. Approval

Owner's decision: approve A (and say whether to start D), or choose B or C. Until then the registry and the catalog behave as before. The registry v6 notes call the reading "pending approval".
