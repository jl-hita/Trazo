# Protocolo de investigación de las contribuciones musculares del catálogo de TRAZO

**Versión 0.5** · 17-12-2026 (criterio de finalización por familia, §17; la versión 0.4 era la de verificación estadística y cierre previo a P1; la v0.3 del mismo día está en `_copias-seguridad/2026-12-17-previa-a-la-verificacion-estadistica/`). Sustituye a la 0.2 (16-12-2026), conservada en `_copias-seguridad/2026-12-16-previa-al-cierre-metodologico/`; la 0.1 está en `_copias-seguridad/2026-12-16-previa-al-piloto/`. **Borrador de método. No autoriza cambios en el catálogo, el seed, el modelo de datos ni el motor. No contiene ni propone coeficientes.** La Fase 8 sigue «No iniciada técnicamente».

Etiquetas: **[H]** hecho comprobado · **[EV]** lo que muestra una fuente citada (según lo leído: casi siempre el resumen) · **[I]** interpretación técnica · **[R]** recomendación pendiente de aprobación.

Archivos nuevos de la v0.3: `LISTA-COTEJO-CALIDAD-ESTUDIOS.md`, `PLANTILLA-COTEJO-ESTUDIO.csv`, `COTEJOS-ESTUDIOS-PRIORITARIOS.md`, `PROCEDIMIENTO-DOBLE-REVISION.md`, `ESTRATEGIA-BUSQUEDA-BIBLIOGRAFICA.md`.

Archivos de la carpeta: `FICHA-CIENTIFICA-EJERCICIO-MUSCULO.md`, `TAXONOMIA-MUSCULAR-PROPUESTA.csv`, `MAPA-FAMILIAS-EJERCICIOS-INVESTIGACION.csv`, `PRIORIZACION-INVESTIGACION.md`, `REGISTRO-FUENTES-CIENTIFICAS.csv`, `MATRIZ-COBERTURA-INVESTIGACION.csv`, `PILOTO-ELEVACIONES-LATERALES.md`, `PILOTO-ADUCCION.md`, `PILOTO-SENTADILLA-PRENSA.md`, `RESULTADO-PILOTO-Y-VALIDACION-METODOLOGIA.md`, `DECISIONES-PENDIENTES-INVESTIGACION.md`, `VERIFICACION-AUDITORIA-CATALOGO-2026-12-16.md`.

## 1. Objetivo y alcance
Reunir, para cada ejercicio del catálogo y cada músculo (o subdivisión) relevante, la evidencia que permita decidir **más adelante** si ese músculo recibe una contribución relevante y con qué confianza. La investigación **aporta información**; la regla que la convierte en ponderación de volumen es una decisión de producto posterior (§11).

Alcance: 153 ejercicios del seed (152 activos), 463 relaciones ejercicio–músculo actuales y las que la investigación descubra. Fuera de alcance: cambios en repositorios, coeficientes, la dosis-respuesta general y la Fase 8.

## 2. Principios
1. Nada se da por equivalente por nombre, patrón, equipamiento, músculos asignados hoy ni «firma» idéntica [H: la firma de la auditoría no incluye técnica ni implemento].
2. La clasificación actual primario/secundario/coeficiente es un dato de partida sin valor probatorio.
3. Cuatro dimensiones separadas (§4); EMG no es hipertrofia; un valor biomecánico no es un coeficiente.
4. «Insuficiente», «contradictoria» y «no evaluable» son resultados válidos.
5. Un músculo secundario no recibe necesariamente menos estímulo que el primario, y que un ejercicio implique a un músculo no demuestra hipertrofia relevante de ese músculo.
6. Trazabilidad, reproducibilidad, versionado y revisión.

## 3. Taxonomía muscular de investigación (provisional, no aprobada)
Detalle de 82 filas en `TAXONOMIA-MUSCULAR-PROPUESTA.csv`.

