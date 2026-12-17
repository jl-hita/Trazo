# 19 · Revisión humana independiente pendiente

> Lista **cerrada y sin duplicados** de las cuestiones que este expediente no puede resolver con código ni con la documentación disponible, separadas en revisión científica y profesional (bloque A) y pendientes técnicos y editoriales internos (bloque B). No se incluyen cuestiones ya cerradas. Ninguna decisión posterior está aprobada: cada una **depende** de la respuesta del profesional.

Las cuestiones cerradas y que por eso no figuran: la discrepancia entre 56 y 59 (son magnitudes distintas, ver [09](09-PANEL-DE-COBERTURA.md)); el recuento de familias con ejercicios `Accessory` (16, ver [02](02-TAXONOMIA-Y-FAMILIAS.md)); y los hallazgos H-02, H-06, H-07 y H-08 de la auditoría inicial, que resultaron coherentes.

## Bloque A. Revisión científica y profesional independiente (18 cuestiones)

Las preguntas de este bloque necesitan criterio especializado en anatomía, entrenamiento o revisión bibliográfica. **La revisión independiente todavía no se ha realizado.**

### A1. Taxonomía anatómica y nomenclatura

| ID | Qué debe verificar el profesional | Decisión que depende de la respuesta |
|---|---|---|
| R-01 | Si las 93 estructuras (42 músculos, 9 cabezas, 15 agrupaciones, 13 porciones y 14 regiones) son adecuadas, completas para los ejercicios del catálogo y están bien nombradas ([13](13-TAXONOMIA-ANATOMICA.csv)) | Si la taxonomía se mantiene, se amplía o se reduce antes de cribar familias |
| R-02 | La nomenclatura de las partes del deltoides (clavicular, acromial, espinal frente a anterior, lateral, posterior) y de las porciones del pectoral (esternal frente a esternocostal) | Qué nombres y cuántas partes se usan |
| R-03 | Si las agrupaciones de registro (`AN-ADD-OTHERS`, `AN-VASTI`, `AN-RHOM`, `AN-HIPFLEX`, `AN-FOREARM`, `AN-FA-FLEX`, `AN-FA-EXT`) son útiles o deben desaparecer | Si se mantienen como agrupaciones de registro o se sustituyen por músculos |


### A2. Subdivisiones discutidas y regiones de medición

| ID | Qué debe verificar el profesional | Decisión que depende de la respuesta |
|---|---|---|
| R-04 | Vasto medial oblicuo y largo: si son estructuras diferenciadas o regiones de un solo músculo ([18](18-SUBDIVISIONES-DISCUTIDAS.csv), REF-A01 y REF-A02) | Mantener, fusionar en `AN-VM` o retirar `AN-VM-OBL` y `AN-VM-LONG` |
| R-05 | Recto del abdomen superior e inferior: si corresponden a segmentos anatómicos o solo a zonas de registro | Mantener como región de medición, subdividir por segmentos o retirar |
| R-06 | Glúteo mayor superior e inferior: existencia de estudios anatómicos de compartimentos (no se encontró ninguno en esta revisión) | Mantener como región de medición, pasar a porción anatómica o retirar |
| R-07 | Porción abdominal del pectoral mayor: porción propia o segmento inferior de la cabeza esternal | Mantener como subdivisión discutida, fusionar con `AN-PEC-MAJ-STCO` o retirar |
| R-08 | Porciones del trapecio, partes del aductor mayor y regiones lumbar y torácica del erector: si merecen su nodo | Mantener o simplificar |


### A3. Correspondencia con los grupos del motor

| ID | Qué debe verificar el profesional | Decisión que depende de la respuesta |
|---|---|---|
| R-09 | Composición real de los 9 grupos con correspondencia `pending_review`: `HipFlexors`, `Forearms`, `Chest`, `Calves`, `Adductors`, `UpperBack`, `Abdominals`, `Glutes` y `Abductors` ([14](14-CORRESPONDENCIA-ANATOMIA-MOTOR.csv)) | Qué correspondencias pasan a `exact`, `aggregate` o `partial` y cuáles candidatas de anclaje se mantienen |
| R-10 | Si las 11 correspondencias `exact` (equivalencias de denominación) son aceptables | Mantenerlas o rebajarlas a `pending_review` |
| R-11 | Si el braquial, el braquiorradial, el pectoral menor, el redondo mayor, el multífido y el transverso pertenecen a `Biceps`, `Forearms`, `Chest`, `Lats`, `ErectorSpinae` y `Abdominals`, y la parte isquiocondílea del aductor mayor a `Hamstrings` | Correspondencia de esas estructuras |


