# P1-F23 · Historial de cambios respecto a la versión del 17-12-2026 (primera entrega)

Copia de la versión anterior: `_copias-seguridad/2026-12-17-previa-a-cierre-F23/`. Los cambios se identifican por «C-n». Nada se ha sustituido sin registro.

## 1. Conclusiones anteriores corregidas

| Id | Relación afectada | Versión anterior | Problema | Corrección | Fuente |
|---|---|---|---|---|---|
| C-01 | Isquios (BFlh, SM), fuerza modelada en el rumano | «Pico de fuerza ≈ 1,6 y 1,9 veces el peso corporal… el semimembranoso recibe el pico más alto» | Los valores se compararon entre tareas dentro de cada músculo, no entre músculos; no se especificó qué representan; se usaban para ordenar músculos | Se describe: pico de fuerza durante la fase excéntrica de 6 repeticiones al RPE ≥ 8, estimado con un modelo guiado por EMG y RM, normalizado al peso corporal, 20 participantes activos. Se elimina la ordenación entre músculos y su uso como estímulo | REF-0065 (resumen) |
| C-02 | Semimembranoso, hipertrofia | «En el peso muerto rígido mostró hipertrofia selectiva (+11,2 %)» dentro de la ficha del rumano | Mezclaba variante y ejercicio | Se declara que es peso muerto con piernas rígidas, NO rumano; se añade «media ± DE», la variabilidad y que no se comprobó si superó al control; se añade que el modelo (REF-0040) no explica esa hipertrofia por la fuerza | REF-0012, REF-0040 |
| C-03 | Aductor mayor, rumano y buenos días | Rumano: «un modelo con EMG le atribuye fuerza alta en peso muerto»; buenos días: «demanda de momento de extensión de cadera alta» | El momento global no se atribuye a un músculo; el modelo de Collings es de peso muerto convencional y sumo y su «nivel 1» es una clasificación relativa entre 8 ejercicios; no se distinguían las porciones | Se reescribe: ningún estudio mide el aductor mayor en rumano ni en buenos días; se separan capacidad anatómica (porciones isquiocondílea y pubofemoral), brazo de momento, EMG isométrico y modelo de peso muerto; estado indirecta con confianza muy baja en ambos | REF-0020, 0068, 0069, 0076–0078 |
| C-04 | Buenos días, aductor mayor | Evidencia insuficiente | Existía información anatómica y EMG isométrica que justificaba al menos inferencia indirecta explícita | Pasa a «Evidencia indirecta» con confianza muy baja; no cambia la ausencia de medida directa | REF-0076–0078 |
| C-05 | Semitendinoso frente a bíceps femoral | «Mayor activación del semitendinoso que del bíceps femoral en varios estudios» | Un metaanálisis posterior no halló diferencia global entre ST y BF y el resultado depende del ejercicio | Se matiza; no se establece orden fiable de activación entre cabezas para el rumano | REF-0074, REF-0080, REF-0079 |
| C-06 | Erectores en buenos días | «La mayor activación media entre los músculos medidos» | Solo se midieron cuatro músculos (isquios medial y lateral y erectores lumbar y torácico) | Se limita la afirmación a esos cuatro músculos | REF-0057 |
| C-07 | Registro: REF-0020 | Texto del resumen parcial («fuerzas altas…») sin aclarar ejercicios | Podía leerse como aplicable al rumano | Se detalla: peso muerto convencional y sumo, no rumano ni buenos días; clasificación k-medias | REF-0020 |
| C-08 | 19 relaciones «No investigado» (RDL 6, DB 6, GM 7) | Estado «No investigado» | Tras las búsquedas específicas del cierre se buscó y no se localizaron estudios; «no investigado» no era correcto | Pasan a «Evidencia insuficiente» con la nota de búsqueda; ninguna relación queda «No investigado» | Registro de búsquedas |
| C-09 | Matriz del cierre | Sin escenario de suficiencia | Faltaba la clasificación en cinco escenarios pedida | Columna `escenarioCierre` en la matriz y en las fichas | — |

## 2. Conclusiones anteriores confirmadas