### 3.1 Tres niveles, no intercambiables
| Nivel | Qué es | Ejemplos | Uso |
|---|---|---|---|
| **1 · Músculo individual** | Una unidad anatómica con nombre propio | Glúteo mayor, braquial, recto femoral | Unidad por defecto de la evidencia |
| **2 · Región o porción anatómica** | Parte de un músculo o de un complejo muscular | Porciones del deltoides, cabezas del tríceps, porciones del aductor mayor | Solo se registra si hay base anatómica; **que responda de forma regional distinta es una hipótesis**. Si no hay evidencia regional, la distinción se conserva y su contribución regional queda como **«no evaluable»** |
| **3 · Grupo funcional o agrupación de presentación** | Conjunto de músculos agrupado por función o por la presentación de TRAZO | Aductores pequeños, flexores del antebrazo, «UpperBack» | **No es unidad de evidencia**: nunca se atribuye contribución al grupo; se deriva de sus músculos |

Reglas: no crear subdivisiones innecesarias; no agrupar músculos distintos solo por simplificar; no asumir respuesta hipertrófica regional por existir la región; identificadores estables (los 52 IDs de la propuesta v0.1 se conservan sin cambios; las filas nuevas llevan «Nuevo» en `idEquivalenteAnterior`); un músculo pertenece a **una** agrupación de presentación salvo la doble pertenencia documentada (glúteo medio y menor).

### 3.2 Decisiones documentales
| Cuestión | Decisión provisional | Alternativa registrada |
|---|---|---|
| **UpperBack** (hoy sin definición escrita [NV]) | Agrupación de presentación que comprende **trapecio (superior, medio e inferior) y romboides**. Excluye dorsal ancho, redondo mayor, deltoides posterior, erectores torácicos, elevador de la escápula, infraespinoso y redondo menor. Razón: el catálogo ya usa «UpperBack» en encogimientos (trapecio superior), remos y face pull | Sacar el trapecio superior a «cuello»; incluir el redondo mayor (hoy presentado con el dorsal ancho por función) |
| **Forearms** | Agrupación de presentación con **un músculo individual** (braquiorradial, nivel 1) y **dos agrupaciones funcionales** (flexores y extensores de muñeca y dedos, nivel 3). **No se atribuye contribución hipertrófica al conjunto**; con la evidencia actual solo cabe hablar de demanda de agarre y de músculos concretos | Descomponer flexores y extensores en músculos individuales si aparecen estudios |
| **Abductors** | Se conserva **solo como agrupación de presentación derivada** (alias `ABD-CAD`), no como unidad de investigación. Sus miembros son glúteo medio, glúteo menor y tensor de la fascia lata; el glúteo mayor se relaciona (fibras superiores) sin pertenecer. Las contribuciones se registran en el músculo individual para no contar dos veces | Eliminar el grupo y trabajar solo con músculos |
| **Multífidos y transverso abdominal** | Se registran como **rol estabilizador** (`soloRolEstabilizador = Sí`), con «no se atribuye contribución hipertrófica». Participar en la estabilización no implica estímulo hipertrófico | Investigar su hipertrofia solo si aparece evidencia directa |
| **Pectoral** | Porciones clavicular, esternocostal y costal inferior (la última «no evaluable por ahora»); pectoral menor solo como rol | Fusionar porciones sin evidencia regional |
| **Tríceps** | Cabeza larga (biarticular) y lateral/medial («no evaluable por ahora» por separado) | Agrupar lateral y medial |
| **Aductores** | Aductor mayor (con porciones pubofemoral e isquiocondílea) y el resto como agrupación; filas provisionales para breve, largo y grácil porque un estudio los estima por separado | Descomponer solo si hace falta |

### 3.3 Solapamientos revisados
Pectoral clavicular ↔ deltoides anterior (flexión de hombro); deltoides posterior ↔ trapecio medio, romboides, infraespinoso, redondo menor; recto femoral ↔ flexores de cadera; aductor mayor isquiocondíleo ↔ glúteo mayor (extensión de cadera); glúteo medio/menor ↔ abductores; erectores torácicos ↔ espalda alta. Los solapamientos de **función** no son solapamientos de **pertenencia**: la tabla `solapamientosYRelaciones` los registra sin duplicar músculos en dos agrupaciones.

## 4. Las cuatro dimensiones y lo que se separa en cada relación
| Dimensión | Pregunta | Evidencia aceptable | No puede concluir |
|---|---|---|---|
| **A. Participación biomecánica** | ¿Qué músculos participan y con qué papel (agonista, sinergista, estabilizador, antagonista, incidental, no relevante)? | Anatomía funcional, momentos articulares, modelos, cinemática | Crecimiento |
| **B. Activación EMG** | ¿Cuánta activación hubo en las condiciones del estudio? | EMG con normalización declarada | Hipertrofia |
| **C. Hipertrofia** | ¿Creció el músculo o la región? | Ensayos longitudinales con medición válida; revisiones | Efectos en otro ejercicio, población o región |
| **D. Ponderación de TRAZO** | ¿Cuánto cuenta una serie? | **No es evidencia**: decisión de producto (§11) | — |

