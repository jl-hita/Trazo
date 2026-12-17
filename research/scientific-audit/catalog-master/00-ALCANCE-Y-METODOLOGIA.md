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

## 5. Estados de evidencia (por relación ejercicio-músculo)

| Código | Estado | Uso |
|---|---|---|
| `not_evaluated` | No evaluada | Estado inicial: la relación aún no se ha investigado |
| `direct_limited` | Evidencia directa limitada | Estudios de la variante (nivel 1) o próximos (nivel 2) pero escasos, pequeños o con limitaciones importantes |
| `direct_consistent` | Evidencia directa consistente | Varios estudios independientes sobre la variante o muy próximos y coherentes |
| `indirect` | Evidencia indirecta | Solo estudios de variantes de nivel 3 o de contexto |
| `contradictory` | Evidencia contradictoria | Estudios de calidad comparable con resultados incompatibles |
| `insufficient` | Evidencia insuficiente | Se buscó y no hay estudios que permitan concluir. **No implica ausencia de participación** |
| `not_pertinent` | No pertinente | Solo con justificación documentada tras examinar la relación |

La **confianza** de la conclusión (`very_low`, `low`, `moderate`, `high`) es un campo **independiente** del estado de evidencia. No se asigna confianza alta por el mero número de publicaciones: varias publicaciones de una misma cohorte, método o grupo cuentan como una sola línea de evidencia (`cohort_group_id`).

## 6. Dos matrices distintas

- **[03-MATRIZ-RELACIONES-MUSCULARES.csv](03-MATRIZ-RELACIONES-MUSCULARES.csv):** una fila por relación ejercicio-músculo **declarada por el seed**. Los coeficientes actuales figuran como valores del modelo, no como evidencia. Las relaciones nuevas que aparezcan durante la investigación se añaden aquí con `relation_origin = new_candidate` y se enlazan con su fila de cribado.
- **[04-MATRIZ-CRIBADO-MUSCULAR.csv](04-MATRIZ-CRIBADO-MUSCULAR.csv):** una fila por cada combinación de los ejercicios con los 20 grupos del modelo vigente. **No afirma que todas sean relaciones reales.** Sirve para que la investigación no se limite a los músculos ya declarados.

Estado inicial del cribado: `declared_pending_review` si la relación existe en el seed y `not_screened` si no. Una combinación no cribada no se marca como no pertinente: para ello debe examinarse, y su justificación se registra en `rationale`. Una combinación cribada y considerada relevante pasa a `screened_relevant` y se vincula con una fila nueva de la matriz 03.

Limitación estructural: el cribado usa los 20 grupos actuales. Un músculo que no pertenezca a ninguno (por ejemplo, un músculo concreto que el modelo agrupa con otros) se registra en `notes` como hallazgo; no se inventan grupos nuevos aquí.

## 7. Procedimiento de búsqueda bibliográfica

1. **Bases:** PubMed, Europe PMC, OpenAlex; Crossref para verificar la referencia (DOI, título, autores, año).
2. **Cadenas:** se registran literalmente, con la fecha, la base, los límites aplicados, la paginación recorrida y el número de resultados. Ninguna cadena se reutiliza sin registrar su ejecución.
3. **Criterios de inclusión y exclusión** definidos antes de cribar y registrados con el motivo de cada exclusión relevante.
4. **Búsqueda de referencias** (hacia atrás) de los estudios relevantes y **de citas posteriores** (hacia delante) cuando la base lo permita.
5. **Cohortes:** se comprueba si varias publicaciones proceden de la misma cohorte y se les asigna el mismo `cohort_group_id`.
6. **Nivel de lectura** (`reading_level`): `full_text` (leído el texto completo), `partial_text`, `abstract` o `metadata`. Una referencia de la que solo se consultaron título o metadatos **no se considera leída**.
7. **Acceso:** se respeta la licencia y el acceso de cada fuente. No se evitan restricciones de acceso. Solo se redistribuye texto con licencia que lo permita; en el resto se guarda la referencia, el identificador y el estado de acceso.
8. **Verificación** (`verification_status`): cada DOI y PMID se comprueba antes de darlo por válido.
9. **Exhaustividad:** una búsqueda se describe como exhaustiva solo si se puede demostrar; en otro caso se describe como «sistemática pero no exhaustiva» y se enumeran sus límites.

## 8. Calidad de los estudios

Se valora cada estudio con la lista de cotejo del protocolo vigente (diseño, muestra, población, control de variables, medidas, estadística, comparaciones múltiples, conflictos de interés, aplicabilidad). Los resultados significativos se contrastan con sus intervalos de confianza y el número de comparaciones.

## 9. Flujo de trabajo por familia

1. Preparar el inventario de la familia y su criterio de agrupación.
2. Cribar los 20 grupos para cada ejercicio de la familia.
3. Buscar y cribar bibliografía; registrar las cadenas.
4. Leer y cotejar los estudios; registrar fuentes en [05-REGISTRO-FUENTES.csv](05-REGISTRO-FUENTES.csv).
5. Completar las filas de la matriz 03 y las fichas ([06](06-PLANTILLA-FICHA-EJERCICIO.md)) y el informe de familia ([07](07-PLANTILLA-INFORME-FAMILIA.md)).
6. Revisión crítica independiente (por una persona distinta de quien investigó) y registro de las correcciones en [08](08-REGISTRO-DECISIONES-Y-CAMBIOS.md).
7. Solo entonces la familia puede pasar a `critical_review_completed` y, tras decisión expresa, a `closed`.

## 10. Datos y validación

Los valores permitidos de cada campo están en [12-DICCIONARIO-DE-DATOS.json](12-DICCIONARIO-DE-DATOS.json). El script [validate_dossier.py](validate_dossier.py) comprueba la coherencia del expediente con el seed. El panel [09-PANEL-DE-COBERTURA.md](09-PANEL-DE-COBERTURA.md) se regenera desde los CSV; los porcentajes de cobertura no se usan como indicador de calidad científica.

## 11. Fuera de alcance de esta metodología

La revisión del campo `selectionPriority` (incluida su posible diferenciación entre hipertrofia y fuerza) es una fase posterior e independiente. No se desarrolla aquí.
