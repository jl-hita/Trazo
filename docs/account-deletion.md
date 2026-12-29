# Account deletion, data export and retention

This page is the technical source for the privacy policy and the Google Play "Data deletion" form.
**Public deletion URL:** `https://trazostrength.duckdns.org/account/delete`

## Ways to delete an account

| Way | How |
|---|---|
| In the app | `GET /api/v1/account` tells the app what to ask for and what to warn about; then `DELETE /api/v1/account` (or `POST /api/v1/account/delete` for clients that cannot send a DELETE body) with recent re-authentication. |
| On the web, without the app | `GET /account/delete` (public page, Spanish) -> the user types their email -> `POST /api/v1/account/deletion-request` -> email with a link -> `GET /account/delete/confirm?token=...` shows an explicit confirmation -> the button posts to `POST /api/v1/account/deletion-request/confirm`, and only then the data is erased. |
| By an administrator | `DELETE /api/v1/admin/users/{id}` (superadmin only) with `{"confirmEmail": "<the account email>"}`. Not allowed on one's own account. The Users page of the console has a "Delete account permanently" box that asks to type the email. |

### Re-authentication (in the app)

Body of `DELETE /api/v1/account`: `{ "password": "..." }` **or** `{ "idToken": "<Google ID token>" }`, plus `"code"` when the account has
two-factor authentication (TOTP or an unused recovery code).

- Accounts with a password need the password. Google-only accounts need a Google ID token issued in the last 5 minutes whose
  subject is the linked Google account.
- Wrong answers count towards the sign-in lockout (5 failures -> 15 minutes). The route is also rate limited per IP.
- Answers: `200 {deleted, playSubscriptionNotCancelled, manageSubscriptionUrl}`, `403 reauthentication_failed`,
  `409 last_superadmin`, `401`.
- The last active superadmin can never be deleted (`GET /api/v1/account` reports `canDelete: false`).

### Web flow guarantees

- `POST /api/v1/account/deletion-request` (form or JSON) **always** answers the same (`202`), whether or not the email has an account,
  is malformed or is rate limited. The email is sent in the background so the response time does not reveal it either.
- Limits: 10 requests per hour per IP and 3 links per hour per email address (counted for any address, known or not).
- The link uses `EmailActionToken` (purpose `delete-account`): single use, valid for 30 minutes, stored only as a SHA-256 hash, and a new
  request invalidates the previous link. Opening the link deletes nothing; the confirmation page needs a click on a POST form. Accounts with
  two-factor authentication must also enter a code there.
- The link base is `Account:PublicBaseUrl` (default `https://trazostrength.duckdns.org`), not `Email:ActionBaseUrl` (which may be an app
  deep link) and never the request's `Host` header.
- The page is plain HTML with no JavaScript and no external resources. CSP: `default-src 'none'; style-src 'sha256-...'; form-action 'self';
  base-uri 'none'; frame-ancestors 'none'`; also `no-store`, `no-referrer`, `nosniff`, `X-Frame-Options: DENY`.

## Health data consent

Injury areas, pain and discomfort marks, illness as a reason and the optional body data used to estimate calories (weight, height,
sex, year of birth; `body_profiles`, erased on withdrawal) are health data (GDPR art. 9). Endurance activities (`cardio_activities`)
are training history: kept on withdrawal, deleted with the account. The app asks for an explicit, optional
consent the first time one of them is about to be entered; `GET /api/v1/account` reports it as `healthConsent`.

- `PUT /api/v1/account/health-consent` `{"consent": true}` records the date it was given.
- `{"consent": false}` withdraws it and erases, in one transaction: the injury areas of every plan and of the generation traces; pain and
  discomfort marks of sessions, sets and exercise feedback; "illness" and "pain" as reasons (they become "other"), and so does
  discomfort as the reason a plan was archived; adaptations and volume
  decisions explained by pain or injuries; and the pain counters of the learning history.
- Training history (sessions, sets, loads) stays. Free-text notes and review messages are the user's own words and are not rewritten;
  deleting the account removes them.
