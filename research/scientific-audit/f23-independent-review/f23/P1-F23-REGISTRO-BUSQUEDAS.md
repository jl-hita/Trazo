# P1-F23 · Registro de búsquedas bibliográficas

Fecha de todas las búsquedas: **17-12-2026**. Responsable: Revisor 1. Reproducible con las cadenas siguientes. **No es una revisión sistemática** (una sola persona, sin protocolo registrado, sin cribado doble); es una búsqueda amplia y documentada.

## 1. Bases y herramientas
| Fuente | Uso | Resultado |
|---|---|---|
| PubMed (E-utilities `esearch` + `efetch`) | 15 cadenas con campos [tiab] (tabla 2); hasta 60 identificadores por cadena | Correcto: 270 registros únicos recuperados |
| Europe PMC (API REST, `resultType=lite`, 40 por consulta) | 8 consultas (tabla 3); la búsqueda de texto falló de forma intermitente (HTTP 503 y tiempos de espera) | 7 de 8 consultas completadas; 1 sin resultado (*timeout*) |
| OpenAlex (API pública) | Búsquedas específicas de F23 (previstas) | **No completadas en la primera ronda** (HTTP 429, sin eludirlo); **completadas en la ronda de cierre** (apéndice A) una vez el servicio respondió con normalidad |
| Crossref | Verificación de DOI, título, correcciones y retractaciones de las 34 referencias nuevas | Correcto; un DOI de PubMed no coincide con Crossref (REF-0058) |
| Google Scholar | **No usado**: no ofrece interfaz automatizable permitida | — |
| Bibliografías de revisiones y artículos | Lectura de la sección de morfología longitudinal y de rumano/peso muerto rígido de Krause Neto 2026 (REF-0046) y de la introducción y discusión de Crawford 2025 (REF-0041) para contrastar la lista de estudios longitudinales | Sin estudios longitudinales adicionales de bisagra aparte de los de isquios |

## 2. PubMed (fecha 17-12-2026)
| Id | Cadena | Resultados |
|---|---|---|
| A1 | `("romanian deadlift"[tiab] OR "stiff-leg deadlift"[tiab] OR "stiff leg deadlift"[tiab] OR "stiff-legged deadlift"[tiab] OR "straight-leg deadlift"[tiab])` | 79 (recuperados 60) |
| A2 | `("good morning"[tiab]) AND (exercise[tiab] OR squat[tiab] OR deadlift[tiab] OR hamstring*[tiab])` | 8 (recuperados 8) |
| A3 | `(hamstring*[tiab]) AND (hypertrophy[tiab] OR "muscle volume"[tiab]) AND ("hip extension"[tiab] OR deadlift[tiab] OR hinge[tiab])` | 13 (recuperados 13) |
| A4 | `(hamstring*[tiab]) AND (electromyograph*[tiab] OR EMG[tiab]) AND (deadlift[tiab] OR "hip extension"[tiab] OR "good morning"[tiab])` | 95 (recuperados 60) |
| A5 | `("hip hinge"[tiab]) AND (muscle[tiab])` | 7 (recuperados 7) |
| A6 | `(deadlift[tiab]) AND (electromyograph*[tiab] OR EMG[tiab]) AND (erector*[tiab] OR "gluteus maximus"[tiab] OR "biceps femoris"[tiab])` | 54 (recuperados 54) |
| A7 | `(deadlift[tiab] OR "hip extension"[tiab]) AND ("adductor magnus"[tiab])` | 13 (recuperados 13) |
| A8 | `(hamstring*[tiab]) AND (exercise[tiab]) AND ("individual muscle"[tiab] OR "semitendinosus"[tiab]) AND (training[tiab]) AND (MRI[tiab] OR "magnetic resonance"[tiab] OR ultrasound[tiab])` | 23 (recuperados 23) |
| A9 | `(deadlift[tiab]) AND (musculoskeletal[tiab] OR "inverse dynamics"[tiab] OR biomechanic*[tiab]) AND (muscle[tiab])` | 33 (recuperados 33) |
| A10 | `("erector spinae"[tiab] OR "trunk extensor*"[tiab]) AND (hypertrophy[tiab]) AND (exercise[tiab] OR training[tiab])` | 12 (recuperados 12) |
| A11 | `(deadlift[tiab] OR "romanian deadlift"[tiab]) AND (hypertroph*[tiab])` | 39 (recuperados 39) |
| A12 | `("hip extension"[tiab] OR "back extension"[tiab]) AND hamstring*[tiab] AND (training[tiab]) AND (randomized[tiab] OR trial[tiab])` | 9 (recuperados 9) |
| A13 | `(gastrocnemius[tiab]) AND (deadlift[tiab] OR "hip extension"[tiab]) AND (electromyograph*[tiab] OR EMG[tiab])` | 33 (recuperados 33) |
| A14 | `(deadlift[tiab]) AND (rectus abdominis[tiab] OR "external oblique"[tiab] OR "core muscle*"[tiab]) AND (electromyograph*[tiab] OR EMG[tiab])` | 5 (recuperados 5) |
| A15 | `(deadlift[tiab] OR squat[tiab]) AND (quadriceps[tiab] OR "vastus"[tiab]) AND (romanian[tiab] OR stiff[tiab]) AND (electromyograph*[tiab] OR EMG[tiab])` | 6 (recuperados 6) |

