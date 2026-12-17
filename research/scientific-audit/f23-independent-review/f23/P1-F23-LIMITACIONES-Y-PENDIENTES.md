# P1-F23 · Limitaciones, contradicciones y cuestiones pendientes

Versión 2.1 (ronda de cierre científico) · 17-12-2026 · Revisor 1.

## 1. Limitaciones de la búsqueda
- No es exhaustiva ni sistemática: una persona, sin protocolo registrado ni cribado doble.
- OpenAlex devuelve los 50 resultados más relevantes por cadena; no se paginó más. La primera ronda sufrió HTTP 429 (no eludido); la ronda de cierre se completó.
- Semantic Scholar y Google Scholar no se utilizaron.
- Citaciones hacia delante de Schellenberg 2013 y 2017, Vigotsky 2015, Jaeggi 2024 y Ju 2025: realizadas en la ronda de cierre mediante OpenAlex por DOI (apéndice B del registro de búsquedas); cribado por título y lectura de resumen solo de los candidatos seleccionados; el resto no se leyó. No se consultaron otras bases de citas.
- Europe PMC: la tercera cadena de la ronda de cierre no devolvió contador y no se repitió.
- Preprints y literatura gris solo ocasionales (resúmenes de congreso y una tesis).
- No se leyó el texto de Collings 2025 (REF-0075) más allá del resumen.

## 2. Limitaciones de acceso
- Referencias nuevas desde REF-0039: **54**; texto completo **3** (Crawford 2025, Coratella 2022, Schellenberg 2013), parcial **5**, solo resumen o metadatos **46**. Kinoshita 2026 se leyó completo en la fase previa.
- Sin acceso legal localizado: Marchiori 2021 (REF-0085; ni resumen), Collings 2026 (REF-0020), Breed 2026 (REF-0065), Morin 2025 y 2026 (solo resumen), McGill 2009 (solo resumen), Takahashi 2025 (REF-0077) y Ju 2025 (REF-0082; solo resumen).
- Algunos textos abiertos de PubMed Central o de repositorios existen y no se leyeron (Arin-Bal 2026, Jurik 2025 y otros): la conclusión que dependa de ellos queda limitada.
- Para los estudios de solo resumen no se leyeron tablas, figuras ni suplementos: no se pueden comprobar IC, ajustes por multiplicidad ni datos por región.

## 3. Contradicciones y discrepancias
| Ítem | Detalle | Tratamiento |
|---|---|---|
| Glúteo mayor en buenos días | Dos modelos musculoesqueléticos discrepan (REF-0064 y REF-0026) | Resultados contradictorios o dependientes de la técnica; no se promedian (E8) |
| Semitendinoso frente a bíceps femoral | Estudios individuales y un metaanálisis (REF-0074) no coinciden | Sin orden fiable de activación entre cabezas |
| EMG frente a hipertrofia selectiva | Mayor activación del semitendinoso con hipertrofia selectiva del semimembranoso en el peso muerto con piernas rígidas | No se pasa de EMG a hipertrofia (E4) |
| Kinoshita 2026 | Texto (P < 0,001 en recto femoral, aductor mayor, aductores y total) frente a IC del suplemento que incluyen cero | Registrada; aductor mayor en confianza baja |
| Coratella 2022 | ηp² publicadas inconsistentes con las F | Anotada en el cotejo |
| Morin 2025 (JSCR) | «Sin diferencia» con p = 0,06 e IC que no incluye cero | Anotada en el cotejo |
| Delgado 2019 | Interpreta p = 0,285 (n = 8) como equivalencia | Rechazada |
| REF-0058 McGill 2009 | DOI de PubMed no coincide con Crossref | Corregido en la ronda de cierre (C-12) por coincidencia de título y autores en Crossref; identificada además por PMID |
| REF-0073 y REF-0079 | DOI del registro pertenecían a otros artículos | Corregidos (C-10 y C-11) |
| Ju 2025 (REF-0082) frente a las fichas de buenos días | Las fichas decían «sin EMG de glúteo mayor»; el estudio lo midió | Corregido (C-13); la cifra de la fase excéntrica no figura en el resumen y no se ha podido comprobar |
| Cohortes duplicadas | REF-0012 y REF-0039 (mismo ensayo); REF-0064 y REF-0073 (mismos datos); REF-0040 (probable); REF-0067 y REF-0075 (posible) | No se cuentan como estudios independientes (C-16 a C-18) |

## 4. Limitaciones de la evidencia
- **Hipertrofia:** solo isquios y con variantes (peso muerto con piernas rígidas en no entrenados; rumano excéntrico sin control). Cero estudios para glúteo mayor, aductor mayor, erectores, cuádriceps, gemelos y resto.
- **Rumano con mancuernas:** cero estudios directos; no se hereda del de barra.
- **Buenos días:** biomecánica (Schellenberg 2013, texto completo), EMG con carga (Vigotsky 2015) y rotación (REF-0082, resumen) y dos modelos; sin hipertrofia ni comparación con rumano.
- **Aductor mayor:** ninguna medida en F23; solo anatomía, EMG isométrica y modelos de peso muerto convencional y sumo.
- **Función estabilizadora frente a estímulo dinámico** (erectores, abdominales, glúteo medio): no distinguible con la evidencia disponible.
- **Fuerza modelada ≠ estímulo; momento articular ≠ contribución muscular; EMG ≠ hipertrofia.**
- La mayoría de los estudios EMG tienen n entre 8 y 20 y normalización por MVIC en una sola posición.

## 5. Cuestiones pendientes
1. Revisión independiente de las 16 relaciones de impacto elevado y de los estudios leídos solo en resumen (no realizada).
2. Lectura de los textos completos pendientes (Morin 2025 y 2026, Breed 2026, Collings 2025 y 2026, Jurik 2025, Yona 2026, Krause Neto 2025, McGill 2009, tesis QUT).
3. Obtener Marchiori 2021 (rugby, peso muerto con piernas rígidas) por vía legal.
4. Ejecutar Semantic Scholar y las citaciones hacia delante pendientes.
5. Comprobar la errata de Bourne 2017.
6. Decisiones de producto (coeficientes, catálogo, motor): fuera del alcance y no tomadas.
7. Confirmar en texto completo: resultado excéntrico del glúteo mayor en Ju 2025; procedencia de los datos crónicos de Morin 2026 (REF-0040); solapamiento de las muestras de Collings 2023 y 2025; porción anterior-proximal del aductor mayor en Takahashi 2025.
8. Decisión del responsable del producto sobre la composición de los grupos del motor (Forearms, Glutes, Adductors, Calves, Abdominals, UpperBack) y revisión anatómica independiente de las correspondencias (`P1-F23-CORRESPONDENCIAS-ANATOMICAS.csv`).
9. **Búsqueda del rumano con mancuernas (R-IND-01):** no se agotó (consulta de Europe PMC con «barbell» obligatorio; sin cadena específica en PubMed). No bloquea el cierre.
10. **Cabezas del bíceps femoral (R-IND-02 y R-IND-03):** el EMG de superficie disponible no aísla la cabeza larga; la cabeza corta solo tiene modelado.
11. **Glúteo medio en buenos días (R-IND-04):** sin cifras extraídas; no se traduce en contribución.
