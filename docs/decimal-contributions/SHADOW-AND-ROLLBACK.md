# Shadow evaluation and rollback of a decimal set (procedure, not executed)

Nothing here is executed by the chain. It reuses the architecture that already exists (F5 shadow, F9 publish/activate/rollback, F10 history) and states what is missing. Every step after the first needs the owner's explicit authorisation.

## What already exists

| Need | Where | State |
|---|---|---|
| A candidate is evaluated against the one in force, offline, with the real generator | `Application/EngineConfig/OfflineShadowService.cs`, `docs/engine-shadow-comparison.md` | Built and tested; no caller in production |
| A candidate set is stored, immutable and hashed | `engine_contribution_sets`, `EngineConfigStore` (F3, F9) | Built; set 1 is the only one |
| A candidate is published without being activated | F9 publish (idempotent, never touches the activation log) | Built; rehearsed on disposable databases |
| Activation and rollback append a line; nothing is edited | F9 route and `docs/f9-7-activation-rehearsal.md` | Built; rehearsed on disposable databases |
| History is read with the configuration it was made under | F10 (`F10HistoryTests`), `docs/decimal-contributions/REVIEW.md` | Built; proven with a synthetic set 2 |
| Relations only the set states are detectable | `ContributionReadingGuard` | Built (#433) |

## What is missing

1. **Policy.** `EngineConfigPolicy.F9` admits only the change kinds `legacy` and `priorities`; "a coefficients change is another step ... no stage of F9 can activate one". A decimal set cannot be activated until a policy admits `coefficients`. That is a code change with its own validation; it is not in this chain.
2. **Approved values.** `approvals.json` of the proposal is empty. The builder of the experimental set uses variant D; with approvals it must read `ProposalSet.ApprovedValues()` instead.
3. **The owner's authorisation** for each step below.

## Sequence

1. **Approve.** The owner records, per relation, Approved or Rejected in `approvals.json` (reviewer and date, bound to the proposal hash). Unapproved relations keep their legacy value.
2. **Rebuild the experimental set** from the approved values (same builder, same validation, new hash). Still a file.
3. **Offline evaluation** in a disposable database: seal the set as set 2 and a configuration 2 (`changeKind: coefficients`) there, and run `OfflineShadowService.RunAsync` against it. Read the report as in this chain's `EVALUATION-ABCDE.txt`: plans that change, by cause (coefficients, V-X), unexplained differences must be 0. Nothing touches production.
4. **Publish to production** (separate authorisation): publication does not activate; the set is immutable from then on. Confirm the list of `ContributionReadingGuard` is empty or reviewed.
5. **Shadow in production** (separate authorisation): `ShadowSnapshotsAsync(2)` resolves the configuration in force and the candidate together; only reads. Compare as in step 3 with real catalog and profiles.
6. **Activate** (separate authorisation, policy extended, authenticated route with a second factor, as F9.7 rehearsed). New plans use set 2; blocks already generated keep their stamp and their stored coefficients (F10).

## Rollback

* **Before activation:** nothing to roll back; do not publish, or leave the set published and inactive (an inactive published set affects nothing).
* **After activation:** the F9 rollback appends an activation line for the previous configuration; nothing is edited or deleted. Blocks generated under set 2 keep set 2 for their own statistics through their stamp; new blocks use the restored set. A block generated while set 2 was in force keeps the coefficients it was planned with.
* **Triggers to roll back:** a plan that fails to generate (`fail` above 0 in the shadow), an unexplained difference above 0, a relation the guard lists that nobody reviewed, a statistics view whose totals move for recorded workouts (it must not: history is read with its own set).
* **Not reversible by rollback:** a published set (immutable) and a stored block's own coefficients; both are harmless while inactive.

## Decisions that need the owner

1. Whether to adopt any of the values at all. The evidence moves one (`seated-calf-raise` Calves 1.0 to 0.7); the reference values of 2026-12-20 for the other relations are blocked by the foundation (variant C), and D's six other moves lie inside the plausible range, where the evidence cannot tell them from the legacy values.
2. Whether the engine may be extended to activate a `coefficients` change (the policy of F9).
3. Whether the first decimal set should wait for the full text of the sources that back direct hypertrophy links and are only known by abstract, or proceed with the provisional values.
4. Whether to store a snapshot of the lists with each prescription (removes the two limits of REVIEW.md, needs a migration), decision D-52.
5. Whether to integrate #428 to #432 (and #433 to #435) and in what order (REVIEW.md section 4).
