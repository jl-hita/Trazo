# Research of 2026-12-25, fourth round: owner decisions applied, upper back by structure, Calves, registry consistency and proposal edition 5

Registry version 7 and the decimal proposal, edition 5. [RESEARCH-V4.md](RESEARCH-V4.md), [RESEARCH-V3.md](RESEARCH-V3.md) and [RESEARCH-V2.md](RESEARCH-V2.md) stay as the record of the earlier rounds. **No real coefficient, set or configuration was changed, nothing was published, sealed, activated or deployed, the priority model was not touched, and the thresholds, bands and eligibility of F12.3 are those of PR 428 to 435.**

Status labels used below: *approved decision* = the owner decided on 2026-12-25 (applied here, not re-opened); *recommendation* = the researcher's view, pending the owner; *technical change* = documentation, registry data and tests only.

## 0. Starting state (checked)

`main` `6f30fdd1d5c1c68bf8b1c908ddeb506e9fb24275`; #436 (head `f3e0fd50`, base `main`), #437 (head `62ff7423`, base the branch of #436) and #438 (head `4b7dcbb3`, base the branch of #437) open, not touched; the CI of #438 finished green (Backend CI, Admin Web CI). #438's real head is `4b7dcbb3`; `62ff742` is #437's. #409 intact; `deploy.yml` on `workflow_dispatch` only. This round's branch derives from #438.

## 1. Approved decisions applied

| Decision | Applied as |
|---|---|
| **UpperBack: option A** | [UPPERBACK-DEFINITION.md](UPPERBACK-DEFINITION.md) rewritten as the approved definition: a catalog group, not a homogeneous muscle; upper, middle and lower trapezius and major and minor rhomboids; outside it the latissimus, the posterior deltoid, the serratus and the erectors. A coefficient for the group is a contribution to the aggregate. No group, identifier, coefficient or relation changed; the 26 exercises were not migrated. A test checks the definition against the seed (counts 21 / 5 / 27; the shrugs and the Y-raise are the only exercises whose only counted group is `UpperBack`) |
| **Calves: keep 1.0, withdraw 0.7, do not adopt 0.4** | Both seated calf raises keep the inherited 1.0 as provisional and undemonstrated; the 0.7 is withdrawn from the machine and dumbbell relations; 0.4 is not adopted; the growth ratio of Kinoshita 2023 is recorded as not being a contribution coefficient. The study and its evidence are kept, now with the per-muscle numbers in the links. The decision is a flag and a note in both inferences and a row in the ledger of withdrawn values |
| **Extrapolation concept and vocabulary** | [EXTRAPOLATION-CATEGORIES.md](EXTRAPOLATION-CATEGORIES.md): three independent dimensions (functional equivalence, mechanical similarity, demonstrated hypertrophic equivalence); categories E1 to E5 that are not evidence levels, not coefficients, do not set a class, do not change F12.3 and do not imply hypertrophic equivalence; 11 concrete examples tied to the registry by a test. No schema, rule or migration |
| **Lanza 2024** | Still pending: see section 2 |

## 2. Lanza 2024 (REF-0009): search repeated

Routes tried again (25-12-2026), none bypassing a restriction: Europe PMC (record N in PMC, one full-text link, the publisher, subscription required, no PDF), OpenAlex (`oa_status` closed; two locations, both the publisher's DOI and PubMed; no repository holds the full text), the earlier search of Semantic Scholar and the citing papers. No preprint, accepted manuscript, supplement or author repository copy was found. Not possible by this means: an institutional library, an interlibrary loan or a request to the corresponding author (no automated request was made, and none was sent on the owner's behalf).

**Classification kept:** abstract only. The registry's note now says the access was retried in the fourth round. Only the abstract was read: no effect sizes, group means or implement are stated, and none is invented in the registry or in these documents. A test keeps the source `AbstractOnly`, every Lanza link `AbstractOnly`, and exactly three `Direct` links (the bench press).

## 3. Upper back: relations reviewed by structure

[UPPERBACK-EVIDENCE.md](UPPERBACK-EVIDENCE.md) reads the five relations structure by structure (upper, middle and lower trapezius, rhomboids), without scoring each. The earlier literature search was not repeated. In short: every exercise loads at least one structure of the group (EMG of the exercise itself for the seated row; EMG of related or similar movements for the others); the rhomboids are measured only with fine wire in unloaded movements; the single growth number (Rønnestad 2007, upper trapezius) cannot be attributed to any exercise. That supports the direction of the contribution and no share of it.

