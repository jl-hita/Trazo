# Catalog curation for the single-member tiers (D-31, F5.11)

Status: classification of the **candidate** set only; nothing here is read by the engine in force. The candidate stays inert, the engine stays 0.42.0, and no
exercise, coefficient, migration or seed was changed.

## What was asked and what was found

F5.10 showed that most accessory repetition comes from tiers with one member. The question was whether the catalog lacks good alternatives or merely classifies
them badly. The catalog-level map (`CatalogGapMap`, test project) lists, for every group, level and material, the members of the best eligible tier.

Where a tier has one member, the cause is one of:

| Cause | Where | What was done |
|---|---|---|
| Material: only one exercise of the best tier needs what the person has | Calves, hamstrings, lats, triceps, upper back, quadriceps and deltoids with dumbbells only; chest, calves, hamstrings, quadriceps and deltoids with no material | Nothing to curate: no alternative of quality was found (see the candidate sheets in the dossier). Kept, and documented as real scarcity |
| Small or stabilising muscle with few exercises (not evaluated for hypertrophy) | Forearms, rotator cuff, tibialis, erector spinae, obliques, hip flexors, adductors | Nothing to curate: the muscles are not hypertrophy targets of the model |
| A classification whose justification overstated the evidence | Biceps (incline curl High, preacher curl Medium) | **Re-grounded** (D-34): the tiers stay as they were, and the cells now say what the one trial shows and does not show |
| A classification the evidence supports, but whose effect on the generator costs muscle coverage | Deltoids (dumbbell lateral raise Medium, cable High) | **Not applied** (see below) |

## What changed

Two cells of the candidate set change their basis and rationale, not their tier. The incline curl stays High, provisionally, on its physiological rationale
(loaded at long muscle lengths), with low confidence. The preacher curl is Medium, out of prudence (D-34).

The only trial that compared the two (Kassiano et al., Int J Sports Med 2025; 63 young women, 8 weeks; abstract read only) reports small regional differences:
0.08 cm more proximal thickness for the incline curl and 0.10 cm more distal thickness for the preacher curl, and no overall difference among the results
reported. It compared the two curls with each other and with nothing else, so it does not show that either is better than the curls ranked Medium, and it does
not extrapolate to men or to trained people. Its regional result alone does not justify High for the preacher curl, and no global advantage over the other Medium
curls has been shown. **This is a decision of prudence, not a finding that the preacher curl is inferior or ineffective.** The lift cells, the contribution
coefficients, the selection rule and the catalog are untouched, and no cell claims the trial as direct evidence of its tier.

## What was evaluated and not applied

Ranking the dumbbell lateral raise with the cable lateral raise (one 8-week trial in trained adults found them similar). In the sequential walks it changes 74 % of
the hypertrophy blocks and **lowers the direct posterior-deltoid coverage from 56.9 % to 52.3 %** and the stated functions covered per walk from 8.62 to 8.52,
for 2.7 points less exact repetition. Muscle coverage is not traded for less repetition, so the cell stays as it was. This is a pending decision, not a refusal of the
evidence.

## Effect (four blocks, 65 hypertrophy and 69 strength scenarios)

Because the tiers equal the original tiers, the sequential walks of the final classification are **identical** to those of the classification before F5.11
(0 of 260 hypertrophy blocks and 0 of 276 strength blocks differ): exact repetition 80.7 %, 21.63 distinct exercises per walk, deltoid coverage 96.9 / 86.9 /
56.9 %, preacher curl used 6 times. F5.11 as first delivered (both curls High) was evaluated and superseded: it used the preacher curl 78 times and moved
repetition by +0.7 points and diversity by -0.11, with no measurable stimulus gain. Both reports are kept in the dossier.

## Limits

The biceps cells rest on one short trial in young women and the deltoid proposal on one in trained adults; the searches read abstracts, not full texts; a 2025 review found no
general advantage of long-length training for the biceps; the walks use synthetic profiles. See `selection-model-spec.md` for the model and the dossier for the
sources and the candidates that were not added.
