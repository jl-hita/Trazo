# TRAZO — final documentation set

Reviewed on 1 January 2027 against the state of `main` of `jl-hita/Trazo` (backend and admin) and `jl-hita/Trazo.Android` (app). It is meant to be kept in step with the code: where a statement depends on a file, the file is named.

**The two Guides of TRAZO («las dos Guías de TRAZO»)** are the two main references of this folder, and are asked for by these names: the **«Guía técnica»** ([TRAZO-para-desarrolladores.md](TRAZO-para-desarrolladores.md)) and the **«Guía general»** ([TRAZO-para-no-desarrolladores.md](TRAZO-para-no-desarrolladores.md)). «Actualiza las Guías» means both. Whenever any change is integrated, consider whether the Guides should be edited. Every change to how the engine trains people is written in both, with the knowledge it rests on and saying which part is a product decision.

| File | For whom | What it is |
|---|---|---|
| [TRAZO-para-desarrolladores.md](TRAZO-para-desarrolladores.md) | programmers (Spanish) | **main developer reference**: «TRAZO — Arquitectura y funcionamiento técnico», 17 chapters, self-contained, reviewed against `main` on 1 January 2027; production status is only claimed where separately rechecked |
| [TRAZO-para-no-desarrolladores.md](TRAZO-para-no-desarrolladores.md) | anyone, no programming needed (Spanish) | **main product reference**: «TRAZO — Entrenamiento de fuerza, diseñado con criterio», 11 sections and glossary |
| [auditoria-ux-2026-12-29.md](auditoria-ux-2026-12-29.md) | owner, developers | UI and UX audit of the app: strengths, weaknesses and proposals (Spanish) |
| [01-tangible-improvements.md](01-tangible-improvements.md) | owner, reviewers | the improvements added to TRAZO in time order, and in what state each one is |
| [02-how-trazo-works.md](02-how-trazo-works.md) | anyone, no programming needed | what TRAZO does inside, in plain words, and what it does not claim |
| [03-architecture-and-internals.md](03-architecture-and-internals.md) | programmers | modules, engine, selection, volume, persistence, explanations, Android, tests, extension points |
- [04-engine-code-map.md](04-engine-code-map.md): what each engine component is for and what not to change by accident.

**Deliverable D (commented code in every repository) is not part of this set and is not done as a block.** Source files already carry comments on responsibilities, contracts and non-obvious rules; a systematic pass over both repositories remains open (see the roadmap).

States used everywhere: *implemented* (code exists), *tested*, *integrated* (in `main`), *deployed* (running in production), *published* (a configuration set exists), *active* (the engine uses it), *validated on a device*. Being in `main` never means deployed or active.
