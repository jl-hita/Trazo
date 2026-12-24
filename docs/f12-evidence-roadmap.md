# F12: from evidence to a reviewed coefficient set

Status after F12.2 (the registry exists; nothing is approved, nothing is activated).

## Flow

```
sources  ->  evidence links  ->  inference per relation  ->  coefficient proposal  ->  review  ->  immutable candidate set  ->  comparison with set 1  ->  separate publish / activate decision
 (F12.2)       (F12.2)              (F12.2)                     (F12.3, rule)         (F12.5)         (F12.3)                   (F12.4)                        (F12.6, owner)
```

Each arrow is a step that can be reviewed and refused. No step is automatic and none can skip the previous one.

* **Evidence to inference.** A class and a foundation, by the rules in `docs/muscle-evidence-registry/README.md`. Longitudinal hypertrophy outweighs isolated EMG; EMG alone never declares a principal role; absence of evidence is `AbsentNotLocated`, never zero.
* **Inference to coefficient proposal (F12.3).** An explicit rule maps a class and a foundation to a permitted band, and says which value inside the band the relation takes and why. The validator accepts any tenth in [0, 1] (`docs/muscle-contribution-scale.md`); that is a permission, not a recommendation, so a relation with an `Insufficient` foundation gets no proposal and keeps set 1's value unchanged. The proposal references the inference id and version.
* **Review (F12.5).** Each proposed change against set 1 is accepted or refused by a reviewer, recorded by name and date.
* **Candidate set (F12.3).** Versioned and immutable like every set (`engine_contribution_sets`): new content, new hash. Never set 1, never published or activated by this phase.
* **Comparison (F12.4).** The candidate against set 1 on the real engine: plans, volumes and selection (the same sequential evaluator). Reports are new files; historical reports and their hashes stay as they are.
* **Publication and activation (F12.6).** A separate decision of the owner, under the F9 operating procedure and D-28.

## Done in this change (F12.2)

* The registry (479 relations, 365 evidence links, 91 sources) and its validator with 13 tests.
* The coverage and gaps report (`docs/muscle-evidence-registry/COVERAGE.md`) and the list of legacy relations with no evidence located (192).
* The comparison with set 1 is a method, not a result yet: by class there is **no** relation with a `Reasonable` or better foundation that contradicts the legacy class; the differences the 2026-12-20 proposal had are of degree inside the principal band.

## What is not done and why

| Phase | State | Depends on |
|---|---|---|
| Per-link grading by reading each source (the 262 abstract-only links) | Not done | Access to the full texts; it can raise or lower foundations. |
| F12.3 rule and candidate set | Not started | The grading above and an owner decision on the permitted bands. |
| F12.4 comparison on the real engine | Not started | F12.3. |
| F12.5 review | Not started | A reviewer. |
| F12.6 publication and activation | Not started | An owner decision; F9 operating procedure. |

F12 is **not complete**: only F12.0, F12.1 and F12.2 are done.

## Decisions that remain with the owner

* The permitted band for each class and foundation (F12.3), including whether `Weak` foundations may move a value at all.
* Whether relations with an `Insufficient` foundation should be searched further before any proposal, and in which order (the list is `legacy-without-evidence.txt`; the biggest groups are Lats, UpperBack, Abdominals and Erector spinae).
* Publication and activation (F12.6).

## History of versions

Registry version 1 is dated 2026-12-24 and comes from the proposal of 2026-12-20. Later versions keep the same ids; a changed inference is a new commit that bumps `registryVersion` and records the reason here.
