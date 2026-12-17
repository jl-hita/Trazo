# 15 · Taxonomía anatómica de investigación

> **Propuesta documental inicial, pendiente de revisión independiente. No está validada científicamente** y no modifica el modelo del producto. Su finalidad es permitir registrar evidencia al nivel anatómico más específico que justifiquen los estudios, sin quedar limitada por los 20 grupos del motor.

## 1. Principios

1. **Independiente del producto.** No se derivan las estructuras de los 20 grupos del motor, ni se convierten estos en estructuras terminales.
2. **Granularidad justificada.** Se separan músculos, cabezas, porciones o regiones solo cuando la anatomía los describe y los estudios de ejercicio pueden informarlos por separado. Se evita la subdivisión que no pueda respaldarse.
3. **Se conserva la baja resolución.** Existen agrupaciones (por ejemplo, isquiotibiales, vastos, oblicuos) para registrar resultados de estudios que no separan sus componentes.
4. **No se infiere hacia abajo ni hacia arriba.** Un resultado de una agrupación no se reparte entre sus componentes, un resultado de un músculo no es evidencia de sus cabezas o porciones, y el resultado de una cabeza no se extiende al músculo completo.
5. **Sin función biomecánica asumida.** Una subdivisión no implica una función independiente.
6. **Sin invención.** No se añaden estructuras para completar una lista. Si un estudio separa una estructura que no existe aquí, se registra como hallazgo antes de añadirla.

## 2. Estructura

- **93 estructuras registradas** ([13-TAXONOMIA-ANATOMICA.csv](13-TAXONOMIA-ANATOMICA.csv)): 10 region, 15 group, 42 muscle, 9 head, 17 portion.
- **85 estructuras cribables**: todas salvo las 8 regiones raíz, que son solo contenedores.
- **5 niveles jerárquicos** (0 a 4): nivel 0: 8, nivel 1: 28, nivel 2: 40, nivel 3: 15, nivel 4: 2.
- **15 agrupaciones anatómicas** (tipo `group`).

Cada estructura tiene: identificador estable (`AN-…`), nombre normalizado en inglés, nombre en español, tipo, padre, nivel, descripción breve, justificación de la granularidad, fuentes de referencia, estado de validación y limitaciones de medición. Una estructura tiene un único padre; las agrupaciones funcionales que cruzan regiones (por ejemplo, abductores de cadera) se expresan en la correspondencia con el motor, no en el árbol.

### Jerarquía

