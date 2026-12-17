# F01 · Press de pecho en banco (barra, mancuernas, máquina)

- **Prioridad inicial de la familia:** P1 (propuesta de ordenación, no medida de calidad).
- **Estado de la familia:** no iniciada. No se ha investigado científicamente ningún ejercicio.
- **Acción articular principal:** Empuje horizontal: flexión horizontal del hombro y extensión de codo.
- **Tipo de resistencia:** Barra, mancuernas, máquina guiada o Smith.
- **Posición:** Tumbado o inclinado sobre banco.

## Criterio de agrupación

Misma acción articular y posición de banco; la inclinación, el agarre estrecho y la pausa son diferencias que impiden equiparar variantes sin evidencia específica.

Este inventario es un punto de partida: la pertenencia a una familia **no implica** que la evidencia de un ejercicio sea trasladable a otro.

## Inventario inicial

| `exercise_id` | Nombre | Rol | Activo | Primarios (seed) | Secundarios (seed) | Equipo | Unilateral | Estado |
|---|---|---|---|---|---|---|---|---|
| `bench-press` | Press de Banca con Barra | reference | sí | Chest | Deltoids, Triceps | barbell | no | `not_started` |
| `chest-press-machine` | Press de Pecho en Máquina | variant | sí | Chest | Deltoids, Triceps | chest_press_machine | no | `not_started` |
| `close-grip-bench-press` | Press de Banca con Agarre Cerrado | independent | sí | Triceps, Chest | Deltoids | barbell | no | `not_started` |
| `db-bench-press` | Press de Banca con Mancuernas | variant | sí | Chest | Deltoids, Triceps | dumbbell | no | `not_started` |
| `incline-bench-press` | Press en Banco Inclinado con Barra | independent | sí | Chest | Deltoids, Triceps | barbell | no | `not_started` |
| `incline-db-press` | Press con Mancuernas en Banco Inclinado | independent | sí | Chest | Deltoids, Triceps | dumbbell | no | `not_started` |
| `paused-bench-press` | Press de Banca con Pausa | variant | sí | Chest | Deltoids, Triceps | barbell | no | `not_started` |
| `smith-machine-bench-press` | Press de Banca en Máquina Smith | variant | sí | Chest | Deltoids, Triceps | smith_machine | no | `not_started` |
| `smith-machine-incline-bench-press` | Press Inclinado en Máquina Smith | independent | sí | Chest | Deltoids, Triceps | smith_machine | no | `not_started` |

## Casos que requieren cuidado

- `bench-press` no debe agruparse sin evidencia específica con: paused-bench-press (La pausa elimina el reflejo de estiramiento-acortamiento.); incline-bench-press (La inclinación modifica la participación del pectoral y del deltoides anterior.)
- `close-grip-bench-press`: Tríceps y pecho como primarios. La asignación se decidió por la acción articular dominante y la posición; la familia alternativa es plausible por el patrón o por los músculos primarios. Familia alternativa considerada: F32.
- `incline-bench-press` no debe agruparse sin evidencia específica con: bench-press (La inclinación modifica la participación del pectoral y del deltoides anterior.)
- `paused-bench-press` no debe agruparse sin evidencia específica con: bench-press (La pausa elimina el reflejo de estiramiento-acortamiento.)

## Estado de la investigación

Sin fichas individuales ni informe de familia todavía.

Plantillas: [ficha de ejercicio](../../06-PLANTILLA-FICHA-EJERCICIO.md) · [informe de familia](../../07-PLANTILLA-INFORME-FAMILIA.md).
