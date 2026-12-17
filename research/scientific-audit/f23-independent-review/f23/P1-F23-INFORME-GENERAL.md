# P1-F23 · Informe de investigación: peso muerto rumano con barra, con mancuernas y buenos días

Versión 2.1 (ronda de cierre científico y documental, ver apartado 10) · 17-12-2026 · Revisor 1. **Investigación P1 de F23 cerrada en esta ejecución; todas las conclusiones son provisionales; ninguna cuenta con revisión independiente; no se asigna ningún coeficiente.** Sin cambios en repositorios, catálogo, motor, seeds, base de datos, versiones ni documentos oficiales; la Fase 8 no está iniciada técnicamente.

Documentos del expediente: `P1-F23-MATRIZ-COBERTURA.csv` (matriz), `P1-F23-FICHAS-EJERCICIO-MUSCULO.md` (fichas), `P1-F23-COMPARACION-VARIANTES.md`, `P1-F23-COTEJOS-ESTUDIOS-PRIORITARIOS.md` y `P1-F23-COTEJOS-PLANTILLA.csv`, `P1-F23-REGISTRO-BUSQUEDAS.md`, `REGISTRO-FUENTES-CIENTIFICAS.csv`, `P1-F23-HISTORIAL-DE-CAMBIOS.md`, `P1-F23-DECISIONES-Y-EXCLUSIONES.md`, `P1-F23-LIMITACIONES-Y-PENDIENTES.md`, `P1-F23-RESUMEN-EJECUTIVO.md`; de la ronda de cierre: `P1-F23-REVISION-CRITICA-FINAL.md`, `P1-F23-REVISION-69-RELACIONES.csv` y `P1-F23-CORRESPONDENCIAS-ANATOMICAS.csv`.

## 1. Alcance
Tres ejercicios (`romanian-deadlift`, `dumbbell-romanian-deadlift`, `good-morning`) × 23 músculos o agrupaciones de la taxonomía vigente = 69 relaciones, sin agrupar músculos por el catálogo antiguo. Los tres se tratan por separado: no se hereda evidencia entre ellos (E2, E7). Exclusiones de frontera: peso muerto convencional, sumo, hexagonal y déficit (F22), puentes y empuje de cadera (F24), extensión lumbar en máquina (F25), curl femoral y nórdico (F26) y rumano a una pierna (no existe en el catálogo).

## 2. Auditoría del trabajo previo
Se revisaron el registro (38 referencias previas y las 34 de la primera entrega de F23), las fichas, la matriz y los documentos; se comprobó la existencia y los identificadores de las referencias (sin duplicados de refId, DOI ni PMID; DOI de McGill 2009 incorrecto en PubMed, identificada por PMID) y se contrastaron las afirmaciones con las fuentes. Resultado completo en `P1-F23-HISTORIAL-DE-CAMBIOS.md`: **9 correcciones (C-01 a C-09) y 5 confirmaciones (K-01 a K-05)**.

| Cuestión | Resultado de la comprobación |
|---|---|
| A · Aductor mayor | Ningún estudio mide el aductor mayor en rumano ni en buenos días. La contribución no se deduce del momento global de extensión de cadera. Capacidad anatómica: las porciones posterior y anterior-distal (> 80 % del volumen) tienen mayor brazo de momento para extensión que para aducción (REF-0077, posición neutra); el brazo de momento extensor del músculo (15 mm en posición anatómica, crece hasta ~75° de flexión) es muy inferior al del glúteo mayor (79 mm) y al de los isquios (61 mm) (REF-0076); el aductor mayor no es una unidad funcional homogénea (REF-0077 distingue tres porciones por la inserción de los fascículos y su resumen no describe la anterior-proximal): las porciones con capacidad de extensión son candidatas a participar, sin medida que lo confirme; EMG máxima en extensión isométrica (REF-0078, 0068, 0069); modelo de peso muerto convencional y sumo (REF-0020), no rumano. Estado **Evidencia indirecta, confianza muy baja**, impacto elevado |
| B · Fuerzas modeladas (1,6 y 1,9 PC) | Son picos de fuerza durante la fase excéntrica de 6 repeticiones al RPE ≥ 8, de un modelo neuromusculoesquelético guiado por EMG y RM, normalizados al peso corporal, con 20 participantes activos; el contraste del resumen es entre tareas dentro de cada músculo. No ordenan músculos entre sí ni equivalen a estímulo hipertrófico; no se usan para ello |
| C · Peso muerto con piernas rígidas | El +11,2 ± 12,7 % (media ± DE) del semimembranoso es de una variante con rodilla extendida y de no entrenados (REF-0012; resumen); se etiqueta así en todas las fichas y no se presenta como resultado del rumano. El modelo del propio grupo (REF-0040) no explica esa hipertrofia por la fuerza |
| D · Kinoshita 2026 | Las diferencias se apoyan en interacciones ejercicio × tiempo ajustadas por BH (glúteo mayor, glúteos y recto femoral < 0,001; aductor mayor 0,029). Un cambio dentro de una condición no se interpreta como superioridad. El IC de la diferencia de cambio excluye cero en glúteo mayor y glúteos, pero incluye cero en recto femoral, aductor mayor, aductores y total: la superioridad de la prensa sobre la extensión para el aductor mayor no queda firmemente establecida (Anexo A de `VERIFICACION-ESTADISTICA-PILOTOS.md`). El resultado no se traslada a F23 |

