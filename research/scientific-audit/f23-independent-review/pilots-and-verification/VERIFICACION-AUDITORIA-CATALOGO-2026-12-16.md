# Verificación de la auditoría del catálogo (16-12-2026)

Comprobaciones hechas antes de diseñar el protocolo. Solo lectura; no se ha tocado ningún repositorio. **[V]** verificado ahora · **[NR]** no reverificado (se acepta como dato de la auditoría, pendiente) · **[E]** error o exceso de la auditoría.

## 1. Coherencia entre archivos (script sobre los siete archivos)

| Comprobación | Resultado |
|---|---|
| Ejercicios en `inventario-ejercicios.csv` y `.json` | 153 y 153; mismos ids [V] |
| Ejercicios activos / inactivos | 152 / 1 (`standing-calf-raise`) [V] |
| Pares ejercicio–músculo en `ejercicio-musculo-contribucion.csv` | 463; los ids coinciden con los 153 del inventario [V] |
| Pares como primario / secundario | 207 / 256 [V] |
| Valores de contribución | 0 ×189, 0,5 ×69, 1 ×205 [V] |
| Contribuciones del inventario frente a las del archivo largo | 0 discrepancias en los 153 ejercicios [V] |
| Recuentos de `taxonomia-muscular.csv` (primario/secundario por grupo) frente al archivo largo | 0 discrepancias en los 20 grupos [V] |
| Firmas en `familias-por-firma-identica.csv` | 36 firmas; suman 153 ejercicios; 27 firmas con más de un ejercicio abarcan 144 [V] |
| Conteos de mecánica, unilaterales, peso corporal, especificidad | compuestos 92 / aislamiento 61; unilaterales 18; peso corporal 32; Reference 4, Variation 10 [V] |
| Sin secundarios / sin secundarios que cuenten | 28 / 88 [V] |
| Entradas de funciones musculares | 111 entradas en 94 ejercicios [V] |
| Dependencias | 29 filas en `dependencias-motor.csv` [V como recuento; su contenido es de la auditoría: NR] |

## 2. Qué significa realmente «misma firma»

La firma de la auditoría es **(patrón de movimiento + conjunto de músculos con contribución mayor que 0 y su valor + funciones musculares)**. Por construcción:

1. **No incluye** equipamiento, implemento, unilateral/bilateral, modo de carga, rangos de repeticiones, ángulo, agarre, postura ni cualquier atributo técnico (el catálogo no los guarda).
2. **Ignora los músculos listados con contribución 0**, de modo que dos ejercicios pueden tener listas de secundarios distintas y la misma firma [V: 20 de las 36 firmas contienen ejercicios con listas de secundarios distintas; p. ej. `assisted-pull-ups` lista Antebrazo y Deltoides con 0, mientras `chin-ups` solo lista Bíceps y Espalda alta; `cable-crunch` lista Oblicuos y `dead-bug` Flexores de cadera].
3. **Ignora el papel** (primario o secundario) si el valor es el mismo [V: ver AUD-05 sobre `close-grip-bench-press` y los fondos].
4. Comprobado en el inventario: `bench-press` e `incline-bench-press`, `push-up` y `knee-push-ups`, `pull-up` y `negative-pull-up`, `leg-curl` y `seated-leg-curl`, `machine-calf-raise` y `standing-calf-raise` comparten firma y **no son equivalentes** en biomecánica.

**Conclusión [V]:** la firma mide cuánto se parece la *descripción actual* de dos ejercicios, no su biomecánica ni su estímulo. En el mapa de investigación **8 firmas quedan repartidas entre varias familias** (p. ej. la firma de los 15 remos horizontales se reparte entre remo libre, remo con apoyo, remo en polea y remo invertido), y **4 familias contienen varias firmas** (peso muerto: 4 firmas; press de pecho: 2; remos en polea: 2; deltoides posterior: 3).

## 3. Diferencias biomecánicas que el catálogo no recoge [V como ausencia de campo; la relevancia es hipótesis]

Profundidad y rango de movimiento · inclinación del banco o del torso · posición de cadera y rodilla (sentado/tumbado/de pie) · anchura y tipo de agarre · trayectoria (libre o guiada) · base de apoyo y estabilidad · implemento y perfil de resistencia (mancuerna, polea, banda, máquina) · tempo, pausa y contracción excéntrica · longitud muscular bajo carga · carga relativa de los ejercicios de peso corporal. Hoy se distinguen solo creando otro `id`; el único atributo parecido es `liftSpecificity` (14 ejercicios) y `isUnilateral`.

