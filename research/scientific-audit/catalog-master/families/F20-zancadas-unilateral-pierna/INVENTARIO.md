# F20 · Zancadas y trabajo unilateral de pierna

- **Prioridad inicial de la familia:** P1 (propuesta de ordenación, no medida de calidad).
- **Estado de la familia:** no iniciada. No se ha investigado científicamente ningún ejercicio.
- **Acción articular principal:** Sentadilla unilateral o asimétrica.
- **Tipo de resistencia:** Mancuernas, barra o peso corporal.
- **Posición:** De pie con apoyo asimétrico.

## Criterio de agrupación

Apoyo unilateral o asimétrico; búlgara, zancada y subida al cajón difieren en la carga relativa de cadera y rodilla.

Este inventario es un punto de partida: la pertenencia a una familia **no implica** que la evidencia de un ejercicio sea trasladable a otro.

## Inventario inicial

| `exercise_id` | Nombre | Rol | Activo | Primarios (seed) | Secundarios (seed) | Equipo | Unilateral | Estado |
|---|---|---|---|---|---|---|---|---|
| `barbell-bulgarian-split-squat` | Sentadilla Búlgara con Barra | variant | sí | Glutes, Quadriceps | Hamstrings | barbell | sí | `not_started` |
| `bodyweight-reverse-lunge` | Zancada Inversa con Peso Corporal | variant | sí | Glutes, Quadriceps | Hamstrings | ninguno | sí | `not_started` |
| `bulgarian-split-squat` | Sentadilla Búlgara | reference | sí | Glutes, Quadriceps | Hamstrings | dumbbell | sí | `not_started` |
| `pistol-squat` | Sentadilla a una Pierna (Pistol) | independent | sí | Glutes, Quadriceps | Hamstrings, Abdominals | ninguno | sí | `not_started` |
| `reverse-lunge` | Zancada Inversa con Mancuernas | variant | sí | Glutes, Quadriceps | Hamstrings | dumbbell | sí | `not_started` |
| `step-ups` | Subidas al Escalón | independent | sí | Glutes, Quadriceps | Calves, Hamstrings | step | sí | `not_started` |
| `walking-lunge` | Zancada Caminando con Mancuernas | independent | sí | Quadriceps, Glutes | Hamstrings, Calves | dumbbell | sí | `not_started` |

## Casos que requieren cuidado

- `barbell-bulgarian-split-squat` no debe agruparse sin evidencia específica con: bulgarian-split-squat (Mancuernas frente a barra: estabilización distinta.)
- `bulgarian-split-squat` no debe agruparse sin evidencia específica con: barbell-bulgarian-split-squat (Mancuernas frente a barra: estabilización distinta.)
- `pistol-squat`: Sentadilla a una pierna con peso corporal. La asignación se decidió por la acción articular dominante y la posición; la familia alternativa es plausible por el patrón o por los músculos primarios. Familia alternativa considerada: F18.
- `step-ups`: Subida al cajón; el seed lo coloca en SingleLeg.

## Estado de la investigación

Sin fichas individuales ni informe de familia todavía.

Plantillas: [ficha de ejercicio](../../06-PLANTILLA-FICHA-EJERCICIO.md) · [informe de familia](../../07-PLANTILLA-INFORME-FAMILIA.md).
