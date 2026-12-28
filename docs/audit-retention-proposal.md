# Retention of the engine governance audit: proposal (decision pending)

Status: proposal of 28 December 2026. **Nothing here is implemented and no period is fixed.** It is a technical recommendation and a product policy to decide; it asserts no legal obligation. Where legal advice is needed it says so.

## What is being retained
`engine_audit_events`: one row per governance request (validate, publish, activate, rollback, catalog addition), including refused and rehearsed ones. Each row holds the time, operation, component, configuration ids, outcome, hashes, a short rejection code, the operator's reference, the role and the audit **pseudonym** (not the account; see [account-deletion.md](account-deletion.md)). With the pseudonym, a row about a deleted account no longer points to anybody.

Rows are tiny (about 1 KB) and rare (operations are performed by hand, in the order of tens a year). **Storage and query cost are not a factor** at any of the periods below; the decision is about purpose and risk.

## Purpose
1. Reconstruct who changed the engine that generates every user's plan, when, with which reviewed hashes, and what the configuration in force was.
2. Investigate an incident ("plans changed on the 3rd: what was activated?").
3. Show the history of publication, activation and rollback of each configuration.
4. Show that refused attempts (wrong proof, stale state) were refused.

Not a purpose: analytics, monitoring of people, or anything that needs the identity of a deleted account.

## Two classes of event
| Class | Events | Why it matters |
|---|---|---|
| Critical | `executed` publish, catalog addition, activate, rollback | They are the history of the engine. Configurations are sealed and never deleted, so the history of how each one came into force stays meaningful as long as the configuration exists. |
| Ordinary | `validated`, `not_valid`, `rehearsed`, `refused` | Useful for incident investigation in the months after; little value later. Refusals can show an attack but only recently. |

## Alternatives
| Alternative | For | Against | What it needs |
|---|---|---|---|
| **12 months, all events** | Smallest footprint; simple to explain | A rollback or activation of the year before disappears while its configuration is still sealed: the history is incomplete exactly when an old configuration is questioned; an annual review cycle may not span it | A purge mechanism (below) |
| **24 months, all events** | Covers two annual review cycles and the usual incident-discovery delay | Same gap for the oldest configurations | Same |
| **36 months, all events** | Longer reconstruction window | More time holding refusals and validations that nobody will read | Same |
| **Differentiated: critical without time limit, ordinary 24 months** (recommended) | Keeps what describes the engine; discards what only served investigation; no personal data is at stake for deleted accounts because the link is gone | Two rules to explain and to implement; "without limit" must be re-confirmed if the privacy notice is updated | A purge of ordinary events only; no purge for critical ones |
| **Keep everything, no purge** (today) | Nothing to build or get wrong | Pseudonymous data of living accounts is kept indefinitely without a stated reason; refusals accumulate | Nothing |

## Mechanisms (any alternative with a purge)
* The tables refuse `DELETE` and `TRUNCATE` by trigger on purpose. A purge must not weaken that for the application. The safe shape is a PostgreSQL function owned by the migration role, `engine_audit_purge(cutoff, classes)`, that disables the trigger for its own statement only, deletes the matching rows, and is executed by an operator by hand (or by a scheduled job that runs as that role), never by the web application's role.
* Before each purge, append a summary event (a counted tombstone: period, classes, number of rows, hash of the deleted ids) so the purge itself leaves a record. This needs one more `Operation` value and nothing else in the schema.
* **Batch deletion consequences:** it is irreversible; take the daily encrypted backup first ([backups.md](backups.md)), which also still contains the rows until its own rotation (the period must account for that); delete in bounded batches inside a transaction; never touch rows of a configuration still in force.
* **Irreversible anonymisation instead of deletion:** since the link to the account is already deleted with the account, ordinary events could instead have their pseudonym replaced by a fixed placeholder after the period (same function, an `UPDATE` instead of a `DELETE`). It keeps counts and dates and removes even the pseudonymous continuity. It is the gentlest option for the ordinary class, and it needs the same function.

## Recommendation
Differentiated: **keep critical events for as long as the configuration they concern exists; keep ordinary events 24 months**, then either delete them or replace their pseudonym by a fixed placeholder (anonymise). Implement the purge as a manually executed function with a tombstone, not as an automatic job, until the first purge has been done and reviewed. Do not start purging until the privacy notice describes this processing (administrators only, no end users), which is a decision to take with legal advice.

## The decision needed from the owner
Choose one:
1. Differentiated policy as recommended (critical: with the configuration; ordinary: 24 months; at expiry: delete or anonymise).
2. The same with another period for the ordinary class (12 or 36 months).
3. A single period for everything (12, 24 or 36 months).
4. Keep everything for now.

and, for any option with a purge, whether expiry **deletes** or **anonymises**, and whether the first purge is run by hand. When decided, the implementation is one migration (the function and one `Operation` value), a runbook paragraph and a PostgreSQL test of the purge.