```
AN-R-SHOULDER  [region]  Región del hombro
  AN-DELT  [muscle]  Deltoides
    AN-DELT-ANT  [portion]  Deltoides, porción anterior (clavicular)
    AN-DELT-LAT  [portion]  Deltoides, porción lateral (acromial)
    AN-DELT-POST  [portion]  Deltoides, porción posterior (espinal)
  AN-RC  [group]  Músculos del manguito rotador
    AN-SSP  [muscle]  Supraespinoso
    AN-ISP  [muscle]  Infraespinoso
    AN-TMI  [muscle]  Redondo menor
    AN-SSC  [muscle]  Subescapular
  AN-TMA  [muscle]  Redondo mayor
AN-R-THORAX-BACK  [region]  Región torácica y dorsal
  AN-PEC-MAJ  [muscle]  Pectoral mayor
    AN-PEC-MAJ-CLAV  [portion]  Pectoral mayor, porción clavicular
    AN-PEC-MAJ-STCO  [portion]  Pectoral mayor, porción esternocostal
    AN-PEC-MAJ-ABD  [portion]  Pectoral mayor, porción abdominal
  AN-PEC-MIN  [muscle]  Pectoral menor
  AN-SERR  [muscle]  Serrato anterior
  AN-LAT  [muscle]  Dorsal ancho
  AN-TRAP  [muscle]  Trapecio
    AN-TRAP-UP  [portion]  Trapecio, porción superior (descendente)
    AN-TRAP-MID  [portion]  Trapecio, porción media (transversa)
    AN-TRAP-LOW  [portion]  Trapecio, porción inferior (ascendente)
  AN-RHOM  [group]  Músculos romboides
AN-R-ARM  [region]  Región del brazo y antebrazo
  AN-BIC  [muscle]  Bíceps braquial
    AN-BIC-LH  [head]  Bíceps braquial, cabeza larga
    AN-BIC-SH  [head]  Bíceps braquial, cabeza corta
  AN-BRA  [muscle]  Braquial
  AN-BRR  [muscle]  Braquiorradial
  AN-TRI  [muscle]  Tríceps braquial
    AN-TRI-LONG  [head]  Tríceps braquial, cabeza larga
    AN-TRI-LAT  [head]  Tríceps braquial, cabeza lateral
    AN-TRI-MED  [head]  Tríceps braquial, cabeza medial
  AN-FOREARM  [group]  Músculos del antebrazo
    AN-FA-FLEX  [group]  Músculos flexores del antebrazo
    AN-FA-EXT  [group]  Músculos extensores del antebrazo
AN-R-ABDOMEN  [region]  Región de la pared abdominal
  AN-RA  [muscle]  Recto del abdomen
    AN-RA-UP  [portion]  Recto del abdomen, porción superior
    AN-RA-LOW  [portion]  Recto del abdomen, porción inferior
  AN-OBL  [group]  Músculos oblicuos del abdomen
    AN-EO  [muscle]  Oblicuo externo
    AN-IO  [muscle]  Oblicuo interno
  AN-TVA  [muscle]  Transverso del abdomen
AN-R-SPINE  [region]  Región espinal (tronco posterior)
  AN-ERE  [group]  Erector de la columna
    AN-ERE-LUM  [region]  Erector de la columna, región lumbar
    AN-ERE-THO  [region]  Erector de la columna, región torácica
  AN-MULT  [muscle]  Multífido
  AN-QL  [muscle]  Cuadrado lumbar
AN-R-HIP  [region]  Región de la cadera y glútea
  AN-GLUT  [group]  Músculos glúteos (mayor, medio y menor)
    AN-GMAX  [muscle]  Glúteo mayor
      AN-GMAX-SUP  [portion]  Glúteo mayor, porción superior
      AN-GMAX-INF  [portion]  Glúteo mayor, porción inferior
    AN-GMED  [muscle]  Glúteo medio
    AN-GMIN  [muscle]  Glúteo menor
  AN-TFL  [muscle]  Tensor de la fascia lata
  AN-HIPFLEX  [group]  Músculos flexores de la cadera (iliopsoas, sartorio)
    AN-ILIOP  [muscle]  Iliopsoas
    AN-SART  [muscle]  Sartorio
AN-R-THIGH  [region]  Región del muslo
  AN-QUAD  [group]  Cuádriceps femoral
    AN-RF  [muscle]  Recto femoral
    AN-VASTI  [group]  Músculos vastos (lateral, medial e intermedio)
      AN-VL  [muscle]  Vasto lateral
      AN-VM  [muscle]  Vasto medial
        AN-VM-OBL  [portion]  Vasto medial, porción oblicua
        AN-VM-LONG  [portion]  Vasto medial, porción larga
      AN-VI  [muscle]  Vasto intermedio
  AN-HAMS  [group]  Músculos isquiotibiales
    AN-BF  [muscle]  Bíceps femoral
      AN-BF-LH  [head]  Bíceps femoral, cabeza larga
      AN-BF-SH  [head]  Bíceps femoral, cabeza corta
    AN-ST  [muscle]  Semitendinoso
    AN-SM  [muscle]  Semimembranoso
  AN-ADDUCTORS  [group]  Músculos aductores de la cadera
    AN-ADD-MAG  [muscle]  Aductor mayor
      AN-ADD-MAG-ADDP  [portion]  Aductor mayor, porción aductora
      AN-ADD-MAG-HAMP  [portion]  Aductor mayor, porción isquiotibial (isquiocondílea)
    AN-ADD-OTHERS  [group]  Aductores distintos del aductor mayor
      AN-ADD-LONG  [muscle]  Aductor largo
      AN-ADD-BREV  [muscle]  Aductor corto
      AN-GRAC  [muscle]  Grácil
      AN-PECT  [muscle]  Pectíneo
AN-R-LEG  [region]  Región de la pierna
  AN-SURAE  [group]  Tríceps sural (gastrocnemio y sóleo)
    AN-GAS  [muscle]  Gastrocnemio
      AN-GAS-MED  [head]  Gastrocnemio, cabeza medial
      AN-GAS-LAT  [head]  Gastrocnemio, cabeza lateral
    AN-SOL  [muscle]  Sóleo
  AN-TA  [muscle]  Tibial anterior
```