Para cada relación ejercicio–músculo se separa expresamente: participación anatómica y funcional · papel biomecánico · evidencia EMG · evidencia longitudinal · región evaluada · condiciones de ejecución · inferencias · incertidumbres · **conclusión respaldada**. Prohibido: usar EMG como sustituto de hipertrofia; convertir momentos, brazos de palanca, fuerzas o activación en coeficientes sin una justificación independiente; inventar valores cuantitativos cuando la evidencia solo permite una clasificación cualitativa.

## 5. Escala de evidencia y confianza (dos dimensiones independientes)

### 5.1 Tipo de evidencia (qué respalda la conclusión)
| Código | Categoría | Criterio |
|---|---|---|
| **DS** | Directa sólida | Dos o más estudios directos y consistentes, o una revisión sistemática de estudios directos, sobre el **mismo ejercicio/variante, músculo/región y medida** de la conclusión |
| **DL** | Directa limitada | Evidencia directa, pero de un solo estudio, con muestra pequeña, sin control, o con limitaciones graves de diseño |
| **IR** | Indirecta razonable | Evidencia de un ejercicio, músculo o población parecidos y una extrapolación que cumple las reglas E1–E10 |
| **IB** | Inferencia biomecánica | Sin estudio de resultado; se deduce de anatomía, mecánica o modelos |
| **EC** | Evidencia contradictoria | Estudios directos con resultados incompatibles que no se explican por las condiciones |
| **INS** | Insuficiente | No hay estudios útiles localizados, o los hallados no permiten responder |
| **NE** | No evaluable | No existe un método razonable de medida o la pregunta no tiene sentido para ese músculo |

### 5.2 Confianza en la conclusión (qué limitaciones tiene lo que se afirma)
**Alta · Media · Baja · Muy baja.** Se asigna a la **conclusión concreta enunciada**, no a la dimensión en general (p. ej. «el aductor mayor participa» puede tener confianza alta como hecho anatómico, y «el aductor mayor crece con este ejercicio» baja).

Asignación [R]: se parte del tipo de evidencia (DS → Alta; DL → Media; IR → Baja; IB → Muy baja para conclusiones de hipertrofia; EC e INS → Muy baja; NE → no se asigna) y se **rebaja un nivel** por cada grupo de limitación presente, hasta dos niveles, salvo en EC e INS, que ya parten de Muy baja:
- **B** · Población no comparable (solo no entrenados, un solo sexo, una edad).
- **C** · Riesgo de sesgo o imprecisión graves (sin control, muestra mínima, intervalos muy amplios, conflicto de interés relevante no mitigado).
- **E** · Extrapolación o resultados parcialmente incoherentes.
- **D** · Lectura limitada al resumen: **no rebaja por sí sola**, pero impide asignar «Alta» y obliga a marcar la conclusión «pendiente de texto completo».
Una conclusión nunca sube de nivel por reiteración de la misma fuente.

### 5.3 Por qué no son equivalentes
- El **tipo** describe cuánta evidencia directa hay; la **confianza** describe cuánto se puede sostener la conclusión **concreta** con ella.
- Varios estudios directos con resultados contradictorios no justifican confianza alta (→ EC, Muy baja).
- Un estudio longitudinal directo de calidad limitada no equivale a evidencia directa sólida (→ DL, Media o Baja).
- Una explicación biomecánica plausible no demuestra hipertrofia (→ IB, Muy baja para hipertrofia).
- Una medición EMG no demuestra por sí misma contribución hipertrófica (→ EMG solo respalda activación).
- **La ausencia de estudios no demuestra ausencia de participación muscular** (→ INS, nunca «no participa»).
No hay puntuación numérica: la escala es ordinal porque los datos no permiten una precisión que una cifra sugeriría.

