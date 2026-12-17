# 02 · Taxonomía y familias

> **Estado:** clasificación de partida, sin validación independiente. Es una herramienta de organización de la investigación: **pertenecer a una familia no implica equivalencia biomecánica** ni que la evidencia de un ejercicio pueda trasladarse a otro.

## 1. Método

`movementPattern` del seed es solo el punto de partida (10 valores, de los cuales `Accessory` agrupa 57 ejercicios sin criterio funcional). Cada ejercicio se asigna a **una familia principal** según, por este orden:

1. **Acción articular dominante** (por ejemplo, abducción del hombro, flexión de rodilla, bisagra de cadera).
2. **Función biomecánica y músculos objetivo** declarados en el seed.
3. **Tipo de resistencia y equipamiento** (barra, mancuernas, polea, máquina, peso corporal, banda).
4. **Unilateralidad** y **posición corporal**.
5. **Diferencias de técnica y amplitud** que impiden equiparar variantes.

El resultado está en [02-ASIGNACION-DE-FAMILIAS.csv](02-ASIGNACION-DE-FAMILIAS.csv), una fila por ejercicio, con familia principal, etiquetas secundarias, justificación, casos ambiguos, variantes próximas y ejercicios con los que no debe agruparse. La asignación inicial parte del mapa de trabajo de la investigación previa de F23; se comprobó que cubre exactamente los ejercicios del seed y se reformuló aquí con su justificación. **Es revisable**: cualquier cambio se anota en [08](08-REGISTRO-DECISIONES-Y-CAMBIOS.md).

## 2. Familias (39)

