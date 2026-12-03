# Energy expenditure estimate

Method `met-2024.2`. An approximation, shown with a range of ±15 % (a chosen margin, not a measured error). Nothing is stored:
estimates are worked out on each request, so editing or undoing a workout, or changing the body data, changes them.

Only for people who give body data (weight required; height, sex and birth year optional). Health data: needs the health consent,
is erased when it is withdrawn, and is in the account export.

| Activity | Method |
|---|---|
| Resting (1 MET) | Harris-Benedict with height, sex and age; else 1 kcal/kg/h |
| Strength | Time = sets × (reps × 3.5 s, doubled if unilateral, + rest up to 180 s) + 90 s per warm-up set. MET: superset 5.8, bodyweight 3.0, squat/hinge/single leg 5.0, other 3.5 (Compendium 2024). Load is not an input. |
| Run, walk with distance | ACSM, level ground: VO2 = 3.5 + 0.2·v (running, v ≥ 117 m/min) or 0.1·v (else) |
| Bike with watts | kJ / 4.184 / 0.23 (same estimate for all bicycle types) |
| Bike without watts | User can enter average speed and bicycle type; distance is derived from speed × duration. Road/urban: speed bands; MTB: 8.5 general or 14 vigorous; e-bike: 4–6 by broad effort; stationary: 6.8 general or 9 spin class (Compendium 2024) |
| Swim, and the rest without distance or watts | Compendium 2024 METs by stroke, speed or effort |

Limits: cycling estimates without power are rough MET-based estimates: speed is not comparable across road, MTB, electric and stationary cycling. The effort selector has only two levels, so this is deliberately broad. The ±15% range is a product display margin, not a validated confidence interval. Strength is the least certain; the session's real duration is not recorded; slopes are not asked; the walking coefficients
were not checked against the ACSM text; swimming speed thresholds are our own. Interference between endurance and strength training
is not taken into account by the planning engine.

Sources: [2024 Adult Compendium – bicycling](https://pacompendium.com/bicycling/) (codes 01003, 01009, 01084, 01088, 01200, 01270); Lytle et al. 2019 (doi:10.1249/MSS.0000000000001925) as a contrast.
