# Capturing the legacy engine configuration in production

Configuration 1 must represent what production was using, which the seed file alone cannot prove (exercises made in the panel, imports, values that
changed over time). The capture reads the production catalog table, so it has to be rehearsed against it before the version that publishes it is deployed.

1. **Read-only rehearsal.** With a read-only connection string to the production database (or a restored copy), run
   `dotnet Trazo.Api.dll --engine-capture-dry-run`. It applies no migration, starts no server and writes nothing. It prints the set and model hashes,
   the provenance (rows, rows that differ from the seed, sample, findings) and any rejection (exit code 1 when rejected). The `engine_*` tables must exist
   for the verification step; the capture itself reads only `exercise_catalog`.
2. **Review.** Compare the rows that differ from the seed and the findings (priorities out of range, unknown lift specificity) with what is expected. They are
   kept as they are: the engine normalises them the same way it always did.
3. **Pin the hashes.** Set `EngineConfig:ExpectedLegacySetHash` and `EngineConfig:ExpectedLegacyModelHash` to the printed values for the deployment. If the
   catalog changes between the rehearsal and the first start, the capture is refused (nothing is published and an error is logged; plan generation, statistics and the
   administration previews then fail with a 500 and an error ticket until the capture is repeated, they do not use the live columns) instead of sealing something nobody reviewed.
4. **Deploy.** The first start captures before the seeder runs. A second instance starting at the same time waits on the advisory lock and finds it done.
5. **Verify.** `engine_contribution_sets` (version 1) and `engine_priority_models` (version 0) have `ContentHash` equal to the pinned hashes and a
   `ProvenanceJson`; `engine_activations` has `legacy-1-initial`.

Nothing here is automatic against production; it needs an authorised read of the production database.
