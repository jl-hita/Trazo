# F24 · Puentes y empuje de cadera

- **Prioridad inicial de la familia:** P2 (propuesta de ordenación, no medida de calidad).
- **Estado de la familia:** no iniciada. No se ha investigado científicamente ningún ejercicio.
- **Acción articular principal:** Extensión de cadera con el tronco apoyado.
- **Tipo de resistencia:** Barra, máquina o peso corporal.
- **Posición:** Espalda apoyada en banco o suelo.

## Criterio de agrupación

Extensión de cadera en rango corto con carga axial distinta; el puente a una pierna difiere en estabilización.

Este inventario es un punto de partida: la pertenencia a una familia **no implica** que la evidencia de un ejercicio sea trasladable a otro.

## Inventario inicial

| `exercise_id` | Nombre | Rol | Activo | Primarios (seed) | Secundarios (seed) | Equipo | Unilateral | Estado |
|---|---|---|---|---|---|---|---|---|
| `barbell-glute-bridge` | Puente de Glúteos con Barra | variant | sí | Glutes | Hamstrings | barbell | no | `not_started` |
| `glute-bridge` | Puente de Glúteos | variant | sí | Glutes | Hamstrings | ninguno | no | `not_started` |
| `hip-thrust` | Hip Thrust con Barra | reference | sí | Glutes | Hamstrings | barbell | no | `not_started` |
| `plate-loaded-glute-drive` | Hip Thrust en Máquina de Discos | variant | sí | Glutes | Hamstrings, Quadriceps | hip_thrust_machine | no | `not_started` |
| `single-leg-glute-bridge` | Puente de Glúteos a una Pierna | independent | sí | Glutes | Hamstrings | ninguno | sí | `not_started` |

## Casos que requieren cuidado

- `glute-bridge`: Puente de glúteo con peso corporal.
- `single-leg-glute-bridge`: Puente a una pierna. La asignación se decidió por la acción articular dominante y la posición; la familia alternativa es plausible por el patrón o por los músculos primarios. Familia alternativa considerada: F20.

## Estado de la investigación

Sin fichas individuales ni informe de familia todavía.

Plantillas: [ficha de ejercicio](../../06-PLANTILLA-FICHA-EJERCICIO.md) · [informe de familia](../../07-PLANTILLA-INFORME-FAMILIA.md).