## 3. Búsqueda y fuentes
PubMed (15 + 11 cadenas), Europe PMC (8 + 3, con paginación), OpenAlex (8 cadenas, citaciones hacia delante y hacia atrás), Crossref (verificación). No se usaron Semantic Scholar ni Google Scholar. Detalle y limitaciones en `P1-F23-REGISTRO-BUSQUEDAS.md`. **No se presenta como exhaustiva**: una sola persona, relevancia en OpenAlex limitada a 50 por cadena, las citaciones hacia delante de Schellenberg 2013 y 2017, Vigotsky 2015, Jaeggi 2024 y Ju 2025 se realizaron en la ronda de cierre (apéndice B del registro de búsquedas); sigue sin usarse Semantic Scholar ni Google Scholar.
Referencias nuevas respecto a antes de F23: **54** (REF-0039 a REF-0092); texto completo 3, parcial 5, solo resumen o metadatos 46. Más Kinoshita 2026 con texto completo y suplemento (fase previa).

## 4. Resultados por ejercicio
Escenarios: **1** valoración cualitativa razonablemente defendible; **2** evidencia que solo permite conclusión provisional; **3** contradictoria; **4** la evidencia disponible no permite valorar la contribución; **5** no se ha podido investigar suficientemente. Los estados A / B / C son biomecánica o modelización, EMG o actividad aguda e hipertrofia longitudinal.

Escenarios por ejercicio: rumano con barra {1: 4, 2: 5, 4: 11, 5: 3}; rumano con mancuernas {4: 23}; buenos días {2: 8, 3: 1, 4: 11, 5: 3}. Estados globales (vocabulario de la ronda de cierre): Sin estudios directos localizados: 41, Evidencia directa limitada: 14, Evidencia insuficiente: 10, Evidencia indirecta: 2, Evidencia biomecánica/modelizada específica, de confianza muy baja: 1, Resultados contradictorios o dependientes de la técnica: 1. Impacto elevado: 16 relaciones. Ninguna relación queda sin buscar: «Sin estudios directos localizados» significa que las búsquedas realizadas no localizaron estudios directos y no es evidencia de ausencia de contribución; para el rumano con mancuernas la búsqueda específica no se agotó (R-IND-01).

