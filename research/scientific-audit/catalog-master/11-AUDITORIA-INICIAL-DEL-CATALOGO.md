# 11 · Auditoría inicial del catálogo

> Auditoría de solo lectura. **No se ha modificado ningún archivo oficial.** Las discrepancias se registran como hallazgos; su corrección, si procede, corresponde a otra tarea.

## 1. Snapshot exacto de la fuente

| Elemento | Valor |
|---|---|
| Repositorio / rama | `jl-hita/Trazo` · `main` |
| Commit de `main` comprobado | `ef38543bfc9c814f50a581789b029522f266a079` |
| Fecha del commit | 2026-12-15T21:30:09+01:00 |
| Fuente del inventario | `src/Trazo.Infrastructure/Seeds/exercise-catalog.json` |
| SHA-256 (saltos de línea normalizados a LF) | `474f225e51e6df49f7ff382db5ff0cde2b1b0b877b1407249587e569ecc62d85` |
| Tamaño normalizado | 311411 bytes |
| Fecha del análisis | 2026-12-17 |

El commit de referencia conocido coincide con el HEAD real de `main` en el momento del análisis. La versión de cada ejercicio (`version`) se conserva en la columna `seed_version` del inventario.

## 2. Conteos verificados

| Dato | Esperado | Verificado |
|---|---|---|
| Ejercicios | 153 | 153 |
| IDs únicos | 153 | 153 |
| Activos | 152 | 152 |
| Inactivos | 1 (`standing-calf-raise`) | 1 (`standing-calf-raise`) |
| `repdb-free` | 100 | 100 |
| `trazo-curated` | 53 | 53 |
| Grupos musculares usados en el seed | 20 | 20 |
| Relaciones declaradas (primarias + secundarias) | 463 | 463 (207 primarias y 256 secundarias) |
| Entradas de `muscleContributions` | 463 | 463 |
| Funciones musculares distintas | 7 | 7 (declaradas en 94 ejercicios, 111 entradas) |
| Combinaciones de cribado | 3.060 | 3060 (153 × 20) |

Distribución por `movementPattern`: Accessory 57, Cardio 1, Core 14, Hinge 14, HorizontalPull 16, HorizontalPush 14, SingleLeg 7, Squat 11, VerticalPull 8, VerticalPush 11 (total 153), coincide con la distribución conocida.

Valores de contribución usados: 0, 0,5 y 1. Entre las relaciones secundarias, 187 tienen contribución 0 (listadas pero no contadas), 69 tienen 0,5 y 0 tienen 1.

## 3. Seed, código, tests y documentación

| ID | Hallazgo | Fuente | Estado |
|---|---|---|---|
| H-01 | `docs/exercise-catalog-seeding.md` dice que el seed cubre **150** ejercicios (100 `repdb-free` y **50** `trazo-curated`). El seed y el test de integridad indican 153 y 53. | `docs/exercise-catalog-seeding.md` (línea 16); `ExerciseSeedAuditTests.cs` (líneas 31-35) | **Desactualizada**; no se corrige aquí |
| H-02 | El seed, el test `SeedIsACompleteSnapshotOfTheCurrentExerciseLibrary` y el inventario coinciden: 153 ejercicios, 100/53, 1 inactivo (`standing-calf-raise`). | seed; `ExerciseSeedAuditTests.cs` | Coherente |
| H-03 | La tabla «Catalog» de `docs/exercise-muscle-contributions.md` tiene 153 filas, una por ejercicio. El test `TheDocumentedContributionsAndRangesAreTheOnesOfTheSeed` la compara con el seed. | `docs/exercise-muscle-contributions.md`; `ExerciseSeedAuditTests.cs` | Coherente (según el test; la comparación no se ha ejecutado aquí) |
| H-04 | `docs/exercise-catalog-audit.md` (2026-11-23) menciona `ExerciseEquipmentRequirements.Overrides` como segunda fuente de verdad de `requiredEquipment` («gana al seed para 33 ids»). No se ha localizado ninguna referencia a `ExerciseEquipmentRequirements` en `src/`. | `docs/exercise-catalog-audit.md`; búsqueda en `src/` | **No verificado / posiblemente obsoleto**; confirmar antes de usar `requiredEquipment` como dato de investigación |
| H-05 | `docs/exercise-catalog-audit.md` cita «10 `equipment` vs `requiredEquipment` gaps», con casos corregidos. Hoy hay 8 discrepancias de vocabulario (ver apartado 5). | doc; seed | Discrepancia de redacción; sin impacto en la investigación |
| H-06 | La documentación afirma que un músculo primario cuenta siempre 1 salvo en cardio. En el seed, 2 entradas primarias no valen 1: `rowing-machine`/Lats, `rowing-machine`/Quadriceps. | `docs/exercise-muscle-contributions.md`; seed | Coherente con la regla (el ejercicio es `Cardio`) |
| H-07 | `TrainingMuscleGroup` define los mismos 20 grupos que usa el seed; `TrainingMuscleNames` los nombra todos. | `TrainingPrescription.cs`; `TrainingMuscleNames.cs` | Coherente |
| H-08 | `TrainingMuscleFunction` define 7 funciones (3 de deltoides, extensión de cadera del glúteo, abducción de cadera, extensión de cadera de isquiotibiales y flexión de rodilla). Coinciden con las 7 del seed. | `TrainingMuscleFunctions.cs`; seed | Coherente |
| H-09 | `ExerciseSeed.Problems()` valida: IDs únicos, fuentes admitidas, versión ≥ 1, presencia de los campos de planificación, una contribución por cada músculo listado y, mediante `ExerciseMetadataValidator`, los metadatos. La lógica interna de `ExerciseMetadataValidator` no se ha revisado en detalle en esta entrega. | `ExerciseSeed.cs` | Informativo |