### A4. Clasificación de las 39 familias y 22 casos ambiguos, y orden de investigación

| ID | Qué debe verificar el profesional | Decisión que depende de la respuesta |
|---|---|---|
| R-12 | Que cada ejercicio esté en la familia adecuada, y especialmente los 22 casos ambiguos y sus familias alternativas ([02](02-ASIGNACION-DE-FAMILIAS.csv)) | Reasignar ejercicios, fusionar o dividir familias antes de investigarlas |
| R-13 | Consulta de priorización profesional: el orden propuesto de las 38 familias nuevas ([10](10-PLAN-DE-INVESTIGACION.md)). La decisión final sobre el orden de investigación corresponde al responsable del producto | Qué familia se investiga primero, decisión que no se ha tomado |

### A5. Composición de `ANT` en F23

| ID | Qué debe verificar el profesional | Decisión que depende de la respuesta |
|---|---|---|
| R-14 | Qué músculos incluía `ANT` en el expediente de F23 ([16](16-CORRESPONDENCIA-F23.csv)) | Si se asigna a `AN-FOREARM`, a `AN-FA-FLEX`, a `AN-FA-EXT` o a varias estructuras |


### A6. Correcciones científicas pendientes de F23 (PR #377)

| ID | Qué debe verificar el profesional | Decisión que depende de la respuesta |
|---|---|---|
| R-15 | Los DOI, la clasificación de evidencia, la interpretación de algunos resultados, las cohortes compartidas y la disponibilidad de textos completos de F23 | Si se corrige y se cierra F23, y si sus fuentes y conclusiones pasan a las matrices 03 y 05 |

| R-15 | Los DOI, la clasificación de evidencia, la interpretación de algunos resultados, las cohortes compartidas y la disponibilidad de textos completos de F23 | Si se corrige y se cierra F23, y si sus fuentes y conclusiones pasan a las matrices 03 y 05 |


### A7. Fuentes anatómicas, referencias y ediciones

| ID | Qué debe verificar el profesional | Decisión que depende de la respuesta |
|---|---|---|
| R-20 | La edición, el año y la paginación de Terminologia Anatomica y de Gray's Anatomy (no se pudieron comprobar) | Si se mantienen como respaldo de la nomenclatura de 64 estructuras |
| R-21 | Lectura a texto completo de las 9 referencias específicas ([17](17-REFERENCIAS-ANATOMICAS.csv)); 3 solo tienen metadatos | Si respaldan lo que la taxonomía les atribuye |
| R-22 | Fuentes anatómicas específicas para glúteo mayor, trapecio, aductor mayor, deltoides y pectoral, y los estudios de EMG del vasto medial | Si cada subdivisión tiene una justificación proporcional a su nivel de detalle |


## Bloque B. Pendientes técnicos y editoriales internos (4 cuestiones)

Corresponden al mantenimiento del repositorio y de la documentación oficial del producto, **no a la revisión científica**. No se asigna ningún responsable concreto; se indica solo el tipo de responsable. No están resueltos ni aprobados.

| ID | Qué debe comprobarse | Tipo de responsable | Corrección que depende de ello |
|---|---|---|---|
| R-16 | H-01 ([11](11-AUDITORIA-INICIAL-DEL-CATALOGO.md)): la documentación oficial indica 150 ejercicios y 50 `trazo-curated`; el seed tiene 153 y 53 | Responsable de la documentación oficial del producto | Corregir esa documentación (fuera de este expediente) |
| R-17 | H-04: la referencia a `ExerciseEquipmentRequirements.Overrides` no se localizó en el código | Responsable técnico del backend del catálogo | Si `requiredEquipment` del seed puede usarse sin reservas y si la documentación está obsoleta |
| R-18 | H-05: la cifra de discrepancias de equipo de la documentación oficial no coincide con las 8 actuales | Responsable de la documentación oficial del producto | Corregir esa redacción |
| R-19 | H-03 y H-09: la comparación del documento de contribuciones con el seed y la lógica de `ExerciseMetadataValidator` no se ejecutaron ni revisaron aquí | Responsable técnico de las pruebas y la validación del catálogo | Si se confía en esas comprobaciones del producto |

Total: 22 cuestiones, 18 en el bloque A y 4 en el bloque B. Esta lista no autoriza iniciar ninguna familia, asignar coeficientes ni modificar el producto.
