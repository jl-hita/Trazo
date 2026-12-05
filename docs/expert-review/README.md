# Expert review of TRAZO's decisions

Twenty invented cases (no data of real people) to compare TRAZO with experienced coaches. **No coach has answered them yet; there
are no results.**

| File | For whom |
|---|---|
| `casos-breve.docx` | **Send first, alone**: 8 cases, about 20 minutes, without the product name. Maps to cases C01, C02, C08, C10, C12, C13, C16 and C20 |
| `casos.docx` | The 20 full cases, only for a coach willing to spend a few hours |
| `respuestas-trazo.docx` | Keep until every coach has answered |
| `hoja-valoracion.docx` | Second step: blind rating of two proposals per case |
| `criterios.md` | What the automated battery blocks and what it only reports (Spanish). Not for coaches before they answer |
| `to_docx.py` | Rebuilds the Word files from the Markdown |

## Procedure

1. Recruit at least three coaches who have not worked on TRAZO. Send `casos.docx` only.
2. When all have answered, prepare for each coach two proposals per case, labelled A and B in random order: one from
   `respuestas-trazo.docx` and one from another coach. Remove wording that gives the author away (this is manual work).
3. Collect `hoja-valoracion.docx`.
4. Report every item marked unacceptable, systematic differences, and how much the coaches agree among themselves: where they
   disagree with each other, TRAZO differing is not an error. Proposed pass: no unacceptable item in TRAZO's answers and a median
   rating not below the coaches'.

## What the cases do not cover

- Plans (C01-C08) come from the generator with the seed catalogue (the production catalogue may differ), without preparation
  weeks, intensity techniques or supersets that the app may add.
- Block decisions (C09-C15) show one muscle; the engine's other reactions in the same weeks (set removals inside the block,
  reactive deload) are not shown.
- Bodyweight and age are given as context; the engine does not read them.

## Regenerating

The current answers come from engine 0.28.0 with the catalogue of `main` at `b7997af`. Regenerate them after any change to the
generator or to the exercise catalogue.

```powershell
$env:TRAZO_EXPERT_CASES="$PWD\docs\expert-review"; dotnet test tests/Trazo.UnitTests --filter "FullyQualifiedName~ExpertReviewCases"
```

```powershell
python docs/expert-review/to_docx.py
```
