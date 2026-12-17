# 03 · Auditoría del motor: cómo se usan hoy las contribuciones musculares

Fecha: 2026-12-17. Solo lectura sobre `main` (`ef38543`, motor `0.42.0`, `TrainingProgramGenerator.cs:31`). Rutas relativas a `src/` salvo indicación. Nada se ejecutó ni se modificó; las afirmaciones salen de leer el código y las pruebas, no de ejecutar el motor.

## 1. Qué significa hoy un coeficiente (hecho)

`docs/exercise-muscle-contributions.md` (líneas 8-30): «`muscleContributions` says how much **one working set** counts toward the **weekly effective volume** of each muscle the exercise lists. They are counting conventions. They are **not** percentages of activation, EMG amplitude or growth». Valores usados: **1** (serie directa), **0,5** (serie indirecta), **0** (lista el músculo pero no cuenta). `0,25` y `0,75` los admite el validador pero **no los usa ningún ejercicio**.

Contraste con el seed (`Trazo.Infrastructure/Seeds/exercise-catalog.json`, 153 ejercicios, todos con coeficientes y `metadataReviewed: true`): 205 valores 1, 69 valores 0,5 y 189 valores 0. Ningún 0,25 ni 0,75.

El motor ya tiene **dos capas** y conviene no mezclarlas:

| Capa | Dónde | Qué responde | Suma volumen |
|---|---|---|---|
| Recuento por grupo (`muscleContributions`) | `Trazo.Training/Engine/TrainingPrescription.cs:224-276` (`TrainingStimulus`) | cuánto cuenta una serie para el volumen semanal de cada uno de los 20 grupos | **Sí** |
| Funciones (`muscleFunctions`) | `TrainingMuscleFunctions.cs:48,75` | si el plan cubre una parte de un grupo (deltoides anterior/lateral/posterior, extensión de cadera del glúteo, abducción, isquios por cadera o rodilla) con rol `Direct` o `Partial` | **No**: «never a second volume» |

## 2. Dónde está cada cosa

| Elemento | Archivo y símbolo |
|---|---|
| 20 grupos musculares | `TrainingPrescription.cs:69` `enum TrainingMuscleGroup` |
| Modelo del catálogo | `Trazo.Domain/Training/ExerciseCatalogItem.cs`: `PrimaryMuscles`, `SecondaryMuscles`, `EffectiveSecondaryMuscles`, `MuscleContributions`, `MuscleFunctions`, `Emphasis` |
| Datos | `Trazo.Infrastructure/Seeds/exercise-catalog.json`; documentados en `docs/exercise-muscle-contributions.md` (tabla fila a fila) |
| Siembra y exportación | `Seeding/ExerciseCatalogSeeder.cs`, `ExerciseSeed.cs`, `ExerciseCatalogArtifactExporter.cs`, `ExerciseLibraryImportService.cs`, `ExerciseSeedReportService.cs` |
| Validación | `Trazo.Application/Catalog/ExerciseMetadataValidator.cs:117-123` (los coeficientes mandan sobre qué secundarios cuentan), `:190-216` (cada valor debe estar en `TrainingStimulus.Scale`) |
| Del catálogo al candidato | `Trazo.Application/Planning/ExerciseCandidateMapper.cs:56,60` |
| Resolución del coeficiente | `TrainingPrescription.cs:236-249` `TrainingStimulus.Of` |
| API pública | `Trazo.Api/Endpoints/ExerciseCatalogEndpoints.cs:113,323,393` (se expone `MuscleContributions`) |
| Android y panel de administración | **No** leen `muscleContributions` ni `muscleFunctions` (búsqueda sin resultados en `Trazo.Android/**/*.kt` y en `admin/`) |

## 3. Cómo se resuelve un coeficiente (flujo real)

`TrainingStimulus.Of` (`TrainingPrescription.cs:236-249`):