## 3. Europe PMC (fecha 17-12-2026)
| Cadena | Resultados |
|---|---|
| `"romanian deadlift" AND (hypertrophy OR "muscle volume" OR "cross-sectional")` | 146 |
| `("romanian deadlift" OR "stiff-leg deadlift" OR "stiff leg deadlift") AND (electromyography OR EMG)` | 93 |
| `"good morning" AND (exercise OR barbell) AND (hamstring OR erector OR EMG)` | 46 |
| `("hip hinge" OR "hip-hinge") AND (muscle activation OR hypertrophy)` | error: The read operation timed out |
| `("romanian deadlift" OR "stiff-leg deadlift") AND ("erector spinae" OR lumbar OR multifidus)` | 81 |
| `("romanian deadlift" OR "stiff-leg deadlift") AND (gastrocnemius OR "adductor magnus" OR quadriceps)` | 150 |
| `("romanian deadlift") AND (dumbbell OR kettlebell) AND (barbell)` | 54 |
| `("hamstring" AND hypertrophy AND (deadlift OR "hip extension" OR "hip hinge") AND (MRI OR ultrasound))` | 181 |

## 4. Criterios de selección
**Incluidos como evidencia de F23:** estudios en humanos sobre peso muerto rumano, peso muerto con piernas rígidas o buenos días (con barra o implemento bilateral): entrenamiento longitudinal con medición de músculo (RM o ecografía), EMG, biomecánica o modelado; revisiones sistemáticas o críticas que los resumen.
**Incluidos como contexto (indirecta):** extensión de cadera, curl femoral, estudios de longitud muscular o anatomía funcional (aductor mayor) que informan sobre una relación concreta, siempre marcados como no heredables.
**Excluidos:** estudios de suplementación, cafeína, lesiones y rehabilitación clínica; rumano a una pierna o con volante como evidencia del bilateral (solo contexto); protocolos sin resultados; informes de caso; peso muerto convencional, sumo o con barra hexagonal (F22) salvo como contraste explícito; hip thrust y extensiones lumbares (F24, F25) salvo como contraste.

## 5. Cribado y lectura
- Registros únicos de PubMed recuperados: **270**; con título afín (rumano, rígido, buenos días, bisagra, isquios, erectores, aductor mayor…): **138**.
- Resúmenes leídos (todas las bases): **66** (incluye los de apoyo).
- Los candidatos de Europe PMC no incluidos en PubMed se cribaron por título; los afines se añadieron (p. ej. REF-0045); el resto se excluyó por ser clínico, de lesión o de otra familia.
- Referencias nuevas registradas: **53** (REF-0039 a REF-0091); textos completos consultados: **3** (Crawford 2025 y Coratella 2022, lectura dirigida); lectura parcial: **5**; solo resumen o metadatos: **45**. Además se usan referencias ya registradas en fases anteriores (incluido Kinoshita 2026 con texto completo y su material suplementario).
- Textos abiertos disponibles y no leídos (por tiempo, no por restricción): varios con PMC; constan en la columna `fuenteAccesoLegal`.

## 6. Qué no se pudo comprobar
- OpenAlex: ver apéndice A (completado en la ronda de cierre con 8 cadenas y citaciones).
- Búsquedas de preprints no realizadas.
- No se buscó literatura no inglesa más allá de lo que indexan las bases.
- Estudios sin resumen indexado o con títulos no afines pueden haberse omitido.
- No se leyó la fe de erratas de Bourne 2017 (REF-0011).