Comprobaciones directas sobre el seed: IDs duplicados: 0; músculos fuera de los 20 grupos: 0; relaciones sin entrada en `muscleContributions`: 0; `effectiveSecondaryMuscles` fuera de los secundarios: 0; funciones fuera de las 7 definidas: 0; `metadataReviewed = true` en los 153.

## 4. Campos incompletos o ambiguos

- `equipment` es nulo en 19 ejercicios (todos de peso corporal o sin equipo) y su `requiredEquipment` está vacío.
- `loadMode` solo está declarado en 33 ejercicios; `liftSpecificity` en 14 (4 `Reference` y 10 `Variation`).
- `emphasis` solo se usa en 5 ejercicios (`LateralDeltoid`); `allowedTechniques` está vacío en 76.
- `muscleFunctions` está vacío en 59 ejercicios.
- `effectiveSecondaryMuscles` solo está presente en 65 ejercicios; `effectiveSecondaryMuscles` y el valor 0,5 de `muscleContributions` son dos mecanismos que conviene reconciliar antes de usar el seed como dato (no se ha verificado su relación).
- **El seed no tiene campos para agarre, anchura de postura, inclinación, amplitud, tempo ni posición de la barra.** Esas diferencias solo aparecen en el nombre y en las instrucciones. No permiten identificar la técnica con suficiente precisión para una investigación de variante exacta sin leer el texto.
- `difficulty` y `minimumExperience` son distintos (el propio documento de auditoría lo señala): no se usan como criterio científico.
- `selectionPriority` no es un dato científico y no se utiliza en este expediente.

## 5. Problemas de nomenclatura (identificadores)

- Prefijo `db-` en lugar de `dumbbell-`: 7 ids (`chest-supported-db-row`, `db-bench-press`, `db-fly`, `db-squat`, `incline-db-curl`, `incline-db-press`, `single-arm-db-row`), frente a 11 con `dumbbell-`.
- Abreviaturas poco claras: `ohp`; `squat`, `deadlift` y `shrug` sin la palabra «barbell» aunque son con barra.
- Plurales inconsistentes: `assisted-pull-ups`, `chin-ups`, `incline-push-ups`, `knee-push-ups`, `step-ups` frente a `push-up` y `pull-up`.
- `bicep` y `tricep` en singular en ids (`machine-bicep-curl`, `tricep-pushdown`, `cable-overhead-tricep-extension`, `overhead-tricep-extension`) frente a los grupos `Biceps` y `Triceps`.
- Posible solape de nombres: `standing-calf-raise` (inactivo) y `machine-calf-raise` (equipo `standing_calf_raise_machine`).
- Vocabulario distinto entre `equipment` y `requiredEquipment` (8 casos): `assisted-pull-ups`: `assisted_pullup_machine` / `assisted-pull-up-machine`; `banded-standing-curl`: `loop_band` / `resistance-band`; `hack-squat`: `hack_squat` / `hack-squat-machine`; `horizontal-leg-press`: `leg_press` / `leg-press-machine`; `leg-curl`: `leg_curl` / `leg-curl-machine`; `leg-extension`: `leg_extension` / `leg-extension-machine`; `leg-press`: `leg_press` / `leg-press-machine`; `seated-leg-curl`: `leg_curl` / `leg-curl-machine`.
- **Los ids no se renombran** (son claves estables); estos hallazgos solo afectan a la lectura.

## 6. Variantes que requieren especial cuidado

Véanse [02](02-TAXONOMIA-Y-FAMILIAS.md), apartados 4 a 6. Los casos más sensibles: bisagras de cadera (peso muerto, rumano, buenos días, rack pull, barra hexagonal), prensas (`leg-press` y `horizontal-leg-press`), curl femoral (`leg-curl` y `seated-leg-curl` comparten clave de equipo), abducción de cadera (máquina, tumbado y de pie), Nordic y reverse Nordic curl, fondos y press de agarre cerrado, elevaciones en Y y `face-pull`.

## 7. Posibles duplicidades

Conjuntos de ejercicios con **idénticos** equipo, unilateralidad, patrón, músculos primarios, secundarios y contribuciones en el seed. Que coincidan en esos campos **no** significa que sean el mismo ejercicio; sirve para decidir qué ejercicios necesitan distinguirse en la investigación.

