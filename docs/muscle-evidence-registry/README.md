# Muscle evidence registry (F12.2)

A versioned research record of what is known, and how well, about each exercise-to-muscle-group relation. It is **data and documentation**: nothing in `src` reads it, it is independent of the selection engine, the priority model and the productive coefficients, and it assigns no value to any relation.

## The three levels

```
Evidence  ->  Inference  ->  Coefficient (future, separate, reviewable)
```

* **Evidence** (`evidence.json`): one link between a source and a relation, on one dimension, with the nature of the support and the document that was actually consulted.
* **Inference** (`inferences.json`): the reasoned reading of all the evidence on one relation: a class and the strength of the foundation. It is not a number.
* **Coefficient**: not part of this registry. Each inference has a `coefficientProposal` field that is `null` in version 1 and must stay `null` until an explicit, reviewable rule (F12.3) says how a proposal is derived. Evidence never becomes a coefficient directly, and EMG never does.

## Files

| File | Content |
|---|---|
| `registry.json` | Manifest: registry and schema version, basis, counts, SHA-256 of each data file (LF-normalised), `coefficientsIncluded: false`. |
| `sources.json` | 91 sources (`REF-0001` to `REF-0091`, the ids of the audit source register) with normalised citation data, what was actually read (`textAccess`) and the verified result and limits as the register states them. `RX-nnnn` is reserved for sources added later. |
| `evidence.json` | Evidence links. Id `EV-<source>-<exercise>-<group>`. |
| `inferences.json` | One inference per relation. Id `INF-<exercise>-<group>`. |
| `COVERAGE.md`, `legacy-without-evidence.txt` | Generated coverage and gap reports (see below). |

The registry stores neither the legacy coefficient nor the catalog data: the catalog stays the single owner of both, and the reports read it.

## Vocabulary

* **Dimensions**: `LongitudinalHypertrophy`, `Emg`, `Biomechanics`, `RomMuscleLength`, `ResistanceProfile`, `Loadability`, `AnatomyFunction`, `VariantParticularity`, `Context` (a source that informs but does not measure a relation).
* **Nature of the evidence**: `Direct`, `Indirect`, `Inferred` (no source, a reasoned basis), `AbsentNotLocated` (searched or proposed with nothing found; **never zero**), `NotEvaluated` (linked, strength not graded).
* **Class**: `Principal`, `RelevantSynergist`, `Marginal`, `NotInvolved`, `Unknown`.
* **Foundation**: `Solid`, `Reasonable`, `Weak`, `Insufficient`.
* **Text consulted**: `FullText`, `PartialText`, `AbstractOnly`, `MetadataOnly`, `Secondary`, `NotRead`. An evidence link always carries the state of its source; an abstract is never described as full text.
* **Catalog status**: `InCatalog`, `ProposedNewRelation` (explicit exception: the relation does not exist in the catalog yet), `OutsideModel`.

## Rules the tests enforce (`EvidenceRegistryTests`)

1. Ids are unique and derived from the relation; every reference resolves.
2. DOI and PMID have a valid format; a source with neither is `Unverified` and cannot back evidence.
3. The document consulted by an evidence link equals what was read of its source.
4. Every `InCatalog` relation exists in the catalog; every exception is explicit.
5. Absence of evidence is its own state: `AbsentNotLocated` and `NotEvaluated` can never be read as `NotInvolved`.
6. With an `Insufficient` foundation the class stays `Unknown`.
7. EMG alone cannot declare `Principal`; a `Solid` foundation needs direct longitudinal hypertrophy evidence; a relation without such evidence says so (`relevantDimensionsLacking`).
8. No inference carries a coefficient proposal; the manifest hashes pin the content; the set 1 contributions, the priority model and the selection rule are not touched.

## Provenance and limits of version 1

Version 1 is the proposal of 2026-12-20 and the scientific source register of the same audit dossier (both outside the repository), restated in this structure. **Nothing was added and no source was re-graded**:

* The strength of each link (`Direct`/`Indirect`) follows the label the 2026-12-20 proposal gave the relation (`gradedBy: proposal-2026-12-20-label`); where the source and the label do not match the link is `NotEvaluated`. Per-link grading by reading each source is pending.
* Foundation comes from the confidence the proposal assigned (`Alta` -> Solid, `Media` -> Reasonable, `Baja` -> Weak, `Muy baja` or no new evidence -> Insufficient), lowered when a rule above requires it.
* 77 of the 91 sources were read as abstract only; the observed results and limits are copied from the register in Spanish (`language: "es"`).
* Free text of the proposal (justifications) is not copied; the inference states its basis in structured fields.
* The evidence of the F9.6 and D-35 reviews (for example Larsen et al. 2025, REF-0010/REF-0031) is already among the sources; sources found after the register was closed are added as `RX-nnnn`.

## Regenerating and reviewing

The data files are produced from the dossier by a deterministic script and then checked by the tests. To change a file by hand, change the data and the manifest hash together; the tests refuse a file that does not match its hash. The coverage reports are regenerated with `TRAZO_F122_WRITE_REPORT=1` on `EvidenceRegistryReportTests` and compared byte for byte otherwise.

## History

A new registry version never overwrites the previous one: bump `registryVersion`, keep the older inference by id and version in the repository history (git is the history), and record why in `docs/f12-evidence-roadmap.md`. An inference changes state `Provisional` -> `Reviewed` only with a reviewer and a date recorded in the same change.
