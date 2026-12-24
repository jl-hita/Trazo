# F9.6 — Prioritized review of the candidate cells (24-12-2026)

Status: **review done, no cell changed.** The candidate set (`f5.7-candidate-1`, hash `e8861ce857feda3211c775c573310251a64f624d77cf50ff51ffbe986f595a2b`) is exactly as published in F9.1: nothing is regenerated, published or activated. This covers condition 2 of decision D-28 (conditional), in proportion to impact, with the evidence found and the limits stated.

## 1. Which cells decide the most holes

Source: the sequential study (F5.9/F5.10, engine 0.42.0, 65 hypertrophy scenarios × 4 blocks). Holes whose best tier has a **single member** are decided by that one cell: 1 787 of 3 520 ranked holes (50.8 %), 98.8 % of which repeat. By exercise:

| Cell (hypertrophy) | Holes decided alone | Tier / basis / confidence | Reading |
|---|---:|---|---|
| incline-db-curl | 377 | High / indirect / low | reviewed in D-34 (kept High, provisional); one regional trial, no global difference |
| reverse-nordic-curl | 338 | Medium / inference / low | alone because it needs no equipment where the others do; the tier is a statement about progression, not evidence |
| cable-lateral-raise | 317 | High / indirect / low | see 2 |
| sliding-leg-curl | 312 | Low / indirect / low | alone only because of material; Low is the intended last resort |
| cable-fly | 224 | High / indirect / low | see 2 |
| straight-arm-pulldown | 214 | Medium / inference / low | no evidence either way |
| db-fly | 110 | Medium / inference / low | see 2 |
| overhead-tricep-extension | 108 | High / direct / moderate | cited trial (Maeo et al. 2023); the best-supported cell of the list |
| bodyweight-calf-raise / dumbbell-single-leg-calf-raise | 102 / 80 | Low / High | progression argument |
| seated-leg-curl | 72 | High / direct / moderate | cited trial (Maeo et al. 2021) |
| leg-extension | 64 | High / indirect / low | see 2 |

Of the 12 highest-impact cells, 2 are backed by a cited direct trial, 1 was reviewed in D-34, and the rest rest on indirect evidence or reasoned inference at low confidence. The candidate is a reasoned proposal, as its own rationale says.

## 2. Evidence reviewed for the cells without direct support

* **Cable versus dumbbell lateral raise** (Larsen et al., Front Physiol 2025;16:1611468; 24 resistance-trained adults, 8 weeks, within-participant): similar lateral-deltoid growth with both. Already known (D-31). It does not show that cable is better, so the High of `cable-lateral-raise` over the Medium of `lateral-raise` is not demonstrated. Equalising them was accepted provisionally in D-31 and not applied because it lowers the direct posterior-deltoid cover (56.9 % to 52.3 % of blocks). No change here.
* **Leg extension and long muscle length:** partial-range work at long lengths grew the quadriceps at least as much as other ranges (Pedrosa et al., Eur J Sport Sci 2022;22:1250-1260), and a 2025 trial on hip angle favoured reduced hip flexion for the rectus femoris. Both support "loaded at a long length" in general, not the ranking of one exercise over another; the cell stays indirect, low.
* **Fly versus press:** one 10-week trial found similar pectoral thickness gains for dumbbell press and dumbbell fly; no cable-versus-dumbbell fly or incline-specific trial was found. The one-tier gap between `cable-fly` and `db-fly` is a reasoning (cable keeps tension at the long length), not a result.
* Nothing found justifies raising or lowering any other high-impact cell, and no tier was moved to improve variety metrics.

## 3. Result

| Item | State |
|---|---|
| Cells changed | none |
| Candidate hash | unchanged |
| High-impact cells without a cited direct trial | 9, all kept provisional, confidence low |
| Separations that rest on reasoning only | cable-fly vs db-fly; cable-lateral-raise vs lateral-raise |
| Needs a decision, not more search | equalise those two pairs and accept the posterior-deltoid cost, or keep them as reasoned tiers |

## 4. Limits

No professional validation; a missing trial is not evidence of no difference; the counts come from synthetic scenarios, not users. The cells that decide most holes were identified, ranked, searched and left provisional; the two pairs separated only by reasoning are named so the owner can decide them knowingly.