1. Recorre **solo** los músculos primarios y los secundarios efectivos del ejercicio.
2. Para cada uno toma el valor declarado en `MuscleContributions`; si falta, 1 para primarios y 0,5 para secundarios efectivos.
3. Descarta los ≤ 0 y recorta a 1 (`Math.Min(Direct, value)`).

Consecuencias:

- Un coeficiente declarado **no puede añadir** un músculo que no figure como primario o secundario efectivo. El seed lo cumple: 0 casos con contribución > 0 fuera de esas listas.
- Un primario con valor 0 desaparece del recuento: ocurre en `rowing-machine` (`Lats` y `Quadriceps` con 0, aunque figuran primarios). Es una incoherencia menor del seed.
- Un ejercicio sin coeficientes (personalizado o importado) cuenta 1/0,5 por defecto (`docs/exercise-muscle-contributions.md:21-23`; prueba `MuscleParticipationTests.WithoutStatedCoefficientsTheCatalogDerivesThem`).

## 4. Dónde se consumen los coeficientes

| Uso | Dónde | Efecto |
|---|---|---|
| Series efectivas por músculo | `TrainingPrescription.cs:268-276` `Volume`; `TrainingProgramQualityAnalyzer.cs:173,186` | suma `series × coeficiente` |
| Reparto de series hacia el objetivo semanal | `TrainingProgramVolumeAllocator.cs:325-350` `DeficitScore`; `:353-370` `IsAtCeiling`; techo `AbsoluteWeeklySetCeiling = 20` (`:22`) | elige qué ejercicio sube cada serie según el déficit **ponderado por el coeficiente**; los secundarios están sometidos al mismo techo |
| Dosis máxima por sesión | `TrainingProgramVolumeAllocator.cs:250,253` (`MaximumSessionSetsPerMuscle = 12`); `TrainingProgramGenerator.cs:720`; `TrainingProgramGenerator.NeedSlots.cs:92-97` | limita las series efectivas de un músculo en una sesión |
| Hueco de volumen al añadir accesorios | `TrainingProgramGenerator.cs:1785-1810` `AccessoryDeficitScore` | pondera el déficit por coeficiente e «importancia» fija (glúteos 0,3; grupos grandes 1; resto 0,6) |
| Bisagra que cuenta para isquios | `TrainingProgramGenerator.cs:99` (≥ 1) y `:222` (≥ 0,5 = `TrainingStimulus.Indirect`) | **umbrales de coeficiente como regla de selección**: un peso muerto cuenta como bisagra de isquios por su 0,5 |
| Cuádriceps «perdido» al preferir bisagra directa | `TrainingProgramGenerator.cs:139,385` | lee `Quadriceps > 0` |
| Glúteo solo | `TrainingProgramGenerator.cs:1732` | «todos los coeficientes > 0 son de `Glutes`» |
| Puntuación de selección en fuerza | `TrainingExerciseSelection.cs:126` | `+ min(4, 2·(n.º de músculos con coeficiente − 1))` |
| Sustituciones | `TrainingExerciseAlternativeFinder.cs:78-92` `Kept` | cuánto del trabajo por músculo conserva la alternativa; pierde funciones directas (`LostFunctions`) |
| Superseries | `TrainingSupersetPairing.cs:48-49` | descarta pares con músculos indirectos solapados |
| Equilibrio entre sesiones | `TrainingProgramBalancer.cs:37,47` | no empuja un músculo secundario por encima de su techo |
| Técnicas | `TechniquePlanner.cs:148` | idem |
| Aprendizaje entre bloques | `Longitudinal/MuscleWeekObserver.cs:98`, `VolumeDelivery.cs:37`, `PriorityDelivery.cs:52` | mide y comprueba el volumen efectivo con los coeficientes |
| Ajuste de tiempo de sesión | `SessionTimeFit.cs:63,84` | idem |
| Cobertura de funciones | `TrainingMuscleFunctions.cs:75-119` `Cover` | cuenta series `Direct` y `Partial` por función, sin sumarlas al grupo; las series de un grupo con funciones que un ejercicio no declara se cuentan como «no evaluadas» |
| Estadísticas y dosis | `LoadMetrics.cs:48,58`; `RecoveryAdvisor.cs:90,155`; `ProgressCalculator.cs:43,102`; `TrainingPlanService.Statistics.cs:20-76` | dosis planificada y realizada por músculo |