| Familia | Nombre | Prioridad inicial | Ejercicios | Acción articular principal | Carpeta |
|---|---|---|---|---|---|
| F01 | Press de pecho en banco (barra, mancuernas, máquina) | P1 | 9 | Empuje horizontal: flexión horizontal del hombro y extensión de codo | [`families/F01-press-pecho-banco`](families/F01-press-pecho-banco/INVENTARIO.md) |
| F02 | Flexiones (peso corporal) | P2 | 3 | Empuje horizontal con el peso corporal | [`families/F02-flexiones-peso-corporal`](families/F02-flexiones-peso-corporal/INVENTARIO.md) |
| F03 | Fondos en paralelas | P1 | 2 | Empuje descendente: extensión de hombro y de codo con inclinación del tronco | [`families/F03-fondos-paralelas`](families/F03-fondos-paralelas/INVENTARIO.md) |
| F04 | Aperturas de pecho | P3 | 4 | Aducción horizontal del hombro con codo casi fijo | [`families/F04-aperturas-pecho`](families/F04-aperturas-pecho/INVENTARIO.md) |
| F05 | Press vertical de hombro | P1 | 8 | Empuje vertical por encima de la cabeza | [`families/F05-press-vertical-hombro`](families/F05-press-vertical-hombro/INVENTARIO.md) |
| F06 | Press vertical con peso corporal | P3 | 3 | Empuje vertical con el cuerpo invertido o inclinado | [`families/F06-press-vertical-peso-corporal`](families/F06-press-vertical-peso-corporal/INVENTARIO.md) |
| F07 | Elevaciones laterales | P1 | 5 | Abducción del hombro en el plano frontal | [`families/F07-elevaciones-laterales`](families/F07-elevaciones-laterales/INVENTARIO.md) |
| F08 | Elevaciones frontales | P3 | 2 | Flexión del hombro en el plano sagital | [`families/F08-elevaciones-frontales`](families/F08-elevaciones-frontales/INVENTARIO.md) |
| F09 | Deltoides posterior y escápulas | P1 | 6 | Abducción horizontal del hombro y retracción escapular | [`families/F09-deltoides-posterior-escapulas`](families/F09-deltoides-posterior-escapulas/INVENTARIO.md) |
| F10 | Encogimientos | P3 | 2 | Elevación escapular | [`families/F10-encogimientos`](families/F10-encogimientos/INVENTARIO.md) |
| F11 | Remo horizontal con el tronco libre | P2 | 5 | Tracción horizontal con el tronco inclinado y sin apoyo | [`families/F11-remo-tronco-libre`](families/F11-remo-tronco-libre/INVENTARIO.md) |
| F12 | Remo con apoyo del torso | P2 | 4 | Tracción horizontal con el torso apoyado | [`families/F12-remo-apoyo-torso`](families/F12-remo-apoyo-torso/INVENTARIO.md) |
| F13 | Remo en polea y unilateral | P2 | 5 | Tracción horizontal en polea o unilateral con mancuerna | [`families/F13-remo-polea-unilateral`](families/F13-remo-polea-unilateral/INVENTARIO.md) |
| F14 | Remo invertido | P3 | 2 | Tracción horizontal con el peso corporal | [`families/F14-remo-invertido`](families/F14-remo-invertido/INVENTARIO.md) |
| F15 | Dominadas | P2 | 5 | Tracción vertical con el peso corporal | [`families/F15-dominadas`](families/F15-dominadas/INVENTARIO.md) |
| F16 | Jalón en polea | P2 | 3 | Tracción vertical en polea | [`families/F16-jalon-polea`](families/F16-jalon-polea/INVENTARIO.md) |
| F17 | Pullover de brazos rectos | P3 | 2 | Extensión del hombro con codo casi extendido | [`families/F17-pullover-brazos-rectos`](families/F17-pullover-brazos-rectos/INVENTARIO.md) |
| F18 | Sentadilla bilateral | P1 | 8 | Sentadilla: flexo-extensión simultánea de cadera, rodilla y tobillo en apoyo bilateral | [`families/F18-sentadilla-bilateral`](families/F18-sentadilla-bilateral/INVENTARIO.md) |
| F19 | Prensa y hack | P1 | 3 | Extensión de rodilla y cadera en máquina guiada | [`families/F19-prensa-y-hack`](families/F19-prensa-y-hack/INVENTARIO.md) |
| F20 | Zancadas y trabajo unilateral de pierna | P1 | 7 | Sentadilla unilateral o asimétrica | [`families/F20-zancadas-unilateral-pierna`](families/F20-zancadas-unilateral-pierna/INVENTARIO.md) |
| F21 | Extensión de rodilla | P2 | 2 | Extensión de rodilla | [`families/F21-extension-de-rodilla`](families/F21-extension-de-rodilla/INVENTARIO.md) |
| F22 | Peso muerto | P1 | 5 | Bisagra de cadera con rodilla flexionada y barra desde el suelo | [`families/F22-peso-muerto`](families/F22-peso-muerto/INVENTARIO.md) |
| F23 | Bisagras de cadera con rodilla casi extendida | P1 | 3 | Bisagra de cadera con rodilla casi extendida | [`families/F23-bisagras-cadera-rodilla-casi-extendida`](families/F23-bisagras-cadera-rodilla-casi-extendida/INVENTARIO.md) |
| F24 | Puentes y empuje de cadera | P2 | 5 | Extensión de cadera con el tronco apoyado | [`families/F24-puentes-empuje-cadera`](families/F24-puentes-empuje-cadera/INVENTARIO.md) |
| F25 | Extensión lumbar | P3 | 1 | Extensión del tronco sobre la cadera | [`families/F25-extension-lumbar`](families/F25-extension-lumbar/INVENTARIO.md) |
| F26 | Curl femoral y flexión de rodilla | P1 | 7 | Flexión de rodilla | [`families/F26-curl-femoral-flexion-rodilla`](families/F26-curl-femoral-flexion-rodilla/INVENTARIO.md) |
| F27 | Gemelos con rodilla extendida | P2 | 7 | Flexión plantar con la rodilla extendida | [`families/F27-gemelos-rodilla-extendida`](families/F27-gemelos-rodilla-extendida/INVENTARIO.md) |
| F28 | Gemelos con rodilla flexionada | P2 | 2 | Flexión plantar con la rodilla flexionada | [`families/F28-gemelos-rodilla-flexionada`](families/F28-gemelos-rodilla-flexionada/INVENTARIO.md) |
| F29 | Aducción de cadera | P2 | 2 | Aducción de cadera | [`families/F29-aduccion-cadera`](families/F29-aduccion-cadera/INVENTARIO.md) |
| F30 | Abducción de cadera | P2 | 3 | Abducción de cadera | [`families/F30-abduccion-cadera`](families/F30-abduccion-cadera/INVENTARIO.md) |
| F31 | Curl de bíceps | P3 | 7 | Flexión de codo | [`families/F31-curl-biceps`](families/F31-curl-biceps/INVENTARIO.md) |
| F32 | Extensiones de tríceps | P2 | 4 | Extensión de codo | [`families/F32-extensiones-triceps`](families/F32-extensiones-triceps/INVENTARIO.md) |
| F33 | Core: flexión de tronco y anti-extensión | P3 | 7 | Flexión de tronco y resistencia a la extensión | [`families/F33-core-flexion-antiextension`](families/F33-core-flexion-antiextension/INVENTARIO.md) |
| F34 | Elevaciones de piernas | P3 | 4 | Flexión de cadera con tronco estable | [`families/F34-elevaciones-de-piernas`](families/F34-elevaciones-de-piernas/INVENTARIO.md) |
| F35 | Core: anti-rotación y lateral | P3 | 2 | Resistencia a la rotación y a la flexión lateral | [`families/F35-core-antirrotacion-lateral`](families/F35-core-antirrotacion-lateral/INVENTARIO.md) |
| F36 | Manguito rotador | P3 | 1 | Rotación externa del hombro | [`families/F36-manguito-rotador`](families/F36-manguito-rotador/INVENTARIO.md) |
| F37 | Tibial anterior | P4 | 1 | Dorsiflexión del tobillo | [`families/F37-tibial-anterior`](families/F37-tibial-anterior/INVENTARIO.md) |
| F38 | Cardio | P4 | 1 | Remo en máquina: acción global de cadena posterior y tracción | [`families/F38-cardio`](families/F38-cardio/INVENTARIO.md) |
| F39 | Cargas de agarre | P4 | 1 | Transporte de carga con agarre sostenido | [`families/F39-cargas-de-agarre`](families/F39-cargas-de-agarre/INVENTARIO.md) |