### 5.4 Interpretación estadística: reglas obligatorias (v0.4)
1. **Un resultado no significativo no demuestra que no exista efecto.**
2. **Una diferencia numérica no demuestra una diferencia real** (p. ej. +5,3 % frente a +2,0 % sin interacción significativa).
3. **Un cambio significativo dentro de un grupo o condición no demuestra que sea superior a otro.** Para afirmar una diferencia entre condiciones se exige una interacción condición × tiempo o una comparación directa de los cambios (idealmente con intervalo de confianza y tamaño del efecto). Si no se publica, la comparación queda **no demostrada o no evaluable**.
4. **La equivalencia requiere un margen de equivalencia previo y un análisis que lo evalúe** (intervalo dentro del margen, prueba TOST o equivalente). «Similar», «sin diferencia significativa» o un factor de Bayes frente a la hipótesis nula puntual **no** la demuestran.
5. **La ausencia de hipertrofia detectada no demuestra contribución muscular cero** (potencia, método y población limitan la detección).
6. **La ausencia de estudios no demuestra ausencia de participación muscular.**
7. La diferencia entre «significativo» y «no significativo» en dos estudios no es en sí una diferencia entre ellos.
8. Un resultado de un grupo muscular, un corte o una región no se atribuye a un músculo individual ni al músculo completo.
9. Se registran las P y los IC tal como los publica el estudio y se indica si están ajustados por multiplicidad.

**Categorías de resultado (no usar con más fuerza de la que dan los datos):**
| Categoría | Cuándo |
|---|---|
| **Diferencia demostrada** | Interacción o comparación directa significativa con IC que excluye cero, y diseño que lo permite |
| **Compatible con ausencia de efecto o de diferencia** | No significativo, IC o intervalo de credibilidad centrado cerca de cero, pero **sin** margen de equivalencia |
| **Inconcluyente** | IC amplio que incluye diferencias relevantes y cero; muestra pequeña; datos solo descriptivos |
| **Equivalencia demostrada bajo condiciones determinadas** | Margen predefinido y análisis que lo respalda; se citan las condiciones (ejercicio, población, rango) |
Cada ficha indica la categoría y, si es nula, qué no se puede inferir.

## 6. Búsqueda y verificación de fuentes

### 6.1 Prioridad de fuentes
1. Estudios longitudinales de hipertrofia con medición muscular directa. 2. Revisiones sistemáticas y metaanálisis pertinentes. 3. Estudios biomecánicos. 4. EMG como evidencia complementaria. 5. Estudios agudos y otras fuentes como contexto. (La v0.1 colocaba las revisiones primero; se invierte para reflejar el encargo: una revisión de EMG no sustituye un estudio de hipertrofia.)

### 6.2 Búsqueda reproducible
Se registra por familia: fecha, base, cadena exacta, filtros, número de resultados, duplicados, inclusiones y exclusiones con motivo. **Mínimo: PubMed y una segunda base de literatura independiente.** En la v0.3 la segunda base es **OpenAlex**; Europe PMC se usa para identificadores y texto completo abierto (su búsqueda por texto falló con error 503); Crossref solo apoya la verificación de metadatos, correcciones y retractaciones. Se busca **evidencia contraria y resultados nulos** de forma expresa y se siguen las bibliografías de los estudios decisivos. **No se declara búsqueda exhaustiva o sistemática** si las herramientas no lo permiten. Detalle, cadenas y resultados en `ESTRATEGIA-BUSQUEDA-BIBLIOGRAFICA.md`. Un buscador **no** es evidencia hasta verificar cada referencia.

### 6.3 Cuatro dimensiones de estado de cada fuente (separadas)
| Dimensión | Pregunta | Valores |
|---|---|---|
| **A. Verificación bibliográfica** | ¿Es una referencia real, identificada correctamente y con qué estado editorial? | **V1** verificada en una fuente primaria o registro oficial (título, autores, año, revista, DOI, PMID, tipo, estado de publicación, correcciones y retractaciones); **V2** identificada y contrastada pero incompleta (p. ej. aviso editorial sin leer, sin PMID); **V3** incompleta, no localizada o insuficientemente verificable |
| **B. Acceso al contenido** | ¿Qué se ha leído? | 1 Texto completo consultado · 2 Texto completo parcial · 3 Solo resumen y metadatos · 4 No localizado |
| **C. Evaluación metodológica** | ¿Qué calidad y aplicabilidad tiene para la pregunta? | Resultado de `LISTA-COTEJO-CALIDAD-ESTUDIOS.md` (fortalezas, debilidades, aplicabilidad, qué permite concluir), sin número global |
| **D. Revisión independiente** | ¿Un segundo revisor ha contrastado la conclusión? | Pendiente · Realizada sin discrepancias · Realizada con discrepancias · No disponible (`PROCEDIMIENTO-DOBLE-REVISION.md`) |