**Review of the seated row (central question).** Version 6 gave the relation Principal / Weak. The evidence shows relevant loading of some structures (EMG of the trapezius) and nothing on others (rhomboids); the growth link is a whole-programme result for the upper trapezius, not attributable to the row; and the registry's own rule is that EMG alone cannot declare a class. Scapular movement, EMG amplitude, participation and hypertrophic stimulus are four different things and only the first two are documented. Principal / Weak is an allowed state in the registry (23 relations are Principal / Weak in version 7, with a class that rests on reasoning on the movement), but it needs reasoning that is not just EMG; this one did not have it. **Corrected: Unknown / Insufficient, hint Principal, flag `emg-alone-cannot-declare-principal`, legacy 1.0 kept as an inherited provisional value.** This is a registry correction with no value effect. The other four relations keep their classes.

## 4. Calves and regional representation

[CALVES-REGIONAL.md](CALVES-REGIONAL.md). Evidence: Kinoshita 2023 (full text) and Cidrais 2026 (new source RX-0020, abstract): with the knee flexed the gastrocnemii barely respond and the soleus responds as much as, or more than, with the knee extended; with the knee extended the gastrocnemii (lateral more than medial) grow clearly; the medial gastrocnemius did not change in a 4-week high-frequency trial. The physiology matters and is **directional**, not quantified for the model. Nine exercises of the catalog count `Calves` (seven knee-extended, two knee-flexed; the machine seated raise is not selected in any of the 134 synthetic scenarios).

**Recommendation: B** (keep `Calves` aggregated and carry the regional information in the registry), the owner's initial preference. A split (C) would need per-muscle coefficients that no trial supports for nine exercises, a new group in the enum, 28 translations, stored prescriptions and quality checks; it would be justified only if several catalog exercises were measured per muscle and the catalog gained more knee-flexed exercises. Nothing in the catalog changed.

## 5. Registry consistency

[REGISTRY-CONSISTENCY.md](REGISTRY-CONSISTENCY.md). Corrected: the seated cable row class (section 3); the Lanza variant links (done in version 6); the per-muscle results of Kinoshita, which the registry used to carry only as a sentence. Labelled, not lowered: 28 inferences with a Reasonable foundation and no evidence link (inherited from the confidence label of the 2026-12-20 proposal) carry `foundation-without-link`; the rule cannot move a value on them because they are not traceable, and a test proves it. Owner decision pending (no value effect): lower those foundations to Weak. Recommendation: the 16 biceps relations of rows and pulls and the 6 calf-raise relations; keep the 6 curls. Not lowered: the 47 relations with class Principal or RelevantSynergist and a Weak foundation (the owner asked not to downgrade inherited relations automatically).

## 6. The decimal proposal, edition 5

Rule, thresholds and bands: those of F12.3. A test asserts the eligible foundations (Solid, Reasonable), the three bands, that Unknown has no band and that every Unknown relation keeps its legacy value.

| | Edition 1 | Edition 2 | Edition 3 | Edition 4 | Edition 5 |
|---|---|---|---|---|---|
| Registry version | 3 | 4 | 5 | 6 | 7 |
| Kept with support / provisional / pending evidence / not evaluable / proposed change | 121 / 217 / 133 / 7 / 1 | 121 / 217 / 132 / 7 / 2 | 121 / 217 / 133 / 7 / 1 | 121 / 217 / 134 / 7 / 0 | 121 / 217 / 134 / 7 / **0** |
| Sufficient foundation | 124 | 124 | 124 | 122 | 122 |
| Confidence Medium / Low / Very low | 115 / 104 / 251 | 115 / 105 / 250 | 115 / 107 / 248 | 113 / 110 / 247 | 113 / 109 / 248 |
| Values the rule moves | 1 | 2 | 1 | 0 | **0** |

The terms are fixed in [proposal/WITHDRAWN-VALUES.md](../proposal/WITHDRAWN-VALUES.md) (generated and checked by a test): *value in force* (set 1, unchanged), *inherited provisional value*, *proposed value* (none), *withdrawn value* with the editions that proposed it, the reason and the approval state. Withdrawn: seated-calf-raise / Calves 0.7 (editions 1 to 3) and seated-dumbbell-calf-raise / Calves 0.7 (edition 2). Kept: every legacy value. Nothing historical was deleted: editions 1 to 4 and registry versions 3 to 6 are frozen files.

The only record that differs from edition 4 is the class of the seated cable row (Principal / Weak to Unknown / Insufficient).

## 7. Generator evaluation (134 synthetic scenarios)

[proposal/EVALUATION-V5.txt](../proposal/EVALUATION-V5.txt). Variants: A the legacy set; P1 to P5 the values of editions 1 to 5 where the foundation is sufficient (a research variant that applies the reference values the rule itself does not apply because the legacy value is inside the plausible range); P6 the rule's own proposal of edition 5.

