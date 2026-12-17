# P1-F23 · Registro de decisiones y exclusiones

Versión 1.0 · 17-12-2026 · Revisor 1. Son decisiones **metodológicas de la investigación**, no decisiones de producto. Ninguna modifica el catálogo, el motor ni el roadmap.

## 1. Decisiones metodológicas

| Id | Decisión | Motivo |
|---|---|---|
| P1F23-D01 | Continuar con F23 tras la comprobación de Kinoshita 2026 sin reabrir los pilotos | La corrección BH por familias consta; las inconsistencias de los IC (RF, aductor mayor, aductores, total) solo obligan a matizar el aductor mayor (R-11 a R-13, Anexo A de `VERIFICACION-ESTADISTICA-PILOTOS.md`) |
| P1F23-D02 | Evaluar 23 músculos o agrupaciones de la taxonomía vigente por ejercicio (69 relaciones), no solo los primarios y secundarios actuales | Requisito del encargo; el catálogo no contempla aductor mayor, cuádriceps, gemelos ni abdominales en F23 |
| P1F23-D03 | Separar tres dimensiones: A (biomecánica y modelado), B (EMG), C (hipertrofia longitudinal) | Evitar confundir activación con hipertrofia o fuerza modelada con estímulo (E4) |
| P1F23-D04 | No heredar nada del rumano con barra al rumano con mancuernas | Regla E7; no hay estudio comparativo barra–mancuernas en este patrón |
| P1F23-D05 | Tratar buenos días como independiente | Barra sobre la espalda, flexión de rodilla con la carga y palanca larga; E2 no se cumple |
| P1F23-D06 | Peso muerto con piernas rígidas solo como apoyo cualitativo para el rumano | Rodilla extendida frente a casi extendida (E2); no entrenados |
| P1F23-D07 | No declarar equivalencia en ningún caso | Ningún estudio del lote analizó equivalencia; «sin diferencia» se registra como compatible con ausencia de diferencia detectable |
| P1F23-D08 | Marcar como «No investigado» las relaciones sin ninguna fuente localizada y como «Evidencia insuficiente» las buscadas sin resultados interpretables | La ausencia de estudios no es ausencia de participación |
| P1F23-D09 | No simular doble revisión | No hay revisor independiente; todo queda «Pendiente» |
| P1F23-D10 | No reintentar OpenAlex tras el HTTP 429 ni eludir el límite | Respeto de las condiciones de acceso; se documenta como limitación |
| P1F23-D11 | Corregir en el registro la atribución de Bourne 2017 | El estudio compara nórdico y extensión de cadera a 45° (F25), no rumano ni rígido |
| P1F23-D12 | Identificar McGill 2009 solo por PMID | El DOI de PubMed apunta a otra obra en Crossref |
| P1F23-D14 | Pasar las relaciones «No investigado» a «Evidencia insuficiente» tras búsquedas específicas | «No investigado» solo es válido si no se ha buscado |
| P1F23-D15 | Reclasificar el aductor mayor como «Evidencia indirecta, confianza muy baja» en rumano y buenos días | Existe capacidad anatómica y EMG isométrica; no hay medida en los ejercicios |
| P1F23-D16 | No usar los valores de fuerza modelada para ordenar músculos | Comparados dentro de cada músculo y entre tareas |
| P1F23-D17 | Etiquetar siempre «peso muerto con piernas rígidas» (no rumano) los resultados de Morin | Variante con rodilla extendida |
| P1F23-D13 | Usar «Revisor 1» en los nuevos documentos | Los documentos pueden pasar a documentación oficial del producto; se usa una denominación neutra del autor |
| P1F23-D18 | Unificar el vocabulario de estados en seis términos (directa consistente, directa limitada, indirecta, insuficiente, contradictoria o dependiente de la técnica y sin estudios directos localizados) | «No investigado» y «insuficiente» mezclaban «no hay estudios» con «hay datos inconclusos»; sustituye parcialmente a P1F23-D08 y P1F23-D14 (historial conservado) |
| P1F23-D19 | Corregir el DOI de McGill 2009 por coincidencia de título y autores en Crossref y mantener el PMID como ancla | Sustituye a P1F23-D12 (C-12) |
| P1F23-D20 | No contar como independientes las publicaciones que comparten cohorte (Morin; Schellenberg; posible Collings) | Evitar contar dos veces la misma muestra (C-16 a C-18) |
| P1F23-D21 | Tratar «ANT» como etiqueta de F23 y no como grupo motor; dejar su correspondencia con Forearms pendiente de definición | El seed y la documentación revisada no definen la composición de Forearms |
| P1F23-D22 | Registrar la relación completa con las 20 categorías del motor en un archivo propio, sin asignar coeficientes | `P1-F23-CORRESPONDENCIAS-ANATOMICAS.csv`; la contención no es participación |

## 2. Exclusiones por frontera de familia

| Ejercicio o patrón | Familia | Motivo |
|---|---|---|
| Peso muerto convencional, sumo, hexagonal, con déficit | F22 | Rodilla flexionada y arranque del suelo |
| Extensión lumbar en máquina | F25 | Otra familia |
| Empuje de cadera y puentes | F24 | Otra familia |
| Curl femoral y nórdico | F26 | Otra familia |
| Peso muerto rumano a una pierna | Fuera del catálogo | No existe en el catálogo; se usa solo como contexto y no se extrapola al bilateral (E7) |
| Extensión de cadera a 45° (Bourne 2017, Carmichael 2022, Lazarczuk 2024) | F25 | Otro ejercicio |

## 2 bis. Exclusiones de la ronda de cierre

| Estudio | Motivo |
|---|---|
| Russian belt deadlift (RM funcional, 2016) | Hip hinge asistido con cinturón; otro ejercicio |
| Extensión de cadera a 45° (Ono 2011, Crawford 2024, Carmichael) | F25 |
| Estudios de lesión, rehabilitación clínica y de rendimiento | Fuera de la pregunta |
| Collings 2026, aducción isométrica | Sin relación con la bisagra |

## 3. Estudios excluidos como evidencia de F23

| Estudio | Motivo |
|---|---|
| Ross 2025 (rumano frente a nórdico en fútbol) | Solo rendimiento |
| Hirose, Ramirez | Sin relación específica con la bisagra |
| Neto 2020 (revisión de activación del glúteo mayor) | No usada; el contenido se cubre con estudios primarios |
| Mo 2023 (REF-0072) | Unilateral; solo contexto |
| Estudios de cafeína, suplementos, lesiones y rehabilitación clínica | Fuera de la pregunta |
