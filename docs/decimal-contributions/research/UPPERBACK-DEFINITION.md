# What `UpperBack` means in TRAZO: audit, options and a proposed definition

Status: **option A approved by the owner on 2026-12-25 (fourth round).** The recommendation of the third round is now the definition. Nothing in the catalog, the engine or the registry coefficients was changed by this document or by the approval: no group, identifier, coefficient or relation moved and the 26 exercises were not migrated.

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

## 4. Definition (approved)

**Option A: keep `UpperBack` as it is and state its composition.**

> **Upper back (`UpperBack`, "Espalda alta")** is a **muscle group of the catalog, not a homogeneous anatomical muscle**. It aggregates the **upper, middle and lower trapezius** and the **major and minor rhomboids**. It does **not** include the latissimus dorsi (`Lats`), the posterior deltoid (`Deltoids`), the serratus anterior (`Serratus`) or the erector spinae (`ErectorSpinae`). The levator scapulae, which the registry cannot tell apart, is not listed as a member.

Consequences of the definition:

* A coefficient of an exercise for `UpperBack` is a **contribution to the aggregate group**. It does not say that every structure of the group receives the same stimulus, and it does not allow inferring equivalent hypertrophy in all its parts.
* Independent contributions for each structure are **not** created: that needs evidence and a later decision.
* An exercise may load one structure strongly and another barely (a shrug loads the upper trapezius; a Y-raise loads mostly the lower trapezius) and still carry the same coefficient for the group: the coefficient is a counting convention of the group, not a measurement of each structure.
* The registry reads evidence **by structure** and asks whether the contribution to the aggregate is justified (see [UPPERBACK-EVIDENCE.md](UPPERBACK-EVIDENCE.md)).

Check against the catalog (done by a test against the seed): the 21 exercises that count 1.0, the 5 that count 0.5 and the 27 that list the group at 0 are the ones in section 1; the shrugs and the Y-raise have the group as their only counted group, which is coherent with the upper trapezius, the lower trapezius and the rhomboids belonging to it; the rows count the group together with `Lats`, which is a convention of counting both; the face pull counts the group together with `Deltoids` (posterior deltoid, outside the group).

What this does **not** decide: whether a row should count 1.0 or less for the group, or whether a shrug, a row and a Y-raise should weigh the same. Those are coefficient questions that need evidence and stay with the legacy values.

Alternatives considered and rejected: B (excluding the upper trapezius) leaves the shrugs without a group; C (splitting into groups) needs a migration of 26 exercises, stored prescriptions, a new priority entry and translations, and no trial separates the parts; D (a functions layer) remains possible later for documentation, with no coefficient.

## 5. The five sensitive relations read under this definition

The evidence is read by structure in [UPPERBACK-EVIDENCE.md](UPPERBACK-EVIDENCE.md). Summary of the registry (version 7):

| Exercise (plans moved by 0.1) | Class and foundation | Why |
|---|---|---|
| Seated cable row (62) | **Unknown / Insufficient**, hint Principal (version 6 had Principal / Weak: withdrawn) | EMG shows the trapezius loaded; no evidence on the rhomboids; the only growth link is a whole-programme result for the upper trapezius, not attributable to the row; EMG alone cannot declare a class |
| Y-raise (52) | Unknown / Insufficient | EMG of related unloaded movements; none is the loaded exercise |
| Barbell row (46) | Unknown / Insufficient | EMG of a prone barbell row, one structure |
| Single-arm dumbbell row (35) | Unknown / Insufficient | EMG of a one-arm row, two structures, women |
| Face pull (22) | Principal / Weak | Anatomy of the movement only |

## 6. Approval

Approved by the owner on 2026-12-25. Registry version 7 records the approval in the inference notes. The earlier approval-pending wording of version 6 is kept only in the history of each inference.
