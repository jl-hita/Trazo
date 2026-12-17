# F22 — Peso muerto: informe de cierre

Fecha: 2026-12-17. Estado: **cerrada documentalmente** (investigación documental propia; **sin revisión independiente**).

RESUMEN-CIFRAS: ejercicios=5 relaciones=115 A=5 B=21 C=89

## 1. Identificación y alcance

Familia F22 del mapa de familias (`MAPA-FAMILIAS-EJERCICIOS-INVESTIGACION.csv`, nivel P1, estado previo «Sin iniciar»). Cinco ejercicios, 23 músculos de la propuesta de taxonomía: 115 relaciones, todas revisadas individualmente.

| exerciseId | Nombre | Nivel | Implemento | Rasgo técnico |
|---|---|---|---|---|
| `deadlift` | Peso Muerto con Barra | Referencia | Barra recta | Convencional; pies a la anchura de caderas; recorrido completo |
| `deficit-deadlift` | Peso Muerto con Déficit | Variante | Barra recta sobre plataforma | Mayor recorrido: arranque por debajo del suelo de referencia |
| `sumo-deadlift` | Peso Muerto Sumo | Independiente | Barra recta | Postura ancha con pies hacia fuera, agarre estrecho, tronco más vertical |
| `hex-bar-deadlift` | Peso Muerto con Barra Hexagonal | Independiente | Barra hexagonal | Carga a los lados; más flexión de rodilla y tronco más vertical |
| `rack-pull` | Peso Muerto desde Rack | Independiente | Barra recta sobre pines | Recorrido parcial desde pines |

Sin duplicados ni omisiones respecto del mapa. Inconsistencias de catálogo documentadas, sin tocarlo: el catálogo actual asigna al peso muerto convencional el glúteo como primario y erectores e isquios como secundarios, y atribuye al sumo y a la barra hexagonal el cuádriceps como primario; estas asignaciones se usaron solo como hipótesis, no como evidencia. Los cinco ejercicios figuran con modo de carga «no declarado».

## 2. Taxonomía y límites

Se usan los mismos 23 músculos que en F23. «ANT» es una agrupación de la investigación (antebrazo y agarre) y su correspondencia con grupos del motor está pendiente de definición por el responsable del producto. No se atribuye composición no documentada a los 20 grupos del motor.

## 3. Hipótesis iniciales

Glúteo mayor, isquios, aductor mayor, cuádriceps, erectores, trapecio y antebrazo, según el mapa. Contrastadas con la evidencia: **se sostiene** la participación de glúteo mayor, isquios (bíceps femoral), cuádriceps y erectores lumbares; **solo se apoya en modelo** el aductor mayor; **antebrazo** apoyado por un estudio de agarre; **trapecio** con datos aislados. El reparto entre estilos (sumo, barra hexagonal) se apoya en pocos estudios.

## 4. Búsqueda (resumen; detalle en `F22-REGISTRO-BUSQUEDAS.md`)

Una búsqueda principal con nueve consultas en PubMed (342 PMID únicos; 337 mencionan «deadlift» en título o resumen) y consultas complementarias en Europe PMC. Se cribaron títulos y se leyeron resúmenes de los candidatos relevantes. **Solo se leyeron resúmenes**; ningún texto completo. Las 21 referencias nuevas figuran en `../REGISTRO-REFERENCIAS-NUEVAS-FAMILIAS.csv` (REF-0093 a REF-0113); se reutilizan las del registro de F23 sin duplicar.

## 5. Evaluación crítica de los estudios clave

| Estudio | Diseño y muestra | Qué aporta | Límite principal |
|---|---|---|---|
| REF-0095 (Escamilla 2002) | EMG cruzado, 13 futbolistas, 16 músculos, 12RM | Única comparación EMG amplia sumo-convencional; vastos y tibial anterior mayores en sumo, gastrocnemio medial en convencional | n = 13; resumen; «aductor de cadera» sin precisar músculo |
| REF-0105 (Hanen 2025) | Biomecánica y EMG, 30 varones, 85 % 1RM | Convencional: más bíceps femoral y erector torácico; sumo: más vasto lateral | Resumen; solo varones |
| REF-0099 (Andersen 2018) | EMG cruzado, 13 varones, 1RM | Barra recta frente a hexagonal en glúteo mayor, bíceps femoral y erectores | n = 13; tres músculos |
| REF-0103 (Jo 2022) | EMG cruzado, 20 sujetos | Efecto de la flexión inicial de rodilla en barra hexagonal | Tres músculos |
| REF-0100, REF-0101, REF-0102 | EMG con n de 10 a 20 | Isquios, erector, vastos y gastrocnemio según posición o comparación con una pierna | Isométrico (REF-0101/0102); n pequeña |
| REF-0093 / REF-0094 / REF-0097 / REF-0104 / REF-0106 | Biomecánica | Momentos articulares por estilo y barra | Sin EMG; momento articular no es contribución muscular |
| REF-0020 y REF-0046 (F23) | Modelo con EMG asistido; revisión | Aductor mayor isquiocondíleo y grácil en el nivel alto de fuerza modelada | Modelado; resumen; relativo entre ocho ejercicios |
| REF-0108 (Neto 2020) | Revisión sistemática de EMG | Activación muy alta del glúteo mayor | No mide hipertrofia; no independiente de los estudios revisados |