**Una referencia V1 no significa que la conclusión científica esté validada**: V1 describe solo la verificación bibliográfica. Ninguna referencia sube a V1 por estar citada en otro documento del proyecto. Si no hay texto completo se registra lo comprobado, se distingue lo conocido por el resumen de lo que exigiría el artículo y **no se descarta por estar sujeto a pago**. Tener el texto completo **no** garantiza calidad alta. Una referencia retractada, corregida o con aviso se registra y **no se usa como fundamento sin explicarlo** (p. ej. el metaanálisis del Copenhagen, retractado en 2026). El registro (`REGISTRO-FUENTES-CIENTIFICAS.csv`) lleva las cuatro dimensiones en columnas separadas, con un aviso de interpretación en cada fila. Para cada referencia: título exacto, autores, año, revista, DOI, PMID, URL del editor/PubMed, tipo de estudio, estado, correcciones, conflictos y financiación declarados, fecha y responsable.

### 6.4 Calidad de cada estudio
Se evalúa con `LISTA-COTEJO-CALIDAD-ESTUDIOS.md` (diseño y muestra, intervención, medición, análisis e interpretación, aplicabilidad a TRAZO). **No hay puntuación numérica global.** Un ítem decisivo «No consta» deja la conclusión «pendiente de texto completo»; un error típico del orden del cambio observado, la ausencia de control para afirmar crecimiento absoluto y no medir directamente el músculo evaluado **rebajan la confianza de la conclusión afectada**, no la de todo el estudio. Plantilla reutilizable: `PLANTILLA-COTEJO-ESTUDIO.csv`.

## 7. Extrapolación y familias
**Tres niveles** por ejercicio (en el mapa: 39 referencias, 63 variantes y 51 independientes): *Referencia*, *Variante* (se documentan las diferencias y lo que se hereda), *Independiente* (investigación propia). Las **familias de investigación** se definieron por mecánica y no por firma: 8 firmas quedan repartidas entre varias familias y 4 familias contienen varias firmas [H].

**Reglas E1–E8 (se conservan) y adiciones propuestas tras los pilotos:**
- **E1.** No se extrapola por nombre, patrón, equipamiento, músculos compartidos, firma idéntica ni clasificación primaria/secundaria.
- **E2.** Solo se hereda si coinciden **todas las condiciones críticas de la familia** (§7.1); si alguna difiere, como máximo IR, con rebaja.
- **E3.** Un solo paso: no se encadena A→B→C.
- **E4.** EMG no se traduce a hipertrofia.
- **E5.** Músculo entero ≠ región; **grupo ≠ músculo individual** (ampliación tras el piloto B).
- **E6.** No se cambia de población sin declararlo.
- **E7.** Máquina↔peso libre, polea↔mancuerna, unilateral↔bilateral y cambios de rango/tempo no se extrapolan sin evidencia que lo respalde; si existe (p. ej. mancuerna↔polea con rango igualado) se hereda **solo con esas condiciones**.
- **E8.** La evidencia contradictoria no se promedia: se registra con sus condiciones.
- **E9 (propuesta).** La herencia se limita a las condiciones estandarizadas del estudio de origen (rango igualado, carga, series).
- **E10 (propuesta).** Una ausencia de crecimiento observada en estudios pequeños no se interpreta como ausencia de estímulo; se registra como «no observado» con la potencia declarada.

### 7.1 Condiciones críticas (hipótesis de partida; se ajustan por familia)
| Familia | Condiciones críticas que deben coincidir |
|---|---|
| F07 Elevaciones laterales | Perfil de resistencia, rango, rotación del húmero, unilateral/bilateral |
| F29 Aducción | Postura (sentado/tumbado), carga y perfil de resistencia, posición de cadera |
| F18 Sentadilla | Profundidad, posición y tipo de barra, posición de pies, carga axial, trayectoria libre o guiada |
| F19 Prensa y hack | Ángulo de cadera y de la plataforma, apoyo del tronco, recorrido, unilateral/bilateral |
| Resto | Se completan al abrir cada familia; deben figurar en la ficha de referencia |