| Variant | Relations changed | Plans differing from A | Selection only | Effective sets/week | Cover | Hinges | Accessories | Supersets | Unexplained | V-X |
|---|---|---|---|---|---|---|---|---|---|---|
| A legacy | 0 | 0 | 0 | 105.52 | 10.52 | 8.00 | 40.78 | 0.00 | 0 | 0 |
| P1 edition 1 | 7 | 53 | 4 | 105.30 | 10.52 | 8.00 | 40.90 | 0.00 | 0 | 0 |
| P2 edition 2 | 8 | 61 | 8 | 105.24 | 10.52 | 8.00 | 40.90 | 0.00 | 0 | 0 |
| P3 edition 3 | 7 | 53 | 4 | 105.30 | 10.52 | 8.00 | 40.90 | 0.00 | 0 | 0 |
| P4 edition 4 | 6 | 53 | 4 | 105.30 | 10.52 | 8.00 | 40.90 | 0.00 | 0 | 0 |
| P5 edition 5 | 6 | 53 | 4 | 105.30 | 10.52 | 8.00 | 40.90 | 0.00 | 0 | 0 |
| P6 conservative (the rule's proposal) | 0 | 0 | 0 | 105.52 | 10.52 | 8.00 | 40.78 | 0.00 | 0 | 0 |

* The six relations of P4 and P5 (five hamstring-curl variants and the pushdown, at the reference 0.8 and 0.9) are the research variant, not the proposal: the rule proposes none. Their 53 plans are all attributed to those six relations (unexplained 0). The machine seated calf raise is not selected in any scenario; the dumbbell one is, which is why edition 2 differs in 37 plans.
* **Causes kept apart.** Edition 5 differs from edition 4 in **0 plans** and its set has the same hash (`10bdf97506f16068`): the change of this round (a class of one relation and labels) moves no coefficient, so no plan. The experiment "seated calves at 0.4" of the third round is not repeated, because the owner did not adopt it (it changed 37 plans and −0.85 effective sets/week). A regional experiment cannot be run without splitting the group in the catalog, which is not authorised and not recommended.
* Primary roles, V-X semantics and group definitions are not changed by this round; the dVx column (V-X semantics) is 0 for every variant, and the definition of `UpperBack` has no value effect, so none of these layers explains any difference.
* Reproducibility: the report and edition 5 files were produced in two independent processes and compared byte by byte (section 9). Hashes: A `1f18485ab8a3b807`, P1 `46e37219b56c8a1d`, P2 `084d684004109f4a`, P3 `46e37219b56c8a1d`, P4 `10bdf97506f16068`, P5 `10bdf97506f16068`, P6 `1f18485ab8a3b807`.
* **The scenarios are synthetic: they do not show that any variant improves hypertrophy and do not validate the model with users.**

## 8. Technical advances in F12 (no coefficient, set or priority involved)

Done: ledger of withdrawn values, generated and checked; protection of the historical registries (every frozen registry's files match its manifest; version 7 is the current one) and of the legacy set (its hash is the same in every evaluation, and the conservative variant is the legacy set); integrity tests of the owner's decisions, of Lanza's classification, of the foundation-without-link label (exactly the relations with a sufficient foundation and no link, none traceable) and of the extrapolation examples; the registry version 6 frozen under `history/registry-v6`. Still open and needing the owner: F12.5 (a reviewer must approve each proposed change; there are none), the per-link grading of abstract-only sources (76 abstracts), F12.6 (publication and activation; D-28).

## 9. Decisions that remain with the owner

1. The 28 `foundation-without-link` foundations: lower to Weak or keep (recommendation in section 5).
2. Whether the registry should carry the extrapolation category as an optional field (recommendation: not yet; the documentation is enough).
3. Whether `Calves` should ever be enriched with a structure of regions beyond the registry (recommendation: no, until several catalog exercises are measured per muscle).
4. Obtaining the full text of Lanza 2024 by an institutional route or a request to the author.

## 10. Limits

Lanza 2024 is read as an abstract; the upper-back evidence is EMG and anatomy from abstracts, and no trial measures the middle or lower trapezius or the rhomboids (a statement about the databases searched); the Calves evidence is one trial with a control-less within-person design and one abstract; the evaluation is a simulation on synthetic scenarios; the full `EngineConfig|Planning` suite is covered by CI.

## Reproduction

`TRAZO_DECIMALPROPOSAL5_WRITE=1`, `TRAZO_PROPOSALEVAL5_WRITE=1`, `TRAZO_WITHDRAWN_WRITE=1`, `TRAZO_F122_WRITE_REPORT=1`, `TRAZO_F123_WRITE=1` and `TRAZO_F126_WRITE=1` regenerate the files; the `_OUT` variants write elsewhere to compare two processes.
