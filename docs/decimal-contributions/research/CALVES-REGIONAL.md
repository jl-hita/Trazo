# Calves: does one aggregate group lose important physiology?

Status: study and recommendation of the fourth round (2026-12-25). The owner's decisions of the same day are applied: the group `Calves` and its coefficients do not change (the inherited 1.0 of both seated calf raises stays, provisional and undemonstrated; 0.7 is withdrawn; 0.4 is not adopted). Nothing in the catalog changed.

## What the group aggregates

`Calves` stands for the triceps surae: the **medial and lateral gastrocnemius** (two-joint muscles, crossing the knee and the ankle, mixed fibre types) and the **soleus** (a one-joint muscle crossing only the ankle, predominantly oxidative fibres). Nine exercises of the catalog count it (all at 1.0): seven are done with the knee extended (standing and single-leg variants, leg-press and Smith-machine calf raises, bodyweight raises) and two with the knee flexed (the seated calf raise on a machine and with a dumbbell). The group has no sub-division, no function flags and no regional field in the catalog, the engine or the registry.

## Evidence read (all sources of the registry; abstracts unless said)

| Source | Design | Gastrocnemius lateral | Gastrocnemius medial | Soleus | Whole triceps surae |
|---|---|---|---|---|---|
| Kinoshita 2023 (RX-0001, full text) | 14 untrained adults, one leg standing and one seated, MRI volume, 12 weeks, no control group | standing +12.4 %, seated +1.7 % (p=0.001 between legs) | standing +9.2 %, seated +0.6 % (p=0.002) | standing +2.1 %, seated +2.9 % (p=0.410) | standing +5.6 %, seated +2.1 % (p=0.011) |
| Cidrais 2026 (RX-0020, abstract) | 28 healthy adults, unilateral plantar flexion with high load or with low load and blood-flow restriction, ultrasound, 4 weeks | about +12 % with high load, +4 % with restriction | no significant change with either | about +12 to +15 % with both | not reported in the abstract |

Reading: with the knee flexed (seated) the gastrocnemii receive little stimulus and barely grow, and the soleus grows as much as, or more than, with the knee extended. With the knee extended the gastrocnemii (lateral more than medial) grow clearly and the soleus grows modestly. The soleus responds to low loads with restriction as well as to high loads; the lateral gastrocnemius responds to high load. The medial gastrocnemius did not change with a 4-week high-frequency programme.

Limits: Kinoshita is one trial of 14 untrained adults without a control group (the within-person comparison of legs is strong; the absolute growth of each leg is less so); Cidrais is an abstract of a short high-frequency trial and does not say whether the plantar flexion was done with the knee extended or flexed; no trial compares exercises of the catalog other than the standing and seated machine calf raise; no trial of the leg-press, Smith-machine, bodyweight or dumbbell variants was found in the searches of this and the earlier rounds (Europe PMC, OpenAlex; that is a statement about those searches). A systematic review of exercises that selectively activate lower-limb muscles (Chiddarwar 2026) and a review of muscle length, range of motion and exercise selection (2026) turned up in the searches; only the abstract of the first was read, so they are not used here.

## Is the physiological information important?

Yes, and it is **directional**: the knee angle changes which muscle of the group is stimulated. It is not **quantified for the model**: no study calibrates how many "sets of calves" a seated calf raise provides relative to a standing one, and the ratio of whole-muscle volume changes is the net of a near-zero gastrocnemius response and a full soleus response, which is why it cannot be a contribution coefficient.

## Alternatives

| | A. Keep the aggregate group | B. Keep it and enrich the registry with regional information | C. Split into gastrocnemii and soleus in the model |
|---|---|---|---|
| What changes | Nothing | Registry notes and documents only: the per-muscle results sit in the evidence links of the standing and seated calf raises | New groups in the enum, 9 exercises re-expressed with two coefficients, the planner target (`Calves` is a half-size target), priorities, translations in 28 languages, stored prescriptions and quality checks |
| What it keeps honest | The current counting | The aggregate counting plus a visible statement that the group aggregates muscles that respond differently | A different counting for knee-extended and knee-flexed exercises |
| Evidence needed | None | None beyond what is already read | Per-muscle coefficients for 9 exercises; today there are 2 trials (one measuring the standing against the seated machine raise) and none for 7 of the 9 exercises |
| Cost and risk | None | Low: no behaviour change | High: migration of data and a new group with coefficients the evidence does not support |
| Benefit for planning | None | None for the plans; clearer for reviewers | Potentially real (a plan with only seated calf raises would under-train the gastrocnemii), but only 2 of the 9 exercises are seated and the machine is selected in none of the 134 synthetic scenarios |

## Recommendation: **B**

Keep `Calves` aggregated and carry the regional information in the registry. The physiology matters, but there is no evidence to give the nine exercises different coefficients for two muscles, and the planning effect of the knee angle is small in the current catalog (seven of nine exercises are knee-extended). A split would be justified only if (1) a trial or a replication measured gastrocnemius and soleus responses for several exercises of the catalog, and (2) the catalog gained more knee-flexed exercises, or the engine needed to guarantee both knee positions in a plan. Neither holds today.

What B has already done in registry version 7: the per-muscle numbers are in the evidence links of the standing and seated calf raises; both seated relations carry the owner's decision; Cidrais 2026 is a source of the registry. What B does **not** do: it adds no field, no coefficient and no rule.

The estimated size of the effect if the owner ever wanted the aggregate to follow the whole-muscle ratio (about 0.4) was measured in the third round: 37 of 134 plans change and the effective sets fall by 0.85 per week; the owner decided not to adopt it, and that experiment is not repeated.
