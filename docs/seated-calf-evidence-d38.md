# Seated calf raise: evidence review (D-38)

Status: the evidence basis of one experimental cell changed from `Indirect` to `Direct`. Nothing else changed: not the priority level, not the confidence, not the coefficient, not the muscle relations, not the selection rule, not the active configuration, not the engine (0.42.0). The candidate set is inert (`f5.7-candidate-1`); it is not used to build plans.

## Source (read in full, not only the abstract)

Kinoshita M, Maeo S, Kobayashi Y, Eihara Y, Sato Y, Shiozaki K, Isaka T, Kanehisa H, Nakamura Y. *Triceps surae muscle hypertrophy is greater through standing than seated calf-raise training.* Front Physiol 2023;14:1272106 (PMC10753835).

* **Design:** within-person, one leg trained standing (knee extended) and the other seated (knee flexed 90 degrees); dominant and non-dominant leg counterbalanced.
* **Participants:** 14 untrained healthy adults (7 women, 7 men, 23.3 ± 2.4 years).
* **Protocol:** unilateral calf-raise on a **machine** in each position, 70 % of one repetition maximum, 5 sets of 10 repetitions, 2 s up and 2 s down, 2 minutes rest, 2 sessions a week for 12 weeks, load raised 5 % when the work was completed.
* **Measurement:** magnetic resonance imaging of muscle volume (3 T), analysed blinded and anonymised, for the whole triceps surae and for lateral gastrocnemius, medial gastrocnemius and soleus separately.
* **Results (change in muscle volume, standing against seated):** whole triceps surae 5.6 % against 2.1 %; lateral gastrocnemius 12.4 % against 1.7 %; medial gastrocnemius 9.2 % against 0.6 %; soleus 2.1 % against 2.9 % (no difference, p = 0.41). All muscles grew significantly in the standing leg; in the seated leg the two gastrocnemii did not grow significantly (p = 0.15 to 0.51). Differences between positions were significant for the gastrocnemii and the whole triceps surae (p ≤ 0.011).
* **Limitations stated by the authors and ours:** no control group (the repeatability of the volume measurement is 9.8 % for the lateral gastrocnemius, 2.2 % for the medial one, 1.8 % for the soleus); small untrained sample; one trial; 12 weeks; no functional measures; machine exercise only; the mechanism (muscle length) is the authors' interpretation, not something the design tests.

## What the source supports, kept apart

| Kind | Statement |
|---|---|
| Direct evidence of hypertrophy | The seated machine calf raise, done as in the trial, produced a measurable gain of the whole triceps surae and of the soleus. The gain of the gastrocnemii was not distinguishable from zero. |
| Direct evidence of a difference between variants | For the gastrocnemii and the whole triceps surae the standing raise produced clearly more hypertrophy than the seated one. For the soleus there was no difference. |
| Physiological inference (not tested) | The cause is the length of the gastrocnemius (shortened seated, lengthened standing). This also suggests that the seated position is the better one for the soleus relatively, but the trial did not show that it is better. |
| Not supported | That the seated raise is useless (the soleus grew), that the result holds for dumbbell or bodyweight seated raises, for trained people, or for longer periods. |

## Decision

The cell is exactly the relationship that the trial measured: the seated calf-raise machine, hypertrophy of the calf, compared with the standing one. Therefore:

* `seated-calf-raise`: basis `Indirect` becomes `DirectEvidence`, rationale `SEATED-CALF` (new, cited, with the full reference and the limits above). Tier stays `Medium` and confidence stays `Low` (a single small untrained trial; the tier already places the exercise below the standing ones, which is what the trial shows).
* `seated-dumbbell-calf-raise` stays `Indirect` with `SHORT-LENGTH`: it shares the knee-flexed position but it is a different exercise (implement, stability, range) that the trial did not test.
* The standing cells (`machine-calf-raise`, barbell, smith, single-leg dumbbell) are untouched. The trial would also support a more direct basis for the standing machine raise; that is not changed here because it was not authorised and because it would be a second cell change. It is recorded as optional pending.
* `SEATED-CALF` was added to the cited keys, which is what the validator requires of every `DirectEvidence` cell.

## Consequences checked

| Check | Result |
|---|---|
| Candidate set hash | The set of the 152 exercises that existed before the two D-35 additions (the one the historical D-35 report used) goes from `513a9784b2197c764390f0e7e375ff6273673cc99f9bc017818a495903ad606c` to `2d3079ad243ff57edbe39f268947638efe46d21bf80a37e355ac18e2ba032312`. The set of the whole current catalog (155 exercises, 205 hypertrophy and 612 lift cells) goes from `8c28ff0e2c68f7dac8a2a776a9470546aef68c030166942f0f3ec45e4318a1c3` to `e8861ce857feda3211c775c573310251a64f624d77cf50ff51ffbe986f595a2b`. (Correction made in F9 preparation: the first version of this page and the pull request gave only the first pair.) The hashes were reproduced in separate test processes. |
| Content difference | A test builds the set with that one cell put back to its previous value and obtains exactly the old hash; so the difference between the two sets is that cell and nothing else. |
| Historical D-35 report | The report built on the old set is reproduced byte for byte (hash `4afdce75…` unchanged) from the current set with the cell put back. The historical hash was therefore not updated; the test now states that the set differs in one cell. |
| Sequential report of the current set against the old set | Identical except for the candidate-set line: the basis of a cell does not change what is selected (selection reads the tier). |
| Validators | `DirectEvidence` cells need a cited key (met); the number of direct hypertrophy cells stays within the reviewed range; every cited text contains its reference. |

## Pending (not part of this change)

* Optional: a more direct basis for the standing machine calf raise, from the same trial.
* The trial does not cover seated dumbbell or bodyweight raises; a trial of those would be needed to move them.
