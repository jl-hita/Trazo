# 15 · Taxonomía anatómica de investigación

> **Propuesta documental inicial, pendiente de revisión independiente. No está validada científicamente** y no modifica el modelo del producto. Su finalidad es permitir registrar evidencia al nivel anatómico más específico que justifiquen los estudios, sin quedar limitada por los 20 grupos del motor. Ninguna estructura, correspondencia ni decisión de esta carpeta está validada.

## 1. Principios

1. **Independiente del producto.** No se derivan las estructuras de los 20 grupos del motor, ni se convierten estos en estructuras terminales.
2. **Granularidad justificada.** Se separan músculos, cabezas, porciones o regiones solo cuando la anatomía los describe y los estudios de ejercicio pueden informarlos por separado. Se evita la subdivisión que no pueda respaldarse. No se eliminan estructuras solo para reducir el tamaño de la taxonomía.
3. **Se conserva la baja resolución.** Existen agrupaciones (por ejemplo, isquiotibiales, vastos, oblicuos) para registrar resultados de estudios que no separan sus componentes.
4. **No se infiere hacia abajo ni hacia arriba.** Un resultado de una agrupación no se reparte entre sus componentes, un resultado de un músculo no es evidencia de sus cabezas o porciones, y el resultado de una cabeza no se extiende al músculo completo.
5. **Estructura anatómica y región de medición no son lo mismo.** Una diferencia de EMG entre zonas de un músculo no prueba una subdivisión anatómica. Cada entrada declara su naturaleza (apartado 3).
6. **Sin función biomecánica asumida.** Una subdivisión no implica una función independiente.
7. **Sin invención.** No se añaden estructuras para completar una lista. Si un estudio separa una estructura que no existe aquí, se registra como hallazgo antes de añadirla.

## 2. Estructura

- **93 estructuras registradas** ([13-TAXONOMIA-ANATOMICA.csv](13-TAXONOMIA-ANATOMICA.csv)): 14 region, 15 group, 42 muscle, 9 head, 13 portion.
- **85 estructuras cribables**: todas salvo las 8 regiones raíz, que son solo contenedores. El cribado anatómico es 153 ejercicios × 85 = 13005 combinaciones, distinto del cribado del modelo (153 × 20 = 3.060).
- **5 niveles jerárquicos** (0 a 4): nivel 0: 8, nivel 1: 28, nivel 2: 40, nivel 3: 15, nivel 4: 2.
- **15 agrupaciones** (tipo `group`).

Cada estructura tiene: identificador estable (`AN-…`), nombre normalizado en inglés, nombre en español, tipo, padre, nivel, naturaleza, base de justificación, descripción breve, justificación de la granularidad, fuentes, estado de comprobación de las referencias, referencias específicas, estado de validación y limitaciones de medición. Una estructura tiene un único padre; las agrupaciones funcionales que cruzan regiones (por ejemplo, abductores de cadera) se expresan en la correspondencia con el motor, no en el árbol.

Tipos permitidos de padre: un músculo cuelga de una región o de una agrupación; una cabeza, de un músculo; una porción, de un músculo, una cabeza u otra porción; una región de medición, de un músculo o de una agrupación; una agrupación, de una región o de otra agrupación.

### Jerarquía

