# 09 · Panel de cobertura

> **Generado automáticamente** por `validate_dossier.py --write-panel` a partir de los CSV. No editar a mano: el validador regenera este texto y falla si difiere. Los contadores describen el **estado documental** del expediente, no la calidad científica: un contador alto no indica evidencia sólida y no se muestran porcentajes de cobertura.

## Catálogo

| Contador | Valor |
|---|---|
| Ejercicios totales | 153 |
| Activos | 152 |
| Inactivos | 1 |
| Familias con ejercicios | 39 |
| Familias que reciben ejercicios `Accessory` | 16 |

### Estado de la investigación por ejercicio

| Estado | Ejercicios |
|---|---|
| `not_started` | 150 |
| `in_research` | 0 |
| `provisional_dossier` | 3 |
| `critical_review_completed` | 0 |
| `closed` | 0 |

### Ejercicios por familia

| Familia | Nombre | Prioridad inicial | Ejercicios | Activos | Estado de la familia |
|---|---|---|---|---|---|
| F01 | Press de pecho en banco (barra, mancuernas, máquina) | P1 | 9 | 9 | `not_started` |
| F02 | Flexiones (peso corporal) | P2 | 3 | 3 | `not_started` |
| F03 | Fondos en paralelas | P1 | 2 | 2 | `not_started` |
| F04 | Aperturas de pecho | P3 | 4 | 4 | `not_started` |
| F05 | Press vertical de hombro | P1 | 8 | 8 | `not_started` |
| F06 | Press vertical con peso corporal | P3 | 3 | 3 | `not_started` |
| F07 | Elevaciones laterales | P1 | 5 | 5 | `not_started` |
| F08 | Elevaciones frontales | P3 | 2 | 2 | `not_started` |
| F09 | Deltoides posterior y escápulas | P1 | 6 | 6 | `not_started` |
| F10 | Encogimientos | P3 | 2 | 2 | `not_started` |
| F11 | Remo horizontal con el tronco libre | P2 | 5 | 5 | `not_started` |
| F12 | Remo con apoyo del torso | P2 | 4 | 4 | `not_started` |
| F13 | Remo en polea y unilateral | P2 | 5 | 5 | `not_started` |
| F14 | Remo invertido | P3 | 2 | 2 | `not_started` |
| F15 | Dominadas | P2 | 5 | 5 | `not_started` |
| F16 | Jalón en polea | P2 | 3 | 3 | `not_started` |
| F17 | Pullover de brazos rectos | P3 | 2 | 2 | `not_started` |
| F18 | Sentadilla bilateral | P1 | 8 | 8 | `not_started` |
| F19 | Prensa y hack | P1 | 3 | 3 | `not_started` |
| F20 | Zancadas y trabajo unilateral de pierna | P1 | 7 | 7 | `not_started` |
| F21 | Extensión de rodilla | P2 | 2 | 2 | `not_started` |
| F22 | Peso muerto | P1 | 5 | 5 | `not_started` |
| F23 | Bisagras de cadera con rodilla casi extendida | P1 | 3 | 3 | `provisional` |
| F24 | Puentes y empuje de cadera | P2 | 5 | 5 | `not_started` |
| F25 | Extensión lumbar | P3 | 1 | 1 | `not_started` |
| F26 | Curl femoral y flexión de rodilla | P1 | 7 | 7 | `not_started` |
| F27 | Gemelos con rodilla extendida | P2 | 7 | 6 | `not_started` |
| F28 | Gemelos con rodilla flexionada | P2 | 2 | 2 | `not_started` |
| F29 | Aducción de cadera | P2 | 2 | 2 | `not_started` |
| F30 | Abducción de cadera | P2 | 3 | 3 | `not_started` |
| F31 | Curl de bíceps | P3 | 7 | 7 | `not_started` |
| F32 | Extensiones de tríceps | P2 | 4 | 4 | `not_started` |
| F33 | Core: flexión de tronco y anti-extensión | P3 | 7 | 7 | `not_started` |
| F34 | Elevaciones de piernas | P3 | 4 | 4 | `not_started` |
| F35 | Core: anti-rotación y lateral | P3 | 2 | 2 | `not_started` |
| F36 | Manguito rotador | P3 | 1 | 1 | `not_started` |
| F37 | Tibial anterior | P4 | 1 | 1 | `not_started` |
| F38 | Cardio | P4 | 1 | 1 | `not_started` |
| F39 | Cargas de agarre | P4 | 1 | 1 | `not_started` |

