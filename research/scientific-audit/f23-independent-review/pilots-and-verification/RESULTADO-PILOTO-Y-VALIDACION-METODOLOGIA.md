# Resultado del piloto y validación de la metodología

16-12-2026 · Protocolo v0.2. **No se asignan coeficientes ni se propone ningún cambio de catálogo.** Todas las fuentes se leyeron a nivel de resumen o metadatos (salvo el texto de la corrección de Plotkin); nada de lo siguiente está validado con texto completo. Sin doble revisión independiente.

## 1. Comparación de los tres casos
| Aspecto | A · Elevaciones laterales | B · Aducción | C · Sentadilla y prensa |
|---|---|---|---|
| Ejercicios con ficha base | 1 (+1 con estudio directo) | 2 | 2 (+9 de prueba) |
| Hipertrofia directa del ejercicio | Sí, un estudio sin control (deltoides lateral) | **Ninguna localizada** | Sí, varios estudios (con limitaciones de población) |
| EMG | Sí (varios) | Ninguna del ejercicio; modelo de fuerzas de ejercicios cercanos | Sí (n pequeños) |
| Resultado dominante | DL, confianza Baja/Media | **INS** | DS/DL según músculo; **INS para isquios**; contradicción parcial en glúteo mayor |
| Regiones | Porciones solo en EMG | Solo fuerzas por porción | Cabezas del cuádriceps y niveles del glúteo mayor; resto, músculo entero |
| Extrapolación | Una herencia respaldada (mancuerna↔polea con rango igualado); resto bloqueado | Bloqueada | Casi todo bloqueado o IR débil |
| Doble revisión necesaria | No | **Sí** (aductores en sentadilla/prensa) | **Sí** (aductores, glúteo mayor en prensa, recto femoral, isquios) |

## 2. ¿Da el protocolo conclusiones consistentes?
**Sí, con cuatro salvedades.** En los tres casos el protocolo produjo un resultado distinto para cada dimensión (biomecánica, EMG, hipertrofia) y obligó a decir «insuficiente» donde no hay estudio (aducción, isquios, deltoides anterior/posterior en hipertrofia). Las reglas E1–E8 impidieron tres herencias que la firma del catálogo habría permitido. **Prueba de aceptación [H]:** el piloto confirma que la firma idéntica no implica equivalencia (S03 agrupa 11 sentadillas/prensas con resultados heterogéneos).

## 3. Problemas detectados en el protocolo v0.1 y cómo los resuelve la v0.2
| Problema | Dónde se vio | Resolución en v0.2 |
|---|---|---|
| V1 exigía texto completo; ninguna referencia habría pasado a V1 con lectura de resumen | Registro | Ejes separados: V1–V3 = verificación bibliográfica; nivel de lectura aparte |
| «Contradictoria/insuficiente» juntas | Glúteo mayor (REF-0022) y aductores | Dos categorías distintas (EC, INS) |
| Confianza dependía del tipo de evidencia | Piloto A | Dimensión independiente con reglas de rebaja |
| Falta de campos: región medida, población, condiciones de ejecución, profundidad | Pilotos A y C | Incorporados a la ficha (§5) |
| E5 no cubría «grupo ≠ músculo» | Piloto B | E5 ampliada |
| E2 sin lista de condiciones críticas | Pilotos A y C | Tabla de condiciones críticas por familia |
| Ausencia de crecimiento leída como ausencia de estímulo | Isquios | Regla E10 propuesta |
| Citas del proyecto atribuidas de más (Bourne→rumano, Lanza→lateral, Larsen sin control) | Verificación | Registrado en `REGISTRO-FUENTES-CIENTIFICAS.csv`; no se modifican los documentos oficiales |

## 4. Campos ambiguos o que faltan aún
1. **Calidad del estudio:** hace falta una lista de cotejo breve y fija (sin puntuación numérica) para decidir las rebajas de confianza; hoy es criterio del revisor.
2. **Nivel «Alta» para hechos anatómicos:** el protocolo distingue conclusión de participación de la de hipertrofia, pero no define cómo documentar «participación anatómica» con fuente (libros de texto no son referencias del registro).
3. **Estudios en no entrenados:** la mayoría de la evidencia de sentadilla es de no entrenados o varones jóvenes; el protocolo exige rebajar por población, pero no define cuándo basta una población para no rebajar.
4. **Equivalencia de nombres entre ejercicios de estudios y del catálogo** («lying leg lift» frente a `side-lying-hip-adduction`): falta un campo de «identidad del ejercicio del estudio».
5. **Estudios sin control** (REF-0010): el efecto ejercicio no se separa; el criterio «DL» lo cubre solo en parte.
6. **Búsqueda:** una base y frases limitadas no localizaron estudios que quizá existen (varios resultados «0»); falta una segunda base (Scopus, SPORTDiscus) y revisión de referencias antes de declarar «insuficiente» definitivo.

