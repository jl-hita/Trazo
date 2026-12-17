# F30 · Abducción de cadera

- **Prioridad inicial de la familia:** P2 (propuesta de ordenación, no medida de calidad).
- **Estado de la familia:** no iniciada. No se ha investigado científicamente ningún ejercicio.
- **Acción articular principal:** Abducción de cadera.
- **Tipo de resistencia:** Máquina o peso corporal.
- **Posición:** Sentado, tumbado de lado o de pie.

## Criterio de agrupación

Máquina, tumbado y de pie difieren en la posición de la cadera y en el brazo de resistencia.

Este inventario es un punto de partida: la pertenencia a una familia **no implica** que la evidencia de un ejercicio sea trasladable a otro.

## Inventario inicial

| `exercise_id` | Nombre | Rol | Activo | Primarios (seed) | Secundarios (seed) | Equipo | Unilateral | Estado |
|---|---|---|---|---|---|---|---|---|
| `hip-abduction` | Abducción de Cadera en Máquina | reference | sí | Glutes, Abductors | — | hip_abduction_machine | no | `not_started` |
| `side-lying-hip-abduction` | Abducción de Cadera Tumbado de Lado | independent | sí | Abductors, Glutes | — | ninguno | sí | `not_started` |
| `standing-hip-abduction` | Abducción de Cadera de Pie | independent | sí | Abductors, Glutes | ErectorSpinae | ninguno | sí | `not_started` |

## Casos que requieren cuidado

- `hip-abduction`: Primarios Glutes y Abductors en máquina; el grupo Glutes también es primario en la abducción de pie.
- `hip-abduction` no debe agruparse sin evidencia específica con: side-lying-hip-abduction (Máquina, decúbito lateral y de pie: posición y brazo de resistencia distintos.); standing-hip-abduction (Máquina, decúbito lateral y de pie: posición y brazo de resistencia distintos.)
- `side-lying-hip-abduction` no debe agruparse sin evidencia específica con: hip-abduction (Máquina, decúbito lateral y de pie: posición y brazo de resistencia distintos.); standing-hip-abduction (Máquina, decúbito lateral y de pie: posición y brazo de resistencia distintos.)
- `standing-hip-abduction` no debe agruparse sin evidencia específica con: hip-abduction (Máquina, decúbito lateral y de pie: posición y brazo de resistencia distintos.); side-lying-hip-abduction (Máquina, decúbito lateral y de pie: posición y brazo de resistencia distintos.)

## Estado de la investigación

Sin fichas individuales ni informe de familia todavía.

Plantillas: [ficha de ejercicio](../../06-PLANTILLA-FICHA-EJERCICIO.md) · [informe de familia](../../07-PLANTILLA-INFORME-FAMILIA.md).
