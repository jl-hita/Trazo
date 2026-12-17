# P1-F23 · Limitaciones, contradicciones y cuestiones pendientes

Versión 2.0 (cierre) · 17-12-2026 · Revisor 1.

## 1. Limitaciones de la búsqueda
- No es exhaustiva ni sistemática: una persona, sin protocolo registrado ni cribado doble.
- OpenAlex devuelve los 50 resultados más relevantes por cadena; no se paginó más. La primera ronda sufrió HTTP 429 (no eludido); la ronda de cierre se completó.
- Semantic Scholar y Google Scholar no se utilizaron.
- Citaciones hacia delante de Schellenberg 2017 y Vigotsky 2015: no realizadas (no resueltas por PMID en OpenAlex).
- Europe PMC: la tercera cadena de la ronda de cierre no devolvió contador y no se repitió.
- Preprints y literatura gris solo ocasionales (resúmenes de congreso y una tesis).
- No se leyó el texto de Collings 2025 (REF-0075) más allá del resumen.

## 2. Limitaciones de acceso
- Referencias nuevas desde REF-0039: **53**; texto completo **3** (Crawford 2025, Coratella 2022, Schellenberg 2013), parcial **5**, solo resumen o metadatos **45**. Kinoshita 2026 se leyó completo en la fase previa.
- Sin acceso legal localizado: Marchiori 2021 (REF-0085; ni resumen), Collings 2026 (REF-0020), Breed 2026 (REF-0065), Morin 2025 y 2026 (solo resumen), McGill 2009 (solo resumen).
- Algunos textos abiertos de PubMed Central o de repositorios existen y no se leyeron (Arin-Bal 2026, Jurik 2025 y otros): la conclusión que dependa de ellos queda limitada.
- Para los estudios de solo resumen no se leyeron tablas, figuras ni suplementos: no se pueden comprobar IC, ajustes por multiplicidad ni datos por región.

## 3. Contradicciones y discrepancias
| Ítem | Detalle | Tratamiento |
|---|---|---|
| Glúteo mayor en buenos días | Dos modelos musculoesqueléticos discrepan (REF-0064 y REF-0026) | Evidencia contradictoria; no se promedia (E8) |
| Semitendinoso frente a bíceps femoral | Estudios individuales y un metaanálisis (REF-0074) no coinciden | Sin orden fiable de activación entre cabezas |
| EMG frente a hipertrofia selectiva | Mayor activación del semitendinoso con hipertrofia selectiva del semimembranoso en el peso muerto con piernas rígidas | No se pasa de EMG a hipertrofia (E4) |
| Kinoshita 2026 | Texto (P < 0,001 en recto femoral, aductor mayor, aductores y total) frente a IC del suplemento que incluyen cero | Registrada; aductor mayor en confianza baja |
| Coratella 2022 | ηp² publicadas inconsistentes con las F | Anotada en el cotejo |
| Morin 2025 (JSCR) | «Sin diferencia» con p = 0,06 e IC que no incluye cero | Anotada en el cotejo |
| Delgado 2019 | Interpreta p = 0,285 (n = 8) como equivalencia | Rechazada |
| REF-0058 McGill 2009 | DOI de PubMed no coincide con Crossref | Identificada solo por PMID |

## 4. Limitaciones de la evidencia
- **Hipertrofia:** solo isquios y con variantes (peso muerto con piernas rígidas en no entrenados; rumano excéntrico sin control). Cero estudios para glúteo mayor, aductor mayor, erectores, cuádriceps, gemelos y resto.
- **Rumano con mancuernas:** cero estudios directos; no se hereda del de barra.
- **Buenos días:** biomecánica (Schellenberg 2013, texto completo), EMG con carga (Vigotsky 2015) y rotación (REF-0082, resumen) y dos modelos; sin hipertrofia ni comparación con rumano.
- **Aductor mayor:** ninguna medida en F23; solo anatomía, EMG isométrica y modelos de peso muerto convencional y sumo.
- **Función estabilizadora frente a estímulo dinámico** (erectores, abdominales, glúteo medio): no distinguible con la evidencia disponible.
- **Fuerza modelada ≠ estímulo; momento articular ≠ contribución muscular; EMG ≠ hipertrofia.**
- La mayoría de los estudios EMG tienen n entre 8 y 20 y normalización por MVIC en una sola posición.

## 5. Cuestiones pendientes
1. Revisión independiente de las 16 relaciones de impacto elevado y de los estudios leídos solo en resumen.
2. Lectura de los textos completos pendientes (Morin 2025 y 2026, Breed 2026, Collings 2025 y 2026, Jurik 2025, Yona 2026, Krause Neto 2025, McGill 2009, tesis QUT).
3. Obtener Marchiori 2021 (rugby, peso muerto con piernas rígidas) por vía legal.
4. Ejecutar Semantic Scholar y las citaciones hacia delante pendientes.
5. Comprobar la errata de Bourne 2017.
6. Decisiones de producto (coeficientes, catálogo, motor): fuera del alcance y no tomadas.
