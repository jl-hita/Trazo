# F05 · Press vertical de hombro

- **Prioridad inicial de la familia:** P1 (propuesta de ordenación, no medida de calidad).
- **Estado de la familia:** no iniciada. No se ha investigado científicamente ningún ejercicio.
- **Acción articular principal:** Empuje vertical por encima de la cabeza.
- **Tipo de resistencia:** Barra, mancuernas, máquina o banda.
- **Posición:** De pie o sentado.

## Criterio de agrupación

Misma dirección de empuje; push press, z-press y Arnold press se separan por técnica (impulso de piernas, sin apoyo, rotación).

Este inventario es un punto de partida: la pertenencia a una familia **no implica** que la evidencia de un ejercicio sea trasladable a otro.

## Inventario inicial

| `exercise_id` | Nombre | Rol | Activo | Primarios (seed) | Secundarios (seed) | Equipo | Unilateral | Estado |
|---|---|---|---|---|---|---|---|---|
| `arnold-press` | Press Arnold | independent | sí | Deltoids | UpperBack, Triceps | dumbbell | no | `not_started` |
| `band-shoulder-press` | Press de Hombros con Banda Elástica | variant | sí | Deltoids | Triceps, UpperBack | resistance_band | no | `not_started` |
| `dumbbell-shoulder-press` | Press de Hombros con Mancuernas | variant | sí | Deltoids | UpperBack, Triceps | dumbbell | no | `not_started` |
| `machine-shoulder-press` | Press de Hombros en Máquina | variant | sí | Deltoids | UpperBack, Triceps | shoulder_press_machine | no | `not_started` |
| `ohp` | Press Militar con Barra | reference | sí | Deltoids | UpperBack, Triceps | barbell | no | `not_started` |
| `push-press` | Push Press | independent | sí | Deltoids | Triceps, Quadriceps, UpperBack | barbell | no | `not_started` |
| `seated-barbell-overhead-press` | Press Militar Sentado con Barra | variant | sí | Deltoids | UpperBack, Triceps | barbell | no | `not_started` |
| `z-press` | Z Press | variant | sí | Deltoids | Triceps, Abdominals, UpperBack | barbell | no | `not_started` |

## Casos que requieren cuidado

- `arnold-press`: Incluye rotación de muñecas durante el recorrido.
- `push-press`: Incluye impulso de piernas; el seed lo coloca en VerticalPush. Se mantiene en F05 pero con diferencia técnica relevante.
- `z-press`: Press vertical sentado sin respaldo; se mantiene en F05.

## Estado de la investigación

Sin fichas individuales ni informe de familia todavía.

Plantillas: [ficha de ejercicio](../../06-PLANTILLA-FICHA-EJERCICIO.md) · [informe de familia](../../07-PLANTILLA-INFORME-FAMILIA.md).
