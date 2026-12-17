# F31 · Curl de bíceps

- **Prioridad inicial de la familia:** P3 (propuesta de ordenación, no medida de calidad).
- **Estado de la familia:** no iniciada. No se ha investigado científicamente ningún ejercicio.
- **Acción articular principal:** Flexión de codo.
- **Tipo de resistencia:** Barra, mancuernas, polea o máquina.
- **Posición:** De pie, sentado o inclinado.

## Criterio de agrupación

Flexión de codo; el agarre (martillo, supino) y la posición del brazo (predicador, inclinado) modifican la participación.

Este inventario es un punto de partida: la pertenencia a una familia **no implica** que la evidencia de un ejercicio sea trasladable a otro.

## Inventario inicial

| `exercise_id` | Nombre | Rol | Activo | Primarios (seed) | Secundarios (seed) | Equipo | Unilateral | Estado |
|---|---|---|---|---|---|---|---|---|
| `barbell-curl` | Curl con Barra | reference | sí | Biceps | Forearms | barbell | no | `not_started` |
| `cable-curl` | Curl en Polea | variant | sí | Biceps | — | cable | no | `not_started` |
| `dumbbell-curl` | Curl con Mancuernas | variant | sí | Biceps | Forearms | dumbbell | no | `not_started` |
| `hammer-curl` | Curl de Martillo con Mancuernas | independent | sí | Biceps | Forearms | dumbbell | no | `not_started` |
| `incline-db-curl` | Curl con Mancuernas en Banco Inclinado | independent | sí | Biceps | — | dumbbell | no | `not_started` |
| `machine-bicep-curl` | Curl de Bíceps en Máquina | variant | sí | Biceps | — | bicep_curl_machine | no | `not_started` |
| `preacher-curl` | Curl en Banco Scott | independent | sí | Biceps | — | ez_bar | no | `not_started` |

## Casos que requieren cuidado

- `dumbbell-curl` no debe agruparse sin evidencia específica con: incline-db-curl (La posición inclinada modifica la longitud del bíceps al inicio.)
- `incline-db-curl` no debe agruparse sin evidencia específica con: dumbbell-curl (La posición inclinada modifica la longitud del bíceps al inicio.)

## Estado de la investigación

Sin fichas individuales ni informe de familia todavía.

Plantillas: [ficha de ejercicio](../../06-PLANTILLA-FICHA-EJERCICIO.md) · [informe de familia](../../07-PLANTILLA-INFORME-FAMILIA.md).