La prioridad (P1 a P4) es una propuesta de orden de trabajo, no una medida de importancia científica ni de calidad.

## 3. De `movementPattern` a familias

Cada celda es el número de ejercicios del seed con ese patrón asignados a cada familia.

| Patrón del seed | Ejercicios | Familias (ejercicios) |
|---|---|---|
| Accessory | 57 | F04 (4), F07 (5), F08 (2), F09 (6), F10 (2), F17 (2), F21 (2), F26 (7), F27 (7), F28 (2), F29 (2), F30 (3), F31 (7), F32 (4), F36 (1), F37 (1) |
| Cardio | 1 | F38 (1) |
| Core | 14 | F33 (7), F34 (4), F35 (2), F39 (1) |
| Hinge | 14 | F22 (5), F23 (3), F24 (5), F25 (1) |
| HorizontalPull | 16 | F11 (5), F12 (4), F13 (5), F14 (2) |
| HorizontalPush | 14 | F01 (9), F02 (3), F03 (2) |
| SingleLeg | 7 | F20 (7) |
| Squat | 11 | F18 (8), F19 (3) |
| VerticalPull | 8 | F15 (5), F16 (3) |
| VerticalPush | 11 | F05 (8), F06 (3) |

### Descomposición de `Accessory` (57 ejercicios)

Los 57 ejercicios `Accessory` se reparten en 16 familias; las otras 23 familias contienen solo ejercicios de otros patrones. Cada familia siguiente agrupa una acción articular y un conjunto de variantes comparable:

