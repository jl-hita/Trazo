# F32 · Extensiones de tríceps

- **Prioridad inicial de la familia:** P2 (propuesta de ordenación, no medida de calidad).
- **Estado de la familia:** no iniciada. No se ha investigado científicamente ningún ejercicio.
- **Acción articular principal:** Extensión de codo.
- **Tipo de resistencia:** Polea, mancuerna o barra.
- **Posición:** De pie, sentado o tumbado.

## Criterio de agrupación

La posición del brazo (por encima de la cabeza o al costado) cambia el estiramiento de la cabeza larga.

Este inventario es un punto de partida: la pertenencia a una familia **no implica** que la evidencia de un ejercicio sea trasladable a otro.

## Inventario inicial

| `exercise_id` | Nombre | Rol | Activo | Primarios (seed) | Secundarios (seed) | Equipo | Unilateral | Estado |
|---|---|---|---|---|---|---|---|---|
| `cable-overhead-tricep-extension` | Extensión de Tríceps sobre la Cabeza en Polea | independent | sí | Triceps | Deltoids | cable | no | `not_started` |
| `overhead-tricep-extension` | Extensión de Tríceps sobre la Cabeza con Mancuerna | independent | sí | Triceps | — | dumbbell | no | `not_started` |
| `skull-crusher` | Skull Crusher | independent | sí | Triceps | — | barbell | no | `not_started` |
| `tricep-pushdown` | Extensión de Tríceps en Polea | reference | sí | Triceps | — | cable | no | `not_started` |

## Casos que requieren cuidado

- `overhead-tricep-extension` no debe agruparse sin evidencia específica con: tricep-pushdown (Brazo sobre la cabeza frente al costado: longitud de la cabeza larga distinta.)
- `tricep-pushdown` no debe agruparse sin evidencia específica con: overhead-tricep-extension (Brazo sobre la cabeza frente al costado: longitud de la cabeza larga distinta.)

## Estado de la investigación

Sin fichas individuales ni informe de familia todavía.

Plantillas: [ficha de ejercicio](../../06-PLANTILLA-FICHA-EJERCICIO.md) · [informe de familia](../../07-PLANTILLA-INFORME-FAMILIA.md).
