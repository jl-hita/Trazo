# Muscle contribution scale (F12.0 contract, F12.1 validator)

Status: contract **closed by the owner's decision of 24-12-2026** (target scale 0.0 to 1.0 in steps of 0.1). Only the validator is adapted. **No coefficient changes, no new contribution set, no activation:** the active set (1) keeps its values (0, 0.5, 1), its hash and its behaviour.

## 1. What a value means

A contribution says what fraction of one hard set of an exercise counts as stimulus for one muscle group when weekly effective volume is added up. 1.0 is a primary mover at full count; 0.5 is the legacy "secondary"; 0.1 is a relation that exists but is small. The numbers are modelling estimates, never measurements.

## 2. Rules of interpretation

1. **Scale:** a value is between 0.0 and 1.0 and a multiple of 0.1. The legacy values 0, 0.5 and 1 are on it, so set 1 validates unchanged. Written forms (`0.5`, `0.50`, `1`, `1.0`) are the same number and produce the same canonical content and hash.
2. **Zero is a statement, absence is not:** `0.0` means "evaluated, no contribution". A missing row means "not evaluated". Absence of evidence is never turned into zero, and a later set may not drop a row of its parent (V-C16).
3. **The scale does not assign anything.** That a value is allowed does not mean any relation should use it: each relation is given a value only with its evidence and inference recorded (F12.2), and acute EMG alone is not a basis for hypertrophy.
4. **Priorities and contributions never change together:** a configuration changes exactly one of them (V-E12). A contribution set is activated on its own, separately from any change of selection priorities.
5. **History is not rewritten:** each workout and block is read with the configuration it was made under (F10), so activating a later set never recalculates earlier statistics.
6. **Not touched:** the catalog column's admission list `TrainingStimulus.Scale` (steps of 0.25) and the rule that a primary counts a whole set are unchanged. They are not a different quantity (`Scale` validates the same coefficient the engine multiplies) but a different *layer*: they guard `exercise_catalog.MuscleContributions` only, never a sealed set. See [decimal-contributions/PROPOSAL.md](decimal-contributions/PROPOSAL.md).

## 3. What F12.1 changed in code

`EngineConfigValidator.OnContributionScale` replaces the fixed list {0, 0.5, 1} in V-C04. Nothing else reads it, no set with other values exists, and publishing or activating a contribution set remains outside the policy of the current stage (`EngineConfigPolicy.F9` allows no coefficients change), so this validator change cannot reach production by itself.

## 4. Next (F12.2 onwards)

Evidence and inference register per relation (kept beside the set, not read by the engine); a versioned candidate set; comparison with the legacy set on the real engine; review of new relations and of those that stop being primary; a separate, later decision to publish and activate. See the F12 phases in the roadmap.