## 5. Ajustes recomendados antes de investigar la prioridad P1
1. **Aprobar** la escala de siete categorías y la confianza independiente, y la taxonomía v0.2.
2. **Añadir a la ficha** (`FICHA-CIENTIFICA-EJERCICIO-MUSCULO.md`): región medida, población, condiciones de ejecución, identidad del ejercicio en el estudio, estado de doble revisión.
3. **Segunda base de datos** y revisión de referencias para las familias P1; registrar cadena y fecha.
4. **Lectura de texto completo** de los estudios decisivos (Kubo 2019, Plotkin 2023, Kinoshita 2026, Larsen 2025, Collings 2026) antes de dar cualquier conclusión de impacto elevado como no provisional.
5. **Disponer de un revisor independiente** para la doble revisión; sin él, las conclusiones de impacto elevado no podrán pasar de «provisional».
6. **Definir la lista de cotejo de calidad** (punto 4.1).
7. **Tratar las familias F18/F19 con cuidado:** la evidencia es abundante para el cuádriceps y escasa para las variantes de máquina; plan de trabajo por condiciones críticas en vez de por nombre.
8. **No usar** los valores actuales de catálogo como referencia en ninguna ficha.

## 6. Cobertura y límites del piloto
- **Cubierto:** 3 familias; 14 ejercicios con ficha o prueba de extrapolación; 29 referencias verificadas en el registro (24 V1, 4 V2, 1 V3).
- **No cubierto:** texto completo; segunda base; estudios en entrenados; variantes de máquina; efectos de sexo, edad y volumen.
- **Referencia sin localizar (REF-0013, V3):** el modelo de momentos articulares de sentadilla que respaldaría el papel del aductor mayor citado en la documentación del proyecto. No se usa como fundamento; sí se localizó una evidencia independiente de fuerzas de aductores (REF-0020, V1).

## 7. Observaciones sobre documentos del proyecto (solo informativas)
La verificación detectó que, en la documentación del proyecto, Bourne 2017 se cita para estudios de peso muerto rumano cuando comparó nórdicos e hiperextensión de cadera; que Lanza 2024 midió deltoides anterior y medio y no «lateral»; que Larsen 2025 no tiene grupo sin entrenamiento; y que Plotkin 2023 tiene una corrección de 2026 (solo la declaración de financiación). **No se modifica ningún documento oficial**; estas notas se pasan a la decisión pendiente DP-IMP-03.


---

# Adenda v0.3 · 17-12-2026 · Cierre metodológico y evaluación de preparación para P1
(El texto anterior se conserva. Donde difiera, prevalece esta adenda.)

## 1. Qué se hizo
Lista de cotejo y plantilla; estrategia de búsqueda con segunda base (OpenAlex) y búsqueda de evidencia contraria; texto completo abierto de Plotkin, Kinoshita y Larsen; procedimiento de doble revisión; separación de cuatro dimensiones de estado de las fuentes; revisión de los tres pilotos.