### 4.1 Peso muerto rumano con barra
| taxId | Músculo | Estado global | A / B / C | Esc. | Confianza | Impacto elevado |
|---|---|---|---|---|---|---|
| ISQ-BFL | Bíceps femoral, cabeza larga | Evidencia directa limitada | directa limitada / directa consistente / insuficiente | 1 | Media | Sí |
| ISQ-BFC | Bíceps femoral, cabeza corta | Sin estudios directos localizados | Sin estudios directos localizados / Sin estudios directos localizados / Sin estudios directos localizados | 4 | Muy baja | No |
| ISQ-ST | Semitendinoso | Evidencia directa limitada | directa limitada / directa consistente / insuficiente | 1 | Media | Sí |
| ISQ-SM | Semimembranoso | Evidencia directa limitada | directa limitada / directa limitada / indirecta | 1 | Baja a Media | Sí |
| GLU-MAX | Glúteo mayor | Evidencia directa limitada | indirecta / directa consistente / Sin estudios directos localizados | 1 | Media | Sí |
| GLU-MED | Glúteo medio | Evidencia insuficiente | Sin estudios directos localizados / insuficiente / Sin estudios directos localizados | 5 | Muy baja | No |
| GLU-MIN | Glúteo menor | Sin estudios directos localizados | Sin estudios directos localizados / Sin estudios directos localizados / Sin estudios directos localizados | 4 | Muy baja | No |
| ADD-MAG | Aductor mayor (porciones isquiocondílea y pubofemoral) | Evidencia indirecta | indirecta / Sin estudios directos localizados / Sin estudios directos localizados | 2 | Muy baja | Sí |
| ADD-OTR | Aductores largo, breve, pectíneo y grácil | Sin estudios directos localizados | Sin estudios directos localizados / Sin estudios directos localizados / Sin estudios directos localizados | 4 | Muy baja | No |
| QUA-RF | Recto femoral | Evidencia directa limitada | directa limitada / directa limitada / Sin estudios directos localizados | 2 | Baja | No |
| QUA-VAS | Vastos (lateral, medial, intermedio) | Evidencia directa limitada | directa limitada / directa limitada / Sin estudios directos localizados | 2 | Baja | No |
| GAS | Gastrocnemio | Evidencia insuficiente | Sin estudios directos localizados / insuficiente / Sin estudios directos localizados | 4 | Muy baja | No |
| SOL | Sóleo | Sin estudios directos localizados | Sin estudios directos localizados / Sin estudios directos localizados / Sin estudios directos localizados | 4 | Muy baja | No |
| ERE-LUM | Erectores espinales lumbares | Evidencia directa limitada | indirecta / directa consistente / insuficiente | 2 | Media | Sí |
| ERE-TOR | Erectores espinales torácicos | Evidencia directa limitada | indirecta / directa limitada / Sin estudios directos localizados | 2 | Baja | No |
| MUL | Multífidos y estabilizadores profundos | Evidencia insuficiente | Sin estudios directos localizados / directa limitada / Sin estudios directos localizados | 4 | Muy baja | No |
| CUAD-LUM | Cuadrado lumbar | Sin estudios directos localizados | Sin estudios directos localizados / Sin estudios directos localizados / Sin estudios directos localizados | 4 | Muy baja | No |
| RA | Recto abdominal | Evidencia insuficiente | Sin estudios directos localizados / insuficiente / Sin estudios directos localizados | 5 | Muy baja | No |
| OBL | Oblicuos externo e interno | Evidencia insuficiente | Sin estudios directos localizados / insuficiente / Sin estudios directos localizados | 5 | Muy baja | No |
| TVA | Transverso del abdomen | Sin estudios directos localizados | Sin estudios directos localizados / Sin estudios directos localizados / Sin estudios directos localizados | 4 | Muy baja | No |
| LAT | Dorsal ancho | Sin estudios directos localizados | Sin estudios directos localizados / Sin estudios directos localizados / Sin estudios directos localizados | 4 | Muy baja | No |
| TRAP | Trapecio (porciones superior, media e inferior) | Sin estudios directos localizados | Sin estudios directos localizados / Sin estudios directos localizados / Sin estudios directos localizados | 4 | Muy baja | No |
| ANT | Antebrazo y agarre (braquiorradial, flexores y extensores) | Sin estudios directos localizados | Sin estudios directos localizados / Sin estudios directos localizados / Sin estudios directos localizados | 4 | Muy baja | No |

