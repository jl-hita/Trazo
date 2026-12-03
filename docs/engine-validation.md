# Engine validation: athlete bank, long simulations, adversarial records and policy comparison

What these prove: how the engine reacts to patterns of records. What they cannot prove: that any reaction makes anybody stronger or
bigger, because each athlete's "response" to a dose is an assumption written in the test. External validation is still pending (the
protocol is in `engine-individualisation-spec.md`, 4.2).

## Athlete bank (`AthleteBankTests`)

Eighteen athletes on the seed catalogue living 24 weeks (four of them also 52): beginner, beginner overweight with a knee
limitation, intermediate, advanced, very advanced, returning, little time, lots of time, high and low volume tolerance, muscle
priorities, home dumbbells, much cardio, irregular, incomplete records, very fast progress, stalled, recurrent discomfort.

Invariants held in every run: every block is generated; a target moves at most one set per block, stays between -3 and +2 of the
plan's own and never above 20; no muscle passes 22 weekly sets; targets do not oscillate; at least 40 % of the exercises are kept
between blocks (measured 67-84 %); no increase where the records do not justify it; no reduction from ordinary variation.

Gaps: "overweight", body weight changes and "much cardio" are only represented by their consequences, since generation reads neither
weight nor cardio. The much-cardio athlete showed no reduction: the simulated drop in leg performance was diluted by other leg lifts
that still progressed, which may also happen with real records.

## Policy comparison (same population, 24 weeks)

| Policy | Targets raised | Lowered | Reversals | Raised against the signals | Final weekly sets, all athletes |
|---|---|---|---|---|---|
| Current (`longitudinal-3.0`) | 33 | 27 | 0 | 0 | 2275 |
| Previous (2.0, only down) | 0 | 27 | 0 | 0 | 2249 |
| Never changes | 0 | 0 | 0 | 0 | 2273 |
| Always progresses (+1 unless unfavourable) | 249 | 84 | 111 | 56 | 2428 |

"Raised against the signals" counts raises for the low-tolerance, irregular and recurrent-discomfort athletes. The comparison says
the current policy is as stable as the conservative ones while allowing some individual increases. It does not say it produces
better results: no policy can be judged on that here. The numbers will change with the catalogue or the athletes.

## Adversarial records (`AdversarialRecordsTests` and related)

| Case | Behaviour |
|---|---|
| Load typed far above the previous one, or pounds as kilos | Not carried, proposed or used for a new block until repeated (**new**) |
| Reserve always wrong, inflated repetitions | A load never moves more than 10 % at once |
| Sudden pain | Progression stops |
| Repeated set, impossible weight or repetitions | Refused by the validator |
| Equipment that cannot make a plan; four emphasised muscles | Explained error |
| Old records, long absence | No load proposed after 42 days |
| Incomplete sessions, low attendance | Volume is not raised |

Not covered: a typing mistake **downwards** (40 for 140) is accepted as written; two identical mistakes in a row are accepted;
frequent exercise swaps and sessions sent twice with different identifiers were not exercised here.

## Faults found by this work and fixed (engine 0.27.0, no change in generation)

1. A raised volume target was announced even when session time or ceilings left the block unchanged: 23 of 56 raises in the
   population. Each raise is now checked against the block generated without it and recorded as a hold otherwise.
2. A single mistyped load became the next target and the reference of the next block.
3. The test simulator did not store the baseline with each decision, so it could never show a second increase.