| Familia | Nombre | Ejercicios Accessory |
|---|---|---|
| F04 | Aperturas de pecho | 4 |
| F07 | Elevaciones laterales | 5 |
| F08 | Elevaciones frontales | 2 |
| F09 | Deltoides posterior y escápulas | 6 |
| F10 | Encogimientos | 2 |
| F17 | Pullover de brazos rectos | 2 |
| F21 | Extensión de rodilla | 2 |
| F26 | Curl femoral y flexión de rodilla | 7 |
| F27 | Gemelos con rodilla extendida | 7 |
| F28 | Gemelos con rodilla flexionada | 2 |
| F29 | Aducción de cadera | 2 |
| F30 | Abducción de cadera | 3 |
| F31 | Curl de bíceps | 7 |
| F32 | Extensiones de tríceps | 4 |
| F36 | Manguito rotador | 1 |
| F37 | Tibial anterior | 1 |

## 4. Casos ambiguos (22)

Ejercicios cuya asignación es discutible: se anota la familia alternativa considerada. La asignación vigente es provisional.

| Ejercicio | Familia asignada | Alternativa | Motivo |
|---|---|---|---|
| `bent-knee-inverted-row` | F14 | F11 | Remo invertido con las rodillas flexionadas. La asignación se decidió por la acción articular dominante y la posición; la familia alternativa es plausible por el patrón o por los músculos primarios. |
| `cable-external-rotation` | F36 | F09 | Rotación externa con polea. La asignación se decidió por la acción articular dominante y la posición; la familia alternativa es plausible por el patrón o por los músculos primarios. |
| `cable-pallof-press` | F35 | F33 | Antirrotación. La asignación se decidió por la acción articular dominante y la posición; la familia alternativa es plausible por el patrón o por los músculos primarios. |
| `close-grip-bench-press` | F01 | F32 | Tríceps y pecho como primarios. La asignación se decidió por la acción articular dominante y la posición; la familia alternativa es plausible por el patrón o por los músculos primarios. |
| `dead-bug` | F33 | F34 | Core en decúbito supino. La asignación se decidió por la acción articular dominante y la posición; la familia alternativa es plausible por el patrón o por los músculos primarios. |
| `dragon-flag` | F33 | F34 | Core avanzado. La asignación se decidió por la acción articular dominante y la posición; la familia alternativa es plausible por el patrón o por los músculos primarios. |
| `dumbbell-farmers-walk` | F39 | F33 | Transporte de carga. La asignación se decidió por la acción articular dominante y la posición; la familia alternativa es plausible por el patrón o por los músculos primarios. |
| `face-pull` | F09 | F11 | Tracción a la cara con polea; primarios Deltoids y UpperBack. La asignación se decidió por la acción articular dominante y la posición; la familia alternativa es plausible por el patrón o por los músculos primarios. |
| `good-morning` | F23 | F22 | Bisagra con la barra a la espalda y la rodilla casi extendida: comparte patrón Hinge con el peso muerto, pero la posición de rodilla y la palanca de tronco lo acercan a los rumanos. |
| `hex-bar-deadlift` | F22 | F18 | Primario Glutes y Quadriceps; en la barra hexagonal la rodilla se flexiona más que en el peso muerto convencional. Se mantiene en F22 por la acción de levantar desde el suelo. |
| `incline-bench-y-raise` | F09 | F07 | Elevación en Y sobre banco inclinado. La asignación se decidió por la acción articular dominante y la posición; la familia alternativa es plausible por el patrón o por los músculos primarios. |
| `kettlebell-tibialis-raise` | F37 | F27 | Dorsiflexión. La asignación se decidió por la acción articular dominante y la posición; la familia alternativa es plausible por el patrón o por los músculos primarios. |
| `leg-press-calf-raise` | F27 | F19 | Flexión plantar en la prensa. La asignación se decidió por la acción articular dominante y la posición; la familia alternativa es plausible por el patrón o por los músculos primarios. |
| `machine-back-extension` | F25 | F23 | Extensión de tronco en máquina. La asignación se decidió por la acción articular dominante y la posición; la familia alternativa es plausible por el patrón o por los músculos primarios. |
| `parallel-bar-dips` | F03 | F01 | Pecho y tríceps como primarios; se trata como acción propia (F03). La asignación se decidió por la acción articular dominante y la posición; la familia alternativa es plausible por el patrón o por los músculos primarios. |
| `pistol-squat` | F20 | F18 | Sentadilla a una pierna con peso corporal. La asignación se decidió por la acción articular dominante y la posición; la familia alternativa es plausible por el patrón o por los músculos primarios. |
| `reverse-nordic-curl` | F21 | F26 | Acción excéntrica del cuádriceps por rodilla; comparte nombre con el Nordic curl pero trabaja la cara anterior. |
| `rowing-machine` | F38 | F11 | Seed lo clasifica como Cardio con primarios Lats y Quadriceps con contribución 0 en el modelo; no se asimila al remo de fuerza. |
| `shrug` | F10 | F09 | Elevación escapular. La asignación se decidió por la acción articular dominante y la posición; la familia alternativa es plausible por el patrón o por los músculos primarios. |
| `side-plank` | F35 | F33 | Plancha lateral. La asignación se decidió por la acción articular dominante y la posición; la familia alternativa es plausible por el patrón o por los músculos primarios. |
| `single-leg-glute-bridge` | F24 | F20 | Puente a una pierna. La asignación se decidió por la acción articular dominante y la posición; la familia alternativa es plausible por el patrón o por los músculos primarios. |
| `weighted-dip` | F03 | F01 | Igual que los fondos con peso corporal, con lastre. La asignación se decidió por la acción articular dominante y la posición; la familia alternativa es plausible por el patrón o por los músculos primarios. |

