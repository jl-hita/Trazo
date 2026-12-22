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
| A classification that does not reflect the evidence | Biceps (incline curl High, preacher curl Medium) | **Corrected**: both curls ranked High on the trial that compared them |
| A classification the evidence supports, but whose effect on the generator costs muscle coverage | Deltoids (dumbbell lateral raise Medium, cable High) | **Not applied** (see below) |

## What changed

Only two cells of the candidate set: `incline-db-curl` and `preacher-curl` for the biceps are both High, `DirectEvidence`, low confidence, rationale
`REGION-BICEPS`: an 8-week trial in 63 young women found the incline curl grew the proximal elbow flexors slightly more and the preacher curl the distal ones
slightly more (differences under a millimetre; the abstract reports no overall difference). They are two different regional emphases with no demonstrated superiority, so they rank together. The trial does not show that either is better than the other curls, and it was read from the abstract only; the cells say so and stay provisional (D-34). The set hash changes; the lift cells, the contribution
coefficients, the selection rule and the catalog are untouched.

## What was evaluated and not applied

Ranking the dumbbell lateral raise with the cable lateral raise (one 8-week trial in trained adults found them similar). In the sequential walks it changes 74 % of
the hypertrophy blocks and **lowers the direct posterior-deltoid coverage from 56.9 % to 52.3 %** and the stated functions covered per walk from 8.62 to 8.52,
for 2.7 points less exact repetition. Muscle coverage is not traded for less repetition, so the cell stays as it was. This is a pending decision, not a refusal of the
evidence.

## Effect of what was applied (four blocks, 65 hypertrophy and 69 strength scenarios)

Exact accessory repetition 80.7 % to 81.4 %; distinct exercises 21.63 to 21.52 per walk; families 18.49 to 18.38; direct anterior, lateral and posterior deltoid
coverage unchanged (96.9, 86.9, 56.9 %); single-member best tiers 68.4 % to 64.5 % of the accessory holes; the preacher curl is used 78 times instead of 6; 17 % of
the hypertrophy blocks change and 12 of 65 walks; strength walks are identical. The change is **a correction of the classification, not a gain in variety**, and it
is reported as such.

## Limits

Both changes rest on one short trial each, in women (biceps) or trained adults (deltoids); the searches read abstracts, not full texts; a 2025 review found no
general advantage of long-length training for the biceps; the walks use synthetic profiles. See `selection-model-spec.md` for the model and the dossier for the
sources and the candidates that were not added.
