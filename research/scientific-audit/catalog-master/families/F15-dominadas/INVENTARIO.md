# F15 · Dominadas

- **Prioridad inicial de la familia:** P2 (propuesta de ordenación, no medida de calidad).
- **Estado de la familia:** no iniciada. No se ha investigado científicamente ningún ejercicio.
- **Acción articular principal:** Tracción vertical con el peso corporal.
- **Tipo de resistencia:** Peso corporal (con lastre o asistencia).
- **Posición:** Suspensión en barra.

## Criterio de agrupación

Misma acción vertical; la asistencia, el lastre y el agarre supinado cambian la carga y la participación del bíceps.

Este inventario es un punto de partida: la pertenencia a una familia **no implica** que la evidencia de un ejercicio sea trasladable a otro.

## Inventario inicial

| `exercise_id` | Nombre | Rol | Activo | Primarios (seed) | Secundarios (seed) | Equipo | Unilateral | Estado |
|---|---|---|---|---|---|---|---|---|
| `assisted-pull-ups` | Dominadas Asistidas | variant | sí | Lats | Biceps, Forearms, Deltoids, UpperBack | assisted_pullup_machine | no | `not_started` |
| `chin-ups` | Dominadas en Supinación | independent | sí | Lats | Biceps, UpperBack | pull_up_bar | no | `not_started` |
| `negative-pull-up` | Dominadas Negativas | variant | sí | Lats | Biceps, Deltoids, UpperBack | pull_up_bar | no | `not_started` |
| `pull-up` | Dominadas | reference | sí | Lats | Biceps, Deltoids, UpperBack | pull_up_bar | no | `not_started` |
| `weighted-pull-up` | Dominadas con Lastre | variant | sí | Lats | Biceps, Deltoids, UpperBack | pull_up_bar | no | `not_started` |

## Casos que requieren cuidado

- `assisted-pull-ups` no debe agruparse sin evidencia específica con: pull-up (La asistencia modifica la carga relativa.)
- `chin-ups` no debe agruparse sin evidencia específica con: pull-up (Agarre pronado frente a supinado: participación del bíceps distinta.)
- `pull-up` no debe agruparse sin evidencia específica con: chin-ups (Agarre pronado frente a supinado: participación del bíceps distinta.); assisted-pull-ups (La asistencia modifica la carga relativa.); lat-pulldown (Carga fija en polea frente a peso corporal.)

## Estado de la investigación

Sin fichas individuales ni informe de familia todavía.

Plantillas: [ficha de ejercicio](../../06-PLANTILLA-FICHA-EJERCICIO.md) · [informe de familia](../../07-PLANTILLA-INFORME-FAMILIA.md).
