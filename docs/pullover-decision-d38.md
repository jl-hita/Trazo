# Dumbbell pullover: final decision (D-38)

**Decision: option A. The exercise stays in the catalog, inactive, with no selection cell.** Nothing in the seed, the candidate set, the coefficients or the selection changes. This replaces the open question left by D-35 ("activate it once the owner decides what to do with the ceiling"): the ceiling is no longer the reason, the function of the exercise is.

The exercise is judged on what it does, not on deltoid coverage. The deltoid question is closed (F5.12 was not integrated; there is no requirement for direct anterior or posterior deltoid work) and plays no part here.

## Evidence (what was verified and how)

| Source | What was read | Finding |
|---|---|---|
| Marchetti PH, Uchida MC. J Appl Biomech 2011;27(4):380-384 (PMID 21975179) | Abstract | 8 healthy men, barbell pullover, 30 % of body weight, 1 set of 10, surface EMG normalised to a maximal isometric contraction. The pullover emphasised the pectoralis major more than the latissimus dorsi; activation depended on the lever arm of the external force. |
| Muyor JM, López-Miñarro PA, Alacid F. Appl Sci 2022;12(21):11138 (doi 10.3390/app122111138) | Abstract, methods and limitations | 20 healthy active adults, barbell pullover against straight-arm pulldown at 100 % and 150 % biacromial width, 8 repetitions at 30 % of body mass. The pullover gave higher EMG in all muscles except the latissimus dorsi and the triceps, which were highest in the straight-arm pulldown. Pectoralis major mainly sternal and lower portions; concentric phase above eccentric. Limitations: one light load, one velocity, one grip width for the pullover. |
| Teixeira LFM, Gomes WA, da Silva JJ. Int J Exerc Sci 2022 (PMID 35992501, doi 10.70252/SYAL7537) | Abstract | 15 resistance-trained men, maximal isometric contractions of pullover and pulldown at 0, 45, 90, 135 and 180 degrees. Peak force and EMG of pectoralis major, latissimus dorsi and posterior deltoid depended on joint position; the latissimus and the posterior deltoid showed no exercise-by-position interaction (similar pattern in both exercises); pectoralis major was sensitive to position. |
| Di Fonza D et al. J Funct Morphol Kinesiol 2026;11(3):315 (doi 10.3390/jfmk11030315) | Abstract and the full section on the pullover | Narrative review (23 studies, EMG only, acute amplitude, not training outcomes). It identifies three primary studies of the pullover (about 43 participants), concludes that the pullover "should not be regarded as a first-choice exercise" for the latissimus and that its feature is engaging latissimus and pectoralis together. |
| Bull ML et al. Electromyogr Clin Neurophysiol 2007 (PMID 18051626) | Abstract | 24 men, anterior deltoid and clavicular pectoralis major in two pull-over variants; weak to moderate pectoral and moderate to strong anterior deltoid activity. Context only. |

Not found: an isometric pullover study of 2020. The only 2020 pull-over record in PubMed is a swimming potentiation study, which is not relevant, and the 2026 review does not cite any other. The reference is therefore not used. No hypertrophy trial of the pullover was found in PubMed (searches on the pullover with hypertrophy, muscle activity and isometric force); everything above is acute EMG or isometric force, so none of it is direct evidence of growth.

## Analysis

* **Stimulus (biomechanical inference, not measured in the studies above).** Shoulder extension from a flexed (overhead) position, loaded most when the arm is horizontal and almost unloaded when the weight is over the chest (a dumbbell has a vertical resistance, so the torque falls to zero at the top). The load is therefore highest in the lengthened position and low in the shortened one. That is a real feature, but it is the same shape as the chest fly and of the straight-arm pulldown with a cable (which keeps tension throughout).
* **Roles.** The evidence says pectoralis major is at least as involved as the latissimus (more, in the barbell studies), with triceps long head and anterior deltoid as helpers. It is a distributed exercise, not a lat isolation exercise. The description in the seed ("potential emphasis on the lats") is a possibility, not a result.
* **What it adds that the catalog lacks.** A dumbbell-and-bench way of loading shoulder extension from a stretched position. The catalog already has the straight-arm pulldown (cable), which the one study that compares them favours for the latissimus, and chest flies and presses for the pectoral stretch. There is no function that the pullover covers and the catalog does not.
* **Level (D-35).** Level 2 functional alternative at best, and only partial: it does not replace the straight-arm pulldown for the latissimus, nor a fly for the chest. Pattern similarity with them is not stimulus equivalence.
* **Dumbbell practicality.** A heavy dumbbell over the face is hard to progress safely: the lighter loads that the studies used are not the ones that drive growth, and the shoulder position limits the load. Practical value for people with only dumbbells and a bench is real (it is one of the few dorsal-chain options there), but small.
* **Selection effects measured earlier (F5.12, F5.13, kept for the record).** In a test copy with the pullover active it replaces the straight-arm pulldown (162 holes) and the chest fly (68), changes about 216 of 536 battery blocks, and the lat single-member best tier falls from 100 % to 31.9 %. Exact repetition of hypertrophy accessories falls from 80.7 % to 77.3 %; that is a selection difference, not proof of a better stimulus, and it is not used as an argument. With it active the block-to-block rear-deltoid guard goes from 8 to 20 losses, which is a consequence, not a reason.

## Why not B, why not C

* B (activate) would give a Medium cell with Low confidence at best, and the evidence points away from the reason the exercise was proposed (lat emphasis). It would displace two exercises that do better what they do, for variety only.
* C (keep with another classification): the model has no state between "selectable" and "not selectable" other than the inactive flag; a new one would be a model change this closure does not justify.

## Reconsider if

1. A training study (hypertrophy, not EMG) shows growth of the latissimus or the pectoral with the pullover comparable to its alternatives, or
2. a study with heavier loads, dumbbell version, shows lat involvement above the alternatives, or
3. the owner defines a product need for a dorsal option for dumbbell-only users that the straight-arm pulldown and rows cannot meet.

Until then the exercise remains visible in the seed and the translations for information, and is not selectable.

## Effect of this decision on the product

None. The seed, the candidate set (for the pullover), the selection and the active configuration are unchanged by this decision; `ExerciseSeedAuditTests` and the D-35 guard that fails if the pullover could be activated still hold.