## 2. Cambios en las conclusiones de los pilotos (resumen)
| Piloto | Antes | Ahora | Evidencia que lo motiva |
|---|---|---|---|
| A | Deltoides lateral crece con elevación lateral (DL, Baja); mancuerna ≈ polea (DL, Media) | Crecimiento absoluto: DL, **Muy baja**; mancuerna ≈ polea: DL, **Baja**, limitado a 0–90° | Larsen texto completo: sin control, error ≈ cambio, financiación y rango fijado |
| B | Sin estudios longitudinales de aducción | **Copenhagen: contradictorio** (+18 % frente a nulo; metaanálisis retractado); máquina y tumbado: INS; heterogeneidad entre aductores también en hipertrofia (aductor mayor sí; largo, breve, pectíneo y grácil no, con prensa) | Dos ensayos; retractación; Kinoshita texto completo |
| C | Isquios: insuficiente; recto femoral: no crece; glúteo mayor y aductores con sentadilla: DS | **Isquios**: cabeza larga del bíceps femoral +5,3 % con prensa, ST y SM sin cambio, sentadilla sin crecimiento; **recto femoral**: contradictorio; **glúteo mayor y aductores con sentadilla: DL** (Media) en vez de DS; profundidad: evidencia mixta | Kinoshita texto completo (isquios); Kojic (recto femoral); Plotkin un solo corte y agrupaciones; Hammami y Larsen (profundidad) |
Ninguna de las conclusiones anteriores se ha eliminado: cada una consta en la tabla de cambios del piloto correspondiente.

## 3. Hallazgos metodológicos nuevos
1. **Los resúmenes pueden ocultar resultados decisivos** (isquios en Kinoshita) y **cifras que se leen mal** (Plotkin: son diferencias entre grupos en un corte con músculos agrupados). Las conclusiones de impacto elevado no deben cerrarse sin texto completo.
2. **El registro de financiación y conflictos** estaba incompleto (Larsen: Jaquish Biomedical).
3. **Los resultados nulos de estudios con baja potencia** (isquios, recto femoral) no se interpretan como contribución cero.
4. **Un metaanálisis publicado puede estar retractado** (Copenhagen): comprobar siempre el estado editorial.
5. **La agrupación de músculos** (cuádriceps con recto femoral, aductores, isquios) impide conclusiones por músculo individual.
6. **La población** (casi siempre no entrenados) limita todas las conclusiones de sentadilla y prensa.

## 4. Preparación para P1
**Resultado: PREPARADA CON LIMITACIONES.** (Recomendación técnica; **no** es la autorización de P1.)

**Se cumple:**
- Protocolo v0.3 con escala de evidencia, confianza independiente, taxonomía, cuatro dimensiones de estado de las fuentes y reglas de extrapolación.
- Lista de cotejo y plantilla; estrategia de búsqueda documentada con segunda base; procedimiento de doble revisión definido.
- Registro de 38 referencias con estados separados.
- Los tres pilotos produjeron resultados insuficientes, contradictorios y positivos sin forzar conclusiones y mostraron que el método detecta errores (lecturas erróneas del resumen, retractación).

**Limitaciones que no impiden empezar pero deben constar:**
1. **No hay segundo revisor independiente**: ninguna conclusión de impacto elevado podrá darse por revisada; P1 produciría fichas «provisionales».
2. **Dos de los cinco textos prioritarios (Kubo, Collings) siguen en resumen** (de pago).
3. **La búsqueda no es sistemática**: una persona, OpenAlex y PubMed; Europe PMC no respondió; sin dedupe formal.
4. **Cobertura de P1**: los pilotos solo cubren tres familias; las demás pueden revelar campos no previstos.
5. **Evidencia casi siempre en no entrenados**: debe consignarse en cada ficha.
6. **La lista de cotejo está sin validar en otras familias** y su uso depende del criterio del revisor.

**Por qué no «No preparada»:** ninguna carencia obliga a rehacer una parte importante; los fallos detectados fueron corregidos sin tocar la estructura.
**Por qué no «Preparada»:** la ausencia de revisor independiente y de texto completo de dos estudios clave impide cerrar conclusiones de impacto elevado, y la búsqueda no es sistemática.

## 5. Recomendación sobre el siguiente paso
1. Que la persona responsable revise esta adenda, el protocolo v0.3 y los documentos nuevos.
2. Que decida si **designa un revisor independiente** (o acepta que las fichas de P1 queden provisionales) y si **obtiene** los textos completos de Kubo y Collings por una vía legal propia (biblioteca, solicitud a los autores).
3. Si autoriza P1, comenzar por **una familia de P1** con revisión de sus resultados antes de continuar con las demás, y registrar los campos que falten.


---

# Adenda v0.4 · 17-12-2026 · Verificación estadística y evaluación definitiva
(Detalle en `VERIFICACION-ESTADISTICA-PILOTOS.md`. Lo anterior se conserva; donde difiera, prevalece esta adenda.)