```
AN-R-SHOULDER  [region · contenedor regional]  Región del hombro
  AN-DELT  [muscle · músculo]  Deltoides
    AN-DELT-ANT  [portion · porción reconocida]  Deltoides, porción anterior (clavicular)
    AN-DELT-LAT  [portion · porción reconocida]  Deltoides, porción lateral (acromial)
    AN-DELT-POST  [portion · porción reconocida]  Deltoides, porción posterior (espinal)
  AN-RC  [group · agrupación con denominación establecida]  Músculos del manguito rotador
    AN-SSP  [muscle · músculo]  Supraespinoso
    AN-ISP  [muscle · músculo]  Infraespinoso
    AN-TMI  [muscle · músculo]  Redondo menor
    AN-SSC  [muscle · músculo]  Subescapular
  AN-TMA  [muscle · músculo]  Redondo mayor
AN-R-THORAX-BACK  [region · contenedor regional]  Región torácica y dorsal
  AN-PEC-MAJ  [muscle · músculo]  Pectoral mayor
    AN-PEC-MAJ-CLAV  [portion · porción reconocida]  Pectoral mayor, porción clavicular
    AN-PEC-MAJ-STCO  [portion · porción reconocida]  Pectoral mayor, porción esternocostal
    AN-PEC-MAJ-ABD  [portion · subdivisión discutida]  Pectoral mayor, porción abdominal
  AN-PEC-MIN  [muscle · músculo]  Pectoral menor
  AN-SERR  [muscle · músculo]  Serrato anterior
  AN-LAT  [muscle · músculo]  Dorsal ancho
  AN-TRAP  [muscle · músculo]  Trapecio
    AN-TRAP-UP  [portion · porción reconocida]  Trapecio, porción superior (descendente)
    AN-TRAP-MID  [portion · porción reconocida]  Trapecio, porción media (transversa)
    AN-TRAP-LOW  [portion · porción reconocida]  Trapecio, porción inferior (ascendente)
  AN-RHOM  [group · agrupación de registro del expediente]  Músculos romboides
AN-R-ARM  [region · contenedor regional]  Región del brazo y antebrazo
  AN-BIC  [muscle · músculo]  Bíceps braquial
    AN-BIC-LH  [head · cabeza muscular]  Bíceps braquial, cabeza larga
    AN-BIC-SH  [head · cabeza muscular]  Bíceps braquial, cabeza corta
  AN-BRA  [muscle · músculo]  Braquial
  AN-BRR  [muscle · músculo]  Braquiorradial
  AN-TRI  [muscle · músculo]  Tríceps braquial
    AN-TRI-LONG  [head · cabeza muscular]  Tríceps braquial, cabeza larga
    AN-TRI-LAT  [head · cabeza muscular]  Tríceps braquial, cabeza lateral
    AN-TRI-MED  [head · cabeza muscular]  Tríceps braquial, cabeza medial
  AN-FOREARM  [group · agrupación de registro del expediente]  Músculos del antebrazo
    AN-FA-FLEX  [group · agrupación de registro del expediente]  Músculos flexores del antebrazo
    AN-FA-EXT  [group · agrupación de registro del expediente]  Músculos extensores del antebrazo
AN-R-ABDOMEN  [region · contenedor regional]  Región de la pared abdominal
  AN-RA  [muscle · músculo]  Recto del abdomen
    AN-RA-UP  [region · región de medición]  Recto del abdomen, región superior (región de medición)
    AN-RA-LOW  [region · región de medición]  Recto del abdomen, región inferior (región de medición)
  AN-OBL  [group · agrupación con denominación establecida]  Músculos oblicuos del abdomen
    AN-EO  [muscle · músculo]  Oblicuo externo
    AN-IO  [muscle · músculo]  Oblicuo interno
  AN-TVA  [muscle · músculo]  Transverso del abdomen
AN-R-SPINE  [region · contenedor regional]  Región espinal (tronco posterior)
  AN-ERE  [group · agrupación con denominación establecida]  Erector de la columna
    AN-ERE-LUM  [region · región de medición]  Erector de la columna, región lumbar
    AN-ERE-THO  [region · región de medición]  Erector de la columna, región torácica
  AN-MULT  [muscle · músculo]  Multífido
  AN-QL  [muscle · músculo]  Cuadrado lumbar
AN-R-HIP  [region · contenedor regional]  Región de la cadera y glútea
  AN-GLUT  [group · agrupación con denominación establecida]  Músculos glúteos (mayor, medio y menor)
    AN-GMAX  [muscle · músculo]  Glúteo mayor
      AN-GMAX-SUP  [region · región de medición]  Glúteo mayor, región superior (región de medición)
      AN-GMAX-INF  [region · región de medición]  Glúteo mayor, región inferior (región de medición)
    AN-GMED  [muscle · músculo]  Glúteo medio
    AN-GMIN  [muscle · músculo]  Glúteo menor
  AN-TFL  [muscle · músculo]  Tensor de la fascia lata
  AN-HIPFLEX  [group · agrupación de registro del expediente]  Músculos flexores de la cadera (iliopsoas, sartorio)
    AN-ILIOP  [muscle · músculo]  Iliopsoas
    AN-SART  [muscle · músculo]  Sartorio
AN-R-THIGH  [region · contenedor regional]  Región del muslo
  AN-QUAD  [group · agrupación con denominación establecida]  Cuádriceps femoral
    AN-RF  [muscle · músculo]  Recto femoral
    AN-VASTI  [group · agrupación de registro del expediente]  Músculos vastos (lateral, medial e intermedio)
      AN-VL  [muscle · músculo]  Vasto lateral
      AN-VM  [muscle · músculo]  Vasto medial
        AN-VM-OBL  [portion · subdivisión discutida]  Vasto medial, porción oblicua
        AN-VM-LONG  [portion · subdivisión discutida]  Vasto medial, porción larga
      AN-VI  [muscle · músculo]  Vasto intermedio
  AN-HAMS  [group · agrupación con denominación establecida]  Músculos isquiotibiales
    AN-BF  [muscle · músculo]  Bíceps femoral
      AN-BF-LH  [head · cabeza muscular]  Bíceps femoral, cabeza larga
      AN-BF-SH  [head · cabeza muscular]  Bíceps femoral, cabeza corta
    AN-ST  [muscle · músculo]  Semitendinoso
    AN-SM  [muscle · músculo]  Semimembranoso
  AN-ADDUCTORS  [group · agrupación con denominación establecida]  Músculos aductores de la cadera
    AN-ADD-MAG  [muscle · músculo]  Aductor mayor
      AN-ADD-MAG-ADDP  [portion · porción reconocida]  Aductor mayor, porción aductora
      AN-ADD-MAG-HAMP  [portion · porción reconocida]  Aductor mayor, porción isquiotibial (isquiocondílea)
    AN-ADD-OTHERS  [group · agrupación de registro del expediente]  Aductores distintos del aductor mayor
      AN-ADD-LONG  [muscle · músculo]  Aductor largo
      AN-ADD-BREV  [muscle · músculo]  Aductor corto
      AN-GRAC  [muscle · músculo]  Grácil
      AN-PECT  [muscle · músculo]  Pectíneo
AN-R-LEG  [region · contenedor regional]  Región de la pierna
  AN-SURAE  [group · agrupación con denominación establecida]  Tríceps sural (gastrocnemio y sóleo)
    AN-GAS  [muscle · músculo]  Gastrocnemio
      AN-GAS-MED  [head · cabeza muscular]  Gastrocnemio, cabeza medial
      AN-GAS-LAT  [head · cabeza muscular]  Gastrocnemio, cabeza lateral
    AN-SOL  [muscle · músculo]  Sóleo
  AN-TA  [muscle · músculo]  Tibial anterior
```

