# How TRAZO works, in plain words

## What it is
TRAZO builds and adapts strength-training plans. You tell it your goal, experience, the days you can train, how long a session can last, the equipment you have and any limitations. It writes a plan, you log what you really did, and the plan changes to follow you.

## Building a plan
1. **What the week must cover.** For each muscle TRAZO knows a range of weekly work (counted in "effective sets") that suits your goal and level. A plan has open places to fill: a main lift for a movement pattern, accessories for the muscles still short of their range.
2. **Choosing exercises.** For each open place it looks at the exercises you can actually do (your equipment, limitations and level), and picks by a fixed order of reasons: how much the exercise is worth for what the place needs, whether it covers a muscle still short, whether it fits the lifts you want to improve, whether it continues the previous block or rotates, and weekly variety. When two are equally valid it uses a fixed tie-break, so the same inputs always give the same plan. There is no hidden score and no randomness you cannot reproduce.
3. **Counting the work.** An exercise is not only for its main muscle: a row also works the biceps. TRAZO counts that secondary work as a fraction of a set. When it is *not known* whether a muscle takes part, or it takes part but nobody can honestly put a number on it, TRAZO says so and does not count it as zero and does not add it to the total.
4. **Setting the dose.** Sets, repetitions, reserve (how close to failure) and starting loads follow your goal and level; newcomers and people returning after a break get preparation weeks.

## Following you
- **Logging and progression.** Loads and repetitions are proposed from what you did last time. Only what you really did counts as evidence: sessions skipped because of your schedule are not read as failure.
- **Recovery.** It estimates what is recovered before suggesting the next session, with hard limits where safety needs them and advice elsewhere.
- **Absences and changes.** Missed sessions can be shifted, omitted, eased back or rebuilt; you can change training days; pain holds back an exercise until you say it is gone.
- **Swaps.** If you swap an exercise, TRAZO offers alternatives and says how close each one is (matches, close, partial, different), what muscles and functions it keeps or loses, and what it did not compare. It never calls two exercises "equivalent" without grounds.

## Explaining itself (Premium)
For an exercise in a plan TRAZO generated, "Why this exercise?" shows what the engine recorded when it chose it: the need it covered, the reasons that decided it, the candidates it compared, who chose (the engine, you, or the TRAZO team) and what was replaced. Three honest limits: plans made before this existed say "not recorded"; if you wrote the plan yourself there is nothing to explain; and the reasons are the criteria used, not proof that this is the best exercise for you.

## What TRAZO does not claim
- The muscle values are a model with stated evidence and confidence, not measurements of what your body received. Electromyography is not read as a direct measure of muscle growth.
- Translations in 28 languages have not been reviewed by native speakers.
- The engine has not had a professional external review yet.
- New evidence-based models (decimal contributions, objective priorities) are built and tested but **not switched on**: switching them on is a separate, deliberate decision.

## Your data
Reasons recorded for your plans are kept with the plan, appear in your data export and are deleted with your account.