## 5. Ejercicios que requieren cuidado de variante (14)

No hay duda sobre su familia, pero tienen una diferencia técnica que limita la extrapolación.

| Ejercicio | Familia | Nota |
|---|---|---|
| `arnold-press` | F05 | Incluye rotación de muñecas durante el recorrido. |
| `band-pull-apart` | F09 | Retracción escapular con banda; en F09. |
| `banded-standing-curl` | F26 | Curl femoral de pie con banda; unilateral. |
| `glute-bridge` | F24 | Puente de glúteo con peso corporal. |
| `hip-abduction` | F30 | Primarios Glutes y Abductors en máquina; el grupo Glutes también es primario en la abducción de pie. |
| `nordic-hamstring-curl` | F26 | Flexión de rodilla excéntrica; seed lo coloca como Accessory. |
| `push-press` | F05 | Incluye impulso de piernas; el seed lo coloca en VerticalPush. Se mantiene en F05 pero con diferencia técnica relevante. |
| `rack-pull` | F22 | Peso muerto parcial desde soportes; el patrón del seed es Hinge, pero el recorrido corto y la posición inicial lo separan del peso muerto del suelo. |
| `standing-ab-wheel-rollout` | F33 | Variante de la rueda abdominal con otra palanca; no se agrupa con la versión de rodillas. |
| `standing-calf-raise` | F27 | Inactivo en el seed; se conserva por completitud. |
| `step-ups` | F20 | Subida al cajón; el seed lo coloca en SingleLeg. |
| `sumo-deadlift` | F22 | Postura ancha con aductores como primario; se mantiene en F22 pero no se agrupa con el convencional. |
| `z-press` | F05 | Press vertical sentado sin respaldo; se mantiene en F05. |
| `zercher-squat` | F18 | Barra en el pliegue de los codos; se mantiene en F18 con diferencia de carga axial. |

## 6. Variantes que no deben agruparse sin evidencia específica

Conjuntos de ejercicios próximos que pueden parecer equivalentes y no lo son. Cada fila se refleja en la columna `do_not_group_with` del CSV.

