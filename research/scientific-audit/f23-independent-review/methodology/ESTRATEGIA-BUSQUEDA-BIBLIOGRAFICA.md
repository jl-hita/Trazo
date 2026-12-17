# Estrategia de búsqueda bibliográfica

**Versión 0.2** · 17-12-2026 (amplía la búsqueda de los pilotos, que usó PubMed y Crossref). Se incorpora al protocolo v0.3 (§6.2).

## 1. Qué se puede y qué no se puede afirmar
- **No es una búsqueda sistemática ni exhaustiva.** Una sola persona (primera pasada), dos bases de literatura efectivamente usadas con resultados, sin revisión de referencias de todos los artículos, sin segundo cribador, sin registro previo de la búsqueda.
- Un resultado «0» o «no localizado» significa **no localizado con estas herramientas**, no «no existe».
- Sirve para detectar evidencia existente y contraria; no para cuantificar el estado de la literatura.

## 2. Bases consultadas
| Base | Papel | Uso real |
|---|---|---|
| **PubMed** (E-utilities) | Base principal, indexa MEDLINE | Búsquedas de los pilotos (16-12) y complementarias (17-12) |
| **OpenAlex** (API pública) | **Segunda base independiente**: índice abierto que agrega Crossref, PubMed, repositorios y otras fuentes; permite búsqueda por texto en título/resumen y devuelve identificadores y estado de acceso abierto | 12 búsquedas el 17-12-2026 (solo artículos; los 10 primeros por consulta) |
| **Europe PMC** | Cobertura de PubMed, PMC y preprints; texto completo abierto | **Búsqueda por texto: fallo persistente (HTTP 503) en 13 consultas y dos intentos**. Sí funcionaron la consulta por identificador y la descarga de texto completo abierto |
| **Crossref** | Apoyo para identificar y contrastar metadatos, correcciones y retractaciones; **no** es base de literatura | Verificación de referencias y localización de Burke 2024 |
| **Semantic Scholar** | Complementaria | Respuesta 429 (límite de uso sin clave); **no utilizada** |
Elección: OpenAlex por disponibilidad y cobertura. Limitaciones: OpenAlex es un buscador por relevancia, con ruido; no filtra por tipo de estudio ni calidad.

## 3. Cadenas y resultados (OpenAlex, 17-12-2026, tipo = artículo)
| Familia | Cadena | Recuentos | Útiles nuevos o relevantes |
|---|---|---|---|
| A | `lateral raise hypertrophy muscle thickness` | 6 179 | Larsen 2025 (ya incluido) |
| A | `deltoid muscle thickness resistance training hypertrophy` | 297 | Ninguno nuevo longitudinal del deltoides |
| A | `posterior deltoid hypertrophy training` | 599 | EMG por porciones (Journal of Human Kinetics 2020, PMID 33312291; no incluido en el registro) |
| A | `overhead press deltoid hypertrophy` | 182 | EMG (ya incluido) |
| B | `hip adduction exercise hypertrophy adductor` | 283 | Copenhagen (grosor del aductor): 2 ensayos |
| B | `adductor muscle volume resistance training` | 2 533 | Sin estudio de ejercicio de aducción |
| B | `Copenhagen adduction exercise adductor muscle size` | 175 | 2 ensayos (+18 % frente a sin efecto) y 1 metaanálisis **retractado** |
| C | `leg press versus knee extension hypertrophy trained` | 3 056 | Larsen 2025 (rango en prensa), Kinoshita; Burke 2024 localizado por la bibliografía de Kinoshita |
| C | `hack squat muscle hypertrophy` | 110 | Kassiano 2025 (hack squat dentro de una pauta); ningún estudio específico |
| C | `squat depth muscle hypertrophy hamstrings adductors` | 87 | Plotkin, Bloomquist 2013, Hammami 2025 |
| C | `rectus femoris hypertrophy squat leg press` | 449 | Kojic 2022 |
| C | `hamstring hypertrophy squat training MRI` | 358 | Estudios de ejercicios específicos de isquios (no de sentadilla) |
**Duplicados:** no se aplicó deduplicación formal; los duplicados se detectaron a mano por PMID/DOI (p. ej. Larsen 2025 en cuatro cadenas).
**Filtros:** solo artículos; sin filtro de idioma ni de años.

## 4. Búsquedas en PubMed el 17-12-2026
`Burke[au] AND "leg press" AND "knee extension" AND hypertrophy` → 0 (Burke no está indexado en PubMed); `"leg press" AND "leg extension" AND trained AND "muscle thickness" AND ultrasound` → 3; `"Copenhagen" AND adduct* AND (hypertrophy OR "muscle thickness")` → 4 (dos ensayos, un metaanálisis retractado, un artículo no relacionado). Otras búsquedas de aducción alcanzaron el límite de peticiones (429) y no se repitieron.

## 5. Búsqueda de evidencia contraria o nula
Se buscó expresamente: ausencia de crecimiento del recto femoral y de isquios con sentadilla/prensa; profundidad sin efecto; Copenhagen sin efecto adicional; prensa frente a extensión en entrenados. **Resultado:** aparecieron resultados contrarios o nulos que modifican los pilotos (Kojic 2022: el recto femoral crece con sentadilla paralela; Hammami 2025: sin diferencia entre profundidades; Alonso-Fernández 2021: Copenhagen sin efecto frente al control; Larsen 2025 prensa: sin efecto del rango de rodilla en entrenados; Burke 2024: vasto lateral favorece la prensa en entrenados).

## 6. Bibliografías consultadas
Referencias del texto completo de Kinoshita (Burke 2024, Maeo 2018, Ema 2013, Zabaleta-Korta 2021, Wakahara) y menciones en Larsen y Plotkin. **Solo se siguió Burke 2024** (localizada). Maeo 2018 y Ema 2013 no se leyeron ni registraron: pendientes.

## 7. Criterios de inclusión y exclusión
- **Incluir:** estudios en humanos adultos o adolescentes sanos, con un ejercicio del catálogo o muy próximo, que midan hipertrofia (ensayos longitudinales con RM/ecografía), activación (EMG) o fuerza estimada por modelo, y revisiones sistemáticas.
- **Excluir:** patología, cirugía, animales, estudios agudos sin relación con el ejercicio, **artículos retractados** (se registran para evitar su uso), documentos sin identificadores comprobables.
- **Peso:** prioridad del protocolo §6.1 (longitudinales con medida directa primero).

## 8. Reproducibilidad
Las cadenas y las fechas figuran arriba. Para repetir: usar la API pública de OpenAlex con `search`, `filter=type:article` y `per-page=10`, y la API de PubMed con las cadenas del §4. Los resultados de OpenAlex cambian con el tiempo.

## 9. Próximas mejoras sugeridas
Repetir la búsqueda en Europe PMC cuando responda; añadir SPORTDiscus o Scopus si el responsable dispone de acceso; seguir las bibliografías de los estudios decisivos de P1; registrar cada búsqueda en una hoja estructurada por familia.
