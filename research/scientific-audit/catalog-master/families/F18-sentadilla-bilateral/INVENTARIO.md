# F18 · Sentadilla bilateral

- **Prioridad inicial de la familia:** P1 (propuesta de ordenación, no medida de calidad).
- **Estado de la familia:** no iniciada. No se ha investigado científicamente ningún ejercicio.
- **Acción articular principal:** Sentadilla: flexo-extensión simultánea de cadera, rodilla y tobillo en apoyo bilateral.
- **Tipo de resistencia:** Barra, mancuernas, kettlebell, Smith o peso corporal.
- **Posición:** De pie.

## Criterio de agrupación

Mismo patrón; la posición de la barra (frontal, Zercher), la pausa y el soporte del Smith se tratan como diferencias.

Este inventario es un punto de partida: la pertenencia a una familia **no implica** que la evidencia de un ejercicio sea trasladable a otro.

## Inventario inicial

| `exercise_id` | Nombre | Rol | Activo | Primarios (seed) | Secundarios (seed) | Equipo | Unilateral | Estado |
|---|---|---|---|---|---|---|---|---|
| `bodyweight-squat` | Sentadilla con Peso Corporal | variant | sí | Glutes, Quadriceps | Hamstrings, ErectorSpinae, Adductors | ninguno | no | `not_started` |
| `db-squat` | Sentadilla con Mancuernas | variant | sí | Glutes, Quadriceps | Hamstrings, Adductors | dumbbell | no | `not_started` |
| `front-squat` | Sentadilla Frontal | independent | sí | Glutes, Quadriceps | ErectorSpinae, Hamstrings, Adductors | barbell | no | `not_started` |
| `goblet-squat` | Sentadilla Goblet | variant | sí | Glutes, Quadriceps | Hamstrings, Adductors | kettlebell | no | `not_started` |
| `pause-squat` | Sentadilla con Pausa | variant | sí | Glutes, Quadriceps | ErectorSpinae, Hamstrings, Adductors | barbell | no | `not_started` |
| `smith-machine-squat` | Sentadilla en Máquina Smith | independent | sí | Glutes, Quadriceps | Hamstrings, Adductors | smith_machine | no | `not_started` |
| `squat` | Sentadilla Trasera con Barra | reference | sí | Glutes, Quadriceps | ErectorSpinae, Hamstrings, Adductors | barbell | no | `not_started` |
| `zercher-squat` | Sentadilla Zercher | independent | sí | Glutes, Quadriceps | ErectorSpinae, Abdominals, Adductors | barbell | no | `not_started` |

## Casos que requieren cuidado

- `db-squat` no debe agruparse sin evidencia específica con: goblet-squat (Mancuernas a los lados frente a carga frontal.)
- `front-squat` no debe agruparse sin evidencia específica con: squat (Posición de la barra distinta, no se equiparan sin evidencia.)
- `goblet-squat` no debe agruparse sin evidencia específica con: db-squat (Mancuernas a los lados frente a carga frontal.)
- `squat` no debe agruparse sin evidencia específica con: front-squat (Posición de la barra distinta, no se equiparan sin evidencia.)
- `zercher-squat`: Barra en el pliegue de los codos; se mantiene en F18 con diferencia de carga axial.

## Estado de la investigación

Sin fichas individuales ni informe de familia todavía.

Plantillas: [ficha de ejercicio](../../06-PLANTILLA-FICHA-EJERCICIO.md) · [informe de familia](../../07-PLANTILLA-INFORME-FAMILIA.md).