- The server does not refuse health data without the consent yet: older versions of the app do not send it, and silently dropping a pain
  report would be unsafe.

## What is deleted

Everything is removed in one database transaction (explicit deletes, children first; each step checks that no row is left, otherwise the
whole transaction is rolled back). All sessions end with it: refresh tokens are deleted and access tokens are rejected because the user no longer exists.

| Table | Content |
|---|---|
| `users` | email, name, password hash, Google subject, 2FA key, time zone |
| `device_tokens` (push), `refresh_tokens`, `auth_challenges`, `auth_recovery_codes`, `email_action_tokens` | sessions, 2FA challenges, recovery codes, email links |
| `subscriptions` | Google Play purchase (including the encrypted purchase token) |
| `training_plans`, `training_plan_phases`, `training_mesocycles`, `planned_sessions` | profile (limitations, equipment) and the plan |
| `pain_holds` | what a pain report is holding back and when the person said it was gone (health data: also erased when the consent is withdrawn; in the export as `painHolds`) |
| `workout_logs`, `workout_set_logs` | logged sessions: loads, repetitions, RIR, recovery, **pain reported, free notes** |
| `plan_adaptations` | changes the engine made to the plan |
| `muscle_week_observations` | per muscle and week observations (deleted before the plans; an anonymous copy of the counters is kept, see "Anonymous engine research") |
| `longitudinal_decisions` | audit log of every volume decision of longitudinal learning (deleted before the plans; an anonymous copy of the structured fields is kept) |
| `frequency_proposals` | proposals and decisions to reorganise the training days (deleted before the plans) |
| `waitlist_entries` | the landing waitlist row with the same email as the account (not linked by id; matched by the normalised email) |
| `feedback_entries` | comments sent from the app ([feedback.md](feedback.md)): deleted |
| `plan_review_requests`, `plan_review_messages` | manual plan reviews: the user's conversations (may contain health data) are deleted; when an administrator is deleted, their reviews go back to the queue and only the reference to them is cleared |

A test (`EveryTableOfTheModelIsEitherDeletedWithTheAccountOrKnownNotToBePersonal`) walks the EF model and fails if a table exists that is
neither in `AccountData.UserOwned` (deleted) nor in `AccountData.NotPersonal` (catalog, settings, anonymous research). Add new user tables to `AccountService` too.
A second test walks the two research tables and fails if they gain an id of a person or plan, a foreign key, a date, a free-text column or an unexpected type.

## What is kept, and why

- **Nothing that identifies the user is kept in TRAZO**, except what the next section describes, which is anonymous and is not about the
  user any more. Subscription payments are processed by Google Play, which is the merchant of record and
  keeps the legally required billing records; TRAZO holds only a verified cache of the purchase, which is deleted with the account.
  No anonymised subscription record is retained (it would add no legal value and would keep a purchase fingerprint).