| Id | Conclusión | Comprobación |
|---|---|---|
| K-01 | Kinoshita 2026: diferencias prensa–extensión de rodilla | Respaldadas por interacción ejercicio × tiempo ajustada (BH) en glúteo mayor, glúteos y recto femoral y, de forma frágil, aductor mayor (P = 0,029). El IC de la diferencia de cambio excluye cero solo en glúteo mayor y grupo de glúteos; en recto femoral, aductor mayor, aductores y total incluye cero. Un cambio dentro de una condición no se interpreta como superioridad (Anexo A de `VERIFICACION-ESTADISTICA-PILOTOS.md`) |
| K-02 | Delgado 2019: «el rumano es igual de eficaz que el hip thrust» | Se mantiene la crítica: ES 0,49, p = 0,285, n = 8; no significativo no es equivalencia |
| K-03 | Crawford 2025: sin diferencias entre rumano y nórdico | Se mantiene como «compatible con ausencia de diferencia detectable»; sin control sin entrenamiento |
| K-04 | Bourne 2017 no estudió el rumano | Se mantiene (extensión de cadera a 45°, F25) |
| K-05 | Hipertrofia solo estudiada en isquios | Reconfirmada por la búsqueda ampliada (OpenAlex y citaciones de Crawford, Coratella, Morin, Breed) |

## 3. Cambios de contenido (primera ronda)

- Registro bibliográfico: 16 referencias nuevas (REF-0073 a REF-0088) y corrección de REF-0020.
- Matriz: 69 relaciones revisadas; estados en `P1-F23-MATRIZ-COBERTURA.csv` v2.
- Nuevos documentos: comparación de variantes, historial de cambios.
- Informe general, registro de búsquedas, cotejos, decisiones, limitaciones y resumen ejecutivo actualizados; el cotejo de Schellenberg 2013 (REF-0073) es nuevo.
- Sin cambios en repositorios, catálogo ni documentos oficiales de TRAZO.

## 4. Ronda de cierre científico y documental (17-12-2026)

Corrección de calidad con contraste directo de fuentes (Crossref, PubMed, Europe PMC, OpenAlex y textos abiertos de PMC). Tipos de cambio: corrección factual (CF), nueva evidencia (NE), cambio de interpretación (CI), cambio de clasificación (CC), corrección editorial (CE), incertidumbre no resuelta (IN). No se eliminó ninguna conclusión anterior sin registrarlo. La matriz refleja el estado anterior en `P1-F23-REVISION-69-RELACIONES.csv` (columna `estadoAnterior`).

