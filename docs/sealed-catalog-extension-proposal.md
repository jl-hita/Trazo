# Proposal: a sealed configuration that covers the current catalog (prepared, NOT sealed, NOT activated)

Status: 27 December 2026. Nothing in this document or in its tests seals, publishes or activates anything, changes configuration 1, a coefficient or a priority, or touches production.

## 1. Exact cause of the blocked deployment

* The seed of the release in production (`4fd8348d78e3…`, 20 December) has 153 exercises, 152 active. The seed of `main` has 155, 153 active. The difference is exactly two exercises added on 22 December by the owner's provisional authorisation (D-35, `alternatives-d35.md`): `dumbbell-pullover` (**inactive**) and `seated-dumbbell-overhead-tricep-extension` (**active**).
* No engine column (`muscleContributions`, `selectionPriority`, `liftSpecificity`, `isActive`) of any of the other 153 exercises differs between the two seeds. Both added exercises are deliberate and consistent with `alternatives-d35.md`; neither is an accident of the seeder.
* Configuration 1 was captured from the catalog table on 20 December, so it does not contain them. The engine reads only sealed content, so the exercise is *unknown* to it; the deployment smoke requires both providers to cover **every active** exercise, and found 152/153 in `contribution-provider-covers-catalog` and `priority-provider-covers-catalog`. The pullover is inactive and not counted.
* Why CI did not see it: the existing smoke test builds the sealed content from the *current* seed, so it always covers it. The new `SealedCatalogExtensionProposalTests.TheFailureOfTheDeploymentIsReproducedWithConfiguration1AndTheCurrentCatalog` uses the reference of configuration 1 instead and reproduces the failure (2 failed checks, `152/153` each).
* Side effect already in production: the new release's seeder ran once and inserted both rows into the catalog table (155 rows, 153 active). The previous release keeps running; it reads sealed content, so it never selects them.

## 2. The proposal

`set 2` / `priority model 1` = configuration 1 plus the two exercises, with exactly the values the seed says (`Reference/sealed-1-reference.json` is the reference of configuration 1; the real hashes must be compared with the production dry run `dotnet Trazo.Api.dll --engine-capture-dry-run`).

| | Reference of configuration 1 | Proposal |
|---|---|---|
| Exercises in the set | 153 (152 active) | 155 (153 active) |
| Contribution set hash | `60b27c64714571bff49ce0619361234c60773bb0fbc58c5047425e6508697424` | `caafb98f4ffe57453252cb3a29d81a2dfe8b2200de9615655e979255963c9aa7` |
| Priority model hash | `8947d3031a4251edb38ae2e167fd96edf957481faf84b6a982a28d178f028772` | `ce613643ff65d11a8c1f503a2e193a85da0659aeaca6bd401a2d745990833b09` |
| Values changed in existing exercises | — | **0** of 153 |

New values (the only difference):

| Exercise | Contributions | Selection priority | Lift specificity | Active |
|---|---|---|---|---|
| `seated-dumbbell-overhead-tricep-extension` | Triceps = 1 | 50 | none | yes |
| `dumbbell-pullover` | Lats = 1, Chest = 0, Triceps = 0 | 50 | none | no |

* No muscle function is stated for either (`muscleFunctions` is empty): nothing is declared as `NotEvaluated` here because the legacy set has no such state; the decimal model keeps them *not stated* in its own candidate (`docs/decimal-muscle-model.md`). The two zeros of the pullover are the seed's, listed explicitly; they are not new evidence.
* Nothing was converted from absence of evidence into a number, no classification changed, and the selection logic was not touched.

## 3. Validation done (offline, in memory)

`SealedCatalogExtensionProposalTests`: configuration 1 reference accepted (153 rows) and fails the smoke exactly as production did; the proposal is accepted without findings, keeps every existing value byte for byte (canonical form), adds exactly the two ids to both contents, passes the **full** smoke (19 checks, `153/153` in both coverage checks), and is reproducible (same hashes from the capture and from `LegacyContent`). Not done: a comparison of generated plans between the two contents (see risks).

