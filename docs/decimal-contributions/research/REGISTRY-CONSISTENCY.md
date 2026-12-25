# Registry consistency review (fourth round, registry version 7)

Method: scripted checks over the 479 inferences, 400 evidence links and 110 sources of version 6, looking only for inconsistencies that matter for eligibility, interpretation, traceability and reproducibility. No blind audit of every relation.

| Check | Result | Action |
|---|---|---|
| Direct hypertrophy evidence with an Insufficient foundation | none | none |
| Duplicate sources (same DOI or PMID) | none | none |
| Sources known by abstract only described as read in full | none found by text check | none |
| Evidence `documentConsulted` different from the source's `textAccess` | none (the validator enforces it) | none |
| Insufficient foundation with a class other than Unknown | none (the validator enforces it) | none |
| Solid foundation without a Direct hypertrophy link | none (the validator enforces it) | none |
| Study linked as Direct to variants it did not train | 19 links of Lanza 2024 (found and corrected in version 6) | none new |
| Class Principal or RelevantSynergist with a **Reasonable foundation and no evidence link at all** | **28 inferences** (16 biceps relations of rows and pulls as RelevantSynergist, 6 biceps relations of curls as Principal, 6 calf-raise relations as Principal): the foundation was inherited from the confidence label of the proposal of 2026-12-20 | Labelled `foundation-without-link` in version 7; **no value effect** (an inference with no Direct or Indirect link is not traceable under F12.3, so the foundation cannot move a value); whether to lower it to Weak is left to the owner |
| Principal or RelevantSynergist with a Weak foundation | 47 relations (23 Principal, 24 RelevantSynergist; one Principal fewer than in version 6); the class rests on reasoning on the movement or on EMG | Not lowered: the owner asked not to downgrade inherited relations automatically. The seated cable row, whose class rested on EMG alone and on a link that cannot be attributed to it, was returned to Unknown / Insufficient (see [UPPERBACK-EVIDENCE.md](UPPERBACK-EVIDENCE.md)) |
| Whole-programme growth results linked to a single exercise | the Rønnestad 2007 link to the seated cable row (Indirect, not attributable) | Kept as context; a test checks that it cannot be the only support of a class |
| Extrapolations between apparatus not identified | the examples of [EXTRAPOLATION-CATEGORIES.md](EXTRAPOLATION-CATEGORIES.md) | Documented; a test ties each example to the registry |
| EMG presented as hypertrophy | none: every EMG link is dimension `Emg` and the validator forbids a class from EMG alone | none |

## The 28 inferences with a Reasonable foundation and no link

16 biceps relations of rows and pulls (RelevantSynergist), 6 biceps relations of curls (Principal) and 6 calf-raise relations (Principal). The class of each is anatomical (the biceps flexes the elbow in a curl and assists in a row; the triceps surae plantar-flexes the ankle); no study of the registry is linked to them. The list is in `docs/muscle-evidence-registry/inferences.json`, flag `foundation-without-link`.

**Decision for the owner (no value effect):** lower these 28 foundations to Weak (a label correction), or keep Reasonable where the reasoning is anatomical and uncontested (a curl for the biceps). Recommendation: lower the 16 biceps relations of rows and pulls (a counting convention) and the 6 calf-raise relations (their only trial, Kinoshita 2023, is linked to the standing and the two seated raises, not to these six), and keep the curls; nothing depends on it, so a mass downgrade is not needed.
