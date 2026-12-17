# F26 · Curl femoral y flexión de rodilla

- **Prioridad inicial de la familia:** P1 (propuesta de ordenación, no medida de calidad).
- **Estado de la familia:** no iniciada. No se ha investigado científicamente ningún ejercicio.
- **Acción articular principal:** Flexión de rodilla.
- **Tipo de resistencia:** Máquina, peso corporal, bola, suspensión o banda.
- **Posición:** Tumbado, sentado o de rodillas.

## Criterio de agrupación

Flexión de rodilla; el Nordic curl y las variantes de bola o deslizamiento difieren en la palanca y la contracción excéntrica.

Este inventario es un punto de partida: la pertenencia a una familia **no implica** que la evidencia de un ejercicio sea trasladable a otro.

## Inventario inicial

| `exercise_id` | Nombre | Rol | Activo | Primarios (seed) | Secundarios (seed) | Equipo | Unilateral | Estado |
|---|---|---|---|---|---|---|---|---|
| `ball-leg-curl` | Curl de Piernas con Pelota de Estabilidad | variant | sí | Hamstrings | Calves, Glutes | stability_ball | no | `not_started` |
| `banded-standing-curl` | Curl de Pierna de Pie con Banda | independent | sí | Hamstrings | Calves | loop_band | sí | `not_started` |
| `leg-curl` | Curl de Piernas Tumbado | reference | sí | Hamstrings | Calves | leg_curl | no | `not_started` |
| `nordic-hamstring-curl` | Curl Nórdico de Isquiotibiales | independent | sí | Hamstrings | Calves, Glutes | glute_ham_developer | no | `not_started` |
| `seated-leg-curl` | Curl de Piernas Sentado | independent | sí | Hamstrings | Calves | leg_curl | no | `not_started` |
| `sliding-leg-curl` | Curl Femoral Deslizante | variant | sí | Hamstrings | Calves, Glutes | ninguno | no | `not_started` |
| `trx-hamstring-curl` | Curl de Isquiotibiales con TRX | variant | sí | Hamstrings | Calves, Glutes | suspension_trainer | no | `not_started` |

## Casos que requieren cuidado

- `banded-standing-curl`: Curl femoral de pie con banda; unilateral.
- `leg-curl` no debe agruparse sin evidencia específica con: seated-leg-curl (Misma clave de equipo en el seed, pero tumbado y sentado cambian la posición de la cadera.); nordic-hamstring-curl (Excéntrico con peso corporal frente a máquina con carga externa.)
- `nordic-hamstring-curl`: Flexión de rodilla excéntrica; seed lo coloca como Accessory.
- `nordic-hamstring-curl` no debe agruparse sin evidencia específica con: leg-curl (Excéntrico con peso corporal frente a máquina con carga externa.)
- `seated-leg-curl` no debe agruparse sin evidencia específica con: leg-curl (Misma clave de equipo en el seed, pero tumbado y sentado cambian la posición de la cadera.)

## Estado de la investigación

Sin fichas individuales ni informe de familia todavía.

Plantillas: [ficha de ejercicio](../../06-PLANTILLA-FICHA-EJERCICIO.md) · [informe de familia](../../07-PLANTILLA-INFORME-FAMILIA.md).