**Observado / interpretación de los autores / interpretación propia.** Lo observado son las diferencias de EMG o momentos citadas; los autores de los biomecánicos interpretan los momentos como demanda muscular (REF-0093, REF-0094), lo cual aquí se trata como inferencia; la lectura propia es solo la matriz. **Cohortes:** las tres publicaciones de Escamilla provienen de muestras distintas del mismo grupo (campeonato nacional, Special Olympics, universitarios) y no se cuentan como un mismo estudio ni como independientes entre sí en autoría.

## 6. Resultado: relaciones, A/B/C y evidencia

Distribución por ejercicio:

| Ejercicio | A | B | C | Total |
|---|---|---|---|---|
| `deadlift` | 5 | 7 | 11 | 23 |
| `deficit-deadlift` | 0 | 0 | 23 | 23 |
| `sumo-deadlift` | 0 | 9 | 14 | 23 |
| `hex-bar-deadlift` | 0 | 5 | 18 | 23 |
| `rack-pull` | 0 | 0 | 23 | 23 |
| **Total** | 5 | 21 | 89 | 115 |

Estado de evidencia:

| Estado de evidencia | Relaciones |
|---|---|
| Evidencia directa consistente | 5 |
| Evidencia directa limitada | 16 |
| Evidencia biomecánica/modelizada específica | 5 |
| Evidencia indirecta | 4 |
| Evidencia insuficiente | 13 |
| Sin estudios directos localizados | 72 |

Tipos de evidencia presentes (una relación puede contar en varios):

| Tipo de evidencia presente | Relaciones |
|---|---|
| EMG | 33 |
| Biomecánica | 7 |
| Modelado | 5 |
| Revisión | 4 |
| Indirecta | 4 |
| Hipertrofia | 3 |

Equivalencia A/B/C del protocolo v0.5 §17: A = escenario 1, B = escenarios 2 y 3, C = escenarios 4 y 5. Son estados de cierre documental, no una escala de calidad científica nueva. Las 72 relaciones «Sin estudios directos localizados» son C por definición: la ausencia de estudios localizados no es ausencia de participación.

## 7. Relaciones de alta incertidumbre y límites por ejercicio

- **`deficit-deadlift`**: no se localizó ningún estudio. Las 23 relaciones son C; no se hereda nada del convencional.
- **`rack-pull`**: solo evidencia indirecta (isométrico por posiciones y fuerza máxima). Cuatro relaciones con estado «Evidencia indirecta», todas C; el resto sin estudios.
- **`hex-bar-deadlift`**: EMG y momentos concordantes sobre menor demanda de cadera y mayor de rodilla, pero poco EMG; no hay hipertrofia específica.
- **Aductores**: solo modelado; no se han hallado estudios de EMG específicos por músculo en el convencional ni en el sumo.
- **Glúteo menor, sóleo, cuadrado lumbar, transverso del abdomen y dorsal ancho**: sin estudios localizados en ningún ejercicio de la familia.
- **Multífidos**: un único ensayo en población clínica, no concluyente.
- Participación (EMG) frente a hipertrofia: **ningún estudio longitudinal específico de músculo** para estos ejercicios; los ensayos hallados miden masa magra total o de tronco.

## 8. Revisión crítica de coherencia (única)

Se revisó la matriz contra los resúmenes leídos. Correcciones materiales: (1) se retiraron autores atribuidos de memoria y se regeneraron las referencias desde el registro de PubMed; (2) las relaciones con varios estudios concordantes pasaron a «Evidencia directa consistente» para que A/B/C sea coherente con el estado, y el vasto de sumo, con dos estudios, quedó en B; (3) el «aductor de cadera» de REF-0095 no se atribuye a un músculo concreto. Ver `F22-HISTORIAL-DE-CAMBIOS.md`.

## 9. Decisiones que no pueden tomarse todavía

Cualquier cambio de contribuciones del catálogo para el peso muerto o sus variantes. Falta evidencia longitudinal, el EMG disponible es de superficie y de muestras pequeñas, y no existe revisión independiente. No se proponen coeficientes.

## 10. Limitaciones

Una sola búsqueda principal; solo resúmenes; un solo revisor; búsqueda no sistemática en sentido PRISMA; sesgo de publicación y de idioma posibles; varones jóvenes entrenados predominantes; muestras pequeñas; la normalización y los músculos medidos varían entre estudios.

## 11. Confirmaciones

Sin coeficientes calculados ni propuestos. Sin modificación de catálogo, seed, motor, backend, base de datos, Android ni documentos oficiales. Revisión independiente: **pendiente (no realizada)**.
