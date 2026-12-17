# 01 · Revisión metodológica del expediente de contribuciones musculares

Fecha: 2026-12-17. Estado: documento nuevo, sin tocar los expedientes originales (PR #377, #378 y #379 intactas, sin commits).

## 0. Independencia y alcance

**Esta revisión no es independiente.** Quien la hace es el mismo que realizó la investigación de la PR #379 (F22, F26, F18-F20, F05/F07/F09, F01/F03) y el cierre de F23. No debe citarse como «revisión independiente» en ningún documento. Su valor es el de una **autocrítica estructurada con comprobaciones automáticas**, no el de un segundo criterio.

Por ese motivo se deja preparada una muestra para un segundo revisor: [04-MUESTRA-PARA-SEGUNDO-REVISOR.csv](04-MUESTRA-PARA-SEGUNDO-REVISOR.csv) (62 relaciones: las 19 A, 20 B limitadas, 6 contradictorias, 3 modeladas, 8 indirectas o insuficientes y 6 sin estudios, elegidas con semilla fija 20261217). Tiene columnas vacías para veredicto y comentario; los expedientes no se han modificado para prepararla.

Se revisaron las matrices de las diez familias (909 relaciones), los registros de referencias (93 nuevas más 92 de F23), los informes de cierre, el protocolo v0.5, el listado de decisiones pendientes y la correspondencia anatomía-motor de la PR #378. No se repitió ninguna búsqueda bibliográfica.

## 1. Comprobaciones realizadas (hechos)

| Comprobación | Resultado |
|---|---|
| Validador de familias y 14 pruebas | `RESULTADO: OK`; 14 pruebas OK (ya ejecutado en la PR #379) |
| Cifras agregadas recalculadas desde las matrices | 909 relaciones; A=19, B=145, C=745; coinciden con la PR #379 |
| Relaciones «sin estudios directos localizados» | 693 de 909 (76,2 %) |
| Cobertura del catálogo | 63 de 153 ejercicios (41 %: 60 de la PR #379 más 3 de F23). Quedan 28 familias sin investigar (p. ej. F27, F31, F33 con 7 ejercicios cada una) |
| Acceso a las fuentes | Registro nuevo: 93 de 93 «solo resumen (PubMed)». F23: 80 de 92 solo resumen, 6 texto parcial, 6 texto completo |
| Números del registro frente a los resúmenes guardados | 197 cifras comprobadas con una búsqueda automática en el texto del resumen. 0 discrepancias reales: las no coincidentes eran tamaños de muestra escritos con letras o sumas (7+7=14; 12+12=24) y valores redondeados (Zhu 2025, Hwang 2025) |
| Referencias usadas por alguna relación | 128 de 185 |
| Ejercicios del mapa que no existen en el catálogo, o al revés | 0 y 0 |

Lo que la comprobación numérica **no** demuestra: que cada afirmación cualitativa («mayor en…», «similar en…») sea fiel al estudio. Eso solo se comprobó por lectura de resumen en la investigación original y por la muestra del segundo revisor.

## 2. Evaluación por criterio

| # | Criterio | Valoración |
|---|---|---|
| 1 | Coherencia del protocolo entre familias | **Defecto material (D1)**: el criterio de A no es el mismo entre tren inferior y superior |
| 2 | Aplicación de los criterios de evidencia | Correcta en el vocabulario de siete estados, que el validador hace cumplir |
| 3 | Separación EMG, biomecánica, modelización, hipertrofia, indirecta | Buena: columnas separadas y el validador fuerza «indirecta → C». Reserva: «biomecánica específica» incluye dos relaciones de **modelo** (pájaro y face pull), que no son medida |
| 4 | Validez de A/B/C | Válidos como estados de **cierre documental**, no como escala de fuerza de evidencia. Se pierde información al agrupar escenarios 2 y 3 |
| 5 | Justificación de los umbrales | Los umbrales no están escritos en el protocolo (D1); en la práctica A se concedió con 2 a 8 referencias |
| 6 | Cohortes compartidas | Gestionado en F22 y F26 (Morin, Schellenberg, Collings). **No gestionado de forma sistemática en tren superior (D2)** |
| 7 | Calidad y trazabilidad | DOI/PMID únicos y con formato válido, 3 sin DOI. Acceso casi siempre a resumen. Retractaciones: el validador solo mira el título |
| 8 | Extrapolación entre variantes | Muy contenida: 693 relaciones sin estudios en lugar de heredadas; implementos no asignados cuando el resumen no los nombra |
| 9 | Músculos, cabezas y agrupaciones | Conjunto propio por familia en tren superior (4-9 filas) y 23 en inferior; filas de músculo completo (`PEC-MAYOR`, `TRI`) para resultados sin cabezas. La correspondencia con grupos del motor sigue pendiente |
| 10 | Cobertura real | 41 % del catálogo y 24 % de relaciones con algún estudio (216 de 909). No hay ninguna familia de brazos, espalda, gemelos ni core |
| 11 | Coherencia matrices, fichas, informes | Garantizada por el validador para cifras y estados; no para la redacción libre |
| 12 | Relaciones sin estudios | Tratadas como laguna, no como cero. Correcto |

## 3. Defectos y limitaciones

### Defectos materiales

**D1. El criterio A difiere entre tren inferior y superior.**
Hecho: en tren inferior, **6 de 14 A no tienen evidencia de tamaño muscular** (5 del peso muerto: `ISQ-BFL`, `GLU-MAX`, `QUA-RF`, `QUA-VAS`, `ERE-LUM`; y `QUA-VAS` de la sentadilla frontal). Se concedieron A por EMG concordante de varios estudios. En tren superior, la regla que apliqué exige tamaño y activación del mismo músculo; la EMG regional concordante se cerró como B.
Efecto cuantificado: con una regla uniforme de «EMG concordante en ≥ 3 estudios», 3 relaciones de tren superior pasarían de B a A (`bench-press` esternocostal, `chest-press-machine` pectoral, `incline-bench-press` pectoral); con la regla de tamaño y activación, 6 de tren inferior pasarían de A a B. La diferencia afecta a ≈ 9 de 909 relaciones.
Valoración sobre su introducción: la regla de tren superior es **defendible** (EMG no es hipertrofia, y es coherente con el principio del protocolo), pero **se introdujo durante la tanda** y no estaba aprobada. No es defendible haberla aplicado solo a una parte del expediente.
Corrección necesaria: **ninguna reclasificación de los expedientes**. Basta con que el modelo no consuma A/B/C como número y distinga dos subetiquetas de evidencia: «participación (EMG)» y «tamaño (hipertrofia)». Las matrices ya tienen esas columnas separadas, así que la distinción se puede derivar sin cambiar nada.

**D2. Posibles cohortes solapadas sin declarar en tren superior.**
Hecho: tres estudios del mismo grupo (Coratella, Tornatore, Longo) con 8 a 10 culturistas de competición figuran como independientes: REF-0016 (elevación lateral), REF-0017 (press trasnuca y máquina) y REF-0166 (press de banca y máquina de pecho). La revisión REF-0015 puede incluir REF-0016, como ya se anotó para REF-0107 en F22.
Efecto: `lateral-raise` `DEL-LAT` (A) descansa en el ensayo de hipertrofia de REF-0010 y en EMG de REF-0016 y REF-0015; si REF-0015 incluye REF-0016, la EMG es una sola fuente. La A se mantendría por la hipertrofia (n = 24), pero con menos margen.
Corrección necesaria: anotar el posible solapamiento en el registro cuando se decida. No cambia ninguna decisión del modelo.

### Defectos menores

- **M1.** La confianza («muy baja», «baja», «media») la asigné sin una regla reproducible. No debe usarse en el modelo.
- **M2.** El texto completo de McKenzie 2022 (fondos) no pudo leerse; el pectoral y el deltoides anterior quedaron como «evidencia insuficiente» o «sin estudios», que es lo prudente.
- **M3.** El implemento de varios estudios (REF-0009 de press de banca, Cha2020, Rod2020, Pao2010) no consta en el resumen; se anotó en cada relación.
- **M4.** La nomenclatura de las porciones del pectoral («esternoclavicular», «porción inferior») no equivale con certeza a `PEC-ESTCOS` o `PEC-COST`; se documentó en las relaciones afectadas.
- **M5.** Las filas «Sin estudios» comparten una frase fija de limitación; no distingue «no se buscó» de «se buscó y no se halló». La búsqueda fue una por tanda.

### Limitaciones que deben conservarse

1. Casi todo es EMG de superficie, sobre todo en varones jóvenes, en muestras de 6 a 30 personas.
2. EMG no es hipertrofia ni contribución cuantitativa; los porcentajes de MVIC no se comparan entre músculos.
3. 50 % de las relaciones B limitadas (73 de 145) se apoyan en **un solo estudio**.
4. No hay revisión independiente, validación profesional ni búsqueda sistemática.
5. Texto casi siempre limitado a resumen.

## 4. Sobre el criterio A de tren superior (pregunta expresa)

- **¿Es metodológicamente defendible?** Sí como criterio conservador, no como criterio retroactivamente aprobado. Evita presentar EMG regional contradictoria como respaldo.
- **¿Ha provocado diferencias de clasificación no justificadas?** Sí, pero pequeñas y acotadas (≈ 9 relaciones, apartado D1). No hay ningún caso donde cambie una decisión de producto, porque el modelo propuesto no usa A/B/C como entrada numérica.
- **Decisión que corresponde al responsable:** aprobar o rechazar la regla (propuesta: sustituir A/B/C por las dos subetiquetas, ver `02-MODELO-PROPUESTO.md` §4).

## 5. Veredicto

**APTO CON RESERVAS.**

- **Apto** porque lo que el modelo necesita del expediente —qué relaciones están documentadas, con qué tipo de evidencia y cuáles son una laguna— está bien separado, es trazable y está validado automáticamente.
- **Con reservas** porque: (1) A/B/C no son comparables entre tren inferior y superior (D1); (2) cohortes sin declarar (D2); (3) la revisión no es independiente y la fuente es casi siempre el resumen; (4) la cobertura es del 41 %.

### Decisiones que se pueden tomar con la evidencia actual

- No convertir A/B/C en coeficientes.
- Mantener la escala de recuento 0, 0,5 y 1 (el expediente no puede justificar escalones intermedios).
- Registrar la evidencia como metadato separado del recuento.
- Señalar, sin cambiarlos, los pocos coeficientes en conflicto con evidencia A (ver `02-MODELO-PROPUESTO.md` §6).

### Decisiones que **no** se pueden tomar

- Modificar un coeficiente a partir de una relación C o de una B de un solo estudio.
- Repartir el recuento entre cabezas del pectoral o del tríceps.
- Afirmar que dos ejercicios son equivalentes o no a partir de la ausencia de diferencia señalada.

### Correcciones necesarias

Ninguna para continuar. Si se quiere dejar el expediente preparado para el segundo revisor: anotar D2 en el registro y declarar D1 en el informe de la PR #379 (ya figura como decisión pendiente en la descripción de esa PR). **No se han realizado** porque no hay autorización expresa para tocar los documentos de investigación.
