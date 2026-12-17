# 00 · Alcance y metodología

> **Estado:** metodología común v1.0 del expediente maestro. Es un marco de trabajo **no validado por una revisión independiente**. Describe cómo se investigará; **no contiene resultados científicos**.

## 1. Propósito y alcance

Investigar de forma sistemática, trazable y reproducible las contribuciones musculares de los ejercicios del catálogo de TRAZO, sin modificar el producto. El expediente es documentación de investigación aislada: no es documentación oficial del producto, no modifica coeficientes, funciones musculares, prioridades ni rangos de repeticiones, y no autoriza ningún cambio de código.

Alcance del inventario: los ejercicios del seed vigente (ver [11-AUDITORIA-INICIAL-DEL-CATALOGO.md](11-AUDITORIA-INICIAL-DEL-CATALOGO.md) para el snapshot exacto). La investigación de F23 (tres ejercicios) es provisional y sigue en revisión crítica; el resto no se ha investigado.

## 2. Principios

1. **El `exercise_id` del seed es la clave estable.** Nunca se identifica un ejercicio por su nombre traducido.
2. **Datos observados e interpretaciones se registran por separado.** Una ficha distingue lo que dice cada estudio de lo que se concluye.
3. **Los coeficientes del modelo vigente no son evidencia.** Son convenciones de conteo que hay que investigar, no justificar.
4. **La ausencia de estudios localizados no significa ausencia de participación muscular.** Se registra como evidencia insuficiente, nunca como no pertinencia.
5. **Ninguna búsqueda se declara exhaustiva** salvo que lo sea y esté demostrado.
6. **No se inventan referencias, DOI ni PMID.** Todo identificador se verifica contra la base bibliográfica antes de registrarlo.
7. **Las conclusiones son provisionales** hasta una revisión crítica independiente completada y registrada.
8. **No se asigna ningún coeficiente** en el expediente. La conversión de conclusiones en valores del modelo es una fase posterior, separada y con decisión propia.

## 3. Categorías de evidencia: no se mezclan

| Código | Categoría | Qué mide | Qué NO permite concluir |
|---|---|---|---|
| `hypertrophy` | A. Hipertrofia longitudinal | Cambios de tamaño muscular (grosor, área transversal, volumen) tras un periodo de entrenamiento | Que otro ejercicio o variante produzca el mismo cambio |
| `emg` | B. EMG | Actividad eléctrica aguda | Hipertrofia, fuerza ejercida ni volumen efectivo |
| `biomechanics` | C. Biomecánica | Fuerzas musculares estimadas, momentos articulares, brazos de momento, modelos | Crecimiento muscular; los modelos dependen de supuestos |
| `kinematics_kinetics` | D. Cinemática y cinética | Posiciones, desplazamientos, velocidades, fuerzas externas y momentos | Qué músculo produce el movimiento |
| `strength_performance` | E. Fuerza y rendimiento | Adaptaciones longitudinales y transferencia a levantamientos concretos | Cambios morfológicos |
| `anatomy_physiology` | F. Anatomía y fisiología | Contexto funcional que ayuda a interpretar | Prueba directa sobre el ejercicio |

### Reglas de interpretación

- Una EMG elevada **no** es prueba de mayor hipertrofia.
- Una fuerza muscular modelada **no** es prueba de crecimiento.
- Un resultado agudo **no** autoriza a deducir un coeficiente de volumen.
- Para EMG se registra siempre: músculo y región medidos, tipo de electrodos, método de normalización, fase del movimiento, intensidad y carga, población y limitaciones de interpretación (diafonía, tejido adiposo, regiones no registradas).
- Para biomecánica se registra: modelo y software, supuestos (cinemática, parámetros musculares), variables de salida, validación y si las fuerzas son valores absolutos o relativos al peso corporal.
- Un músculo medido solo en una región no representa al músculo completo.

## 4. Aplicabilidad a la variante

Cada vez que un estudio se usa para una relación, se declara su nivel de aplicabilidad (`variant_applicability`):

| Nivel | Código | Significado |
|---|---|---|
| 1 | `exact` | El estudio evalúa exactamente la variante del catálogo (mismo equipo, técnica, amplitud y carga relevante) |
| 2 | `close` | Variante similar con diferencias descritas y justificadas |
| 3 | `contextual` | Mismo patrón general, con diferencias relevantes (posición, equipo, unilateralidad, amplitud) |
| 4 | `anatomical_theoretical` | Información de contexto anatómico o teórico, no evidencia específica |