---

# Apéndice A · Ronda de cierre (17-12-2026)

Esta ronda responde a la petición de completar las búsquedas truncadas y de revisar la cobertura. No convierte la búsqueda en exhaustiva ni en revisión sistemática.

## A.1 OpenAlex (API pública, 50 resultados por consulta, relevancia)
| Cadena | Resultados totales |
|---|---|
| `"romanian deadlift"` | 1092 |
| `"stiff-leg deadlift" OR "stiff leg deadlift" OR "straight-leg deadlift"` | 426 |
| `"good morning exercise" OR "good-morning exercise"` | 93 |
| `"romanian deadlift" hypertrophy` | 407 |
| `"romanian deadlift" electromyography` | 279 |
| `"hip hinge" muscle` | 582 |
| `"adductor magnus" hip extension exercise` | 1123 |
| `"hamstring" hypertrophy "deadlift" MRI` | 210 |

Se cribaron por título los 50 primeros de cada cadena que no estaban ya revisados (111 candidatos con términos afines; la mayoría clínicos, rehabilitación, lesiones o de otras familias). Los pertinentes se leyeron a nivel de resumen y están en el registro (REF-0082 a REF-0088); OpenAlex no pagina más allá de los 50 resultados de relevancia de esta consulta, por lo que **la cobertura detrás de cada cadena no es completa**.

## A.2 Citaciones hacia delante (OpenAlex `cites:`)
| Estudio semilla | Citantes recuperados |
|---|---|
| Crawford 2025 (REF-0041) | 16 |
| Coratella 2022 (REF-0048) | 17 de 19 |
| Morin 2025 (REF-0039) | 5 |
| Morin 2026 (REF-0040) | 1 |
| Breed 2026 (REF-0065) | 9 |
| Krause Neto 2026 (REF-0046) | 0 |
| Collings 2023 (REF-0067) | 44 de 47 |

Se cribaron por título; los útiles que aportaron: Coratella 2025 (REF-0074), Collings 2025 (REF-0075). Schellenberg 2017 y Vigotsky 2015 no se pudieron resolver por PMID en OpenAlex en esta ronda, por lo que **no se hicieron sus citaciones hacia delante**.

## A.3 Citaciones hacia atrás (listas de referencias en OpenAlex)
Se cribaron por título las referencias de Crawford 2025 (66), Breed 2026 (48), Coratella 2022 (26), Morin 2025 (63), Krause Neto 2026 (63) y Collings 2023 (52). Aportaron: Schoenfeld 2015 (REF-0089), Kawama 2023 (REF-0090) y Pratt 2020 (REF-0091). Otros candidatos (extensión de cadera, entrenamiento excéntrico de isquios, sumo y convencional) pertenecen a otras familias.

## A.4 PubMed, cadenas adicionales B1–B11 (17-12-2026)
| Id | Cadena | Resultados |
|---|---|---|
| B1 | `("adductor magnus"[tiab]) AND ("moment arm"[tiab] OR "hip extension"[tiab] OR "muscle length"[tiab] OR "hip flexion"[tiab]) AND (extension OR extensor)` | 20 |
| B2 | `("adductor magnus"[tiab]) AND (deadlift[tiab] OR squat[tiab] OR "good morning"[tiab] OR hinge[tiab] OR "hip extension exercise"[tiab] OR bridge[tiab])` | 14 |
| B3 | `("adductor magnus"[tiab]) AND (hypertrophy[tiab] OR "muscle volume"[tiab]) AND (training[tiab] OR exercise[tiab])` | 9 |
| B4 | `("erector spinae"[tiab] OR "lumbar extensor"[tiab] OR multifidus[tiab]) AND (hypertrophy[tiab] OR "cross-sectional area"[tiab]) AND (deadlift[tiab] OR "Romanian deadlift"[tiab] OR "good morning"[tiab] OR "resistance training"[tiab])` | 9 |
| B5 | `("good morning"[tiab]) AND (exercise[tiab] OR barbell[tiab] OR squat[tiab]) AND (EMG[tiab] OR electromyograph*[tiab] OR kinematics[tiab] OR moment[tiab] OR hypertrophy[tiab] OR training[tiab])` | 5 |
| B6 | `("stiff-leg deadlift"[tiab] OR "stiff leg deadlift"[tiab] OR "Romanian deadlift"[tiab]) AND (gluteus[tiab] OR gluteal[tiab]) AND (hypertrophy[tiab] OR "muscle thickness"[tiab] OR "muscle volume"[tiab])` | 0 |
| B7 | `(deadlift[tiab] OR "hip hinge"[tiab]) AND ("semimembranosus"[tiab] OR "semitendinosus"[tiab]) AND (force[tiab] OR "musculoskeletal model*"[tiab] OR "muscle length"[tiab])` | 10 |
| B8 | `(hamstring[tiab]) AND ("muscle length"[tiab] OR "fascicle length"[tiab] OR "musculotendon"[tiab]) AND (deadlift[tiab] OR "hip extension"[tiab] OR "hip hinge"[tiab])` | 20 |
| B9 | `("Romanian deadlift"[tiab] OR "stiff-leg deadlift"[tiab]) AND (quadriceps[tiab] OR gastrocnemius[tiab] OR soleus[tiab] OR calf[tiab])` | 6 |
| B10 | `("Romanian deadlift"[tiab] OR "stiff-leg deadlift"[tiab] OR "good morning"[tiab]) AND ("rectus abdominis"[tiab] OR "external oblique"[tiab] OR "trunk muscles"[tiab] OR "core muscle*"[tiab] OR "latissimus"[tiab] OR trapezius[tiab] OR forearm[tiab] OR grip[tiab])` | 4 |
| B11 | `("quadratus lumborum"[tiab]) AND (deadlift[tiab] OR "good morning"[tiab] OR "hip hinge"[tiab] OR "Romanian deadlift"[tiab] OR "resistance exercise"[tiab])` | 2 |