## 3. Naturaleza de cada entrada y base de justificación

La columna `entity_type` describe la posición en la jerarquía. `subdivision_nature` describe **qué es** la entrada y `justification_level` en qué se apoya. Conviene no tratar igual una cabeza muscular reconocida y una zona de registro de EMG.

| Naturaleza | Entradas | Significado |
|---|---|---|
| Músculo | 42 | Músculo con denominación anatómica |
| Cabeza muscular | 9 | Cabeza con denominación anatómica (bíceps, tríceps, bíceps femoral, gastrocnemio) |
| Porción reconocida | 10 | Porción descrita en textos generales o en un estudio de disección; sin que la separación se haya validado aquí |
| Subdivisión discutida | 3 | Separación anatómica controvertida: se conserva para poder registrar estudios que la usen, sin asumirla |
| Región de medición | 6 | Zona definida por la colocación del electrodo o por el nivel vertebral; **no se presenta como estructura anatómica** equivalente a una cabeza |
| Agrupación con denominación establecida | 8 | Cuádriceps, isquiotibiales, manguito rotador, tríceps sural y similares |
| Agrupación de registro | 7 | Agrupación de este expediente que permite registrar resultados sin separar componentes; su composición puede no coincidir con ninguna otra convención |
| Contenedor regional | 8 | Raíz de la jerarquía; no se criba |

Bases de justificación (`justification_level`): `nomenclature_recognized` (denominación reconocida), `anatomical_description_supported` (descripción respaldada por un estudio comprobado), `functional_interpretation` (interpretación funcional), `discussed_subdivision` (subdivisión discutida) y `dossier_convention` (convención de este expediente). Ninguna base implica validación independiente.

## 4. Subdivisiones discutidas y regiones de medición

[18-SUBDIVISIONES-DISCUTIDAS.csv](18-SUBDIVISIONES-DISCUTIDAS.csv) documenta, para cada una, qué se clasifica, qué evidencia anatómica la respalda, qué evidencia procede solo de mediciones regionales, qué incertidumbre queda y qué decisión se deja a la revisión independiente. Resumen de los casos principales:

