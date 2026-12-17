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

## 3. Cambios de contenido

- Registro bibliográfico: 16 referencias nuevas (REF-0073 a REF-0088) y corrección de REF-0020.
- Matriz: 69 relaciones revisadas; estados en `P1-F23-MATRIZ-COBERTURA.csv` v2.
- Nuevos documentos: comparación de variantes, historial de cambios.
- Informe general, registro de búsquedas, cotejos, decisiones, limitaciones y resumen ejecutivo actualizados; el cotejo de Schellenberg 2013 (REF-0073) es nuevo.
- Sin cambios en repositorios, catálogo ni documentos oficiales de TRAZO.