Las prioridades del usuario (`TrainingMusclePriorityPlanner.cs`) actúan sobre los **objetivos por grupo** (Grow/Emphasize/Maintain), no sobre coeficientes; pero el efecto real de un objetivo depende de qué ejercicios lo cubren y con qué coeficiente.

## 5. Supuestos implícitos que el código da por hechos

1. **Las 20 categorías son suficientes** para repartir volumen. `Deltoids` es una categoría; la distinción anterior/lateral/posterior vive solo en funciones.
2. **Los presses y remos cuentan 0 para `Deltoids` a propósito** (`docs/exercise-muscle-contributions.md`, «Known weak points» 2 y `TrainingMuscleFunctions.cs:46-47`): el deltoides anterior de un press se registra como función `Partial`, no como series.
3. **Un coeficiente es una propiedad del ejercicio**, independiente del usuario, la carga, el rango o la técnica.
4. **0,5 es «la mitad»**: se apoya en que el recuento fraccional (Pelland 2026) ajustó mejor que contar entero o no contar, no en un coeficiente estimado (`docs/exercise-muscle-contributions.md`, tabla de evidencia).
5. **Los umbrales 0,5 y 1 son reglas de selección** (bisagra, glúteo solo): subir o bajar un coeficiente cambia qué ejercicio entra en un hueco, no solo cuántas series se cuentan.
6. **Las series de aproximación no cuentan** (documentado).

## 6. Comportamiento con planes ya existentes (hecho con matiz)

- Cada prescripción **guarda los coeficientes con los que se generó** (`TrainingPrescription.cs:57-61`: «as the catalog said when the exercise was prescribed»); las anteriores a los coeficientes cuentan 1/0,5 por defecto.
- La **dosis planificada** (`TrainingPlanService.Statistics.cs:45-47`) usa esa copia guardada.
- La **dosis realizada** (`TrainingPlanService.Statistics.cs:64-76`, resumen por bloques) lee el **catálogo actual**. Si se cambia un coeficiente, los bloques ya hechos pasarían a contarse con el valor nuevo y el contraste planificado/realizado de planes antiguos mezclaría dos versiones. **Es el único punto en que un cambio de coeficientes alteraría resultados históricos.** (Matiz: no se ha ejecutado; se deduce de la lectura.)
- Las adaptaciones (`TrainingAdaptationPrescriptionAdjuster.cs:192-196`) reescriben `muscleContributions` de la prescripción al sustituir un ejercicio.

## 7. Pruebas que fijan el comportamiento

| Prueba | Qué fija |
|---|---|
| `ExerciseSeedAuditTests.TheDocumentedContributionsAndRangesAreTheOnesOfTheSeed` | La tabla de `docs/exercise-muscle-contributions.md` coincide con el seed (un cambio exige el mismo cambio en ambos) |
| `ExerciseSeedAuditTests.TheDocumentedFunctionsAreTheOnesOfTheSeed` | Lo mismo para funciones |
| `MuscleParticipationTests.EverySeedExerciseStatesValidContributionsAndRanges` | Cada ejercicio del seed declara coeficientes válidos |
| `MuscleParticipationTests.StatedCoefficientsWin_IncludingAZeroAndAnotherStepOfTheScale` | Un coeficiente declarado gana, incluido 0 y otro escalón de la escala |
| `MuscleParticipationTests.AMultiJointSetCountsWholeForThePrimaryMuscle_HalfForTheSecondary_AndNothingForTheIncidental` | Semántica 1/0,5/0 |
| `MuscleParticipationTests.TheAllocatorBindsSecondaryMusclesToTheirCeiling`, `TheBalancerNeverTakesASecondaryMusclePastItsCeiling`, `TheBalancerOnlyTakesSetsFromASurplus`, `DoseStatisticsSeparateDirectAndIndirectSets` | Techos y estadísticas con coeficientes |
| `MuscleFunctionTests`, `FunctionContinuityTests` | Funciones |
| `EngineBaselineTests` (usa `RealCatalog`) y `Planning/Golden/classical-plans.txt` | Salida del generador; regenerar el golden **exige subir la versión** (`docs/engine-versioning.md`) |
| `ExerciseMetadataValidatorTests`, `AdminExercisesApiTests` | Validación y API de administración |