### 4.2 Buenos días con barra
| taxId | Músculo | Estado global | A / B / C | Esc. | Confianza | Impacto elevado |
|---|---|---|---|---|---|---|
| ISQ-BFL | Bíceps femoral, cabeza larga | Evidencia directa limitada | directa limitada / directa limitada / Sin estudios directos localizados | 2 | Baja | Sí |
| ISQ-BFC | Bíceps femoral, cabeza corta | Evidencia biomecánica/modelizada específica, de confianza muy baja | Evidencia biomecánica/modelizada específica, de confianza muy baja / Sin estudios directos localizados / Sin estudios directos localizados | 2 | Muy baja | No |
| ISQ-ST | Semitendinoso | Evidencia directa limitada | directa limitada / directa limitada / Sin estudios directos localizados | 2 | Baja | No |
| ISQ-SM | Semimembranoso | Evidencia insuficiente | directa limitada / insuficiente / Sin estudios directos localizados | 5 | Muy baja | No |
| GLU-MAX | Glúteo mayor | Resultados contradictorios o dependientes de la técnica | Resultados contradictorios o dependientes de la técnica / directa limitada / Sin estudios directos localizados | 3 | Muy baja | Sí |
| GLU-MED | Glúteo medio | Evidencia insuficiente | insuficiente / insuficiente / Sin estudios directos localizados | 4 | Muy baja | No |
| GLU-MIN | Glúteo menor | Sin estudios directos localizados | Sin estudios directos localizados / Sin estudios directos localizados / Sin estudios directos localizados | 4 | Muy baja | No |
| ADD-MAG | Aductor mayor (porciones isquiocondílea y pubofemoral) | Evidencia indirecta | indirecta / Sin estudios directos localizados / Sin estudios directos localizados | 2 | Muy baja | Sí |
| ADD-OTR | Aductores largo, breve, pectíneo y grácil | Sin estudios directos localizados | Sin estudios directos localizados / Sin estudios directos localizados / Sin estudios directos localizados | 4 | Muy baja | No |
| QUA-RF | Recto femoral | Evidencia directa limitada | directa limitada / insuficiente / Sin estudios directos localizados | 2 | Baja | No |
| QUA-VAS | Vastos (lateral, medial, intermedio) | Evidencia directa limitada | directa limitada / insuficiente / Sin estudios directos localizados | 2 | Baja | No |
| GAS | Gastrocnemio | Evidencia insuficiente | Sin estudios directos localizados / insuficiente / Sin estudios directos localizados | 4 | Muy baja | No |
| SOL | Sóleo | Sin estudios directos localizados | Sin estudios directos localizados / Sin estudios directos localizados / Sin estudios directos localizados | 4 | Muy baja | No |
| ERE-LUM | Erectores espinales lumbares | Evidencia directa limitada | directa limitada / directa limitada / Sin estudios directos localizados | 2 | Media | Sí |
| ERE-TOR | Erectores espinales torácicos | Evidencia directa limitada | indirecta / directa limitada / Sin estudios directos localizados | 2 | Baja | No |
| MUL | Multífidos y estabilizadores profundos | Sin estudios directos localizados | Sin estudios directos localizados / Sin estudios directos localizados / Sin estudios directos localizados | 4 | Muy baja | No |
| CUAD-LUM | Cuadrado lumbar | Sin estudios directos localizados | Sin estudios directos localizados / Sin estudios directos localizados / Sin estudios directos localizados | 4 | Muy baja | No |
| RA | Recto abdominal | Evidencia insuficiente | Sin estudios directos localizados / insuficiente / Sin estudios directos localizados | 5 | Muy baja | No |
| OBL | Oblicuos externo e interno | Evidencia insuficiente | Sin estudios directos localizados / insuficiente / Sin estudios directos localizados | 5 | Muy baja | No |
| TVA | Transverso del abdomen | Sin estudios directos localizados | Sin estudios directos localizados / Sin estudios directos localizados / Sin estudios directos localizados | 4 | Muy baja | No |
| LAT | Dorsal ancho | Sin estudios directos localizados | Sin estudios directos localizados / Sin estudios directos localizados / Sin estudios directos localizados | 4 | Muy baja | No |
| TRAP | Trapecio (porciones superior, media e inferior) | Sin estudios directos localizados | Sin estudios directos localizados / Sin estudios directos localizados / Sin estudios directos localizados | 4 | Muy baja | No |
| ANT | Antebrazo y agarre (braquiorradial, flexores y extensores) | Sin estudios directos localizados | Sin estudios directos localizados / Sin estudios directos localizados / Sin estudios directos localizados | 4 | Muy baja | No |