## 3. Fuentes y su estado

Las referencias de la columna `reference_sources` son obras generales de terminología y anatomía (`Terminologia Anatomica`, 2.ª ed.; `Gray's Anatomy`, 42.ª ed.). **No se ha comprobado en esta revisión su edición ni su paginación** y no respaldan por sí mismas la medición separada de cada subdivisión. Las fuentes científicas específicas de las cabezas y porciones están **pendientes de verificación bibliográfica**; no se han hecho búsquedas ni se han inventado citas.

## 4. Subdivisiones discutidas

Estas subdivisiones se incluyen porque se describen en la anatomía o aparecen en estudios de EMG, pero su separación es discutida o su uso en ejercicios es escaso: porciones del pectoral mayor (especialmente la abdominal), porciones oblicua y larga del vasto medial, porciones superior e inferior del glúteo mayor y del recto del abdomen, y partes del aductor mayor. Todas figuran con la justificación en el CSV y pueden eliminarse en la revisión.

## 5. Limitaciones de medición

Las limitaciones de cada estructura están en `measurement_limitations`. De forma general: la EMG de superficie no registra de forma fiable los músculos profundos (por ejemplo, transverso del abdomen, multífido, glúteo menor, iliopsoas, subescapular, vasto intermedio) y puede tener diafonía entre músculos vecinos; los modelos musculoesqueléticos dependen del grado de detalle del modelo; la imagen muscular depende de la región y del momento de la medida. Un estudio debe registrar qué estructuras midió y con qué resolución antes de usarse.

## 6. Correspondencia con los 20 grupos del motor

La correspondencia ([14-CORRESPONDENCIA-ANATOMIA-MOTOR.csv](14-CORRESPONDENCIA-ANATOMIA-MOTOR.csv)) es **solo de investigación** y no autoriza cambios en el producto. Permite una estructura con varios grupos y varios grupos con una misma estructura.

| Tipo | Significado |
|---|---|
| `exact` | La estructura coincide con lo que representa el grupo del motor |
| `aggregate` | El grupo agrega varias estructuras y esta está contenida por completo en él |
| `partial` | Solapamiento incompleto entre la estructura y el grupo |
| `pending_review` | Correspondencia ambigua o dependiente de la composición del grupo, que el seed no define |
| `none` | Sin correspondencia con ningún grupo |

Entre las 85 estructuras cribables, la correspondencia **primaria** (la más fuerte) es: exact 16, aggregate 46, partial 1, pending_review 21, none 1. La tabla tiene 98 filas porque algunas estructuras corresponden a varios grupos.

**Estructuras ancla.** Para cada grupo del motor, la estructura ancla es la que representa lo que una relación declarada por el seed identifica. Una relación declarada marca como `declared_or_identified_pending_review` solo la estructura ancla, **nunca sus subdivisiones**. Los grupos `UpperBack` y `Abductors` tienen varias anclas candidatas (el seed no define su composición): el cribado marca todas, y la relación del seed queda con resolución `engine_group_only`.

## 7. Correspondencia con F23

F23 usó 23 estructuras. [16-CORRESPONDENCIA-F23.csv](16-CORRESPONDENCIA-F23.csv) las asigna una a una a esta taxonomía. 22 coinciden por nombre y resolución; `ANT` (antebrazo) queda `pending_review` porque debe comprobarse su composición en el expediente de F23. La agrupación `QUA-VAS` (vastos) se asigna a `AN-VASTI` y `ADD-OTR` a `AN-ADD-OTHERS`, una agrupación residual creada para conservar la resolución de F23. **No se importan resultados ni estados de evidencia de F23**: su revisión crítica sigue abierta (PR #377).

## 8. Limitaciones de esta propuesta

- No tiene revisión independiente.
- No incluye todos los músculos del cuerpo (por ejemplo, cuello, músculos profundos de la cadera ni del tronco más allá de los listados); se amplía solo cuando un ejercicio o un estudio lo requiera.
- Los romboides y los flexores y extensores del antebrazo se mantienen como agrupación porque los estudios de ejercicios rara vez los separan.
- La asignación de correspondencias con el motor depende de supuestos sobre la composición de los grupos que el seed no declara.
