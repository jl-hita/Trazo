# TRAZO — final documentation set

Written on 27 December 2026 from the state of `main` of `jl-hita/Trazo` (backend and admin) and `jl-hita/Trazo.Android` (app). It is meant to be kept in step with the code: where a statement depends on a file, the file is named.

| File | For whom | What it is |
|---|---|---|
| [01-tangible-improvements.md](01-tangible-improvements.md) | owner, reviewers | the improvements added to TRAZO in time order, and in what state each one is |
| [02-how-trazo-works.md](02-how-trazo-works.md) | anyone, no programming needed | what TRAZO does inside, in plain words, and what it does not claim |
| [03-architecture-and-internals.md](03-architecture-and-internals.md) | programmers | modules, engine, selection, volume, persistence, explanations, Android, tests, extension points |
- [04-engine-code-map.md](04-engine-code-map.md): what each engine component is for and what not to change by accident.

**Deliverable D (commented code in every repository) is not part of this set and is not done as a block.** Source files already carry comments on responsibilities, contracts and non-obvious rules; a systematic pass over both repositories remains open (see the roadmap).

States used everywhere: *implemented* (code exists), *tested*, *integrated* (in `main`), *deployed* (running in production), *published* (a configuration set exists), *active* (the engine uses it), *validated on a device*. Being in `main` never means deployed or active.
