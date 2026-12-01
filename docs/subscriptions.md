# Subscriptions (Google Play Billing)

TRAZO supports free manual training plans and optional Premium access. Google Play Billing is integrated for store purchases, but subscription enforcement is **off by default**; while it remains off, authenticated users are not required to purchase a subscription. The backend is the source of truth for access: the Android app never decides on its own whether the user has paid.

Do not confuse the two independent trial mechanisms: the account welcome grant is promotional Premium time (enabled by default, currently 30 days), while any free-trial offer on a Google Play base plan is configured separately in Play Console. This document does not assume a fixed Play offer duration.

## Flow

1. The app starts the purchase with Play Billing, setting the TRAZO user id (the JWT `sub`) as the
   *obfuscated account id*.
2. The app sends the result to `POST /api/v1/subscription/verify` with `productId` and `purchaseToken`.
3. The API asks Google (`purchases.subscriptionsv2.get`), checks the product, links the token to the user,
   acknowledges the purchase (`purchases.subscriptions.acknowledge`; Google refunds unacknowledged purchases
   after three days) and returns the state.
4. Google Pub/Sub sends real-time developer notifications (RTDN) to `POST /api/v1/subscription/notifications`.
   The notification body is **not trusted**: the API only takes the purchase token from it and asks Google again.
   Voided purchases (refunds) revoke access at once.
5. The app calls `GET /api/v1/subscription` to learn the state and whether the user has access.

## Endpoints

| Route | Auth | Purpose |
|---|---|---|
| `POST /api/v1/subscription/verify` | user | Validate a purchase and link it to the caller. `200` state, `400` unknown purchase/wrong product, `409` token already linked to another account or bought by another account, `502/503` Google problem. |
| `GET /api/v1/subscription` | user | `{ hasAccess, enforced, status, productId, startedAt, expiresAt, autoRenewing, source }`. `status` is `none` without a subscription. |
| `POST /api/v1/subscription/notifications` | Pub/Sub OIDC token or `?secret=` | RTDN webhook. Always `200` for messages that can be ignored (test, unknown token, other package, malformed); `503` when Google cannot be reached so Pub/Sub redelivers; `401` without valid credentials. |
| `GET /api/v1/admin/subscriptions` | superadmin | Paged list. Filters: `q` (name/email), `status`, `source`, `user`, `expiresFrom`, `expiresTo`; `sort` = `expires`, `started` (default: last change). |
| `GET /api/v1/admin/subscriptions/{id}` | superadmin | Detail (token fingerprint only, never the token). |
| `POST /api/v1/admin/subscriptions/{id}/refresh` | superadmin | Re-read the purchase from Google. |
| `GET/PUT /api/v1/admin/settings/play-billing`, `POST …/test` | superadmin | Configuration and connection test. |

## Enforcement switch ("Require a subscription")

Settings → Access (stored as `Billing:Enforced` in `app_settings`, edited with `GET/PUT /api/v1/admin/settings/access`).
**Off by default: TRAZO is free.** While off:

- `RequireActiveSubscription()` lets any authenticated user through (still `401` without a user);
- `GET /api/v1/subscription` returns `hasAccess: true` and `enforced: false` (the real `status` is still reported,
  `none` without a subscription), so the app shows no plans screen;
- Play Billing does not need to be configured. `verify` and the webhook still work if it is.

While on, everything below applies. `enforced` is also returned (as `true`) in that case.

## Statuses and access

`pending`, `trial`, `active`, `grace_period`, `on_hold`, `canceled`, `expired`, `revoked`.

Access (`SubscriptionAccess.Grants`) requires a **future expiry** and one of `trial`, `active`,
`grace_period` or `canceled`. A *cancelled* subscription still has access until its end date, because the
user already paid (or is in the trial) for that period. `on_hold`, `pending`, `expired` and `revoked` have none.

Google state mapping: `ACTIVE` → `active` (or `trial` while the offer phase is a free trial),
`IN_GRACE_PERIOD` → `grace_period`, `ON_HOLD` / `PAUSED` → `on_hold`, `PENDING` → `pending`,
`CANCELED` → `canceled` (or `expired` once past its end), `EXPIRED` / `PENDING_PURCHASE_CANCELED` → `expired`.

One purchase token belongs to exactly one user: `purchase_token_hash` has a unique index, and a second user
sending the same token gets `409`. A user can have several rows over time (re-subscribing creates a new
token); the API reports the one that grants access.