### 4.3 Peso muerto rumano con mancuernas
| taxId | Músculo | Estado global | A / B / C | Esc. | Confianza | Impacto elevado |
|---|---|---|---|---|---|---|
| ISQ-BFL | Bíceps femoral, cabeza larga | Sin estudios directos localizados | Sin estudios directos localizados / Sin estudios directos localizados / Sin estudios directos localizados | 4 | Muy baja | Sí |
| ISQ-BFC | Bíceps femoral, cabeza corta | Sin estudios directos localizados | Sin estudios directos localizados / Sin estudios directos localizados / Sin estudios directos localizados | 4 | Muy baja | No |
| ISQ-ST | Semitendinoso | Sin estudios directos localizados | Sin estudios directos localizados / Sin estudios directos localizados / Sin estudios directos localizados | 4 | Muy baja | Sí |
| ISQ-SM | Semimembranoso | Sin estudios directos localizados | Sin estudios directos localizados / Sin estudios directos localizados / Sin estudios directos localizados | 4 | Muy baja | Sí |
| GLU-MAX | Glúteo mayor | Sin estudios directos localizados | Sin estudios directos localizados / Sin estudios directos localizados / Sin estudios directos localizados | 4 | Muy baja | Sí |
| GLU-MED | Glúteo medio | Sin estudios directos localizados | Sin estudios directos localizados / Sin estudios directos localizados / Sin estudios directos localizados | 4 | Muy baja | No |
| GLU-MIN | Glúteo menor | Sin estudios directos localizados | Sin estudios directos localizados / Sin estudios directos localizados / Sin estudios directos localizados | 4 | Muy baja | No |
| ADD-MAG | Aductor mayor (porciones isquiocondílea y pubofemoral) | Sin estudios directos localizados | Sin estudios directos localizados / Sin estudios directos localizados / Sin estudios directos localizados | 4 | Muy baja | Sí |
| ADD-OTR | Aductores largo, breve, pectíneo y grácil | Sin estudios directos localizados | Sin estudios directos localizados / Sin estudios directos localizados / Sin estudios directos localizados | 4 | Muy baja | No |
| QUA-RF | Recto femoral | Sin estudios directos localizados | Sin estudios directos localizados / Sin estudios directos localizados / Sin estudios directos localizados | 4 | Muy baja | No |
| QUA-VAS | Vastos (lateral, medial, intermedio) | Sin estudios directos localizados | Sin estudios directos localizados / Sin estudios directos localizados / Sin estudios directos localizados | 4 | Muy baja | No |
| GAS | Gastrocnemio | Sin estudios directos localizados | Sin estudios directos localizados / Sin estudios directos localizados / Sin estudios directos localizados | 4 | Muy baja | No |
| SOL | Sóleo | Sin estudios directos localizados | Sin estudios directos localizados / Sin estudios directos localizados / Sin estudios directos localizados | 4 | Muy baja | No |
| ERE-LUM | Erectores espinales lumbares | Sin estudios directos localizados | Sin estudios directos localizados / Sin estudios directos localizados / Sin estudios directos localizados | 4 | Muy baja | Sí |
| ERE-TOR | Erectores espinales torácicos | Sin estudios directos localizados | Sin estudios directos localizados / Sin estudios directos localizados / Sin estudios directos localizados | 4 | Muy baja | No |
| MUL | Multífidos y estabilizadores profundos | Sin estudios directos localizados | Sin estudios directos localizados / Sin estudios directos localizados / Sin estudios directos localizados | 4 | Muy baja | No |
| CUAD-LUM | Cuadrado lumbar | Sin estudios directos localizados | Sin estudios directos localizados / Sin estudios directos localizados / Sin estudios directos localizados | 4 | Muy baja | No |
| RA | Recto abdominal | Sin estudios directos localizados | Sin estudios directos localizados / Sin estudios directos localizados / Sin estudios directos localizados | 4 | Muy baja | No |
| OBL | Oblicuos externo e interno | Sin estudios directos localizados | Sin estudios directos localizados / Sin estudios directos localizados / Sin estudios directos localizados | 4 | Muy baja | No |
| TVA | Transverso del abdomen | Sin estudios directos localizados | Sin estudios directos localizados / Sin estudios directos localizados / Sin estudios directos localizados | 4 | Muy baja | No |
| LAT | Dorsal ancho | Sin estudios directos localizados | Sin estudios directos localizados / Sin estudios directos localizados / Sin estudios directos localizados | 4 | Muy baja | No |
| TRAP | Trapecio (porciones superior, media e inferior) | Sin estudios directos localizados | Sin estudios directos localizados / Sin estudios directos localizados / Sin estudios directos localizados | 4 | Muy baja | No |
| ANT | Antebrazo y agarre (braquiorradial, flexores y extensores) | Sin estudios directos localizados | Sin estudios directos localizados / Sin estudios directos localizados / Sin estudios directos localizados | 4 | Muy baja | No |

