# 09 · Panel de cobertura

> **Generado automáticamente** por `validate_dossier.py --write-panel` a partir de los CSV. No editar a mano: el validador regenera este texto y falla si difiere. Los contadores describen el **estado documental** del expediente, no la calidad científica. No se muestran porcentajes de cobertura a propósito: un contador alto no indica evidencia sólida.

## Inventario

| Contador | Valor |
|---|---|
| Ejercicios totales | 153 |
| Activos | 152 |
| Inactivos | 1 |
| Familias con ejercicios | 39 |

## Estado de la investigación por ejercicio

| Estado | Ejercicios |
|---|---|
| `not_started` | 150 |
| `in_research` | 0 |
| `provisional_dossier` | 3 |
| `critical_review_completed` | 0 |
| `closed` | 0 |

## Familias

| Estado de la familia | Familias |
|---|---|
| No iniciadas (`not_started`) | 38 |
| Abiertas (algún ejercicio con trabajo iniciado y la familia sin cerrar) | 1 |
| Cerradas (todos sus ejercicios cerrados) | 0 |

| Familia | Nombre | Prioridad | Ejercicios | Activos | Estado de la familia | Ejercicios no iniciados |
|---|---|---|---|---|---|---|
| F01 | Press de pecho en banco (barra, mancuernas, máquina) | P1 | 9 | 9 | `not_started` | 9 |
| F02 | Flexiones (peso corporal) | P2 | 3 | 3 | `not_started` | 3 |
| F03 | Fondos en paralelas | P1 | 2 | 2 | `not_started` | 2 |
| F04 | Aperturas de pecho | P3 | 4 | 4 | `not_started` | 4 |
| F05 | Press vertical de hombro | P1 | 8 | 8 | `not_started` | 8 |
| F06 | Press vertical con peso corporal | P3 | 3 | 3 | `not_started` | 3 |
| F07 | Elevaciones laterales | P1 | 5 | 5 | `not_started` | 5 |
| F08 | Elevaciones frontales | P3 | 2 | 2 | `not_started` | 2 |
| F09 | Deltoides posterior y escápulas | P1 | 6 | 6 | `not_started` | 6 |
| F10 | Encogimientos | P3 | 2 | 2 | `not_started` | 2 |
| F11 | Remo horizontal con el tronco libre | P2 | 5 | 5 | `not_started` | 5 |
| F12 | Remo con apoyo del torso | P2 | 4 | 4 | `not_started` | 4 |
| F13 | Remo en polea y unilateral | P2 | 5 | 5 | `not_started` | 5 |
| F14 | Remo invertido | P3 | 2 | 2 | `not_started` | 2 |
| F15 | Dominadas | P2 | 5 | 5 | `not_started` | 5 |
| F16 | Jalón en polea | P2 | 3 | 3 | `not_started` | 3 |
| F17 | Pullover de brazos rectos | P3 | 2 | 2 | `not_started` | 2 |
| F18 | Sentadilla bilateral | P1 | 8 | 8 | `not_started` | 8 |
| F19 | Prensa y hack | P1 | 3 | 3 | `not_started` | 3 |
| F20 | Zancadas y trabajo unilateral de pierna | P1 | 7 | 7 | `not_started` | 7 |
| F21 | Extensión de rodilla | P2 | 2 | 2 | `not_started` | 2 |
| F22 | Peso muerto | P1 | 5 | 5 | `not_started` | 5 |
| F23 | Bisagras de cadera con rodilla casi extendida | P1 | 3 | 3 | `open` | 0 |
| F24 | Puentes y empuje de cadera | P2 | 5 | 5 | `not_started` | 5 |
| F25 | Extensión lumbar | P3 | 1 | 1 | `not_started` | 1 |
| F26 | Curl femoral y flexión de rodilla | P1 | 7 | 7 | `not_started` | 7 |
| F27 | Gemelos con rodilla extendida | P2 | 7 | 6 | `not_started` | 7 |
| F28 | Gemelos con rodilla flexionada | P2 | 2 | 2 | `not_started` | 2 |
| F29 | Aducción de cadera | P2 | 2 | 2 | `not_started` | 2 |
| F30 | Abducción de cadera | P2 | 3 | 3 | `not_started` | 3 |
| F31 | Curl de bíceps | P3 | 7 | 7 | `not_started` | 7 |
| F32 | Extensiones de tríceps | P2 | 4 | 4 | `not_started` | 4 |
| F33 | Core: flexión de tronco y anti-extensión | P3 | 7 | 7 | `not_started` | 7 |
| F34 | Elevaciones de piernas | P3 | 4 | 4 | `not_started` | 4 |
| F35 | Core: anti-rotación y lateral | P3 | 2 | 2 | `not_started` | 2 |
| F36 | Manguito rotador | P3 | 1 | 1 | `not_started` | 1 |
| F37 | Tibial anterior | P4 | 1 | 1 | `not_started` | 1 |
| F38 | Cardio | P4 | 1 | 1 | `not_started` | 1 |
| F39 | Cargas de agarre | P4 | 1 | 1 | `not_started` | 1 |

## Relaciones declaradas en el seed (matriz 03)

| Contador | Valor |
|---|---|
| Relaciones del seed (`relation_origin = seed`) | 463 |
| Relaciones nuevas (`relation_origin` distinto de `seed`) | 0 |
| Estado de evidencia `not_evaluated` | 463 |
| Estado de evidencia `direct_limited` | 0 |
| Estado de evidencia `direct_consistent` | 0 |
| Estado de evidencia `indirect` | 0 |
| Estado de evidencia `contradictory` | 0 |
| Estado de evidencia `insufficient` | 0 |
| Estado de evidencia `not_pertinent` | 0 |

## Cribado (matriz 04)

| Contador | Valor |
|---|---|
| Combinaciones ejercicio × grupo | 3060 |
| Cribado `declared_pending_review` | 463 |
| Cribado `not_screened` | 2597 |
| Cribado `screened_relevant` | 0 |
| Cribado `screened_uncertain` | 0 |
| Cribado `screened_not_relevant` | 0 |
| No pertinentes con justificación documentada | 0 |
| Relaciones pendientes de cribado (`not_screened`) | 2597 |

## Fuentes (registro 05)

| Contador | Valor |
|---|---|
| Fuentes únicas (`study_id`) | 0 |
| Cohortes distintas (`cohort_group_id` no vacío) | 0 |