| Id | Relación o referencia | Estado anterior | Estado nuevo | Modificación y justificación | Fuentes | Incertidumbres | Tipo |
|---|---|---|---|---|---|---|---|
| C-10 | REF-0073 (Schellenberg 2013) | DOI 10.1519/JSC.0b013e318267918b; «PMID y DOI coincidentes» | DOI 10.1186/2052-1847-5-27 | El DOI anterior pertenece a otro artículo (Crossref); PubMed y Crossref confirman el nuevo con título y autores. Corregido en el registro y en las referencias de las fichas | Crossref; PubMed 24314057 | Ninguna; no cambia ninguna conclusión | CF |
| C-11 | REF-0079 (Hirose 2021) | DOI 10.1249/MSS.0b013e318236a3d2 | DOI 10.1371/journal.pone.0245838 | Mismo tipo de error; PubMed y Crossref coinciden con el nuevo | Crossref; PubMed 33561137 | Ninguna | CF |
| C-12 | REF-0058 (McGill 2009) | DOI de PubMed (…3e3181a0227e) que Crossref asigna a otro artículo; identificada por PMID | DOI 10.1519/JSC.0b013e31818efcb3 | Crossref devuelve este DOI para el mismo título y autores; PubMed registra J Strength Cond Res 2009;23(2):455-64 | Crossref (búsqueda bibliográfica); PubMed 19258883 | El campo DOI de PubMed sigue sin resolver al mismo artículo | CF |
| C-13 | Buenos días × glúteo mayor; REF-0082 (Ju 2025) | EMG «Evidencia insuficiente»; texto «sin EMG de glúteo mayor» | EMG «Evidencia directa limitada» | El resumen confirma EMG del glúteo mayor en 19 varones y cuatro rotaciones de cadera: menor actividad concéntrica con rotación interna (p = 0,011). No es hipertrofia ni magnitud relativa | OpenAlex (resumen) | La fase excéntrica (p = 0,069 según el dato de partida) no figura en el resumen; sin comprobar | CF, CC |
| C-14 | Buenos días × glúteo mayor; REF-0064 frente a REF-0026 | «Evidencia contradictoria»; diferencias de población, carga y modelo «sin resolver» | «Resultados contradictorios o dependientes de la técnica» | Ambos modelos usan OpenSim Gait2392_Simbody con optimización estática y el 25 % del peso corporal; difieren en la flexión de rodilla (< 10° frente a ≈ 39,8°), en el sexo y el tamaño de la muestra (13 con 4 mujeres frente a 8 mujeres) y en el laboratorio. REF-0026 no midió el EMG del glúteo mayor (sí ocho otros músculos). Los autores de REF-0026 atribuyen la diferencia a la flexión de rodilla: compatible, no demostrado. REF-0026 pasa de resumen a texto parcial | PMC11036218; PMC5513080; PMC4304869 | La causa de la discrepancia no se puede aislar; el resumen de REF-0026 cita la parte medial y el texto la intermedia | CI, CC |
| C-15 | REF-0041 (Crawford 2025); rumano × isquios | «Con rumano de sesgo excéntrico el área de sección … aumentó ≈ 10 %» | Efecto agregado del tiempo, sin atribución al rumano | Texto completo: dos grupos (rumano y nórdico) sin control; ACSA 8,2 → 8,9 cm² (+0,78; IC 0,45–1,11), efecto principal del tiempo, sin interacción grupo × tiempo ni tiempo × músculo (p > 0,07) ni diferencia entre grupos (p = 0,60). No atribuible al rumano por separado ni a músculos individuales | PMC13588141 | Dosis y duración (6 semanas); sin control | CI |
| C-16 | REF-0012, REF-0039 y REF-0040 (Morin) | Contados por separado | Un único ensayo (36 personas, control, nórdico y peso muerto con piernas rígidas, 9 semanas) | Los resúmenes describen el mismo diseño y las mismas cifras; REF-0040 repite las cifras crónicas (+24,4 % y +11,2 %) y se trata como probablemente no independiente | Europe PMC (resúmenes) | n y procedencia de REF-0040 sin confirmar | CF |
| C-17 | REF-0073 y REF-0064; ETH 2015 | Dos estudios de buenos días | Una cohorte (13 participantes); REF-0064 reutiliza sus datos | REF-0064 declara usar datos de estudios previos; existe una tesis con datos de la misma medición | PMC5513080; OpenAlex | — | CF |
| C-18 | REF-0067 y REF-0075 (Collings) | Independientes | Posible misma muestra (14 futbolistas, ocho ejercicios) | Edades 18-32 y 18-30; no confirmado | Europe PMC | Sin texto completo | IN |
| C-19 | Acceso de REF-0026, 0057, 0064, 0065, 0077 y 0082 | 3, 2, 2, 3, 3 y 3 | 2, 2, 2, 3, 3 y 3 | Solo REF-0026 cambia (texto abierto leído de forma dirigida). REF-0065, 0077 y 0082 siguen en resumen: sin texto abierto localizado | PMC; Europe PMC; OpenAlex | — | CF |
| C-20 | Aductor mayor (rumano y buenos días); REF-0077 | «La porción pubofemoral es principalmente aductora y no hay motivo para atribuirle participación; la isquiocondílea es la candidata» | Sin división clásica asumida | El resumen define tres porciones por la inserción de los fascículos (posterior, anterior-distal y anterior-proximal), caracteriza las dos primeras y no describe la tercera; datos en posición neutra y 15 adultos. Se evita tratar el músculo como unidad homogénea y se conserva la evidencia indirecta y la confianza muy baja | Europe PMC (resumen) | Equivalencia con la división isquiocondílea-pubofemoral no establecida | CI |
| C-21 | 19 relaciones con «No investigado» | Texto «No investigado» en la conclusión | «Sin estudios directos localizados» | Expresión coherente con el estado; no se interpreta como ausencia de contribución | Registro de búsquedas | — | CE |
| C-22 | ANT en los tres ejercicios | «El catálogo lo lista como secundario» (rumano con barra y buenos días) | El catálogo no lo lista (solo figura en el rumano con mancuernas, valor 0) | Contraste con el seed (solo lectura): `primaryMuscles` y `secondaryMuscles` | exercise-catalog.json | La composición del grupo Forearms no está documentada | CF |
| C-23 | Buenos días × semitendinoso | «Se activa más que el bíceps femoral en los ejercicios comparados» | Afirmación limitada a un estudio, con matiz del metaanálisis | Contradecía C-05; los dos modelos dan fuerza baja (< 5 N/kg) | REF-0049, REF-0074, REF-0064, REF-0026 | EMG y modelo discrepan | CI |
| C-24 | 69 relaciones | «Evidencia insuficiente» (52), «indirecta razonable» (2), «contradictoria» (1) | «Sin estudios directos localizados» (41), «Evidencia insuficiente» (11), «Evidencia indirecta» (2), «Resultados contradictorios o dependientes de la técnica» (1) | «Sin estudios» cuando las búsquedas no hallaron estudios directos; «insuficiente» cuando hay datos que no permiten concluir | Matriz | — | CE, CC |
| C-25 | Rumano × bíceps femoral y vastos; REF-0092 (nueva) | Sin esta referencia | Referencia añadida | Estudio EMG (n = 15; solo resumen): sin diferencia de bíceps femoral entre rumano y convencional; vasto lateral mayor en el convencional | OpenAlex; Crossref | Solo resumen; revista universitaria | NE |
| C-26 | Buenos días × glúteo medio, cuádriceps y bíceps femoral cabeza corta; REF-0026 | REF-0026 no citada en estas relaciones | Citada | El modelo y el EMG de REF-0026 aportan datos omitidos; sin magnitudes extraídas | PMC11036218 | Cifras de figuras y tablas sin leer | NE |
| C-27 | Buenos días × erectores lumbares | «La mayor activación media de los músculos medidos» | «De los cuatro músculos medidos» | Precisión de C-06 | PMC4304869 | — | CF |

