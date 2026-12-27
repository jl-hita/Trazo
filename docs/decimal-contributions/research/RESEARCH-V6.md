# Research of 2026-12-25, fifth round: inference quality, evidence priority and proposal edition 6

Registry version 8 and the decimal proposal, edition 6. [RESEARCH-V5.md](RESEARCH-V5.md), [RESEARCH-V4.md](RESEARCH-V4.md), [RESEARCH-V3.md](RESEARCH-V3.md) and [RESEARCH-V2.md](RESEARCH-V2.md) stay as the record of the earlier rounds. **No real coefficient, set or configuration was changed, nothing was published, sealed, activated or deployed, the priority model and the selection rule were not touched, and the thresholds, bands and eligibility of F12.3 are the same.** This round is research, evaluation and documentation.

Status labels: *approved decision* = decided by the owner (not re-opened); *recommendation* = the researcher's view, pending the owner; *technical change* = documentation, registry data and tests only.

## 0. Starting state (checked)

`main` `6f30fdd1d5c1c68bf8b1c908ddeb506e9fb24275`; #436 (head `f3e0fd50`, base `main`), #437 (`62ff7423`, base the branch of #436), #438 (`4b7dcbb3`, base the branch of #437) and #439 (`5e09c96a`, base the branch of #438) open, not touched; #409 intact (`c8339416`); `deploy.yml` on `workflow_dispatch` only. This round's branch derives from #439 and is a fifth link of the chain.

## 1. What this round did

| Task | Result | Document |
|---|---|---|
| Decide the 28 inferences with a Reasonable foundation and no link, one by one | 17 foundations lowered to Weak, 11 kept at Reasonable with evidence found in this round; the label `foundation-without-link` is gone | [INFERENCE-QUALITY-REVIEW.md](INFERENCE-QUALITY-REVIEW.md) |
| Prioritise the abstract-only sources by impact | 32 of 78 are linked to relations; ranked by the plans a one-tenth move of their relations changes and by the support the relation has | [EVIDENCE-PRIORITY-REVIEW.md](EVIDENCE-PRIORITY-REVIEW.md) |
| Review the quality of the registry as a whole | counts before and after; four concepts kept apart (source quality, pertinence, quality of the inference, final confidence) | [INFERENCE-QUALITY-REVIEW.md](INFERENCE-QUALITY-REVIEW.md) section 4 |
| Update the proposal and evaluate | edition 6 proposes no change; its 134 plans are the plans of edition 5 | `proposal/COEFFICIENTS-V6.*`, `proposal/EVALUATION-V6.txt` |

## 2. The 28 relations

* **16 biceps relations of rows (and pulls by rows)**: lowered to Weak. No trial in the registry measures an elbow flexor after a row; the one trial of a pull (Gentil 2013, lat pulldown) is not carried over to rows. The biceps is a plausible synergist and the class RelevantSynergist and the inherited 0.5 stay (a Weak foundation cannot move a value).
* **6 curls**: kept at Reasonable, now with links. Four trials were found by a targeted search (Kobayashi 2026, Larsen 2026, Nunes 2020, Havers 2025) and the incline curl, the cable curl, the preacher curl, the dumbbell curl, the barbell curl and the machine curl each have a Direct or Indirect link. Not Solid: each result is one small trial, two are abstracts, none used an EZ bar or a machine.
* **6 calves**: the leg-press calf raise has two independent Direct links (Kassiano 2023, Nunes 2020); the standing machine has the Direct link of Kinoshita 2023; the barbell, Smith machine and single-leg dumbbell raises are E3 extrapolations of it; all Reasonable. The body-weight raise is lowered to Weak because its load cannot reach the dose of the trials. The seated variants keep the owner's decision (1.0 provisional, 0.7 withdrawn, 0.4 not adopted); it was not reopened.
* **Two hip-hinge relations of the glutes** (not in the 28) have a Reasonable foundation resting on EMG and biomechanics only: they stay, labelled `reasonable-without-hypertrophy-evidence`.

No class and no value of any edition moved. The only changes of foundation are the 17 lowerings.

### A correction to the fourth round

The fourth round wrote that its search of Europe PMC "found no new longitudinal trial of calf-raise variants". The search used terms for knee angle and seated or standing raises; the trials of this round were found by terms for range of motion, foot position and elbow-flexor training, and two of them (Kassiano 2023, Nunes 2020) trained the calf raise on a leg press. The statement was true of what it searched and wrong as a general finding; the line in `SOURCES-REVIEW.md` is annotated.

## 3. Sources

* 117 sources (110 + 7), 418 evidence links (400 + 18: 5 Direct, 11 Indirect and 2 of context that are not graded as growth).
* Read in open text in this round: Larsen 2026, Nunes 2020 (preacher curl), Havers 2025 (in part: abstract, design, results, discussion, limitations; tables not extracted), Coratella 2020 (REF-0016) and Zhu 2026 (RX-0019). The text access fields say `PartialText`, and no document says "read in full" for them.
* **Lanza 2024 (REF-0009)**: routes tried again (Europe PMC, OpenAlex, Semantic Scholar, Crossref); still closed. It stays abstract only.
* Open copies that a plain request could not retrieve, because the publisher or repository answered with a bot check or with script-rendered pages (Maeo 2023, Hecker 2021, Fischer 2025, Burke 2024, Kobayashi 2026, and two free-to-read pages of Wolters Kluwer): they were not bypassed; each can be read legally with a browser. See [EVIDENCE-PRIORITY-REVIEW.md](EVIDENCE-PRIORITY-REVIEW.md).

## 4. The decimal proposal, edition 6

