# Tangible improvements, in time order

Each entry: what the person using TRAZO gets, and its state on 27 December 2026. Evidence is in the pull requests and in the documents named; this list does not repeat them.

## Autumn 2026 — one engine for every kind of plan
- **A single planning engine** builds weekly plans for fixed-day schedules and for "next session" (asynchronous) schedules, with one definition of an effective set, recovery rules that are hard limits where safety needs them and advice elsewhere, and progression that works at any weight (engine 0.11 to 0.14). *Deployed.* See `docs/planning-engine.md`.
- **Returning after time away** (re-entry), sessions not done (shift, omit, ease back, rebuild) and a view of what the engine adjusted and why. *Deployed.*
- **Preparation for newcomers and returners** (readiness, long break, preparation weeks). *Deployed.*
- **Muscle feedback and priorities** (Emphasize / Grow / Maintain) that actually add or hold volume. *Deployed.*
- **Languages:** the app and the server texts in 28 languages. *Deployed; no native review yet.*

## November–December — measuring and correcting the engine
- **Audit-driven fixes**: self-adjustments, ramp and reserve, arm volume, hamstring volume, duration estimates (engine 0.20 to 0.26). *Deployed.*
- **Fractional muscle participation** (an exercise counts a fraction of a set towards a secondary muscle) and the effective-set rule shared by every screen (0.20). *Deployed.*
- **Phases 0 to 7 of the engine roadmap** (measurement baseline, one closing of a session, exercise roles, muscle model, selection and substitutions, weekly volume and time, home catalogue, learning and adaptation), engine 0.33 to 0.42. *Deployed; professional review pending.*
- **Plan changes in the app:** change training days, archive reason, manual plans without network, energy estimate. *Deployed, device checks partly pending.*

## 20 December — engine configuration store (G3)
- Coefficients and priorities can be read from a stored, versioned, hashed configuration instead of only from the code, with a readiness check in `/health/ready` and a strict smoke step in deployment. *Deployed.* **No new set is active**: the legacy configuration is captured and immutable (`docs/engine-configuration.md`, `docs/engine-readiness.md`).

## Late December — evidence-based models, built but not switched on
- **Shadow comparison (F5)**: a new selection rule can be run beside the real one on the same inputs and the differences classified, with nothing changed for the user. *Integrated, not activated.* (`docs/engine-shadow-comparison.md`)
- **Objective priorities (F9)**: the support to choose exercises by a stated hierarchy of reasons, with an authorisation design and an activation rehearsal. *Integrated, not activated.*
- **History stability (F10)**: plans and logs keep meaning after the engine changes. *Integrated.* (`docs/f10-history-stability.md`)
- **Decimal muscle contributions (F12)**: each exercise–muscle relation can carry a decimal value with evidence, confidence and a state that separates "takes part, no estimable amount" and "participation unknown" from zero. Research rounds, registry versions v3 to v9, calibration framework, shadow evaluator and integrated manifest v2. *Integrated, not published, not active.* (`docs/decimal-contributions/`, `docs/muscle-evidence-registry/`)
- **Coherent volume (F12.19–F12.20)**: direct sets, secondary credit, equivalent total, sets with participation but no magnitude, and unknown participation are kept apart in progress, recovery and adaptation; volume really performed can be computed from the log. *Integrated, not deployed.*

## 27 December — explanations, suitability, volume parts (F13)
- **"Why this exercise?"** for Premium: the engine's own recorded reasons, who chose it (engine, user, administrator), what replaced what, with five states never mixed (recorded, incomplete, not recorded, manual plan, unavailable). Old plans say "not recorded"; nothing is invented. *Backend and Android integrated; backend not deployed; device validation pending.*
- **Suitability of alternatives**: four categories (matches, close, partial, different) with the dimensions compared and those not compared, never a score. *Same state.*
- **Volume parts** in progress: direct, secondary and total, with the two "cannot be counted" kinds shown apart. *Same state.*
- **Compatibility**: an app facing a server without the route says so instead of failing (Android PR 176, in `main` on 28 December and published to the closed test by the usual flow; the explanation link is withdrawn once the server shows it has no such route). *Integrated.*

## Still open
Deployment of the F12/F13 code and its migration; publishing and activating any configuration set (owner decision); native review of translations; professional review of the engine; Xiaomi/HyperOS validation; the independent blind review of the muscle relations (the research dossiers are kept out of `main` on purpose until it ends); deliverable D.