## 8. Inconsistencias y datos duplicados

1. **`rowing-machine`**: primarios `Lats` y `Quadriceps` con coeficiente 0.
2. **Ejercicios hermanos con coeficientes idénticos sin diferenciar evidencia**: `squat`, `pause-squat`, `leg-press` y `hack-squat` tienen exactamente `Glutes 1, Quadriceps 1, Adductors 0,5`; `bench-press`, `incline-bench-press` y `smith-machine-bench-press` tienen `Chest 1, Triceps 0,5`. Es coherente con un recuento operativo, pero no refleja ninguna diferencia documentada (ni su ausencia).
3. **Tres vías paralelas leen `MuscleContributions`**: motor (`TrainingStimulus`), estadísticas de dosis (`LoadMetrics`, `ProgressCalculator`, `RecoveryAdvisor`) y mapeo de feedback (`TrainingMuscleFeedbackMapper.cs:76,116`). `TrainingMuscleFeedbackMapper` usa `TrainingStimulus.Of`; no leí `LoadMetrics.Coefficients` ni el equivalente de `RecoveryAdvisor` hasta el final, así que **no puedo afirmar que las tres vías coincidan**.
4. **Tabla documentada duplicada del seed**: la tabla de `docs/exercise-muscle-contributions.md` repite el seed y una prueba obliga a mantenerlas iguales.
5. **`effectiveSecondaryMuscles` es derivable** de los coeficientes (en el seed: iguales en los 153 ejercicios) pero se almacena aparte.

## 9. Comparación con el modelo propuesto

Ver el modelo en `02-MODELO-PROPUESTO.md`. Resumen: el modelo **no cambia el recuento ni las 20 categorías**; añade un registro de evidencia separado y, como mucho, una función nueva.

| Área actual | Funcionamiento real | Compatibilidad | Cambio potencial |
|---|---|---|---|
| Coeficiente de recuento 0/0,5/1 | Convención de series efectivas por grupo | **Compatible** (se mantiene) | Ninguno en la escala; revisar valores señalados (§6 del modelo) |
| Escalones 0,25 y 0,75 | Admitidos por el validador, sin uso | Compatible | Mantener admitidos o retirarlos; **no usarlos** |
| 20 grupos del motor | Unidad de objetivos, topes y prioridades | Compatible | Sin cambio |
| Funciones `Direct`/`Partial` | Cobertura sin sumar volumen | **Compatible y es el punto de extensión** | Posible función nueva para el recto femoral (decisión del responsable) |
| `effectiveSecondaryMuscles` | Derivado de coeficientes, almacenado | Compatible | Podría pasar a derivarse; sin urgencia |
| Registro de evidencia por ejercicio y estructura | **No existe** | Nuevo | Campo/almacén separado, no leído por el motor |
| Prescripciones guardadas | Copia de coeficientes por prescripción | Compatible | Ninguna migración si el recuento no cambia |
| Estadísticas realizadas por bloque | Leen el catálogo actual | **Riesgo** si se cambia un coeficiente | Congelar el coeficiente en el registro de series o versionarlo |
| `docs/exercise-muscle-contributions.md` y su prueba | Tabla = seed | Compatible | Añadir columna/anexo de evidencia, sin romper la prueba |
| Umbrales de bisagra y glúteo solo | Dependen de 0,5 y 1 | **Sensible** | Cualquier cambio de valor exige revisar `TrainingProgramGenerator.cs:99,222,1732` y subir versión |
| Android y admin | No leen coeficientes | Compatible | Mostrar evidencia al usuario es una decisión de producto aparte |

