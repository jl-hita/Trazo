# Catalog alternatives (D-35)

Status: research and evaluation only. No change to the production catalog, the seed, the experimental candidate set (hash `513a9784b2197c764390f0e7e375ff6273673cc99f9bc017818a495903ad606c`), the coefficients, the selection rule or the active configuration.

## What was done

Thirty-two candidate alternatives were reviewed in two levels (equivalent first, functional only if no equivalent exists) for calves, lats, triceps, quadriceps, deltoids, chest and hamstrings. Most candidates the brief named already exist in the catalog (mostly classified `Medium`); eight do not exist.

## Findings

* No candidate has enough exercise-specific hypertrophy evidence to enter the experimental set. Absence of a trial is recorded as "pending evidence", never as rejection.
* The selection hierarchy is not relaxed (D-27): adding a `Medium` exercise to a group whose best tier is already `High` changes nothing; only a single-member best tier gains from a new member, and a new `High` needs evidence.
* A test-only what-if (five hypothetical exercises added to a copy of the catalog) lowers exact repetition of hypertrophy accessories from 80.7 % to 70.2 %. Most of that drop comes from a two-leg standing calf raise that is the same stimulus as the existing one-leg exercise, so it is not reported as a gain. The dumbbell pullover adds a real option (lat isolation without a cable); its value as stimulus is not demonstrated.
* Deltoid portion coverage is unchanged (96.9 / 86.9 / 56.9 %). The dumbbell lateral raise is still not promoted.
* The catalog cannot distinguish leg-curl postures or knee position in calf raises; that needs an attribute and a validated source (INC-130).

## Evaluation code

`tests/Trazo.UnitTests/EngineConfig/Sequential/SeqAlternatives.cs` (test project only). The report is written when `TRAZO_D35_REPORT_DIR` is set and is byte-identical across processes. Nothing under `src` references the hypothetical exercises (guarded by a test).

## Decisions left to the owner

1. Whether to add any of the evaluated exercises to the catalog (recommended: at most the dumbbell pullover, provisionally).
2. Whether to remove the equipment requirement of the Nordic curl.
3. Whether to introduce posture and knee-position attributes.
4. Whether to raise any `Medium` exercise to `High`, which needs evidence and a professional review.