### 7.2 Excepciones por ejercicio
Se registran en la ficha del ejercicio («excepciones a la herencia») con motivo y fuente. Si una familia necesita varias fichas por técnica, anatomía, recorrido o perfil de resistencia, **se divide**.

## 8. Metodología del piloto
**Tres familias** (no se sustituyen por otras más fáciles): A elevaciones laterales (F07), B aducción (F29), C sentadilla y prensa (F18/F19). Cada piloto sigue el mismo guion: (1) selección y justificación de ejercicios, (2) búsqueda registrada, (3) verificación de las fuentes en el registro, (4) fichas por relación con las dimensiones A, B y C separadas, (5) prueba de las reglas de extrapolación, (6) comparación informativa con el catálogo sin proponer valores, (7) estado de la doble revisión, (8) incertidumbres. El **resultado del piloto** se evalúa contra criterios previos: consistencia de conclusiones, campos que faltan, ambigüedades de la escala y fallos de las reglas (`RESULTADO-PILOTO-Y-VALIDACION-METODOLOGIA.md`).

## 9. Doble revisión de conclusiones de impacto elevado
El procedimiento completo está en `PROCEDIMIENTO-DOBLE-REVISION.md`: criterios de impacto elevado (contribución indirecta en multiarticulares, diferencias entre variantes, cambio primario↔secundario o participa↔no participa, prescripción semanal de grandes grupos, ausencia de estímulo, herencia entre ejercicios), condiciones de independencia, material que recibe el segundo revisor, fases independiente y de contraste, resolución de discrepancias, desacuerdo («en disputa» y criterio conservador) y ausencia de revisor («No disponible»). **No se simula ni se presenta una única revisión, ni una relectura del mismo investigador o del mismo modelo, como doble revisión.** Estado actual: **no hay segundo revisor independiente**; todas las conclusiones de impacto elevado de los pilotos permanecen **provisionales**.

## 10. Orden de trabajo
Fase 0 (aprobar método y definiciones) → piloto → ajustes (esta versión) → P1 (11 familias, 63 ejercicios) → P2 → P3 → P4 (`PRIORIZACION-INVESTIGACION.md`). **No se inicia la investigación masiva sin autorización expresa.**

## 11. De la evidencia a la ponderación (decisión posterior)
La ponderación de volumen es una decisión de producto, no un resultado experimental. Antes de proponer valores, el responsable define una regla escrita (qué evidencia y confianza exige cada nivel, cómo se trata INS/EC/NE, cómo se trata la herencia, si la contribución a volumen y la información al usuario se separan). **No se asume que 1/0,75/0,5/0,25 sea una escala correcta.** [H: el catálogo solo usa 0, 0,5 y 1.]

## 12. Registro, revisión y actualización
Identificadores de ficha `FX-<idEjercicio>-<músculoActual>` (`MATRIZ-COBERTURA-INVESTIGACION.csv`). Estados: Sin iniciar · En búsqueda · En revisión · Provisional · Con evidencia insuficiente · Con evidencia contradictoria · No evaluable · Revisada. Cada ficha lleva versión, fecha, revisor y motivo de cambio; revisión al aparecer una revisión sistemática nueva o una retractación y como mínimo cada 12 meses [R]. Todo vive fuera de los repositorios.

## 13. Cambios de la v0.2 respecto a la v0.1
1. Taxonomía en tres niveles, con definiciones de UpperBack, Forearms, Abductors y estabilizadores; 30 filas nuevas (contenedores, 19 agrupaciones de presentación y 5 filas derivadas del piloto B).
2. Escala de evidencia ampliada (EC e INS separadas) y **confianza como dimensión independiente** con reglas de asignación.
3. V1/V2/V3 redefinidos (bibliografía) y nivel de lectura como eje aparte.
4. Prioridad de fuentes: longitudinales primero.
5. Doble revisión con criterios y condición de independencia.
6. Reglas E9 y E10 propuestas; E5 ampliada; condiciones críticas por familia.
7. Piloto de tres familias.

