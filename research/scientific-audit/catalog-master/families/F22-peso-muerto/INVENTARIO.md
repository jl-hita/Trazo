# F22 · Peso muerto

- **Prioridad inicial de la familia:** P1 (propuesta de ordenación, no medida de calidad).
- **Estado de la familia:** no iniciada. No se ha investigado científicamente ningún ejercicio.
- **Acción articular principal:** Bisagra de cadera con rodilla flexionada y barra desde el suelo.
- **Tipo de resistencia:** Barra o barra hexagonal.
- **Posición:** De pie, con la carga en el suelo o en soportes.

## Criterio de agrupación

Familia fronteriza con F23: la posición inicial, la flexión de rodilla y el recorrido separan ambas familias.

Este inventario es un punto de partida: la pertenencia a una familia **no implica** que la evidencia de un ejercicio sea trasladable a otro.

## Inventario inicial

| `exercise_id` | Nombre | Rol | Activo | Primarios (seed) | Secundarios (seed) | Equipo | Unilateral | Estado |
|---|---|---|---|---|---|---|---|---|
| `deadlift` | Peso Muerto con Barra | reference | sí | Glutes | ErectorSpinae, Hamstrings, Quadriceps, UpperBack | barbell | no | `not_started` |
| `deficit-deadlift` | Peso Muerto con Déficit | variant | sí | Glutes | ErectorSpinae, Hamstrings, Quadriceps, UpperBack | barbell | no | `not_started` |
| `hex-bar-deadlift` | Peso Muerto con Barra Hexagonal | independent | sí | Glutes, Quadriceps | Hamstrings, ErectorSpinae, Forearms, UpperBack | trap_bar | no | `not_started` |
| `rack-pull` | Peso Muerto desde Rack | independent | sí | Glutes | UpperBack, ErectorSpinae, Hamstrings, Forearms, Lats | barbell | no | `not_started` |
| `sumo-deadlift` | Peso Muerto Sumo | independent | sí | Glutes, Quadriceps, Adductors | Hamstrings, ErectorSpinae, UpperBack, Forearms | barbell | no | `not_started` |

## Casos que requieren cuidado

- `deadlift` no debe agruparse sin evidencia específica con: romanian-deadlift (Rodilla flexionada con barra en el suelo frente a bisagra con rodilla casi extendida: acciones y rangos distintos.)
- `hex-bar-deadlift`: Primario Glutes y Quadriceps; en la barra hexagonal la rodilla se flexiona más que en el peso muerto convencional. Se mantiene en F22 por la acción de levantar desde el suelo. Familia alternativa considerada: F18.
- `rack-pull`: Peso muerto parcial desde soportes; el patrón del seed es Hinge, pero el recorrido corto y la posición inicial lo separan del peso muerto del suelo.
- `sumo-deadlift`: Postura ancha con aductores como primario; se mantiene en F22 pero no se agrupa con el convencional.

## Estado de la investigación

Sin fichas individuales ni informe de familia todavía.

Plantillas: [ficha de ejercicio](../../06-PLANTILLA-FICHA-EJERCICIO.md) · [informe de familia](../../07-PLANTILLA-INFORME-FAMILIA.md).
