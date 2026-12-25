# The 42 relations of marginal participation with none assigned: deltoids and upper back

Status: research, nothing approved, no value moves. Registry version 10, edition 8. Evaluation: [../proposal/EVALUATION-V9.txt](../proposal/EVALUATION-V9.txt) (`sha256=e72045ce7bd593b4f6b1b931a2f8f6278871fd53b0f4c60e9463d3fde2e70094`).

## 1. What these 42 relations are

The registry classes the relation as **Marginal** (a muscle that takes part without a relevant share; rule F12.3 band 0.1 to 0.4), the foundation is **Weak** in all of them, and the catalogue lists no contribution (0). They are not "no contribution": the registry says the opposite. A zero in the catalogue means *none assigned*, and the generator reads it as a physiological zero. The 42 split as:

| Family | Relations | Muscle | Evidence in the registry | State |
|---|---:|---|---|---|
| Presses, push-ups, dips (bench-press, paused, close-grip, dumbbell, machine, Smith, incline x3, push-ups x3, parallel-bar dips, weighted dip) | 14 | Deltoids (anterior portion) | Lanza 2024 (REF-0009, abstract): after the bench press the anterior deltoid grew more than in controls, and every trained muscle grew more than the middle deltoid; no figures by muscle | C (the incline presses, dips and push-up variants rest on the bench press only) |
| Rows (barbell, dumbbell, cable, chest-supported, inverted, band, single-arm, wide-grip) | 14 | Deltoids (posterior portion) | Rabello 2024 (REF-0015, EMG review); Zhu 2025 (RX-0019): modelled posterior-deltoid force was higher in the incline lateral raise and the face pull than in the bent-over row | C |
| Vertical pulls (pull-up, assisted, negative, weighted, lat pulldown) | 5 | Deltoids (posterior) | Rabello 2024: pull-ups gave the highest posterior-deltoid activation of the exercises reviewed | C |
| Incline-bench Y-raise | 1 | Deltoids | No hypertrophy evidence | C/D |
| Vertical pulls (pull-up, chin-up, assisted, negative, weighted, lat pulldown, V-bar pulldown, band pulldown) | 8 | Upper back | None located; inferred from the movement | D |

## 2. Deltoids: anterior, lateral, posterior

| Portion | What the evidence shows | What it does not show |
|---|---|---|
| Anterior | Bench press at 50 to 55 % of 1RM for 10 weeks grew the anterior deltoid more than control; its growth was not distinguished from the triceps or the pectoralis minor in the abstract | The magnitude; any figure by muscle; the incline press, the dip, the push-up; presses at heavy loads; any other population than the one studied |
| Lateral | Direct trials of lateral raises (Larsen 2025: +3.3 to +4.6 %, dumbbell equal to cable); the bench press grew it less than the other muscles | A set-for-set ratio of press to raise |
| Posterior | EMG and a force model: the incline lateral raise and the face pull load it more than the row; the pull-up gave the highest activation of the reviewed exercises | Any longitudinal trial of the posterior deltoid |

Length, range, resistance profile and loadability: the deltoid contributes more to abduction force with increasing angle (24 % at 0 degrees to 75 % at 120 degrees, REF-0019), which is a statement about force and not about the portion that grows; no trial compares the muscle length at which the anterior or posterior portion is loaded by a press or a row with a hypertrophy outcome. Redundancy: a press and a lateral raise are not redundant for the lateral portion, and a row and a reverse fly are not redundant for the posterior portion; the catalogue already counts the reverse fly and face pull as Deltoids contributors and applies a **separate portion factor of 0.7** to the anterior and posterior portions against the lateral.

**Reading.** Lanza 2024 is direct evidence that the anterior deltoid grows with the bench press. It does not say how much. The triceps, with a Reasonable foundation at 0.5 on the strength of the same abstract, grew no more than the anterior deltoid could be distinguished from. A reader can legitimately say the evidence is *compatible with* a value up to the triceps' 0.5 and it is equally compatible with 0.1. Neither can be chosen, and the rule is not to raise a value by intuition.

## 3. Upper back (definition kept)

The group is the upper, middle and lower trapezius and the major and minor rhomboids; the dorsal, posterior deltoid, serratus anterior and erectors are excluded ([UPPERBACK-DEFINITION.md](UPPERBACK-DEFINITION.md)). A contribution to the aggregate never says all its structures receive the same stimulus. For the eight vertical pulls there is no evidence located and the class Marginal is inferred from the movement (the middle and lower trapezius work to depress and retract the scapula in a pull-down); the pulls keep **no value assigned**. The row relations with UpperBack (15 at 1.0) are a different matter: they rest on EMG and anatomy and appear in [PRIORITY-INVENTORY-V2.md](PRIORITY-INVENTORY-V2.md).

## 4. Does any relation justify more than its class suggests?

No. For every one of the 42 the evidence is Weak or absent, and the rule moves a proposed value only when the evidence *excludes* the inherited one; a zero is excluded by the class (Marginal says 0.1 to 0.4), but a Weak foundation is not eligible to move anything. What the review does establish is that **the representation is wrong for these relations**: the number scale has no way to say "participates, magnitude unknown", and zero says something else.

## 5. What a number would do (what-if, not a proposal)

The evaluation gives the 42 relations (or a family of them) one tenth and measures the generator on the 134 scenarios; relations not listed by any catalogue entry are applied only in the experiment.

| Variant | Relations | Plans that differ (of 134) | Selection also differs | Deltoid effective sets/week, re-read of the same plans | Upper back |
|---|---:|---:|---:|---:|---:|
| Presses at 0.2 (W1) | 14 | 116 | 83 | +1.55 | 0 |
| Rows at 0.2 (W2) | 14 | 105 | 73 | +1.27 | 0 |
| Vertical pulls at 0.2 (W3) | 13 | 39 | 16 | +0.40 | +0.66 |
| All 42 at 0.1 (W4) | 42 | 118 | 112 | +1.81 | +0.33 |
| All 42 at 0.2 (W5) | 42 | 120 | 114 | +3.61 | +0.66 |
| All 42 at 0.3 (W6) | 42 | 120 | 114 | +5.42 | +0.99 |

The baseline is 9.70 effective deltoid sets and 9.83 upper-back sets per week per plan. Three things stand out:

1. **A zero is also a number.** Moving from none assigned to 0.1 changes 118 of 134 plans; the choice between 0 and 0.2 is as consequential as the choice between 0.2 and 0.3, and no evidence chooses either. The generator is far more sensitive to *whether* a relation is listed than to its tenth.
2. **The selection changes when a relation enters.** With the 42 listed, the shrug enters 94 plans and the incline Y-raise leaves 103, because the exercise stops being a one-muscle exercise (observed; the mechanism in the selector was not analysed here).
3. **The accounting moves by 13 % to 56 % of the deltoid volume (+1.27 to +5.42 sets on 9.70).** At 0.2 the same plans count 37 % more deltoid sets; this would require a matching review of the weekly volume targets, which are expressed in the unit the current coefficients define.

None of these effects is evidence for a value.

## 6. Proposal (documented, nothing implemented)

1. Keep the 42 at no value assigned in every set.
2. Express them in the registry as **participation present, magnitude not estimated** instead of zero (calibration state C or D, never "no contribution"). This needs a schema field and an engine decision on how to count an unknown, so it is a proposal, not a change.
3. The trials that would resolve them: a within-participant press versus lateral raise trial on anterior and lateral deltoid with MRI; a rear-delt trial of the reverse fly against the row; a trapezius and rhomboid growth trial of a row against a shrug or a Y-raise.