B6 (rumano o peso muerto rígido con glúteo y su hipertrofia) devolvió 0 resultados: no existe ningún estudio indexado con esas condiciones.

## A.5 Europe PMC con paginación (cursorMark, 100 por página)
| Cadena | Resultados |
|---|---|
| `("hip hinge" OR "hip-hinge") AND (muscle activation OR hypertrophy)` | 171 (recuperados 171) |
| `("romanian deadlift" OR "stiff-leg deadlift" OR "stiff leg deadlift" OR "good morning exercise") AND (hypertrophy OR "muscle volume" OR "cross-sectional area" OR "muscle thickness")` | 175 (recuperados 175) |
| `"good morning" AND (barbell OR exercise) AND (electromyography OR EMG OR kinematics)` | None (recuperados 0) |

La cadena que falló por tiempo de espera en la primera ronda se repitió y devolvió 171 registros (todos recuperados); no aportó estudios nuevos pertinentes. La tercera cadena no devolvió contador (error de la consulta) y no se repitió.

## A.6 Herramientas no utilizadas
- Semantic Scholar: no se utilizó.
- Google Scholar: no se utilizó.
- Citaciones de Schellenberg 2017 y Vigotsky 2015 (hacia delante): no realizadas en la primera ronda; realizadas en la ronda de cierre (apéndice B).

## A.7 Estudios leídos en la ronda de cierre
Texto completo en PMC: Schellenberg 2013 (REF-0073; tablas 1 y 2). Resumen: el resto. Acceso restringido sin versión abierta: Marchiori 2021 (REF-0085; solo metadatos), Collings 2026 (REF-0020; resumen), Breed 2026 (REF-0065; resumen), Morin 2025 y 2026 (resúmenes). No se consultaron los textos disponibles en repositorios de las tesis (REF-0086).

---

# Apéndice B · Ronda de cierre científico (17-12-2026)

Todas las consultas son de la fecha indicada, con las API públicas sin autenticación y un agente genérico; ninguna se repitió para obtener otro resultado. No convierten la búsqueda en exhaustiva ni en revisión sistemática.