| Ejercicios | Motivo |
|---|---|
| `deadlift`, `romanian-deadlift` | Rodilla flexionada con barra en el suelo frente a bisagra con rodilla casi extendida: acciones y rangos distintos. |
| `romanian-deadlift`, `dumbbell-romanian-deadlift` | Barra frente a mancuernas: agarre, trayectoria y estabilización pueden diferir; no se equiparan sin evidencia. |
| `romanian-deadlift`, `good-morning` | Carga en las manos frente a barra en la espalda: palanca de tronco distinta. |
| `squat`, `front-squat` | Posición de la barra distinta; no se equiparan sin evidencia. |
| `leg-press`, `horizontal-leg-press` | Mismo equipo en el seed, pero la orientación de la prensa es distinta. |
| `leg-curl`, `seated-leg-curl` | Misma clave de equipo en el seed, pero tumbado y sentado cambian la posición de la cadera. |
| `hip-adduction`, `side-lying-hip-adduction` | Máquina frente a decúbito lateral: posición y carga distintas. |
| `hip-abduction`, `side-lying-hip-abduction`, `standing-hip-abduction` | Máquina, decúbito lateral y de pie: posición y brazo de resistencia distintos. |
| `pull-up`, `chin-ups` | Agarre pronado frente a supinado: participación del bíceps distinta. |
| `assisted-pull-ups`, `pull-up` | La asistencia modifica la carga relativa. |
| `bench-press`, `paused-bench-press` | La pausa elimina el reflejo de estiramiento-acortamiento. |
| `bench-press`, `incline-bench-press` | La inclinación modifica la participación del pectoral y del deltoides anterior. |
| `seated-calf-raise`, `machine-calf-raise` | Rodilla flexionada frente a extendida: participación distinta de gastrocnemio y sóleo. |
| `lat-pulldown`, `pull-up` | Carga fija en polea frente a peso corporal. |
| `nordic-hamstring-curl`, `leg-curl` | Excéntrico con peso corporal frente a máquina con carga externa. |
| `plank`, `side-plank` | Planos de resistencia distintos. |
| `ab-wheel-rollout`, `standing-ab-wheel-rollout` | Palanca y demanda de antiextensión distintas. |
| `db-squat`, `goblet-squat` | Mancuernas a los lados frente a carga frontal. |
| `bulgarian-split-squat`, `barbell-bulgarian-split-squat` | Mancuernas frente a barra: estabilización distinta. |
| `incline-db-curl`, `dumbbell-curl` | La posición inclinada modifica la longitud del bíceps al inicio. |
| `overhead-tricep-extension`, `tricep-pushdown` | Brazo sobre la cabeza frente al costado: longitud de la cabeza larga distinta. |

## 7. Variantes próximas que pueden compartir contexto científico

Dentro de cada familia, los ejercicios con rol `reference` y `variant` comparten contexto científico **potencial**; esa posibilidad solo se acepta cuando una ficha demuestre que las condiciones del estudio coinciden con las de la variante (ver aplicabilidad en [00](00-ALCANCE-Y-METODOLOGIA.md)). Los ejercicios con rol `independent` se investigan por separado.

## 8. Dos dimensiones distintas

La taxonomía de **familias de ejercicios** (este documento) y la taxonomía **anatómica** ([15-TAXONOMIA-ANATOMICA.md](15-TAXONOMIA-ANATOMICA.md)) son independientes: una clasifica ejercicios, la otra estructuras musculares. Las etiquetas secundarias de [02-ASIGNACION-DE-FAMILIAS.csv](02-ASIGNACION-DE-FAMILIAS.csv) describen rasgos del ejercicio (patrón, equipo, mecánica, unilateralidad) y **nunca** son familias principales; la familia alternativa de un caso ambiguo está en su columna propia.

## 9. Limitaciones de esta clasificación

- La clasificación usa los datos del seed y su descripción; el seed no tiene campos de agarre, ancho de postura, inclinación exacta, amplitud ni tempo (ver [11](11-AUDITORIA-INICIAL-DEL-CATALOGO.md)). Las diferencias de técnica proceden de los nombres y de las instrucciones en texto libre.
- Los cuatro rasgos que se tienen en cuenta (acción, resistencia, posición, unilateralidad) pueden entrar en conflicto; en esos casos prevalece la acción articular, y el caso se registra como ambiguo.
- Una familia con un solo ejercicio (F25, F36 a F39) no permite comparar variantes.
- No se ha comprobado con revisión independiente.