## Investigación anatómica

Taxonomía anatómica de investigación (propuesta, sin validación independiente). No modifica el modelo del producto.

| Contador | Valor |
|---|---|
| Estructuras registradas (todas) | 93 |
| Estructuras cribables (excluye contenedores regionales) | 85 |
| Niveles jerárquicos | 5 (0 a 4) |
| Estructuras de tipo `region` | 10 |
| Estructuras de tipo `group` | 15 |
| Estructuras de tipo `muscle` | 42 |
| Estructuras de tipo `head` | 9 |
| Estructuras de tipo `portion` | 17 |

Correspondencia **primaria** con los 20 grupos del motor, entre las estructuras cribables:

| Tipo de correspondencia | Estructuras |
|---|---|
| `exact` | 16 |
| `aggregate` | 46 |
| `partial` | 1 |
| `pending_review` | 21 |
| `none` | 1 |

Filas de correspondencia (puede haber varias por estructura): 98.

### Cribado anatómico

| Contador | Valor |
|---|---|
| Combinaciones ejercicio × estructura cribable | 13005 |
| Estado `not_screened` | 12483 |
| Estado `declared_or_identified_pending_review` | 522 |
| Estado `screened_relevant` | 0 |
| Estado `screened_not_relevant` | 0 |
| Estado `insufficient_information` | 0 |
| Relaciones anatómicas identificadas (declaradas o identificadas, o relevantes) | 522 |
| Relaciones anatómicas pendientes de evaluación (`declared_or_identified_pending_review`) | 522 |
| Combinaciones no cribadas (`not_screened`) | 12483 |

## Investigación científica

| Contador | Valor |
|---|---|
| Relaciones de la matriz 03 | 463 |
| De origen `seed` | 463 |
| De origen `new_identification` | 0 |
| Pendientes de revisión crítica (`review_status` distinto de `critically_reviewed` o `closed`) | 463 |
| Fuentes únicas (`study_id`) | 0 |
| Cohortes distintas (`cohort_group_id` no vacío) | 0 |

### Relaciones evaluadas por tipo de evidencia

Cada dominio se evalúa por separado: un estado en un dominio no implica nada en otro.

| Dominio | `not_evaluated` | `direct_limited` | `direct_consistent` | `indirect` | `contradictory` | `insufficient` | `not_pertinent` |
|---|---|---|---|---|---|---|---|
| hypertrophy | 463 | 0 | 0 | 0 | 0 | 0 | 0 |
| emg | 463 | 0 | 0 | 0 | 0 | 0 | 0 |
| biomechanics | 463 | 0 | 0 | 0 | 0 | 0 | 0 |
| kinematics_kinetics | 463 | 0 | 0 | 0 | 0 | 0 | 0 |
| strength_performance | 463 | 0 | 0 | 0 | 0 | 0 | 0 |
| anatomy_physiology | 463 | 0 | 0 | 0 | 0 | 0 | 0 |

### Conclusión global provisional

| Estado global | Relaciones |
|---|---|
| `not_evaluated` | 463 |
| `direct_limited` | 0 |
| `direct_consistent` | 0 |
| `indirect` | 0 |
| `contradictory` | 0 |
| `insufficient` | 0 |
| `not_pertinent` | 0 |
| Directas (limitada + consistente) | 0 |

## Estado de las familias

Cada familia se cuenta una sola vez, en el estado que resulta de sus ejercicios.

| Estado | Familias |
|---|---|
| Provisionalmente investigadas, con revisión crítica abierta | 1 (F23) |
| Nuevas no iniciadas | 38 |
| En investigación | 0 |
| Revisadas (revisión crítica completada, sin cerrar) | 0 |
| Cerradas | 0 |