Estos estados no son coeficientes ni se convierten en ellos.

## 5. Comparación entre variantes
Ver `P1-F23-COMPARACION-VARIANTES.md`. Resumen: no hay estudios que comparen directamente las tres variantes; lo demostrado son diferencias entre buenos días y peso muerto convencional (rodilla ≈ 5° frente a ≈ 108°; cadera ≈ 75° frente a ≈ 103° de flexión máxima con 25 % del peso corporal; momento de cadera 1,63 frente a 1,40 N·m/PC), entre rumano, rumano sobre escalón y peso muerto con piernas rígidas (EMG) y entre rumano tradicional y landmine (sin diferencias detectables en EMG, sin análisis de equivalencia). El rumano con mancuernas no hereda nada del rumano con barra.

## 6. Suficiencia de la investigación
**Bien cubierto:** participación de isquios en el rumano (EMG consistente en varios estudios y un modelo con RM); activación moderada a alta del glúteo mayor en rumano y peso muerto con piernas rígidas; baja activación relativa del cuádriceps; activación de erectores en buenos días y su dependencia de la carga; cinemática y momentos de buenos días.
**Con lagunas:** hipertrofia de cualquier músculo salvo isquios (y esta con variantes, no con el rumano estándar); glúteo mayor en hipertrofia; aductor mayor (sin medida alguna en los ejercicios); erectores y multífidos (sin hipertrofia ni separación entre función estabilizadora y estímulo dinámico); abdominales y cuadrado lumbar; gemelos y sóleo; dorsal ancho, trapecio y antebrazo.
**Ejercicios sin estudios directos:** rumano con mancuernas (ninguno); buenos días (ninguno de hipertrofia; EMG y modelado escasos y discrepantes para el glúteo mayor).
**Conclusiones que dependen sobre todo de EMG o modelado:** casi todas; la activación no demuestra hipertrofia y la fuerza modelada no demuestra estímulo (E4); la concordancia entre ordenar por EMG y por fuerza modelada es baja en glúteos (REF-0075).
**Estudios adicionales especialmente valiosos:** ensayos con medición por músculo (RM) de rumano, buenos días y rumano con mancuernas frente a control y entre sí, con glúteo mayor, aductor mayor y erectores; EMG y modelado de aductor mayor en el rumano; estudios comparativos barra–mancuernas; replicación independiente de Morin 2025 con el rumano.
**Revisión independiente necesaria:** las 16 relaciones de impacto elevado; las interpretaciones de estudios leídos solo en resumen; la lectura de Kinoshita 2026 y de la discrepancia IC–texto; la inferencia sobre el aductor mayor.
**Limitaciones de acceso o búsqueda que impiden cerrar:** ver `P1-F23-LIMITACIONES-Y-PENDIENTES.md` (en particular, 46 de 54 referencias nuevas solo a nivel de resumen o metadatos, Marchiori 2021 sin acceso, ausencia de Semantic Scholar y Google Scholar, citaciones hacia delante incompletas).

**Consecuencia para una decisión futura:** con esta evidencia el expediente permite afirmar la participación activa de isquios y glúteo mayor en el rumano, y poco más con fundamento. No se recomienda completar los huecos con valores arbitrarios.

## 7. Preparación para segunda revisión independiente
Está **listo para una segunda revisión parcial**: cada conclusión cita refId, las referencias tienen DOI o PMID, acceso y estado, los cotejos están por ítem (`P1-F23-COTEJOS-PLANTILLA.csv`) y el historial de cambios identifica lo corregido. No está listo para una revisión completa de las lecturas de resumen, que deberían hacerse sobre los textos completos. Todas las revisiones independientes figuran como «Pendiente».

