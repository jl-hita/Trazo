# F23 · Bisagras de cadera con rodilla casi extendida

- **Prioridad inicial de la familia:** P1 (propuesta de ordenación, no medida de calidad).
- **Estado de la familia:** **expediente provisional, revisión crítica abierta**: ver la PR #377 (no fusionada).
- **Acción articular principal:** Bisagra de cadera con rodilla casi extendida.
- **Tipo de resistencia:** Barra o mancuernas.
- **Posición:** De pie, tronco inclinado.

## Criterio de agrupación

Bisagra con rodilla casi extendida; el rumano con barra, con mancuernas y los buenos días son variantes de carga distinta que no se equiparan sin evidencia.

Este inventario es un punto de partida: la pertenencia a una familia **no implica** que la evidencia de un ejercicio sea trasladable a otro.

## Inventario inicial

| `exercise_id` | Nombre | Rol | Activo | Primarios (seed) | Secundarios (seed) | Equipo | Unilateral | Estado |
|---|---|---|---|---|---|---|---|---|
| `dumbbell-romanian-deadlift` | Peso Muerto Rumano con Mancuernas | variant | sí | Glutes, Hamstrings | ErectorSpinae, Forearms | dumbbell | no | `provisional_dossier` |
| `good-morning` | Buenos Días con Barra | independent | sí | Glutes, Hamstrings | ErectorSpinae | barbell | no | `provisional_dossier` |
| `romanian-deadlift` | Peso Muerto Rumano | reference | sí | Glutes, Hamstrings | ErectorSpinae | barbell | no | `provisional_dossier` |

## Casos que requieren cuidado

- `dumbbell-romanian-deadlift` no debe agruparse sin evidencia específica con: romanian-deadlift (Barra frente a mancuernas: agarre, trayectoria y estabilización pueden diferir, no se equiparan sin evidencia.)
- `good-morning`: Bisagra con la barra a la espalda y la rodilla casi extendida: comparte patrón Hinge con el peso muerto, pero la posición de rodilla y la palanca de tronco lo acercan a los rumanos. Familia alternativa considerada: F22.
- `good-morning` no debe agruparse sin evidencia específica con: romanian-deadlift (Carga en las manos frente a barra en la espalda: palanca de tronco distinta.)
- `romanian-deadlift` no debe agruparse sin evidencia específica con: deadlift (Rodilla flexionada con barra en el suelo frente a bisagra con rodilla casi extendida: acciones y rangos distintos.); dumbbell-romanian-deadlift (Barra frente a mancuernas: agarre, trayectoria y estabilización pueden diferir, no se equiparan sin evidencia.); good-morning (Carga en las manos frente a barra en la espalda: palanca de tronco distinta.)

## Estado de la investigación

El expediente provisional de F23 está en la rama `research/f23-independent-review-package` (PR #377, no fusionada). Tiene correcciones pendientes (DOI, clasificación de evidencia, interpretación de algunos resultados, cohortes compartidas y disponibilidad de textos completos). **No se ha importado ninguna conclusión a las matrices de este expediente.** La correspondencia explícita de las 23 estructuras que usó F23 con la taxonomía anatómica de investigación está en [16-CORRESPONDENCIA-F23.csv](../../16-CORRESPONDENCIA-F23.csv).

Plantillas: [ficha de ejercicio](../../06-PLANTILLA-FICHA-EJERCICIO.md) · [informe de familia](../../07-PLANTILLA-INFORME-FAMILIA.md).