## 1. Resultado de la verificación
- **Pregunta crítica de Kinoshita:** la cabeza larga del bíceps femoral **no** muestra interacción condición × tiempo (P = 0,588); sí efecto del tiempo (P = 0,010), con aumentos pequeños en ambas condiciones (prensa +5,3 %, extensión +2,0 %; g 0,23 y 0,09). **No está demostrado que la prensa produzca más hipertrofia que la extensión**, ni que el aumento sea específico de la prensa. La interpretación del 17-12 (v0.3) se rectifica (R-01).
- **El mismo criterio aplicado a todos los músculos** respalda diferencias entre condiciones solo en recto femoral (extensión > prensa), glúteo mayor, aductor mayor, grupos de glúteos y aductores, y total (prensa > extensión). En vastos, cuádriceps e isquios (grupo) no hay interacción: no se demuestra diferencia ni equivalencia.
- **Otros estudios:** 9 errores de interpretación detectados y 10 rectificaciones (equivalencia presentada sin margen en Larsen y otros; «heterogeneidad entre aductores» no contrastada; contradicciones entre estudios inferidas de significativo/no significativo; resultados agrupados de Plotkin leídos como musculares).
- **Ninguna rectificación invalida los pilotos**: todas reducen la fuerza con la que se enuncian conclusiones; ninguna cambia el estado de «Fase 8 no iniciada» ni obliga a rehacer el método.

## 2. Estado final de los tres pilotos
Cerrados documentalmente; todas las conclusiones de impacto elevado **provisionales**; sin doble revisión independiente; ningún coeficiente propuesto.

## 3. Evaluación definitiva de preparación
**Se mantiene: PREPARADA CON LIMITACIONES.** El problema estadístico detectado era de **interpretación en los informes** (no del método) y se ha corregido incorporando las reglas del §5.4 del protocolo. No hay errores sin corregir que puedan invalidar una conclusión vigente.

**Limitaciones aceptables para empezar P1 (documentadas):** ausencia de segundo revisor independiente; textos de pago (Kubo, Collings) sin leer; búsqueda no sistemática; muestras pequeñas y poblaciones no entrenadas; evidencia contradictoria o insuficiente en varias relaciones; intervalos de confianza de las figuras de Kinoshita no leídos.

**Errores que habrían bloqueado (ya resueltos):** presentar como diferencia una no demostrada; presentar como equivalencia una no significativa; atribuir un resultado de grupo a un músculo.

**Riesgo residual:** la regla estadística depende de la disciplina del revisor al leer cada estudio; el procedimiento de doble revisión lo mitigaría cuando haya revisor.

## 4. Primera familia de P1: recomendación razonada (no autorización)
| Familia | Delimitación | Utilidad para el método | Riesgos |
|---|---|---|---|
| **F23 Bisagras con rodilla casi extendida** (peso muerto rumano, rumano con mancuernas, buenos días; 3 ejercicios) | Muy delimitada | Hay estudios con RM **por músculo individual** de isquios (referencias ya verificadas en el registro: Maeo 2024, Morin 2025, Bourne 2017); resuelve el hueco de isquios que dejó el piloto C; ejercita las reglas estadísticas con comparaciones entre condiciones por cabeza; ficha de referencia y variantes bien definidas; ciclo de revisión corto | Es la que menos pone a prueba la herencia entre muchas variantes; evidencia del buenos días probablemente escasa |
| F22 Peso muerto (5 ejercicios) | Delimitada | Máxima incertidumbre reconocida por el proyecto; incluye aductores y glúteos en multiarticulares; Collings aporta fuerzas estimadas | Probable predominio de «insuficiente»; poca hipertrofia directa; menos informativa sobre el método |
| F26 Curl femoral (7 ejercicios) | Delimitada | Literatura abundante; prueba de herencia con 7 ejercicios | Es aislamiento: no pone a prueba la contribución indirecta en multiarticulares |
| F18/F19/F20 (sentadilla, prensa, zancada: 18 ejercicios) | Amplia | Ya piloteada | Demasiado grande para una primera familia; mucho trabajo de herencia |
**Recomendación:** empezar por **F23**, y dejar F22 como segunda. Es la mejor combinación de tamaño, existencia de evidencia por músculo individual y valor para comprobar las reglas estadísticas. Si el responsable prefiere priorizar el riesgo documentado del proyecto, F22 es la alternativa razonable. **Decisión suya.**