## 10. Inventario, dependencias, riesgos y complejidad

**Componentes afectados si se implementa el modelo recomendado** (solo metadatos): catálogo y siembra (5 archivos), validador (`ExerciseMetadataValidator`), exportador, documentación de contribuciones y sus 2 pruebas de auditoría del seed; opcionalmente una función nueva en `TrainingMuscleFunctions` con `ExerciseCatalogVocabulary` y `MuscleFunctionTests`.

**Dependencias funcionales:** el valor 0,5 sostiene reglas de selección (bisagra, glúteo solo); `docs ↔ seed` están atados por una prueba; el golden fija la salida del generador.

**Riesgos técnicos:** (1) estadísticas históricas con catálogo actual; (2) cambio de coeficiente = cambio de salida = versión minor y golden nuevo; (3) cambios de un coeficiente en un ejercicio hermano pueden desplazar la selección (`NeedSlots`); (4) duplicación seed/documento.

**Riesgos de producto:** presentar evidencia en la app puede leerse como precisión; el 76 % de las relaciones no tiene estudio; la cobertura es del 41 % del catálogo.

| Área | Complejidad | Motivo |
|---|---|---|
| Registro de evidencia como metadato | **Baja-media** | almacén nuevo sin consumidores; requiere esquema, validador y documentación |
| Revisión de 2-3 coeficientes en conflicto | **Baja** técnica / **media** de producto | cambia salida: versión minor, golden, docs y seed |
| Función nueva (recto femoral) | **Media** | vocabulario, validación de `Fits`, cobertura, pruebas; sin tocar volumen |
| Congelar coeficientes en estadísticas realizadas | **Media** | afecta lectura de registros históricos |
| Escala ampliada a 0,25/0,75 | **Alta** y no recomendada | retocaría umbrales, selección y todo el golden sin evidencia |
| Granularidad fina (cabezas, regiones) como grupos del motor | **Muy alta** y no recomendada | rehace objetivos, prioridades y topes |

## 11. Secuencia de implementación futura (si se aprueba)

1. **Fase 0 (decisión):** aprobar el modelo y las dos subetiquetas de evidencia; fijar la política de revisión independiente.
2. **Fase 1 (sin riesgo de salida):** almacén de evidencia (solo lectura para el motor), validador y documento; **ninguna versión nueva** (no cambia lo que se genera).
3. **Fase 2 (opcional, decisión de producto):** revisar los coeficientes señalados (p. ej. deltoides anterior en el press de banca; cuádriceps en el peso muerto). Versión minor, golden nuevo, documento y seed a la vez.
4. **Fase 3 (opcional):** función para el recto femoral.
5. **Fase 4 (opcional):** congelar el coeficiente en estadísticas realizadas.
6. **Fuera de secuencia:** mostrar evidencia al usuario; ampliar la escala; subdividir grupos.

## 12. Qué no pude comprobar

No ejecuté el motor ni las pruebas del producto (restricción de esta etapa). No leí cada uso de `Contributions()` hasta su última línea (hay ~40 llamadas; se leyeron los de generación, asignación, selección, sustitución, estadística y aprendizaje). No audité `TrainingMuscleFeedbackMapper` ni `TrainingAdaptationPolicy` más allá de la lectura de coeficientes. Todo lo anterior se afirma como lectura, no como ejecución.