| Estructura | Naturaleza asignada | Motivo | Evidencia comprobada |
|---|---|---|---|
| `AN-VM-OBL`, `AN-VM-LONG` | Subdivisión discutida | La controversia sobre si el vasto medial tiene dos componentes sigue abierta | REF-A01 (revisión sistemática, resumen) y REF-A02 (disección, resumen) |
| `AN-RA-UP`, `AN-RA-LOW` | Región de medición | Son zonas de registro de un músculo con intersecciones tendinosas; la EMG no halló diferencias entre ellas | REF-A04 (EMG, resumen); REF-A07 (solo metadatos) |
| `AN-GMAX-SUP`, `AN-GMAX-INF` | Región de medición | No se comprobó ningún estudio anatómico de compartimentos; las zonas proceden de EMG | REF-A06 (EMG, resumen) |
| `AN-PEC-MAJ-ABD` | Subdivisión discutida | La disección comprobada describe cabeza clavicular y cabeza esternal segmentada; no menciona una porción abdominal | REF-A03 (disección, resumen) |
| `AN-PEC-MAJ-CLAV`, `AN-PEC-MAJ-STCO` | Porción reconocida | Respaldadas en parte por la disección comprobada; el nombre depende de la nomenclatura | REF-A03 |
| `AN-DELT-ANT`, `AN-DELT-LAT`, `AN-DELT-POST` | Porción reconocida | Nomenclatura clavicular, acromial y espinal sin comprobar en la fuente | REF-A08 y REF-A09 (solo metadatos) |
| `AN-ERE-LUM`, `AN-ERE-THO` | Región de medición | Definidas por nivel vertebral | Ninguna |

En las regiones de medición, `entity_type` es `region` y no `portion`: el cambio respecto a la versión anterior (donde `AN-RA-UP`, `AN-RA-LOW`, `AN-GMAX-SUP` y `AN-GMAX-INF` eran porciones) evita presentarlas como porciones anatómicas. **Ninguna entrada se ha eliminado**: los identificadores se conservan.

## 5. Fuentes y su estado

Las obras generales de terminología y anatomía (`Terminologia Anatomica`, `Gray's Anatomy`) pueden respaldar la nomenclatura, pero no demuestran por sí solas cada subdivisión. En esta revisión **no se pudo comprobar la edición, el año ni la paginación** de las obras indicadas en las bases consultadas (PubMed y Crossref): Crossref devolvió la 41.ª edición de Gray's Anatomy (2015) y no se localizó la 42.ª; Terminologia Anatomica no pudo consultarse directamente. Esto no significa que no existan: significa que no están comprobadas. Por eso el estado de comprobación de la mayoría de las estructuras es `general_works_edition_unverified`.

9 referencias específicas registradas y verificadas bibliográficamente ([17-REFERENCIAS-ANATOMICAS.csv](17-REFERENCIAS-ANATOMICAS.csv)): 6 con resumen consultado y 3 comprobadas únicamente mediante metadatos; 3 corresponden a estudios de EMG, que no son evidencia anatómica. Ninguna se ha leído a texto completo y la comprobación de su adecuación para cada subdivisión sigue pendiente. Quedan sin referencia específica, entre otras, las porciones del trapecio, las partes del aductor mayor y los compartimentos del glúteo mayor.

## 6. Limitaciones de medición

Las limitaciones de cada estructura están en `measurement_limitations`. De forma general: la EMG de superficie no registra de forma fiable los músculos profundos (por ejemplo, transverso del abdomen, multífido, glúteo menor, iliopsoas, subescapular, vasto intermedio) y puede tener diafonía entre músculos vecinos; los modelos musculoesqueléticos dependen del grado de detalle del modelo; la imagen muscular depende de la región y del momento de la medida. Un estudio debe registrar qué estructuras midió y con qué resolución antes de usarse.

## 7. Correspondencia con los 20 grupos del motor

La correspondencia ([14-CORRESPONDENCIA-ANATOMIA-MOTOR.csv](14-CORRESPONDENCIA-ANATOMIA-MOTOR.csv)) es **solo de investigación**, no está validada y no autoriza cambios en el producto. Permite una estructura con varios grupos y varios grupos con una misma estructura. El seed y el motor **no documentan** la composición anatómica de sus grupos.

| Tipo | Significado |
|---|---|
| `exact` | El nombre del grupo del motor es el término anatómico estándar de la estructura; es una equivalencia de denominación que requiere revisión |
| `aggregate` | El grupo agrega varias estructuras y esta está contenida por completo en él |
| `partial` | Solapamiento incompleto entre la estructura y el grupo (sin casos por ahora) |
| `pending_review` | Correspondencia ambigua o dependiente de la composición del grupo, que el seed no define |
| `none` | Sin correspondencia con ningún grupo |

Entre las 85 estructuras cribables, la correspondencia **primaria** (la más fuerte registrada) es: exact 11, aggregate 28, partial 0, pending_review 45, none 1. La tabla tiene 98 filas porque algunas estructuras corresponden a varios grupos.