### Confirmaciones de la ronda de cierre

| Id | Conclusión | Comprobación |
|---|---|---|
| K-06 | Takahashi 2025: porciones posterior y anterior-distal > 80 % del volumen y del área de sección fisiológica; mayor brazo de momento para extensión que para aducción; torque potencial más del doble para extensión | Confirmado en el resumen; cadera en posición neutra, 15 adultos |
| K-07 | Breed 2026: rumano bilateral con el mayor pico de fuerza de bíceps femoral cabeza larga (1,6 PC) y semimembranoso (1,9 PC) entre las tareas comparadas; 10 hombres y 10 mujeres | Confirmado en el resumen; comparación entre tareas dentro de cada músculo |
| K-08 | Vigotsky 2015: EMG de isquios medial y lateral y erectores lumbar y torácico; 15 hombres; el glúteo mayor no se midió | Confirmado en texto parcial |
| K-09 | Crawford 2025: longitud de fascículo +0,80 cm (9 %), ángulo de peniación −1,2°, grosor sin cambio (p = 0,29) | Confirmado en texto completo |
| K-10 | Jaeggi 2024: 8 mujeres; 25 % del peso corporal; Gait2392_Simbody con optimización estática; flexión de rodilla ≈ 39,8° en buenos días | Confirmado en texto parcial |

## 5. Cierre definitivo de F23: observaciones de la revisión científica independiente (17-12-2026)

Sin nuevas búsquedas bibliográficas. Se usan las referencias ya registradas. Los cambios son de redacción y, en un caso, de clasificación.

| Id | Observación | Relación o referencia | Estado anterior | Estado nuevo | Modificación y justificación | Fuentes | Incertidumbres | Tipo |
|---|---|---|---|---|---|---|---|---|
| C-28 | R-IND-01 | Rumano con mancuernas, 23 relaciones | «Sin estudios directos localizados» sin matiz de búsqueda | Igual, con la limitación declarada | Una consulta de Europe PMC exigía también «barbell» y pudo excluir estudios exclusivos con mancuernas; no hubo cadena específica en PubMed. No se repite la búsqueda; las 23 relaciones no cambian de estado | Registro de búsquedas, tabla 3 | La existencia de estudios con mancuernas no está descartada | IN |
| C-29 | R-IND-02 | Buenos días × bíceps femoral, cabeza corta | «Evidencia insuficiente» (escenario 4) | «Evidencia directa limitada» solo de modelado (escenario 2; confianza muy baja) | Dos modelos específicos del ejercicio (REF-0064 y REF-0026) incluyen la cabeza corta; es modelado genérico escalado y no validado, no EMG ni hipertrofia ni contribución elevada | REF-0064; REF-0026 | Sin medición in vivo; REF-0064 comparte cohorte con REF-0073 | CC |
| C-30 | R-IND-03 | Buenos días × bíceps femoral, cabeza larga | Redacción sin precisión anatómica | Estado igual; se precisa que el EMG de superficie no aísla la cabeza larga | Las mediciones se refieren a isquios laterales o bíceps femoral en conjunto | REF-0057; REF-0049; REF-0082; REF-0026 | Atribución a la cabeza larga convencional | CI |
| C-31 | R-IND-04 | Buenos días × glúteo medio | «Evidencia insuficiente» | Igual, con cautela explícita | EMG y modelo no se traducen en contribución relevante ni hipertrofia; la incertidumbre se conserva | REF-0049; REF-0026 | Cifras no extraídas | IN |