## 4. Grupos demasiado amplios y músculos no representados [V como estructura; la utilidad de dividirlos es objeto de la investigación]

Demasiado amplios para una evaluación rigurosa: Deltoides, Pecho, Tríceps, Bíceps (incluye braquial), Cuádriceps, Glúteos, Isquiosurales, Gemelos, Aductores, Erectores, Espalda alta (definición no escrita), Antebrazo (definición no escrita), Manguito y Abductores (definición no escrita). No representados como entradas propias: porciones del pectoral, cabezas del tríceps, braquial, braquiorradial, recto femoral y vastos, cada isquiosural, glúteo medio y menor, aductor mayor, sóleo y gastrocnemio, trapecio superior/medio/inferior, romboides, redondo mayor y multífidos. Los «músculos» de las 7 funciones (deltoides, glúteo, abducción, isquios/rodilla) existen solo como **función de ejercicio**, sin coeficiente.

## 5. Errores, excesos y puntos no verificados de la auditoría

| ID | Tipo | Detalle |
|---|---|---|
| V-01 | [E] | La auditoría (§4 punto 5, y §5 pregunta 5) dice que «un ejercicio del catálogo declara funciones en 107 de 153». **Son 94 ejercicios** (111 entradas de función). La cifra 107 era un cálculo erróneo mío etiquetado como interpretación |
| V-02 | [E] | La auditoría (§6.3 fila 11 y AUD-16) afirma que `TrainingProgramVolumeAllocator.CalculatePrimaryVolume` «no tiene llamadas» (código muerto). **No tiene llamadas en `src`, pero sí en tres pruebas** (`MuscleParticipationTests.cs:35`, `TrainingProgramVolumeAllocatorTests.cs:229-230 y 324`). Es un método público usado por pruebas |
| V-03 | [E] | Inconsistencia interna: el resumen ejecutivo habla de «al menos nueve puntos» con solo la clasificación y la sección 6.3 enumera **once** (de los cuales uno es el método anterior). El recuento correcto es «once en la tabla, uno solo usado en pruebas» |
| V-04 | [E] | AUD-20 dice «Los 4 `bin/`»: el número no se comprobó. Debe decir «existen copias del seed en carpetas de compilación ignoradas por Git; número no verificado» |
| V-05 | [E] | El informe llama «datos» al nombre normalizado: son columnas generadas por la auditoría, no campos del modelo (ya lo decía; se repite por claridad) |
| V-06 | [V] | AUD-14 (el comentario de `ExerciseCatalogItem` dice que el seed nunca sobrescribe la curación, mientras el seeder la sobrescribe) se confirma: el comentario existe en `ExerciseCatalogItem.cs:4-5` |
| V-07 | [V] | AUD-15: la lista de «puntos débiles» está numerada 1, 2, 4, 5, 3, 4 (líneas 41-49 del documento) |
| V-08 | [NR] | Números de línea citados en la auditoría para ~30 archivos de código (p. ej. `TrainingProgramGenerator.cs:1353-1543`) y las filas D01–D29 de `dependencias-motor.csv` no se han reabierto una a una. Se aceptan como punto de partida; deben comprobarse antes de modificar nada |
| V-09 | [NR] | «Ejercicios fuera del seed», estado de producción, curación local y valores 30143/30148 de Android: no consultables desde el repositorio |
| V-10 | [E] | La auditoría presenta «once puntos» como obstáculo para una mejora de contribuciones indirectas. Es verdad que usan clasificación, pero **no se ha medido** cuántos cambiarían de resultado con valores distintos; hay que decir «dependen de la clasificación», no «quedarían sin efecto». Solo `MuscleWeekObserver` y las preguntas de recuperación atribuyen realmente solo a primarios |
| V-11 | [V] | Los DOI de documentos del proyecto (Lanza, Larsen, Bourne, Morin, Schoenfeld) **no estaban verificados** en ninguna tarea previa: la auditoría no los usa, pero el protocolo los registra como «sin verificar» |
| V-12 | [E] | La auditoría usa «ficha» y «base» para la documentación del proyecto (códigos P0/H1…) como si fuera procedencia; es **justificación por familia**, no por ejercicio y músculo. La auditoría ya lo distingue, pero conviene no citarla como «evidencia» en las fichas |

Ningún hallazgo de la auditoría se ha dado por bueno solo por aparecer allí: los verificados arriba lo están por script o consulta directa; el resto queda marcado [NR].