## 14. Cambios de la v0.3 respecto a la v0.2
1. Lista de cotejo de calidad y aplicabilidad (sin puntuación global) y plantilla.
2. Segunda base bibliográfica (OpenAlex), estrategia documentada y búsqueda de evidencia contraria; Europe PMC solo para identificadores y texto completo.
3. Textos completos abiertos de Plotkin, Kinoshita y Larsen consultados; Kubo y Collings siguen en resumen (de pago).
4. Cuatro dimensiones de estado de fuente separadas; V1/V2/V3 limitado a la verificación bibliográfica.
5. Procedimiento de doble revisión definido (sin revisor disponible).
6. Pilotos revisados con trazabilidad de las conclusiones anteriores.
7. Se añaden al registro 9 referencias (REF-0030 a REF-0038), una de ellas retractada.

## 15. Cambios de la v0.4
1. Reglas de interpretación estadística y categorías de resultado (§5.4).
2. `VERIFICACION-ESTADISTICA-PILOTOS.md`: revisión de Kinoshita (P de tiempo e interacción por músculo) y de los demás estudios; 9 errores de interpretación detectados y 10 rectificaciones.
3. Registro de fuentes: columnas de análisis estadístico decisivo y categoría de resultado nulo o equivalencia.

## 16. Cómo empezaría P1 si el responsable la autoriza (condiciones)
1. **Una sola familia** para empezar; resultados entregados para revisión antes de pasar a la siguiente.
2. Familia **representativa y delimitada**, elegida con los motivos expuestos en `RESULTADO-PILOTO-Y-VALIDACION-METODOLOGIA.md` (adenda v0.4).
3. Investigar **todas** las relaciones ejercicio–músculo relevantes de la familia (incluidas las que el catálogo da como cero), identificar las variantes que requieren ficha independiente y aplicar el protocolo v0.4 y la lista de cotejo.
4. **Estadística**: para toda conclusión comparativa se cita la interacción o la comparación directa; se aplican las reglas de §5.4.
5. Las conclusiones de impacto elevado permanecen **provisionales** hasta la doble revisión (`PROCEDIMIENTO-DOBLE-REVISION.md`).
6. **No** se asignan coeficientes definitivos, **no** se actualiza el seed y **no** se modifica el motor.
7. Antes de pasar a otra familia: informe de resultados, campos que faltaron y ajustes del protocolo.

## 17. Criterio de finalización por familia (v0.5)
**Esta sección prevalece sobre las condiciones de avance de los apartados 9, 10 y 16** (entrega para revisión antes de pasar a la siguiente familia; conclusiones de impacto elevado provisionales hasta la doble revisión). Esas condiciones siguen describiendo el procedimiento de revisión, pero ya no impiden avanzar.

### 17.1 Estados de cierre de cada relación
| Estado | Significado |
|---|---|
| A. Suficientemente respaldada | Evidencia adecuada para sostener una conclusión cualitativa. |
| B. Provisional | Evidencia limitada, indirecta o contradictoria; se conserva la incertidumbre. |
| C. Sin evidencia suficiente | No permite establecer una conclusión fiable; se documenta la laguna. |

Los tres estados permiten cerrar una familia. **Una relación no bloquea el cierre de una familia por carecer de evidencia concluyente.** La investigación debe identificar qué se sabe, qué puede sostenerse provisionalmente y qué se desconoce. Asignación de referencia a partir del escenario de cierre: 1 → A; 2 y 3 → B; 4 y 5 → C. No sustituye al estado de evidencia ni a la confianza, que se registran aparte.

### 17.2 Reglas de trabajo por familia
1. Una investigación bibliográfica principal por familia.
2. Una revisión crítica de calidad y coherencia.
3. Corrección de los errores materiales detectados.
4. Registro de incertidumbres y limitaciones.
5. Cierre documental y avance a la siguiente familia.

### 17.3 Qué no se exige
- Exhaustividad bibliográfica absoluta.
- Repetir búsquedas por cada reserva menor (una limitación de búsqueda se registra, no se repite).
- Resolución definitiva de cada relación.
- Revisión humana previa para continuar investigando otras familias.
- Reabrir relaciones ya revisadas sin evidencia nueva relevante o error material.

### 17.4 Qué se mantiene
La revisión profesional humana sigue siendo necesaria antes de decisiones importantes que afecten al producto (coeficientes, seed, motor, funciones musculares, prioridades). No es requisito para avanzar en la investigación documental del catálogo. No se asignan coeficientes en la investigación. La investigación no se presenta como revisión sistemática.