**La extrapolación se declara siempre**: qué se traslada, de qué estudio a qué ejercicio, y qué diferencias podrían invalidarla. Compartir nombre, equipo o patrón de movimiento no basta para equiparar dos ejercicios.

## 5. Estados de evidencia (por relación y por dominio)

El estado se registra **por dominio de evidencia** (sección 3). Una relación puede estar `direct_limited` en EMG e `insufficient` en hipertrofia; no se fuerza un único estado.

| Código | Estado | Uso |
|---|---|---|
| `not_evaluated` | No evaluada | Estado inicial: la relación aún no se ha investigado |
| `direct_limited` | Evidencia directa limitada | Estudios de la variante (nivel 1) o próximos (nivel 2) pero escasos, pequeños o con limitaciones importantes |
| `direct_consistent` | Evidencia directa consistente | Varios estudios independientes sobre la variante o muy próximos y coherentes |
| `indirect` | Evidencia indirecta | Solo estudios de variantes de nivel 3 o de contexto |
| `contradictory` | Evidencia contradictoria | Estudios de calidad comparable con resultados incompatibles |
| `insufficient` | Evidencia insuficiente | Se buscó y no hay estudios que permitan concluir. **No implica ausencia de participación** |
| `not_pertinent` | No pertinente | Solo con justificación documentada tras examinar la relación |

La tabla de estados se aplica a cada dominio.

La **confianza** de la conclusión (`very_low`, `low`, `moderate`, `high`) es un campo **independiente** del estado de evidencia. No se asigna confianza alta por el mero número de publicaciones: varias publicaciones de una misma cohorte, método o grupo cuentan como una sola línea de evidencia (`cohort_group_id`).

## 6. Granularidad anatómica

Los 20 grupos del motor de TRAZO **no son el universo anatómico de la investigación**: son parámetros del producto que agregan estructuras distintas. La investigación registra la evidencia en una taxonomía anatómica propia ([13-TAXONOMIA-ANATOMICA.csv](13-TAXONOMIA-ANATOMICA.csv), descrita en [15](15-TAXONOMIA-ANATOMICA.md)), independiente del producto y de la taxonomía de familias de ejercicios.

Reglas:

1. **Se registra al nivel anatómico que el estudio informa, ni más ni menos.** Un estudio que informa «isquiotibiales» se registra en la agrupación `AN-HAMS`; no se reparte entre bíceps femoral, semitendinoso y semimembranoso. Un estudio que informa «bíceps femoral» sin especificar la cabeza se registra en `AN-BF`, no en `AN-BF-LH` ni en `AN-BF-SH`.
2. **Un resultado de una agrupación no es evidencia de sus componentes**, ni un resultado de un músculo lo es de sus cabezas o porciones. La inversa tampoco: un resultado de una cabeza no se generaliza al músculo completo.
3. **Cada fuente registra su resolución anatómica** (`reported_structures` y `anatomical_resolution_note` en [05](05-REGISTRO-FUENTES.csv)): qué estructuras midió, con qué electrodos o modelo, y qué quedó sin separar.
4. **Las subdivisiones propuestas no se asumen funcionalmente independientes.** Existen para poder registrar resultados que las separan, no porque la biomecánica las distinga.
5. **No se inventan subdivisiones.** Si la literatura de un ejercicio separa una estructura que la taxonomía no contiene, se añade como hallazgo, con su referencia, y se anota en [08](08-REGISTRO-DECISIONES-Y-CAMBIOS.md).
6. **La correspondencia con los grupos del motor** ([14](14-CORRESPONDENCIA-ANATOMIA-MOTOR.csv)) es solo de investigación y no autoriza cambios en la taxonomía del producto. `exact` significa equivalencia de denominación con el término anatómico estándar; como el seed y el motor no documentan la composición de sus grupos, ninguna correspondencia está validada y las que dependen de una definición de producto desconocida son `pending_review`.
7. **Estructura anatómica y región de medición no son lo mismo.** Cada entrada de la taxonomía declara su naturaleza (`subdivision_nature`) y su base (`justification_level`): músculo y cabeza (denominación anatómica), porción reconocida, subdivisión discutida, región de medición (definida por dónde se coloca el electrodo o por el nivel vertebral, no estructura anatómica), agrupación con denominación establecida, agrupación de registro de este expediente y contenedor. Una diferencia de EMG entre zonas **no se interpreta** como prueba de una subdivisión anatómica, y la ausencia de referencia específica no se interpreta como inexistencia de la estructura. Las subdivisiones discutidas y las regiones de medición se documentan una a una en [18-SUBDIVISIONES-DISCUTIDAS.csv](18-SUBDIVISIONES-DISCUTIDAS.csv).
8. **Referencias anatómicas.** Se distinguen nomenclatura reconocida, descripción anatómica respaldada, interpretación funcional y subdivisión discutida. Las obras generales de nomenclatura no demuestran por sí solas una subdivisión. Las referencias específicas registradas y verificadas bibliográficamente están en [17-REFERENCIAS-ANATOMICAS.csv](17-REFERENCIAS-ANATOMICAS.csv) con su nivel de verificación (`abstract_read`: resumen consultado; `metadata_only`: solo metadatos) y su tipo (no todas son estudios anatómicos: algunas son de EMG). Ninguna se ha leído a texto completo. No se cita ninguna que no se haya podido identificar.