## 4. Impact and risks

* Selection: while configuration 1 stays in force the engine skips the new exercise; with the proposal it becomes selectable in triceps holes, below `overhead-tricep-extension` (66). That is what the owner authorised in D-35, but its effect on generated plans has **not** been measured here; the shadow comparison (`engine-shadow-comparison.md`) with the proposal as candidate is the way to measure it before activating.
* Volume and statistics: plans already generated keep the configuration they were generated with; the new exercise only affects new plans.
* Hash comparison: the reference is derived from the seed of the deployed release, not from the production table; if the dry run in production gives different hashes for configuration 1, stop and investigate before anything else.

## 5. What blocks sealing today (separate from the decision)

1. `EngineConfigPolicy.F9` allows only `legacy` and `priorities`; a `coefficients` change is refused by design (V-E11/V-E12). A set that adds exercises is a coefficients change.
2. V-E05: one manifest changes only one of coefficients, priorities or selection. The proposal changes the set **and** the model (both need the new ids for the smoke). Either the rule gets a narrow, explicit exception for *adding exercises without altering existing entries*, or the change is two steps (priorities first, which V-P03 allows because the catalog has the ids; then coefficients).
3. `EngineConfigOperations` publishes only the objective-priority candidate; there is no operation that publishes a contribution set.
4. Criterion 18 of `f9-activation-request.md`: no authenticated path exists to publish or activate on a real database.

Each of these is a design/security decision for the owner; none was changed here.

## 6. Procedure once decided (not executed)

1. Owner decides the shape (section 5) and authorises the code that implements it; review and merge it with its tests.
2. In production run `--engine-capture-dry-run`; compare the hashes of configuration 1 with the table above (reference column). Different hashes stop the procedure.
3. Rehearse publish → activate → roll back on a disposable database; run the shadow comparison for the effect on plans.
4. With explicit authorisation, publish and activate the new configuration (authenticated path), confirm `/health/ready` shows the new ids and hashes.
5. Only then request `Deploy TRAZO` again for a commit of `main`; the smoke now covers 153/153.
6. Rollback of the configuration: a new activation line pointing at configuration 1 (the history is not edited).

## 7. Alternatives the owner may still choose

Set the exercise inactive in the seed, or relax the smoke. Neither was done: the owner asked for neither.

## 10. Result (28 December 2026)

The proposal is now carried by a first-class configuration kind, `catalog_addition` ([catalog-addition.md](catalog-addition.md)): one atomic publication writes the new set, the new priority model and the manifest, proven to change nothing that exists, with the declaration shipped as `Seeds/engine-addition-d35-two-exercises.json` and compared with the catalog rows. Sections 5 and 6 above describe the situation before that; items 1 to 3 of section 5 are resolved in code, item 4 (the authenticated path) exists and is switched off. **Nothing was sealed, published or activated in production.**

Shadow comparison of configuration 1 against the proposal (`TRAZO_SEAL_PROPOSAL_REPORT_DIR`, 72 synthetic scenarios, 4020 decisions, the real generator and the real catalog, offline; not an observation of production):

* 32 decisions change (0.8 %), all of kind *Rotation*, severity *Relevant*, none *Unexplained*, none *PotentiallyCritical*.
* They are in 18 of the 72 scenarios (hypertrophy 12, strength 6), all with dumbbells and a bench only, all in the **second** block: the seated overhead extension takes the place of the standing one in the rotation. The first block is identical in all 72.
* Gym and no-equipment scenarios do not change. The pullover never appears. Sessions, slots, distinct exercises, patterns and muscles with primary work are the same on both sides; the exercises kept from one block to the next go from 928 to 910.
* Not measured: effects on real users' plans, which this synthetic grid cannot show.