## 8. Decisiones que podrían plantearse después (no adoptadas ni ejecutadas)
- Si el responsable acepta que la evidencia justifica una valoración cualitativa para los isquios y el glúteo mayor del rumano con barra, y no para el resto.
- Si se encarga una revisión independiente de las 16 relaciones de impacto elevado antes de cualquier uso.
- Si se obtienen los textos completos pendientes antes de dar por cerrada la lectura.
- Si se pide un estudio específico de aductor mayor y erectores.
- Si el rumano con mancuernas se considera «sin evidencia propia» hasta que exista comparación.
- Si el contraste entre la evidencia y los valores actuales del catálogo se aborda en una fase posterior del proyecto, con revisión independiente previa.

## 9. Control de calidad
| Comprobación | Resultado |
|---|---|
| Ejercicios de F23 cubiertos | 3 de 3, verificados contra el inventario |
| Relaciones consideradas | 69 en la matriz |
| Referencias duplicadas o mal identificadas | Sin duplicados de refId, DOI ni PMID; tres DOI corregidos en la ronda de cierre (REF-0073, REF-0079 y REF-0058); Bourne 2017 reclasificada (F25) |
| Cifras frente a fuentes | Cifras de resumen o de texto completo indicadas como tales; sin cálculo propio salvo ηp² de Coratella |
| Dentro de condición frente a entre condiciones | Revisado en cada cotejo y en Kinoshita |
| Equivalencia | Ningún estudio del lote la analizó; «sin diferencia» se registra como compatible con ausencia de diferencia detectable |
| Ausencia de evidencia | «Evidencia insuficiente» no se interpreta como ausencia de participación |
| Trazabilidad | Cada conclusión enlaza a refId; la mayoría de las cifras proceden de resumen o de tablas de texto completo (REF-0073, REF-0048, REF-0041) |
| Aspectos no verificables | Lista en `P1-F23-LIMITACIONES-Y-PENDIENTES.md` |

## 10. Ronda de cierre científico y documental (17-12-2026)

Detalle en `P1-F23-REVISION-CRITICA-FINAL.md`, `P1-F23-HISTORIAL-DE-CAMBIOS.md` (C-10 a C-27 y K-06 a K-10) y `P1-F23-REVISION-69-RELACIONES.csv`. No hay revisión independiente humana: todas las conclusiones siguen siendo provisionales.

- **Correcciones factuales:** tres DOI erróneos en el registro (REF-0073, REF-0079 y REF-0058); el estudio de Ju 2025 sí midió el EMG del glúteo mayor; Crawford 2025 no permite atribuir el aumento del área de sección al rumano; el catálogo no lista el antebrazo en el rumano con barra ni en los buenos días.
- **Cohortes:** REF-0012 y REF-0039 son el mismo ensayo (36 personas); REF-0040 probablemente comparte sus datos crónicos; REF-0064 reutiliza los datos de REF-0073; REF-0067 y REF-0075 posiblemente comparten muestra. No se cuentan como estudios independientes.
- **Terminología:** vocabulario unificado (seis estados) y desaparición de «No investigado».
- **ANT:** no es un grupo motor de TRAZO, sino la etiqueta de F23 para antebrazo y agarre; el grupo del motor es Forearms, sin composición documentada: correspondencia pendiente de definición del responsable del producto.
- **Las 69 relaciones** se revisaron una a una; resultado: rumano con barra {'Evidencia directa limitada': 8, 'Sin estudios directos localizados': 9, 'Evidencia insuficiente': 5, 'Evidencia indirecta': 1}; rumano con mancuernas {'Sin estudios directos localizados': 23}; buenos días {'Evidencia directa limitada': 6, 'Evidencia insuficiente': 6, 'Resultados contradictorios o dependientes de la técnica': 1, 'Sin estudios directos localizados': 9, 'Evidencia indirecta': 1}.
- **Sin cambios** en el catálogo, el motor, el seed, la base de datos, Android, coeficientes ni documentación oficial; no se propone ningún coeficiente.

## 11. Cierre de F23 (observaciones independientes)
Véase `P1-F23-CIERRE-FINAL.md`: criterio A/B/C, tratamiento de R-IND-01 a R-IND-04 (C-28 a C-31) y conclusiones por relación.