- **Audit log:** one line `Account deleted: subject <16 hex of a SHA-256>, initiated by self|web-link|superadmin <id>, N rows removed.`
  The subject tag is not reversible and there is no email or name. (For admin deletions the acting superadmin's id is logged.)
- **Backups:** if the server database is backed up, deleted data disappears from backups when they rotate out. State the backup retention in the policy.

## Anonymous engine research (kept on purpose)

**Status: needs legal review before the privacy policy that mentions it is published.** The design below is meant to be anonymous in the
sense of recital 26 GDPR (nobody can single the person out with means reasonably likely to be used); that is a legal judgement, not only
a technical one, and it has not been made by a lawyer or a DPO yet.

When an account is deleted, `AccountService.DeleteAsync` first copies a few allowed fields into two tables **in the same transaction** as
the deletes (so a failed deletion rolls the copy back and leaves no orphan rows), and then deletes everything else as described above.
The copy is built by `EngineResearchSampler`, which works by allow-list.

| Table | What it holds | Source |
|---|---|---|
| `engine_research_observations` | per muscle and plan period: `Period`, `MesocycleSequence`, `IsDeload`, `Muscle`, `Quality`, `Reason`, prescribed/performed sets, sessions planned/done, exposures, completed and below-range sets, performance change %, performance samples, fatigue signals, feedback / low-stimulus / discomfort answers, pain sessions, `ReturnFromAbsence` | `muscle_week_observations` |
| `engine_research_decisions` | `MesocycleSequence`, `Muscle`, `Action`, baseline / previous / proposed sets, analysed period range, `PolicyVersion` | `longitudinal_decisions` |

Both tables also repeat a **generalised plan profile**: goal, experience, split, readiness (`Regular`, `New`, `Returning`), engine version,
sessions per period (capped at 7) and plan length rounded **up to a multiple of 4** weeks (capped at 52).

### What is deliberately NOT copied

- Any user id, plan id or original row id; nothing maps the new random row ids back to the old ones, and no mapping is stored anywhere
  (a stored mapping would make it pseudonymisation, which is still personal data).
- Dates and times of any kind (`ProcessedThrough`, `UpdatedAt`, `CreatedAt`, plan start date, time zone, training days, `PerformedAt`).
- `LongitudinalDecision.Reason` (generated prose) and `SignalsJson` (unversioned JSON): they could carry anything, so they are dropped.
  `MuscleWeekObservation.Reason` is kept only if it is one of the closed codes the observer writes (`deload`, `preparation`, `pain`,
  `return_from_absence`, `date_unreliable`, `no_valid_exposure`, `low_completion`); anything else becomes null.
- From the plan: `Limitations`, `MusclePriorities`, `AvailableEquipment`, `ExcludedExerciseIds`, `Seed`, `TrainingDays`, exact `TotalWeeks`,
  `StartDate`, macrocycle texts. Text fields that are copied (goal, experience, split, muscle, versions) must match a strict token pattern
  (letters, digits, `_`, `-`, at most 30-40 characters) or are dropped; a row whose muscle or action is not a valid token is not exported.
- Workout logs (notes, pain, dates), exact weights, reviews and messages, emails, names, anything free-text. These are deleted as before.

### Consent: `ResearchConsent`

`users.ResearchConsent` (default **false**), set by `PUT /api/v1/account/research-consent` `{ "consent": true|false }` and reported in
`GET /api/v1/account` as `researchConsent`. It is optional, revocable at any time and never a condition of using the app (the Android
client has no screen for it yet; the backend is ready).

- **Without consent (default):** the rows are written independent of each other (`SampleGroupId` is null). Each row is one
  muscle-week counter plus a generalised profile; rows of the same person cannot be linked to each other.
- **With consent:** the rows of one deleted plan share a `SampleGroupId`, a **new random Guid per deletion** (not derived from the plan id
  or anything else, not stored elsewhere). It lets the engine study sequences (what happened after a volume decrease). This is the
  riskier of the two modes, because a long, unusual sequence can start to single someone out; that is why it needs the opt-in.

### Anonymisation criteria applied

1. No direct identifier and no foreign key (a test fails if the tables get a `UserId`/`PlanId`/email/name/text/date column or any FK).
2. No stored mapping to the original ids.
3. Allow-list copy: numbers, flags, closed vocabularies, tokens; never free text.
4. Generalisation of quasi-identifiers (plan length in bands, sessions capped, no dates, no limitations or equipment).
5. Linkage only with explicit opt-in, through a random id.

### Known limits (for the legal / DPO review)

- No k-anonymity threshold is enforced: a deleted account with a very unusual profile still produces rows. If the review asks for one,
  suppress rows whose (goal, experience, split, band, engine version) combination has fewer than k members, at write or at analysis time.
- The pain counters (`PainSessions`, `DiscomfortAnswers`, `Reason = pain`) are health-related in origin. They are counters with no
  person, date or body area attached, but this is the part to look at first under art. 9 GDPR.
- Rows cannot be erased on request after deletion (nobody can be identified), which the privacy policy states.
- The two tables are not part of `AccountData.UserOwned`; they are in `AccountData.NotPersonal`, with the reasoning in a comment there.
- Database backups taken before a deletion still contain the original rows until they rotate out.

## Application logs (`app_logs`)

The application never writes emails or names to the log: only user ids (random GUIDs) in a few warnings (for example a rejected purchase),
and exception texts. On deletion, log lines containing the user's id are removed (best effort, PostgreSQL only). Everything else is purged
by the log retention (30 days by default, editable in Settings). Mail-sending failures are logged by exception type only, because SMTP errors can quote
the recipient. Reverse proxy access logs (nginx) hold IPs and URLs (the confirmation URL contains the single-use token) and rotate under the host's policy.

## Google Play subscription

Deleting the account does **not** cancel the Google Play subscription. The API does not cancel it on the user's behalf: the Play Developer API can
cancel or revoke a subscription, but it needs a service account with financial permissions, `revoke` refunds money, and a failure would leave a
deleted user still being billed without any warning. Instead:

- `GET /api/v1/account` -> `deletion.playSubscriptionNotCancelled`, `deletion.warning` and `deletion.manageSubscriptionUrl` so the app warns first;
- the deletion answer repeats `playSubscriptionNotCancelled` and `manageSubscriptionUrl`; the web page and the email say it too.

A Play notification (RTDN) for a purchase that is no longer linked is ignored.

## Export (access and portability)

`GET /api/v1/account/export` (signed in) returns a JSON file (`Content-Disposition: attachment`), version `2`:

| Part | Content |
|---|---|
| `account` | identity, sign-in methods, language, time zone and both consents |
| `plans`, `blocks` | plans with phases, sessions and prescriptions; each block with the context it was generated from |
| `workoutLogs` | sets, pain, notes, when it was done and the post-exercise answers |
| `adaptations`, `sessionAdjustments`, `longitudinalDecisions`, `muscleObservations`, `frequencyProposals` | what the plan changed and why |
| `reviews` | manual review requests and their messages (the team's internal lines and identities are left out) |
| `feedback` | comments sent from the app |
| `subscriptions`, `premiumGrants` | product, state, dates and Premium time |
| `referrals`, `campaign` | the account's code and invitations (other people are not identified) and the campaign it came from |
| `community` | Comunidad: groups and alias used in each, kudos, blocks, reports and invitation dates of the account (nobody else is identified); deletion removes or unlinks all of it ([community.md](community.md)) |
| `devices`, `notificationDevices` | sessions and phones registered for notifications, without tokens |
| `productEvents`, `waitlist` | usage milestones and the waitlist entry of the same email |

It never contains password or token hashes, the 2FA key, recovery codes, or purchase or notification tokens. Application logs
and anonymous error tickets are not included. `AccountData.Exported` maps every personal table to its part, and a test fails
when a table is missing.

## Operations

- **nginx:** the Angular fallback would swallow `/account/delete`. The block is in `deploy/nginx/trazo-site.conf`; apply it on the
  server with `sudo bash deploy/scripts/install-trazo-nginx.sh` (see the deployment runbook). Do not add a `Content-Security-Policy`
  in nginx for that path.
- **Email:** SMTP must be configured (Settings); otherwise the web flow answers normally but no link is sent.
- **Migrations:** `20261114140000_UserTimeZone` adds `users."TimeZoneId"`; `20261203100000_EngineResearchSamples` adds `users."ResearchConsent"` and the two research tables.

## Health data needs consent

The API enforces the consent given in the app (`PUT /api/v1/account/health-consent`):

| Request without consent | Answer |
|---|---|
| Creating a plan with injury areas, adding one to a plan, or omitting a session for illness | `403 health_consent_required` |
| Registering a workout with pain, discomfort or illness | The workout is saved **without** them (reasons become "other"), nothing is adapted from it and the answer says so |

A workout is never refused, so nothing queued on a phone is lost. Removing injury areas needs no consent. Data stored before
this rule is not touched; withdrawing the consent erases it.

## Engine governance audit

`engine_audit_events` records what superadmins did with the engine configurations (who, what, outcome). It is append-only (application and PostgreSQL triggers refuse updates and deletes) and is **not deleted with an account**. What keeps it from identifying a person is a **pseudonym** (migration `20261228140000_EngineAuditActors`).

### Design
* Each account that takes part in a governance operation gets a random audit identifier (`aa-` and 24 hexadecimal characters of cryptographic randomness). It is **not derived from the account id** and cannot be computed from it.
* The only record that ties the two is a row of `engine_audit_actors (UserId, AuditActorId, CreatedAt)`. It is not append-only; it has a foreign key to `users` with `ON DELETE CASCADE`, and `AccountService` also deletes it explicitly. Deleting the account therefore removes the link even if the delete is done outside the application, and a request that is in flight while the account disappears cannot recreate it (the foreign key refuses the row; `EngineAuditActors.ResolveAsync` returns nothing).
* The data export of the account includes its pseudonym (`EngineAuditPseudonym`), so a superadmin can see which identifier their governance events carry.
* Events store `AuditActorId` and never the account id (`ActorUserId` stays null; it exists only because installations with older events have it). Sealed configuration notes ("Author <id>") and activation lines ("actor <id>") carry the pseudonym too, and so does the application log line of a governance operation.
* After the deletion the events remain, can be filtered by the pseudonym, and keep the role, time, operation, component, configuration, outcome and hashes. The panel shows no email for them: nothing in the database says whose pseudonym it was.
* Email addresses typed into reasons and references are replaced by `[email removed]` before they are stored or logged (`EngineFreeText`). Other personal data in free text cannot be recognised reliably; the panel tells the operator not to write it.

### What was checked (and is covered by tests)
| Question | Answer |
|---|---|
| Is the identifier independent of the account id? | Yes (random; the test also checks the id never appears in any event, note, activation line or log line, in any spelling). |
| Can the identity be recovered after deletion from the database? | No: no table, column or text holds both. `engine_audit_actors` has no row for the account. |
| From the logs? | No. The governance log line carries the pseudonym; the deletion log line carries `SubjectHash(userId)`, which cannot be matched to a pseudonym (the pseudonym is not derived from the id). The test captures every log line of the whole scenario and finds neither the account id nor the email. |
| From the endpoints? | No: the panel resolves an email only through `engine_audit_actors`, which is gone. Reading the audit is superadmin-only (403 for `admin`/`user`, 401 anonymous). |
| Concurrency | Concurrent first operations of one account create one pseudonym; an operation racing with the deletion either finishes before it (the link is then deleted with the account) or finds no account and creates no link (a concurrency test on SQLite; on PostgreSQL the foreign key and the refusal for a missing account are tested). |
| Other actors | Unaffected: each has their own pseudonym and still resolves to their email while their account exists. |

### Historical events
The migration converts, in its own transaction, what an installation may already hold: every account id found in an event gets a pseudonym (the account's existing one, or a new one; a new row in `engine_audit_actors` only if the account still exists), the event is rewritten (`ActorUserId` null, `AuditActorId` set) and the same id is replaced inside configuration notes and activation lines. The append-only triggers of those three tables are disabled for that statement only and enabled again; a PostgreSQL test builds that legacy state, runs the same SQL, checks the result, checks that the tables refuse changes afterwards and that running it again changes nothing. **Limits:** the account id is only recognised in notes and lines in its canonical text form; the pseudonym of an account that was already deleted is new (the link was already unrecoverable). **Production has no such rows**: the governance operations were never switched on there, and the table did not exist.

### Remaining limitations
* The pseudonym is stable for an account, so someone with the audit can tell that two events came from the same (unknown) person, and a person can be recognised from context (for example, there is a single superadmin). That is inherent to an accountability record and is why the role is kept and the email is not.
* The application log of other features still writes account ids (for example, the exercise administration log line `Superadmin <id> ...`). Those are not linked to any pseudonym, are outside the engine governance, and were not changed.
* The retention period is not decided: see [audit-retention-proposal.md](audit-retention-proposal.md).
