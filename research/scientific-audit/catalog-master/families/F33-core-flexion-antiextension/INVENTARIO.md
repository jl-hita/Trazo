# F33 · Core: flexión de tronco y anti-extensión

- **Prioridad inicial de la familia:** P3 (propuesta de ordenación, no medida de calidad).
- **Estado de la familia:** no iniciada. No se ha investigado científicamente ningún ejercicio.
- **Acción articular principal:** Flexión de tronco y resistencia a la extensión.
- **Tipo de resistencia:** Peso corporal, rueda, polea o máquina.
- **Posición:** Suelo, de rodillas o sentado.

## Criterio de agrupación

Flexión de tronco frente a antiextensión isométrica son acciones distintas dentro de la familia.

Este inventario es un punto de partida: la pertenencia a una familia **no implica** que la evidencia de un ejercicio sea trasladable a otro.

## Inventario inicial

| `exercise_id` | Nombre | Rol | Activo | Primarios (seed) | Secundarios (seed) | Equipo | Unilateral | Estado |
|---|---|---|---|---|---|---|---|---|
| `ab-wheel-rollout` | Rueda Abdominal | independent | sí | Abdominals | Deltoids, Lats, Obliques, Serratus | ab_wheel | no | `not_started` |
| `cable-crunch` | Crunch en Polea | reference | sí | Abdominals | Obliques | cable | no | `not_started` |
| `dead-bug` | Dead Bug | independent | sí | Abdominals | HipFlexors | ninguno | no | `not_started` |
| `dragon-flag` | Dragon Flag | independent | sí | Abdominals | Obliques, HipFlexors, Lats | bench | no | `not_started` |
| `machine-seated-crunch` | Crunch en Máquina Sentado | variant | sí | Abdominals | Obliques | ab_crunch_machine | no | `not_started` |
| `plank` | Plancha Frontal | independent | sí | Abdominals | Obliques, ErectorSpinae, Glutes, Deltoids | ninguno | no | `not_started` |
| `standing-ab-wheel-rollout` | Rueda Abdominal de Pie | independent | sí | Abdominals | Deltoids, Lats, Obliques, Serratus | ab_wheel | no | `not_started` |

## Casos que requieren cuidado

- `ab-wheel-rollout` no debe agruparse sin evidencia específica con: standing-ab-wheel-rollout (Palanca y demanda de antiextensión distintas.)
- `dead-bug`: Core en decúbito supino. La asignación se decidió por la acción articular dominante y la posición; la familia alternativa es plausible por el patrón o por los músculos primarios. Familia alternativa considerada: F34.
- `dragon-flag`: Core avanzado. La asignación se decidió por la acción articular dominante y la posición; la familia alternativa es plausible por el patrón o por los músculos primarios. Familia alternativa considerada: F34.
- `plank` no debe agruparse sin evidencia específica con: side-plank (Planos de resistencia distintos.)
- `standing-ab-wheel-rollout`: Variante de la rueda abdominal con otra palanca; no se agrupa con la versión de rodillas.
- `standing-ab-wheel-rollout` no debe agruparse sin evidencia específica con: ab-wheel-rollout (Palanca y demanda de antiextensión distintas.)

## Estado de la investigación

Sin fichas individuales ni informe de familia todavía.

Plantillas: [ficha de ejercicio](../../06-PLANTILLA-FICHA-EJERCICIO.md) · [informe de familia](../../07-PLANTILLA-INFORME-FAMILIA.md).
