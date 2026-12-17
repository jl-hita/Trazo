# F27 · Gemelos con rodilla extendida

- **Prioridad inicial de la familia:** P2 (propuesta de ordenación, no medida de calidad).
- **Estado de la familia:** no iniciada. No se ha investigado científicamente ningún ejercicio.
- **Acción articular principal:** Flexión plantar con la rodilla extendida.
- **Tipo de resistencia:** Máquina, barra, Smith, mancuerna o prensa.
- **Posición:** De pie.

## Criterio de agrupación

Flexión plantar con rodilla extendida; la prensa de gemelos tiene otra posición de cadera.

Este inventario es un punto de partida: la pertenencia a una familia **no implica** que la evidencia de un ejercicio sea trasladable a otro.

## Inventario inicial

| `exercise_id` | Nombre | Rol | Activo | Primarios (seed) | Secundarios (seed) | Equipo | Unilateral | Estado |
|---|---|---|---|---|---|---|---|---|
| `barbell-standing-calf-raise` | Elevación de Gemelos de Pie con Barra | variant | sí | Calves | — | barbell | no | `not_started` |
| `bodyweight-calf-raise` | Elevación de Gemelos con Peso Corporal | variant | sí | Calves | — | ninguno | no | `not_started` |
| `dumbbell-single-leg-calf-raise` | Elevación de Gemelo a una Pierna con Mancuerna | independent | sí | Calves | — | dumbbell | sí | `not_started` |
| `leg-press-calf-raise` | Elevación de Gemelos en Prensa | independent | sí | Calves | — | leg_press_machine | no | `not_started` |
| `machine-calf-raise` | Elevación de Gemelos en Máquina | reference | sí | Calves | — | standing_calf_raise_machine | no | `not_started` |
| `smith-machine-calf-raise` | Elevación de Gemelos en Máquina Smith | variant | sí | Calves | — | smith_machine | no | `not_started` |
| `standing-calf-raise` | Elevación de Talones de Pie | variant | no | Calves | — | standing_calf_raise_machine | no | `not_started` |

## Casos que requieren cuidado

- `leg-press-calf-raise`: Flexión plantar en la prensa. La asignación se decidió por la acción articular dominante y la posición; la familia alternativa es plausible por el patrón o por los músculos primarios. Familia alternativa considerada: F19.
- `machine-calf-raise` no debe agruparse sin evidencia específica con: seated-calf-raise (Rodilla flexionada frente a extendida: participación distinta de gastrocnemio y sóleo.)
- `standing-calf-raise`: Inactivo en el seed; se conserva por completitud.

## Estado de la investigación

Sin fichas individuales ni informe de familia todavía.

Plantillas: [ficha de ejercicio](../../06-PLANTILLA-FICHA-EJERCICIO.md) · [informe de familia](../../07-PLANTILLA-INFORME-FAMILIA.md).