**Grupos con correspondencia `exact` (11):** Biceps, Deltoids, ErectorSpinae, Hamstrings, Lats, Obliques, Quadriceps, RotatorCuff, Serratus, TibialisAnterior, Triceps. **Grupos con correspondencia `pending_review` (9):** Abdominals, Abductors, Adductors, Calves, Chest, Forearms, Glutes, HipFlexors, UpperBack.

**Revisión de los casos con denominación o composición dudosa.**

- `HipFlexors` ↔ `AN-HIPFLEX`: pasa de `exact` a `pending_review`. `AN-HIPFLEX` es una agrupación de este expediente (iliopsoas y sartorio) y los flexores de cadera son un grupo funcional cuya composición varía (puede incluir el recto femoral, el tensor de la fascia lata o el pectíneo). El seed no define el grupo y no se inventa una definición.
- `Forearms`, `Chest`, `Calves` y `Adductors` pasan también a `pending_review`: el grupo designa una región o su pertenencia varía según la convención (`Calves` se muestra como «Gemelos» en la interfaz, sin que se sepa si es solo el gastrocnemio).
- `UpperBack`, `Abdominals`, `Glutes` y `Abductors` ya eran `pending_review`.
- El recto femoral y el sartorio ya no figuran como `partial` respecto a `HipFlexors`, sino como `pending_review`, porque la composición del grupo es desconocida. La parte isquiocondílea del aductor mayor respecto a `Hamstrings` también pasa de `partial` a `pending_review`.

## 8. Candidatas de anclaje

Un grupo del motor puede tener **varias estructuras candidatas de anclaje**: 20 grupos tienen 23 candidatas en total (`UpperBack`: trapecio y romboides; `Abductors`: glúteo medio, glúteo menor y tensor de la fascia lata; el resto, una). El anclaje existe para poder marcar para revisión las relaciones que el seed declara para el grupo. **No demuestra** que todas las candidatas participen en el ejercicio, **no es** una relación anatómica confirmada y **no permite** inferir una contribución individual. Una relación declarada nunca marca las subdivisiones de una candidata.

**Cómo leer los estados.** `exact` es una equivalencia de denominación, no fisiológica, y no demuestra participación en ningún ejercicio. `aggregate` es una contención anatómica: no demuestra que participen todas las estructuras incluidas. `pending_review` significa que el producto no documenta la composición del grupo; no es ausencia de evidencia ni un resultado negativo. Una combinación de cribado es un espacio de revisión, no evidencia científica. La palabra «identificada» solo se usa para relaciones nuevas halladas mediante investigación (`identified_pending_review`, `screened_relevant`); hoy no hay ninguna. Una región de medición no es una estructura anatómica independiente y una subdivisión discutida no es una unidad anatómica reconocida.

Cuatro conceptos separados: (1) relaciones declaradas por el seed (463, a nivel de grupo); (2) combinaciones generadas por candidatas de anclaje (522 `seed_anchor_candidate_pending_review`: 463 relaciones + 59 combinaciones adicionales, porque `UpperBack` tiene 2 candidatas, +53, y `Abductors` 3, +6; las 56 relaciones de esos dos grupos son relaciones, no combinaciones adicionales); (3) relaciones anatómicas identificadas mediante investigación (0); (4) relaciones científicamente revisadas (0). Las 13.005 combinaciones del cribado anatómico son un espacio de cribado, no relaciones.

## 9. Correspondencia con F23

F23 usó 23 estructuras. [16-CORRESPONDENCIA-F23.csv](16-CORRESPONDENCIA-F23.csv) las asigna una a una a esta taxonomía. 22 coinciden por nombre y resolución; `ANT` (antebrazo) queda `pending_review` porque debe comprobarse su composición en el expediente de F23. La agrupación `QUA-VAS` (vastos) se asigna a `AN-VASTI` y `ADD-OTR` a `AN-ADD-OTHERS`, una agrupación residual creada para conservar la resolución de F23. **La asignación es de nombres y resolución: no es un resultado científico ni evidencia, y no se importan resultados ni estados de evidencia de F23**, cuya revisión crítica sigue abierta (PR #377).

## 10. Limitaciones de esta propuesta

- No tiene revisión independiente y ninguna entrada está validada.
- No incluye todos los músculos del cuerpo (por ejemplo, cuello, músculos profundos de la cadera ni del tronco más allá de los listados); se amplía solo cuando un ejercicio o un estudio lo requiera.
- Los romboides y los flexores y extensores del antebrazo se mantienen como agrupación porque los estudios de ejercicios rara vez los separan.
- La asignación de correspondencias con el motor depende de supuestos sobre la composición de los grupos que el seed no declara.
- La mayoría de las estructuras solo cuenta con obras generales cuya edición no se ha podido comprobar.