## 7. Matrices

| Matriz | Qué contiene | Qué no afirma |
|---|---|---|
| [03-MATRIZ-RELACIONES-MUSCULARES.csv](03-MATRIZ-RELACIONES-MUSCULARES.csv) | Relaciones ejercicio-estructura-grupo del motor: las **463 declaradas por el seed** más las que se identifiquen (`new_identification`) | Los valores `seed_contribution` son parámetros del motor, no evidencia ni coeficientes propuestos |
| [04-MATRIZ-CRIBADO-MUSCULAR.csv](04-MATRIZ-CRIBADO-MUSCULAR.csv) | Cribado de los ejercicios × **20 grupos del motor** (3.060 combinaciones) | Que cada combinación sea una relación real |
| [04-MATRIZ-CRIBADO-ANATOMICO.csv](04-MATRIZ-CRIBADO-ANATOMICO.csv) | Cribado de los ejercicios × estructuras anatómicas cribables | Que cada combinación sea una relación real |

El cribado de los grupos del motor se conserva por continuidad. El cribado anatómico es el que debe guiar la investigación.

**Cuatro conceptos que no se mezclan.**

1. **Relaciones declaradas por el seed:** 463, a nivel de grupo del motor.
2. **Combinaciones generadas por candidatas de anclaje:** cada relación declarada marca para revisión las estructuras que son *candidatas de anclaje* de su grupo ([14](14-CORRESPONDENCIA-ANATOMIA-MOTOR.csv), `is_anchor_candidate`), con el estado `seed_anchor_candidate_pending_review`. Un grupo puede tener varias candidatas (por ejemplo, `UpperBack` con trapecio y romboides, o `Abductors` con glúteo medio, glúteo menor y tensor de la fascia lata), de modo que 463 relaciones generan más combinaciones que relaciones. El anclaje solo permite localizar una relación declarada que necesita revisión: **no demuestra** que todas las candidatas participen en el ejercicio, no es una relación anatómica confirmada y no permite inferir la contribución de ninguna estructura individual. Las subdivisiones de una candidata y el resto de combinaciones quedan `not_screened`. Con los datos actuales: 463 relaciones + 59 combinaciones adicionales = 522 (`UpperBack`, 53 relaciones con 2 candidatas, +53; `Abductors`, 3 relaciones con 3 candidatas, +6); las 56 relaciones de esos dos grupos son un número de relaciones y las 59 adicionales, un número de combinaciones. La tabla completa y sus fórmulas están en [09](09-PANEL-DE-COBERTURA.md).
3. **Relaciones anatómicas identificadas mediante investigación:** `identified_pending_review` o `screened_relevant`, siempre con una relación nueva (`new_identification`) en la matriz 03.
4. **Relaciones científicamente revisadas:** las de la matriz 03 con `review_status` igual a `critically_reviewed` o `closed`.

Cuando un grupo tiene una sola candidata y su correspondencia es `exact`, la matriz 03 rellena `anatomical_structure_id`; en los demás casos queda vacío (`engine_group_only`) y las candidatas se listan en `anchor_candidate_structure_ids`. Una combinación no se marca `screened_not_relevant` sin justificación escrita.

