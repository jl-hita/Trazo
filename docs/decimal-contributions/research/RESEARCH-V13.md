# Twelfth research round (F12.19): coherent volume and consumers ready for relations without a magnitude

Registry version 10 and proposal edition 8 unchanged. No coefficient, target or priority changed. The full account (functional and technical) is [../VOLUME-COHERENCE-F12-19.md](../VOLUME-COHERENCE-F12-19.md); the evaluation is [../proposal/EVALUATION-V13.txt](../proposal/EVALUATION-V13.txt).

| Id | Decision | Reason | State |
|---|---|---|---|
| D-127 | The relation state "takes part, magnitude not estimated" is carried by the product as a separate optional list on the prescription and the candidate, never as a number, a zero or a list default. Absent means as before. | A number would be invented, a zero would claim an evaluation, and removing the number made the lists default to 1 or 0.5. | Implemented, inert |
| D-128 | The volume of a muscle is read in parts: direct sets, credited secondary volume, total equivalent (equal to the engine's one definition) and, beside it, sets that take part with no magnitude. | One definition of volume; the sum is a model convention, not a measurement; nothing unknown is summed as zero. | Implemented |
| D-129 | OPEN: how a configuration will state the relation state (a companion read by the engine, or a new schema of the numeric set). | Decides T7; needs the owner; nothing depends on it today. | Open |
| D-130 | A change of volume is read from the prescriptions the operation recorded and labelled with the stored author; a substitute never inherits the state or the explanation of the original. | The F10 principle (a record keeps its meaning); vocabulary reused from the Premium explanations design (#447), no code or storage taken from it. | Implemented |
| D-131 | Biceps and triceps credits stay: rows 0.5, pulldowns 0.5 provisional and not generalised from one trial, triceps in presses unchanged; the pulldown credit stays a candidate for review. | No evidence allows a change; no tenth added. | Closed (no change) |
| D-132 | OPEN: whether the statistics should show the parts and in which unit the arm targets are read. | Changes what the user sees. | Open |
| D-133 | T1 is judged by a behavioural contract over the eight consumers, not by a text search. | The text search could not tell a consumer that handles the state from one that mentions it, and two real gaps (feedback mapper, primary volume) existed. | Implemented |

## Facts established

* 148 scenarios (134 kept + 14 new): the current numbers read with the new code give identical plans; B by state equals B by removal in 148 of 148 plans; the breakdown total equals the engine's volume in every plan of every variant; 146 real swaps reconcile with the recorded before/after and none inherits a state.
* Two inconsistencies found and fixed: the feedback mapper read the stored JSON by hand and would have read a stored state as the list default; the allocator's primary volume counted whole sets of a muscle that takes part with no magnitude.
* T1 is ready; T2, T4 and T7 are not; the transition is not complete and C has no expiry.
