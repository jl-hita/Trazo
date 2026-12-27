# Decimal muscle contributions in plain language

Status: proposal. Nothing described here is active, and no number in the app changes because of this document.

## What a "contribution" is

Every exercise works several muscles. To add up how much weekly work a muscle gets, TRAZO counts each hard set not as one set for everything, but as a **fraction** for each muscle:
a bench press counts fully for the chest (1.0) and for half a set for the triceps (0.5). That fraction is the *contribution*. Today it can only be 0, 0.5 or 1.

The plan is to let it take eleven values (0.0, 0.1, 0.2 ... 1.0) so the model can say, for example, that a muscle gets "a little" (0.2) or "most of a set" (0.8).

## What a "primary muscle" is

A primary muscle is the muscle an exercise is *for*. It is a label of the exercise, not a number. Until now the app treated "primary" and "counts as 1.0" as the same thing.
From version F12.6 the label comes from the exercise's own list, so an exercise can have a primary muscle that counts 0.8 without losing its role.

## What the investigation found

1. **The two obstacles that were reported are not the real ones.** The old rule that only allows 0, 0.25, 0.5, 0.75 and 1 protects the exercise catalogue's own column, which the engine does not use for counting.
   The engine counts with a *published set of contributions*, and the check on those sets already accepts every tenth. So decimals can already reach the engine.
2. **Storing and calculating tenths is exact.** Changing only how a value is written (a number, a text, a stored record) changes nothing: the 134 test plans were identical and the set's fingerprint was identical.
   Computer arithmetic with ordinary fractional numbers would have been wrong in about one calculation in four; the app uses exact decimal numbers, so it is not affected.
3. **Past results are safe.** Each training block and each workout is read with the contributions it was made with. Publishing a new set later would not rewrite any past figure.
   (A deliberate mistake, reading everything with the new set, would have moved the test history by about 10 effective sets; the app does not do that.)
4. **Three places would behave differently with decimals** and need a small, behaviour-preserving change first: the rule that picks the exercises that "work the hamstrings fully", the rule that keeps only hinge exercises
   with a meaningful hamstring part, and the rule that decides whether two exercises compete for the same muscle. They compare a contribution with a fixed number (1 or 0.5). With decimals, a muscle at 0.4 would stop counting as "relevant",
   and a primary at 0.9 would stop counting as "full". Those limits are, on purpose, the edges of the evidence bands already documented (principal from 0.7, relevant from 0.5).
5. **Writing a value is not the same as using it.** Which muscles count in an exercise is decided by the exercise's lists. If a published set writes 0.1 for a muscle the exercise does not list, the engine ignores it without saying so.
   The proposal adds a check that reports such cases.

## What is recommended

* Keep using exact decimal numbers; write them in the same canonical text as today.
* Give the contribution its own small type and one validation (eleven tenths), separate from the catalogue's old 0.25 list.
* Replace the three fixed-number comparisons by named rules that give exactly the same answer for today's values.
* Add the check for ignored values.
* Do not change the catalogue's old rules, the database, the API or the Android app: none needs it.
* Decide separately (owner) what the catalogue column is for once a decimal set exists, and decide separately, with evidence, any actual value.

## What changes for people using the app

Nothing, until a decimal set is published and activated, which is a separate decision. When that happens, plans can differ because the *values* differ, not because of how they are stored:
in the simulation, one uniform change of the secondary muscles' value changed between 82 % and 93 % of the generated plans.

## How to check it

`EVALUATION-V1.txt` in this folder is produced by an automated test and can be reproduced; the numbers in this document come from it. The values used in that test are placeholders, never proposals of what a muscle should count.