**No se confunden** relación anatómica, función biomecánica, actividad EMG, fuerza muscular estimada, hipertrofia y coeficiente del motor. Cada dominio de evidencia tiene su propia columna de estado en la matriz 03 (`status_hypertrophy`, `status_emg`, `status_biomechanics`, `status_kinematics_kinetics`, `status_strength_performance`, `status_anatomy_context`) y la conclusión global (`global_provisional_status`) es una síntesis provisional que no sustituye a los estados por dominio. Una relación puede tener varios estudios de distinto tipo.

## 8. Procedimiento de búsqueda bibliográfica

1. **Bases:** PubMed, Europe PMC, OpenAlex; Crossref para verificar la referencia (DOI, título, autores, año).
2. **Cadenas:** se registran literalmente, con la fecha, la base, los límites aplicados, la paginación recorrida y el número de resultados. Ninguna cadena se reutiliza sin registrar su ejecución.
3. **Criterios de inclusión y exclusión** definidos antes de cribar y registrados con el motivo de cada exclusión relevante.
4. **Búsqueda de referencias** (hacia atrás) de los estudios relevantes y **de citas posteriores** (hacia delante) cuando la base lo permita.
5. **Cohortes:** se comprueba si varias publicaciones proceden de la misma cohorte y se les asigna el mismo `cohort_group_id`; las publicaciones de una misma cohorte cuentan como una línea de evidencia para evitar el doble conteo.
6. **Nivel de lectura** (`reading_level`): `full_text` (leído el texto completo), `partial_text`, `abstract` o `metadata`. Una referencia de la que solo se consultaron título o metadatos **no se considera leída**.
7. **Acceso:** se respeta la licencia y el acceso de cada fuente. No se evitan restricciones de acceso. Solo se redistribuye texto con licencia que lo permita; en el resto se guarda la referencia, el identificador y el estado de acceso.
8. **Verificación** (`verification_status`): cada DOI y PMID se comprueba antes de darlo por válido.
9. **Exhaustividad:** una búsqueda se describe como exhaustiva solo si se puede demostrar; en otro caso se describe como «sistemática pero no exhaustiva» y se enumeran sus límites.

## 9. Calidad de los estudios

Se valora cada estudio con la lista de cotejo del protocolo vigente (diseño, muestra, población, control de variables, medidas, estadística, comparaciones múltiples, conflictos de interés, aplicabilidad). Los resultados significativos se contrastan con sus intervalos de confianza y el número de comparaciones.

## 10. Flujo de trabajo por familia

1. Preparar el inventario de la familia y su criterio de agrupación.
2. Cribar las estructuras anatómicas (y, por continuidad, los 20 grupos del motor) para cada ejercicio de la familia.
3. Buscar y cribar bibliografía; registrar las cadenas.
4. Leer y cotejar los estudios; registrar fuentes en [05-REGISTRO-FUENTES.csv](05-REGISTRO-FUENTES.csv).
5. Completar las filas de la matriz 03 y las fichas ([06](06-PLANTILLA-FICHA-EJERCICIO.md)) y el informe de familia ([07](07-PLANTILLA-INFORME-FAMILIA.md)).
6. Revisión crítica independiente (por una persona distinta de quien investigó) y registro de las correcciones en [08](08-REGISTRO-DECISIONES-Y-CAMBIOS.md).
7. Solo entonces la familia puede pasar a `critical_review_completed` y, tras decisión expresa, a `closed`.

## 11. Datos y validación

Los valores permitidos de cada campo están en [12-DICCIONARIO-DE-DATOS.json](12-DICCIONARIO-DE-DATOS.json). El diccionario describe la taxonomía anatómica, su correspondencia con el motor, el cribado anatómico, las relaciones, los estados de evidencia y de revisión y la aplicabilidad de las variantes. El script [validate_dossier.py](validate_dossier.py) comprueba la coherencia del expediente con el seed. El panel [09-PANEL-DE-COBERTURA.md](09-PANEL-DE-COBERTURA.md) se regenera desde los CSV; los porcentajes de cobertura no se usan como indicador de calidad científica.

## 12. Fuera de alcance de esta metodología

La revisión del campo `selectionPriority` (incluida su posible diferenciación entre hipertrofia y fuerza) es una fase posterior e independiente. No se desarrolla aquí.