## Protecting endpoints

`RequireActiveSubscription()` (`Trazo.Api.Security`) is an endpoint filter for any route or group:

```csharp
var plans = app.MapGroup("/api/v1/plans").RequireActiveSubscription();
```

> **Plans are not gated as a group.** The API applies subscription checks to selected generated-plan operations. Manual plans are free to create and edit. A generated plan without Premium is read-only: the week response marks it `locked`, and Premium-only operations such as logging/adaptation, substitutions and generated-plan changes can return `402 premium_required`. Automatic adaptation is not applied without Premium (`adaptation.locked`). Administrators bypass the subscription requirement.

The endpoint filter answers `401` without a user, `402 subscription_required` without access, and lets `admin` and `superadmin` through. The filter is attached only where required; do not infer that every route in `/api/v1/plans` is gated. The exercise catalogue (`/api/v1/exercises/...`) is not subscription-gated by this mechanism.

## Configuration

Saved by a superadmin in the administration console (Settings → Google Play Billing), stored in
`app_settings`; the service-account key and the notification secret are encrypted with Data Protection and are
never returned by the API:

| Setting | Meaning |
|---|---|
| Package name | e.g. `com.trazo.android`; notifications for other packages are ignored. |
| Service-account key (JSON) | Linked in Play Console with access to financial data/orders. |
| OIDC audience (+ optional sender email) | Pub/Sub push authentication (recommended): create the push subscription with a service account and this audience. |
| Shared secret | Alternative: append `?secret=<value>` to the push endpoint URL (URLs may appear in access logs). |

At least one of audience/secret is required for the webhook; otherwise it answers `503`. "Test connection"
queries Google with a fake token: an "unknown purchase" answer proves the credentials and package name work.
`app_settings.Value` was widened to 16000 characters to hold the encrypted key.

## Not covered

- The wizard on first start is unchanged; Play Billing is configured afterwards in Settings.
- There is no periodic reconciliation job yet: rows only change on verify, on a notification, or on an admin
  refresh. Expiry is still enforced on every access check from `ExpiresAt`.

## Promotional Premium time (ledger) and welcome period

Premium time that does not come from a store purchase lives in its own table, `premium_grants`. **The `subscriptions` table is never
altered to fake a purchase.** Effective access is the union of both:

```
hasAccess = (a Google Play row grants access) OR (an active promotional window covers "now")
```

`GET /api/v1/subscription` reports `source: "google_play"` while a purchase grants access, `source: "promo"` when only promotional time
does, and always returns `promoExpiresAt` (end of the current promotional access, or `null`). Older clients ignore the new field.

| Kind | Reason (`SourceKey`) | Notes |
|---|---|---|
| `signup_trial` | the account id | Given when the account is activated (e-mail verified, admin-verified, or first Google sign-in). |
| `referral_reward` | the referral | See `docs/referrals.md`. |
| `admin_grant` | free text id | Manual, always with a reason. |

`(Kind, SourceKey)` is unique: the same reason can never be rewarded twice, even with concurrent requests. Active grants are chained
(a new one starts when the user's earlier promotional time ends, or when a non-renewing paid period ends), so days accumulate and never
overlap. Statuses: `active` (a window), `pending` (earned, waiting to be applied), `deferred` (applied by deferring the Google renewal,
confirmed by Google) and `voided` (kept for audit).

Superadmin settings (`GET/PUT /api/v1/admin/settings/promotions`, Settings → Promotions): welcome period on/off (default on) and its days
(default 30), referral programme on/off and reward days (default 30). Each grant stores the days it was given with, so changing the
setting never rewrites the past. This welcome period is independent from any free-trial offer configured on the Google Play base plan.

## Funnel events

`growth_events` is a small, privacy-preserving log (no e-mail, name, IP or device id; the user id becomes `NULL` when the account is
deleted). The economic events are written by the backend from purchases verified with Google Play: `trial_started`, `first_purchase`
(first real payment, never the trial), `renewed`, `canceled`, `expired`, `refunded`. Account events: `signup`, `email_verified`,
`signup_trial_granted`. Every event has a dedupe key, so duplicate or out-of-order notifications never count twice. The same table
serves the general conversion funnel and the referral funnel (`reference` = referral code, `channel` = `referral`).
