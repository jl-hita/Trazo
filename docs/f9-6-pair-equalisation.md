# F9.6: the two pairs put at the same tier (decision D-43)

Status: **closed.** Applied to the candidate set; the candidate remains inactive. The owner accepted the effect on the direct lateral-deltoid coverage (86.9 % to 66.5 % of the blocks, in the candidate only; the rule in force still gives 86.9 %) and decided not to change any coverage criterion to compensate: no new requirement for the anterior or posterior deltoid, and no change to the evaluation to recover the old figure. Active configuration 1 and engine 0.42.0 are unchanged; `deploy.yml` still runs only by manual dispatch.

## Decision

The owner decided that the two pairs whose tiers were separated only by reasoning take the **most conservative common tier** of their two previous levels. Nothing goes up.

| Pair | Before | After | Group |
|---|---|---|---|
| `cable-fly` / `db-fly` | High (basis indirect, low) / Medium (reasoned, low) | Medium / Medium (both reasoned, low) | Chest |
| `cable-lateral-raise` / `lateral-raise` | High (indirect, low) / Medium (reasoned, low) | Medium / Medium (both reasoned, low) | Deltoids |

Only the two cable cells changed (`PAIR-FLY`, `PAIR-LATERAL` rationales). Both stay provisional with low confidence. Candidate set hash: `e8861ce8…` -> `98e588ae…`. Putting the two previous cells back gives exactly the previous hash, which is how the historical reports are still reproduced.

## What is and is not claimed

Three things are kept apart:

* **Functional equivalence**: both exercises of each pair do the same joint action against resistance (horizontal shoulder adduction for the fly, shoulder abduction for the lateral raise) and load the same muscle directly.
* **Biomechanical similarity**: the cable keeps tension nearer the long length and has a different resistance profile; the dumbbell does not. This is recorded as information, not as a demonstrated difference in growth.
* **Demonstrated hypertrophy equivalence**: not claimed. For the lateral raise there is one within-participant trial (Larsen et al., Front Physiol 2025;16:1611468, 24 resistance-trained adults, 8 weeks) with similar lateral-deltoid growth; it supports not ranking the cable higher, and it is one small trial. For the fly there is no trial comparing the two.

## Effect, measured with the existing sequential evaluator (same inputs, scenarios and seeds)

Report: `estudio-d27.txt` of the audit dossier; its SHA-256 is `21e50fa9a499faf0f20a3f9361b3ed65d2709e53b52cb30deada1d1823f94e81` in two independent test processes. Hypertrophy, 65 scenarios, F5.7 strict rule, before -> after:

| Measure | Before | After |
|---|---|---|
| Accessory holes that repeat the previous block's exercise | 80.7 % | 67.4 % |
| Distinct exercises per scenario | 21.63 | 24.05 |
| Families per scenario | 18.49 | 19.69 |
| Muscle groups per scenario | 9.66 | 9.66 |
| Holes decided by a single member of the best tier | 1787 of 3520 (50.8 %) | 1385 of 3548 (39.0 %) |
| ...of which deltoids / chest | 341 / 334 | 24 / 109 |
| Rule in force (legacy) repetition | 31.1 % | 31.1 % |
| Strength scenarios | unchanged | unchanged |

Blocks that train each deltoid portion directly (260 blocks), F5.7 strict, before -> after:

| Portion | Before | After |
|---|---|---|
| Anterior | 96.9 % | 96.9 % |
| **Lateral** | **86.9 %** | **66.5 %** |
| Posterior | 56.9 % | 58.8 % |

The lateral deltoid is trained directly in fewer blocks: with the cable lateral raise no longer the only High member, other Medium deltoid exercises compete for the slot. The posterior portion goes slightly up (the figure of 52.3 % mentioned earlier in the review did not materialise). Neither portion was optimised and no criterion changed: anterior and posterior deltoid direct work are not requirements. The lateral-deltoid figure is the one the owner should know about, because it is the price of the decision and the rule in force still gives 86.9 %.

The other changes in the report are the expected consequence: the holes that were decided by `cable-lateral-raise` (317) and `cable-fly` (224) now have a peer in the tier, so the exercise renews more often.

## Tests

`F96PairEqualisationTests` (same tier, more conservative of the two, low confidence, no direct-evidence claim, biomechanical difference documented, only the two cells differ, previous hash reproducible); historical reports (D-35) are rebuilt with `PreEqualisation`; the pinned hashes and the committed rehearsal report were updated.
