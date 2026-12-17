# F19 · Prensa y hack

- **Prioridad inicial de la familia:** P1 (propuesta de ordenación, no medida de calidad).
- **Estado de la familia:** no iniciada. No se ha investigado científicamente ningún ejercicio.
- **Acción articular principal:** Extensión de rodilla y cadera en máquina guiada.
- **Tipo de resistencia:** Máquina de prensa o hack.
- **Posición:** Sentado, reclinado o apoyado en la espalda.

## Criterio de agrupación

Trayectoria guiada con el tronco apoyado; no se asimila a la sentadilla libre.

Este inventario es un punto de partida: la pertenencia a una familia **no implica** que la evidencia de un ejercicio sea trasladable a otro.

## Inventario inicial

| `exercise_id` | Nombre | Rol | Activo | Primarios (seed) | Secundarios (seed) | Equipo | Unilateral | Estado |
|---|---|---|---|---|---|---|---|---|
| `hack-squat` | Hack Squat | independent | sí | Glutes, Quadriceps | Calves, Hamstrings, Adductors | hack_squat | no | `not_started` |
| `horizontal-leg-press` | Prensa de Piernas Horizontal | independent | sí | Glutes, Quadriceps | Hamstrings, Adductors | leg_press | no | `not_started` |
| `leg-press` | Prensa de Piernas | reference | sí | Glutes, Quadriceps | Hamstrings, Adductors | leg_press | no | `not_started` |

## Casos que requieren cuidado

- `horizontal-leg-press` no debe agruparse sin evidencia específica con: leg-press (Mismo equipo en el seed, pero la orientación de la prensa es distinta.)
- `leg-press` no debe agruparse sin evidencia específica con: horizontal-leg-press (Mismo equipo en el seed, pero la orientación de la prensa es distinta.)

## Estado de la investigación

Sin fichas individuales ni informe de familia todavía.

Plantillas: [ficha de ejercicio](../../06-PLANTILLA-FICHA-EJERCICIO.md) · [informe de familia](../../07-PLANTILLA-INFORME-FAMILIA.md).
