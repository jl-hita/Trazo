# Delivery 2: V-X, relation states and role apart from size

Status (24-12-2026): **Implemented and tested; Evaluated in isolation; not Approved for activation; nothing published, sealed or activated.** Stacked on delivery 1 ([DELIVERY-1.md](DELIVERY-1.md), PR #430), which sits on #429 and #428.
No coefficient, set, configuration or migration changes; the catalog column and `TrainingStimulus.Scale` are untouched (delivery 3).

## 1. Problem

* **V-X.** A sealed set could state a relation (exercise, muscle) that no catalog list names. Every counting consumer reads `TrainingStimulus.Of(primary, effectiveSecondary, stated)`, whose participation was decided by the lists: the value
  of such a relation was ignored without a word (187 relations written 0.1 in the #429 study "Z set only" world: the set said 0.1, the engine read 0). Two representations disagreed and the lists silently won.
* **Role tied to size.** V-O10 refused a set in which a primary muscle counted below 0.7 or a non-primary one counted 0.7 or more. That is the confusion D-3 forbids: the role is the catalog's explicit classification, the coefficient is a quantity.

## 2. Decision: one source of truth for each question

| Question | Source | Consumers |
|---|---|---|
| Does the muscle take part, and how much does one set count? | **the sealed set**, when it has a row for the muscle; otherwise the default of the lists (primary 1, effective secondary 0.5) | everything that counts: volume, delivery, ceilings, balance, statistics, recovery, dose, alternatives, time fit, superset overlap, strength breadth (D-2), the feedback and uncomfortable-exercise muscle checks |
| Which muscles are the exercise's primary muscles, and which are secondary? | **the catalog lists** (explicit classification) | selection slots, role (`PrimaryMuscleRole`), limitation areas, session feedback by muscle, the quality report's raw traceability counts, display |
| How big is the contribution (none, small, relevant, principal)? | the coefficient, through `MuscleContribution` (delivery 1) | the three threshold consumers of delivery 1 |
| Is anything stated at all? | `RelationState` (below) | tests, evaluation, review |

`TrainingStimulus.Of` now adds a muscle the set states above zero even when no list names it (still clamped to a whole set); a stated zero still removes a listed muscle; a muscle with no row keeps the default of the lists. The lists give defaults and the
role, the set has the last word on participation and size. No data is duplicated and nothing is synchronised: the engine never combines two active sources, it reads one resolved relation.

### The seven distinctions

`TrainingStimulus.Read(...)` returns a `ContributionReading(State, Value, Band, IsPrimaryRole, IsListedSecondary)`:

| Distinction | Where it lives |
|---|---|
| a relation exists | `State` is `StatedPositive` or `StatedZero` (a row in the set) |
| a contribution of zero | `State == StatedZero`, `Value == 0`: evaluated, does not count, whatever the lists say |
| a positive contribution | `Counts` (`MuscleContribution.HasAny`) |
| a relevant one / a principal one | `Band` (`IsRelevant` from 0.5, `IsPrincipal` from 0.7) |
| the explicit primary role | `IsPrimaryRole` (the catalog list), independent of `Value` |
| no evaluation or information | `State == NotStated` (`IsDefault`): no row, so `Value` is the default of the lists, or 0 when no list names the muscle |

Absence is never zero: the validator already refuses a new set that drops a row of its parent (V-C16, "absence is not zero"); in set 1 all 274 listed muscles have a stated positive row (`notStated=0`).

## 3. Validation

* One definition of a valid value: `MuscleContribution.OnScale` (0 to 1 in steps of 0.1, `decimal`, no approximate comparison) with `MuscleContribution.Refusal(value)` giving the reason. The sealed-set validator (V-C04) uses `Refusal`; its message now says why.
  The values 0.0 to 1.0 pass; 0.05, 0.15, 0.25, 0.33, 0.75, 1.1, -0.1 and 2 are refused; NaN, Infinity, an out-of-range number such as `1e400` and a quoted number never reach the set because a set stores `decimal` and its parser refuses them.
* The catalog layer (`ExerciseMetadataValidator`, `TrainingStimulus.Scale`, `AdminExercisesEndpoints.KeepGrading`) still has its own list of quarters and its whole-set rule for primaries: that is delivery 3, which makes it use `Refusal`.
* **V-O10 no longer couples role and size.** `PrimaryMuscleRole.Consistency` (V-O10) now refuses only an active entry without its primary list. A primary at 0.7, 0.8 or 0.5, a non-primary at 0.7 and a synergist at 0.5 coexist. The old size/role mismatches are reported by
  `PrimaryMuscleRole.Observations`: notes for reviews and reports, never validation, never repair. The role is not changed when a coefficient changes.

## 4. Compatibility

* Set 1 hash `1f18485ab8a3b807…` unchanged; its 274 rows are exactly the muscles the lists name (test `TheLegacySetAndTheCatalogColumnStateNoRelationOutsideTheLists`), so with legacy data `Of` returns exactly what it returned before, for every exercise of the catalog
  (`WithTheLegacyDataEveryExerciseCountsExactlyWhatItCountedBeforeVX`). The evaluation confirms it: 0 plans differ from the previous code in the three legacy worlds.
* Stored prescriptions copy the coefficients of the candidate and only for muscles the lists name; with legacy data nothing changes. A prescription stored with coefficients for a muscle no list names (not produced by the legacy data; the catalog validator has required
  "counted equals effective" since delivery of the column) would now count it. The risk is documented, not observed.
* F10 still resolves the set of each workout; the active configuration (1), the engine version and the F9.5 route are not touched.

## 5. Consumers

* **Modified:** `TrainingStimulus.Of` (all counting consumers inherit V-X); the "uncomfortable exercise" muscle check in `TrainingPlanService` (it read the lists to decide whether a muscle takes part; it reads the coefficients now).
* **Deliberately on the lists** (role, not participation): selection slots (`PrimaryMuscleGroups.Contains(...)` in the generator, balancer and need slots), `PrimaryMuscleRole`, limitation areas, feedback-by-muscle (which muscles to ask about), the quality analyzer's raw primary/secondary set counts "for traceability" (its effective volume already reads the coefficients), the historical completion of prescriptions stored before coefficients (`StoredStimulus`).
* **Still reading the coefficient:** every quantity consumer (volume, delivery, ceilings, recovery, statistics, dose, balance, alternatives, time fit).

## 6. Tests

* `Training/ContributionRelationTests` (31): V-X (a row outside the lists counts, a zero row removes a listed muscle, a missing row keeps the default), the distinctions of `Read`, whole-catalog equivalence with the formula before V-X, the legacy set and column state no relation outside the lists, the eleven tenths accepted by every layer, invalid values refused with one reason by V-C04, non-decimal numbers refused, legacy hash.
* Updated: the role tests (a primary at 0.4 is accepted and noted; a synergist at 1.0 is accepted, not promoted, and noted), the F12.6 primary-role evaluation, the #429 study (the "set only" relation now counts; the V-O10 column is "role/size notes"), the delivery 1 evaluation (the "Z set only" world is no longer a legacy world).
* `EngineConfig/DecimalContributions/Delivery2EvaluationTests` (2).
* Existing suites: `EngineConfig`, `Planning` and `Training` together: 5068 tests, 4911 passed, 156 skipped, 1 failed (16 m 34 s). The one failure was the committed F12.3 proposal evaluation (`muscle-evidence-registry/proposals/EVALUATION.txt`):
  its hypothetical worlds C and C2 state relations the lists do not name, which the engine now reads (blocks with another exercise list than A: C 242 to 233 of 260, C2 164 to 168); its legacy lines A and B are unchanged. The report was regenerated and its test passes (1 of 1);
  the earlier version stays in git history. The rest of the three suites was not run again after that regeneration.

## 7. Evaluation (isolated; `delivery-2/EVALUATION-DELIVERY-2.txt`)

134 scenarios, 15 worlds; two independent processes give the same file SHA-256 `ec985536774cf279e5421e23137d35578737b6e675fcba5cbda266cf38ac5ff8`.

| Measure | Result |
|---|---|
| A (legacy), B (#430, named predicates) and C (this code) in the three legacy-coefficient worlds | 0 of 134 plans differ, in each |
| Relations the engine ignored before V-X | 0 in the catalog and in set 1; 187 in the hypothetical "Z set only" world |
| Plans that move against the previous code | 132 of 134, only in "Z set only", and there they become the plans of "ZC set and list" (the same relations declared in the lists) |
| Plans that move in a world with no relation outside the lists | 0 (unexplained cases: 0) |
| V-O10 errors | 0 in every world; the 69 principal-size non-primary relations of the S0.7 to S0.9 worlds are only noted |
| Relation states in the current catalog | 274 stated positive, 0 stated zero, 0 not stated |

The wider coverage of the "Z" world (13.86 muscles with work against 10.52) is a property of the hypothetical values, not an improvement demonstrated for hypertrophy.

## 8. Limits

* No decimal coefficient exists or is approved. The catalog column and `TrainingStimulus.Scale` still admit quarters and require a whole set for a primary (delivery 3).
* A relation outside the lists counts for volume but is invisible to consumers that read the lists as role (slots, limitation areas, feedback): by design. A catalog entry that should be classed as a secondary has to be edited in the catalog, a separate, owner-approved act.
* The historical-prescription risk of section 4 is documented, not observed.
