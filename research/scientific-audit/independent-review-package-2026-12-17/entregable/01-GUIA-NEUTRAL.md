# Guía para el revisor

Esta guía describe cómo leer; no indica qué respuesta es la esperada. Cada decisión es suya y debe justificarla en `04-FORMULARIO-EVALUACION.csv`.

## 1. Objetivo y límites

- **Objetivo:** comprobar si cada afirmación del expediente se corresponde con lo que dicen las fuentes citadas, si las limitaciones documentadas son correctas y si hay errores materiales.
- **Fuera de alcance:** buscar bibliografía nueva de forma general, proponer coeficientes, valorar el motor de TRAZO o dar una opinión clínica. Si una fuente adicional que usted ya conoce cambia su valoración, anótela en comentarios con su identificador.
- Esto es una revisión documental. No sustituye una validación profesional.

## 2. Cómo identificar ejercicio, variante y músculo

- **Ejercicio:** `exerciseId` y `ejercicioCatalogo` dan la forma del catálogo. Compárela con lo que realizó la muestra del estudio: implemento (barra, mancuernas, máquina, polea), agarre, ángulo, rango, una o dos piernas, peso añadido o corporal.
- **Variante:** si el estudio usó otra variante distinta de la del catálogo, anótelo en «¿El ejercicio estudiado coincide…?» y explique la diferencia.
- **Músculo:** `taxId` y `musculoEvaluado` indican la estructura evaluada (músculo completo, cabeza, porción o región). Compruebe si el estudio midió exactamente esa estructura, una parte de ella o un grupo mayor.
- Si el resumen no dice el implemento o la estructura, no lo suponga: déjelo en blanco o marque «no evaluable».

## 3. Tipos de evidencia

| Tipo | Qué es | Qué no es |
|---|---|---|
| **Hipertrofia** | Medida repetida del tamaño del músculo (resonancia, ecografía, grosor, volumen) tras un periodo de entrenamiento con ese ejercicio | Un cambio de fuerza, de masa magra total o de rendimiento |
| **EMG** | Actividad eléctrica registrada durante la ejecución | No mide crecimiento ni aporte de fuerza; depende de la normalización, de los electrodos y de cada músculo |
| **Biomecánica / modelización** | Momentos articulares, brazos de palanca o estimaciones de un modelo | No es una medida directa en el músculo |
| **Indirecta** | Evidencia de otro ejercicio, otro músculo, otra población o un resultado intermedio | Evidencia del ejercicio y músculo evaluados |
| **No identificable** | No puede deducirse del resumen ni del texto al que accedió | |

Una relación puede tener más de un tipo. Marque el conjunto que realmente respalda la afirmación.

## 4. Músculo concreto o grupo agregado

- Un resultado de «deltoides», «isquios» o «cuádriceps» no es automáticamente un resultado de una cabeza o porción concreta.
- Anote si el estudio mide el músculo evaluado, una parte, o un grupo que lo contiene, y si el agregado oculta diferencias entre sus partes.

## 5. Extrapolación entre ejercicios y variantes

- Compruebe si la afirmación se apoya en el mismo ejercicio, en una variante cercana o en un ejercicio distinto.
- Considere diferencias de población (entrenados o no, sexo, rehabilitación), de carga, de esfuerzo (hasta el fallo o no) y de duración.
- Si la afirmación depende de una extrapolación que la fuente no hace, indíquelo y valore si se declara como tal.

## 6. Resultados que no coinciden entre fuentes

- Compruebe si las fuentes citadas dicen lo mismo, o si la afirmación resume solo una parte.
- Si hay diferencias por técnica, ángulo, población o músculo medido, anótelas.
- Si dos referencias pueden proceder de la misma cohorte o grupo de autores, compruébelo (columna `publicacionesRelacionadas` del dossier) y diga si la afirmación las cuenta como independientes.

## 7. Limitaciones

Valore si las `limitacionesDocumentadas` recogen, cuando procedan: diseño (cruzado, con control, sin control), tamaño y tipo de muestra, normalización de la EMG, acceso solo al resumen, implemento no confirmado, conflictos de interés, cohortes relacionadas. Anote las que falten o sobren.

## 8. Cuándo declarar «no evaluable»

Marque `no evaluable` y diga por qué cuando:

- no pueda acceder a las fuentes necesarias;
- el resumen no permita saber qué ejercicio o músculo se midió;
- la afirmación dependa de datos que solo estén en el texto completo al que no accede;
- no existan fuentes citadas y no pueda comprobar la ausencia.

Anote en «referencias comprobadas directamente» y «referencias que no pudo consultar» exactamente a qué accedió.

## 9. Respuestas del formulario

| Campo | Valores admitidos |
|---|---|
| `veredicto` | `respaldada`, `respaldada parcialmente`, `no respaldada`, `no evaluable` |
| `ejercicioEstudiadoCoincideConElDelCatalogo` | `sí`, `parcialmente`, `no`, `no evaluable` |
| `musculoEstudiadoCoincideConElEvaluado` | `sí`, `parcialmente`, `no`, `no evaluable` |
| `tipoDeEvidencia` | uno o varios de: `hipertrofia`, `EMG`, `biomecánica-modelización`, `indirecta`, `no identificable` (separados por coma) |
| `descripcionFielALaFuente` | `sí`, `parcialmente`, `no`, `no evaluable` |
| `limitacionesCorrectamenteRecogidas` | `sí`, `parcialmente`, `no`, `no evaluable` |
| `errorMaterialDetectado` | `sí` o `no`; si es `sí`, descríbalo en `correccionRecomendada` |
| Resto | texto libre |

Puede dejar cualquier campo en blanco. Un campo en blanco significa «no lo he podido valorar», no «sin problema».