| Edition 5 → edition 6 | Value |
|---|---|
| Relations | 479 (463 with a legacy value, 16 relations the catalog does not have) |
| Proposed changes | 0 (as in editions 4 and 5) |
| InheritedKeptSupported | 121 → 104 (the 17 lowered relations are provisional now) |
| InheritedProvisional | 217 → 234 |
| PendingEvidence / NotEvaluable | 134 / 7 (unchanged) |
| Confidence High / Medium / Low / Very low | 9 / 113 → 96 / 109 → 126 / 248 |
| Foundation sufficient | 122 → 105 |
| Relations whose record changed | 28 (17 foundation changes; 11 evidence type or links); none changed a value |

No change is justifiable. What prevents one: for the relations with a sufficient foundation, the legacy value is inside the plausible range of its class (the rule keeps it); for the others, the foundation does not allow a change. Every inherited value stays provisional where the registry does not demonstrate it, and the ledger of withdrawn values (`proposal/WITHDRAWN-VALUES.*`) keeps the 0.7 of the two seated calf raises.

## 5. Evaluation on the 134 scenarios

Variants: **A** legacy set; **P1 to P5** the values of editions 1 to 5 where the foundation is sufficient; **P6** edition 6 (the updated proposal); **P7** the conservative alternative (the rule's own proposal of edition 6, which is the legacy set). Real generator, 134 synthetic scenarios, no failure of the generator (`fail` = 0 for every variant).

| Variant | Relations changed | Plans different from A | Effective sets per week per plan |
|---|---|---|---|
| A legacy | 0 | 0 | 105.52 |
| P2 edition 2 | 8 | 61 | 105.24 |
| P1, P3, P4, P5, P6 | 6 to 7 | 53 | 105.30 |
| P7 conservative | 0 | 0 | 105.52 |

* **Plans differing without an explanation: 0 for every variant; V-X effect: 0.** Hashes of the sets: A and P7 `1f18485ab8a3b807`; P4, P5 and P6 `10bdf97506f16068`; P1 and P3 `46e37219b56c8a1d`; P2 `084d684004109f4a`.
* **Edition 6 against edition 5: 0 plans differ and the set hash is the same.** The corrections of this round are changes of foundation, evidence and labels, and change no value: they change no plan.
* **Where the 53 plans of P5 and P6 come from.** Of the six relations the variant moves (five hamstring-curl variants 1.0 → 0.8 and the pushdown 1.0 → 0.9), one exercise decides it: the sliding leg curl is in 90 of the 134 plans and 53 of them differ; the other five exercises are in no plan. The aggregate "53 plans" is therefore the effect of one relation, not of an accumulation. By goal: hypertrophy 39 of 65 scenarios, strength 14 of 69.
* **By muscle group (P6 against A, effective sets per week per plan):** hamstrings -0.25, glutes +0.10, quadriceps -0.08, erector spinae +0.05, adductors -0.04, upper back +0.02, deltoids +0.01, the others 0.00. The differences are small (at most 0.25 sets per week) and follow the lower credit the variant gives the sliding leg curl; whether the resulting plan is better is not measured here.
* A more effective-sets-per-week figure is not a better plan: the numbers say how much the generator moves, not what grows muscle.

Reproducibility: two independent processes produced byte-identical `EVALUATION-V6.txt`, `COEFFICIENTS-V6` and the ledger; the evaluation equals the committed copy (sha256 of the report `8e3b8e5453cd55c011efca3f68cb3beb89f72b5c4c155907f2adc841a10d40fc`).

## 6. Observations that need a separate proposal (not implemented)

* The catalog has two standing machine calf raises (`standing-calf-raise` and `machine-calf-raise`, the same equipment): one could be the alias of the other, and the registry holds the same evidence for both. A catalog change is outside this round.
* The group `Calves` aggregates muscles that respond differently (Kinoshita 2023: the soleus grew as much seated as standing; the gastrocnemii did not). Splitting the group is a model change (see `CALVES-REGIONAL.md`, recommendation B); nothing was changed.

## 7. Decisions that need new evidence or the owner

1. **Whether any row grows the biceps** and how much: needs a trial that measures an elbow flexor after a row (none exists in the indexes searched).
2. **Whether Calves is weighed by muscle** (owner), and the soleus after the standing and the leg-press raise (evidence: a trial that measures both).
3. **The full text of Lanza 2024** by a library, an interlibrary loan or the corresponding author (owner or a person with access).
4. **Reading the open copies that need a browser** (Maeo 2023, Hecker 2021, Fischer 2025, Kobayashi 2026, Burke 2024); a person with a browser can do it legally.
5. **Whether to keep the edition-6 research variant P6 as an experiment**: it moves one exercise (the sliding leg curl), and no rule proposes it.

## 8. Limits

The new links are mostly abstracts or open text read in part; no trial measures the growth per set of any relation; the curls and calves trials are single small trials in untrained people (one in trained); the plans are synthetic; the foundation lowered for the rows is a statement about the evidence, not about the exercises (a row may grow the biceps). Whether an edition is defensible for an approval review is the owner's call: it proposes no value, so there is nothing to approve in it yet.

## Reproduction

`TRAZO_DECIMALPROPOSAL6_WRITE=1`, `TRAZO_PROPOSALEVAL6_WRITE=1`, `TRAZO_WITHDRAWN_WRITE=1`, `TRAZO_F122_WRITE_REPORT=1`, `TRAZO_F123_WRITE=1` and `TRAZO_F126_WRITE=1` regenerate the files; the `_OUT` variants (`TRAZO_DECIMALPROPOSAL6_OUT`, `TRAZO_PROPOSALEVAL6_OUT`, `TRAZO_WITHDRAWN_OUT`) write elsewhere to compare two processes byte for byte.