| Id | Base | Consulta exacta o criterio | Filtros | Resultados | Selección | Incorporado o descartado |
|---|---|---|---|---|---|---|
| CB-1 | Crossref | `GET /works/{DOI}` para los 83 DOI de las 91 referencias previas a REF-0092 | Ninguno | 83 respuestas | Comparar título del registro con el de Crossref | Discrepancias: REF-0073, REF-0079 y REF-0058 (DOI erróneos, corregidos); REF-0038 figura como retractada (ya registrada) |
| CB-2 | PubMed (E-utilities `esummary`) | Una petición con los 81 PMID del registro | `retmode=json` | 81 registros | Comparar título y DOI de PubMed con el registro | Coinciden todos los títulos; el DOI de PubMed de REF-0073 y REF-0079 difiere del registrado (corregido) |
| CB-3 | Europe PMC REST | `EXT_ID:{PMID} AND SRC:MED` para REF-0012, 0020, 0026, 0039, 0040, 0041, 0042, 0065, 0067, 0075, 0077 y 0090; `DOI:"10.21598/jkpnfa.2025.23.2.283"` para REF-0082 | `resultType=core` | 12 con registro; REF-0082: 0 | Lectura de resúmenes | REF-0082 no está en Europe PMC (resumen obtenido por OpenAlex) |
| CB-4 | OpenAlex | `GET /works/doi:10.21598/jkpnfa.2025.23.2.283` y de siete DOI candidatos | Ninguno | 8 obras | Lectura del resumen | Ver CB-6 |
| CB-5 | OpenAlex (citas hacia delante) | `filter=cites:{id}` para Schellenberg 2017 (W2734697288), Vigotsky 2015 (W2141710923), Schellenberg 2013 (W2073941154), Jaeggi 2024 (W4394563716) y Ju 2025 (W7118979205) | `per-page=200`, paginación completa | 31, 30, 30, 7 y 0 citantes (todos recuperados) | Cribado por título con los términos good morning, romanian, stiff, deadlift, hip hinge, hip extension, gluteus maximus y hamstring: 9, 17, 17, 1 y 0 candidatos | Ver CB-6 |
| CB-6 | Lectura de candidatos de CB-5 | Resumen de 7 candidatos | — | 7 | Aplicabilidad a F23 | **Incorporada:** REF-0092 (EMG del rumano frente al convencional, n = 15). **Ya registradas:** Sahinis 2025, Beyond Exercise Labels 2026, Biceps Femoris Activation 2021, Jaeggi 2024, Ju 2025, Schellenberg 2017 y Vigotsky 2015. **Descartadas:** artículo técnico de buenos días de Strength and Conditioning Journal 2023 (narrativo, sin datos); EMG de alta densidad de isquios (Hegyi 2018; el resumen no confirma rumano ni buenos días, sin comprobar); peso muerto unilateral frente a convencional 2021 (otro ejercicio); evaluación visual de movimientos lumbopélvicos 2021 (no mide contribución); tesis de ETH 2015 (mismos datos que REF-0073). Los demás candidatos de CB-5 se descartaron por título (peso muerto convencional, lesiones, rehabilitación u otros temas) sin leer su resumen |
| CB-7 | PubMed Central (`efetch`, texto) | PMC13588141, PMC11036218, PMC5513080 y PMC4304869 | Ninguno | 4 textos | Lectura dirigida | Crawford 2025, Jaeggi 2024, Schellenberg 2017 y Vigotsky 2015 (acceso abierto legal) |
| CB-8 | Crossref (búsqueda bibliográfica) | `query.bibliographic = «Exercises for the torso performed in a standing posture: spine and hip motion and motor patterns and spine load McGill 2009»`, 3 filas | `rows=3` | 3 | Primer resultado con título y autores coincidentes | DOI de REF-0058 |
| CB-9 | Repositorio de TRAZO (solo lectura) | `exercise-catalog.json` (tres ejercicios), enumeración `TrainingMuscleGroup`, documentos de contribuciones musculares y del motor | — | — | Composición de los grupos del motor | Sin definición de Forearms ni de otros grupos más allá del nombre |

## B.1 Limitaciones que permanecen
Semantic Scholar y Google Scholar siguen sin usarse. OpenAlex cubre solo las obras que indexa; el cribado de citantes fue por título. Quedan sin comprobar en texto completo: los resultados excéntricos de Ju 2025, el solapamiento de cohortes de Morin 2026 y de Collings 2023 y 2025, y la porción anterior-proximal del aductor mayor.

---

# Apéndice C · Cierre definitivo (17-12-2026)

No se realizó ninguna búsqueda nueva. Se registra una limitación (R-IND-01): para el rumano bilateral con mancuernas, la única consulta específica de la variante fue en Europe PMC, `("romanian deadlift") AND (dumbbell OR kettlebell) AND (barbell)` (54 resultados), que exige también el término «barbell» y pudo excluir estudios que solo usaron mancuernas. Ninguna cadena de PubMed incluye el término «dumbbell». Por tanto, la búsqueda específica de esta variante no se agotó y «Sin estudios directos localizados» no equivale a ausencia de estudios. Se asume como limitación documentada, no como tarea bloqueante.