- `ab-wheel-rollout`, `standing-ab-wheel-rollout`
- `bench-press`, `incline-bench-press`, `paused-bench-press`
- `db-bench-press`, `incline-db-press`
- `deadlift`, `deficit-deadlift`
- `dumbbell-curl`, `hammer-curl`
- `dumbbell-front-raise`, `lateral-raise`
- `front-squat`, `pause-squat`, `squat`
- `handstand-push-up`, `pike-push-up`
- `hanging-knee-raise`, `hanging-leg-raise`
- `horizontal-leg-press`, `leg-press`
- `leg-curl`, `seated-leg-curl`
- `machine-calf-raise`, `standing-calf-raise`
- `negative-pull-up`, `pull-up`
- `smith-machine-bench-press`, `smith-machine-incline-bench-press`

Nombres: el test `EveryExerciseNameIsUniqueAndPresentInBothLanguages` impone nombres únicos en español e inglés; no se ha comprobado aquí la ausencia de sinónimos.

## 8. Limitaciones del modelo de 20 grupos musculares

El seed solo puede expresar una participación a nivel de grupo. Las limitaciones siguientes son estructurales. Por ellas, la investigación no usa los 20 grupos como universo anatómico: dispone de una taxonomía anatómica propia ([15](15-TAXONOMIA-ANATOMICA.md)) y conserva el cribado de los 20 grupos solo por continuidad.

| Grupo del modelo | Lo que el grupo no distingue |
|---|---|
| `Chest` | Fibras clavicular y esternocostal |
| `Deltoids` | Tres porciones; las 3 funciones del seed registran solo cobertura sí/no, no volumen |
| `Lats` y `UpperBack` | `UpperBack` agrupa músculos de la región escapular; algunos pueden quedar sin cobertura propia |
| `Quadriceps` | Recto femoral y vastos |
| `Hamstrings` | Bíceps femoral, semitendinoso y semimembranoso; 2 funciones (extensión de cadera y flexión de rodilla) |
| `Glutes` y `Abductors` | Glúteo mayor, medio y menor; `Abductors` cubre solo 3 ejercicios |
| `Calves` | Gastrocnemio y sóleo (la rodilla extendida o flexionada los separa en la práctica, no en el modelo) |
| `Adductors` | Aductor mayor (que también extiende la cadera) y el resto |
| `ErectorSpinae` | Regiones lumbar y torácica; no incluye músculos profundos del tronco |
| `Abdominals`, `Obliques`, `HipFlexors` | No incluyen la musculatura profunda del tronco ni el suelo pélvico |
| `Biceps` | Braquial y braquiorradial (relevantes en el curl martillo) |
| `Triceps` | Tres cabezas |
| `Forearms` | Flexores, extensores y braquiorradial |
| `RotatorCuff` | Cuatro músculos |
| Ausentes del modelo | Cuello, trapecio superior como entidad propia, músculos profundos del tronco, rotadores profundos de la cadera |

## 9. Funciones musculares que no cubren todos los subgrupos

Las 7 funciones cubren solo deltoides (3), glúteos (extensión de cadera), abductores (abducción de cadera) e isquiotibiales (2). No existen funciones para el resto de subgrupos anotados arriba. 59 ejercicios no declaran ninguna función. Las funciones del seed son una pregunta de cobertura sí/no (según el propio código) y **no tienen coeficiente**.

## 10. Riesgos de extrapolación

- Trasladar resultados entre barra y mancuernas, entre ejercicio libre y máquina guiada, entre bilateral y unilateral o entre peso corporal y carga externa.
- Tratar la proximidad de nombre como equivalencia (ver apartado 5).
- Usar resultados de EMG o de modelos como volumen o hipertrofia (ver [00](00-ALCANCE-Y-METODOLOGIA.md)).
- Trasladar resultados de poblaciones entrenadas a principiantes y viceversa.
- Depender de varias publicaciones de una misma cohorte como si fueran independientes.
- Usar el catálogo vigente (coeficientes, funciones, prioridades) como dato de partida de una conclusión.

## 11. Decisiones pendientes que no deben resolverse todavía

- Si ampliar o subdividir los 20 grupos musculares.
- Si ampliar las funciones musculares.
- Cómo convertir conclusiones científicas en coeficientes del modelo (fase posterior, con decisión propia).
- Revisión de `selectionPriority` y su posible diferenciación entre hipertrofia y fuerza (fase posterior e independiente).
- Corrección de la documentación oficial desactualizada (H-01, H-04, H-05).
- Normalización de vocabulario y nomenclatura de ids (los ids no se renombran sin una decisión explícita).
- Cierre documental de F23 y revisión de la correspondencia explícita de sus 23 estructuras con la taxonomía anatómica ([16](16-CORRESPONDENCIA-F23.csv)).
- Revisión independiente de la taxonomía anatómica propuesta y de su correspondencia con el motor.
- Diseño de licencias y redistribución de textos científicos.

## 12. Qué no se ha hecho

No se ha investigado científicamente ningún ejercicio nuevo. No se ha tocado el seed, el motor, la base de datos, Android ni la documentación oficial. No se han ejecutado tests del proyecto.
