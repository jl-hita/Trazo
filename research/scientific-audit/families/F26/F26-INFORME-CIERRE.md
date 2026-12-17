# F26 — Curl femoral y flexión de rodilla: informe de cierre

Fecha: 2026-12-17. Estado: **cerrada documentalmente** (investigación documental propia; **sin revisión independiente**).

RESUMEN-CIFRAS: ejercicios=7 relaciones=161 A=5 B=15 C=141

## 1. Identificación y alcance

Familia F26 del mapa (nivel P1, estado previo «Sin iniciar»). Siete ejercicios, 23 músculos de la taxonomía propuesta: 161 relaciones, todas revisadas una a una.

| exerciseId | Nombre | Nivel | Implemento | Rasgo técnico |
|---|---|---|---|---|
| `leg-curl` | Curl de Piernas Tumbado | Referencia | Máquina de curl tumbado | Tumbado boca abajo: isquios en longitud intermedia-corta |
| `seated-leg-curl` | Curl de Piernas Sentado | Independiente | Máquina de curl sentado | Sentado: isquios en mayor longitud |
| `nordic-hamstring-curl` | Curl Nórdico de Isquiotibiales | Independiente | Peso corporal | Caída controlada hacia delante con los tobillos sujetos |
| `ball-leg-curl` | Curl de Piernas con Pelota de Estabilidad | Variante | Pelota de estabilidad | Cadera extendida con control |
| `sliding-leg-curl` | Curl Femoral Deslizante | Variante | Deslizador | Deslizamiento |
| `trx-hamstring-curl` | Curl de Isquiotibiales con TRX | Variante | Suspensión | Suspensión |
| `banded-standing-curl` | Curl de Pierna de Pie con Banda | Independiente | Banda elástica | De pie, banda y unilateral |

Sin duplicados ni omisiones respecto del mapa. Ejes que impiden extrapolar: posición de la cadera (flexionada o extendida), tipo de contracción (concéntrica o excéntrica), implemento y carga unilateral. El catálogo actual asigna a todos el grupo Hamstrings; solo se usó como hipótesis. El curl nórdico figura como peso corporal y el de banda como unilateral.

## 2. Hipótesis iniciales y resultado

Bíceps femoral (cabezas larga y corta), semitendinoso, semimembranoso y gastrocnemio. **Se sostienen** como participantes en el curl tumbado, sentado y nórdico. Lo nuevo frente a la hipótesis es el reparto: el semitendinoso predomina en el nórdico y en el curl sentado, el curl tumbado aparece con mayor peso del bíceps femoral en EMG de superficie pero no en el T2 por resonancia (resultado dependiente de la técnica), y el sóleo y el glúteo mayor participan en el curl tumbado (isométrico) en proporciones no cuantificables.

## 3. Búsqueda (detalle en `F26-REGISTRO-BUSQUEDAS.md`)

Una búsqueda principal en PubMed con nueve consultas (260 PMID únicos) y consultas complementarias en Europa PMC para pelota, deslizador, banda, suspensión y curl sentado. **Solo resúmenes.** Se reutilizan referencias del registro de F23 (nórdico, curl sentado frente a tumbado, arquitectura) y se añaden 17 nuevas (REF-0114 a REF-0130). No se localizaron estudios sobre el curl con pelota, el deslizante ni el de banda; para el TRX solo hay un estudio de vibración sin niveles por músculo.

## 4. Evaluación crítica de los estudios clave

| Estudio | Diseño y muestra | Qué aporta | Límite principal |
|---|---|---|---|
| REF-0047 (Maeo 2021) | Intrapersona, 12 semanas, 20 adultos, RM | Curl sentado frente a tumbado: +14 % frente a +9 % de volumen de isquios; biarticulares más; monoarticular similar | Un solo laboratorio; sin desglose por músculo en el resumen |
| REF-0007 (Maeo 2024) | Ensayo con 42 varones, RM | Entrenamiento excéntrico con cadera flexionada frente a nórdico: patrones de hipertrofia distintos según la función de cada músculo | No es el curl sentado exacto |
| REF-0040 / REF-0012 / REF-0039 (Morin) | Cohorte única de 36 personas no entrenadas | Nórdico: semitendinoso +24 %; modelo de longitud y fuerza | Tres publicaciones de una misma cohorte, no independientes |
| REF-0055, REF-0119 (REF-0119), REF-0127 | HD-EMG, T2, EMG | Semitendinoso más activo que la cabeza larga en el nórdico | Muestras de 6 a 12 |
| REF-0028 y REF-0125 | Revisión y EMG | Alta activación del bíceps femoral en el nórdico | Resúmenes |
| REF-0115, REF-0116, REF-0114, REF-0118 | EMG, ecografía, T2 | Curl tumbado: gastrocnemio, sóleo, grosor de la cabeza larga, reparto entre cabezas | Isométricos o muestras pequeñas; técnica distinta |

**Observado, interpretación de los autores, interpretación propia.** Lo observado es cada diferencia de EMG, T2 o volumen. Las explicaciones por longitud muscular (REF-0047, REF-0040) son interpretación de los autores. La matriz solo recoge lo observado y marca como «dependiente de la técnica» lo que difiere entre EMG de superficie y T2. **No** se extrapola entre curl sentado y tumbado, ni del nórdico al curl en pelota, deslizante o banda.

## 5. Resultado: relaciones, A/B/C y evidencia

| Ejercicio | A | B | C | Total |
|---|---|---|---|---|
| `leg-curl` | 1 | 6 | 16 | 23 |
| `seated-leg-curl` | 2 | 3 | 18 | 23 |
| `nordic-hamstring-curl` | 2 | 6 | 15 | 23 |
| `ball-leg-curl` | 0 | 0 | 23 | 23 |
| `sliding-leg-curl` | 0 | 0 | 23 | 23 |
| `trx-hamstring-curl` | 0 | 0 | 23 | 23 |
| `banded-standing-curl` | 0 | 0 | 23 | 23 |
| **Total** | 5 | 15 | 141 | 161 |

| Estado de evidencia | Relaciones |
|---|---|
| Evidencia directa consistente | 5 |
| Evidencia directa limitada | 14 |
| Evidencia insuficiente | 8 |
| Resultados contradictorios o dependientes de la técnica | 1 |
| Sin estudios directos localizados | 133 |

| Tipo de evidencia presente | Relaciones |
|---|---|
| EMG | 20 |
| Hipertrofia | 11 |
| RM-T2 | 7 |
| Modelado | 1 |
| EMG-modelado | 1 |
| Ecografía aguda | 1 |
| Arquitectura | 1 |

Equivalencia A/B/C del protocolo v0.5 §17: A = escenario 1, B = escenarios 2 y 3, C = escenarios 4 y 5; estados de cierre documental, no una escala científica nueva. Las 133 relaciones «Sin estudios directos localizados» son C por definición.

## 6. Relaciones de alta incertidumbre y huecos

- **`ball-leg-curl`, `sliding-leg-curl`, `banded-standing-curl`**: ninguna relación con estudio; las 23 son C. El curl en supino de REF-0114 (Zebis 2013) no especifica implemento y no se usa para la pelota.
- **`trx-hamstring-curl`**: cinco relaciones con EMG medido pero sin niveles accesibles (C).
- **Semitendinoso en el curl tumbado**: resultado dependiente de la técnica (EMG de superficie frente a T2); se mantiene provisional.
- **Gastrocnemio y sóleo**: dato isométrico en el tumbado y agudo en el sentado; sin hipertrofia.
- **Glúteo mayor**: solo medido como baja activación; no se cuantifica.
- Ninguna relación del cuádriceps, erectores o abdominales más allá del nórdico y de un cociente isquios:cuádriceps.

## 7. Revisión crítica de coherencia (única)

Contrastada la matriz con los resúmenes: (1) los tres artículos de Morin se tratan como una sola cohorte; (2) «dependiente de la técnica» se asigna solo al semitendinoso del curl tumbado, donde los métodos difieren; (3) el nórdico no hereda el curl sentado ni al revés. Sin correcciones materiales adicionales. Ver `F26-HISTORIAL-DE-CAMBIOS.md`.

## 8. Decisiones que no pueden tomarse todavía

Cualquier modificación de contribuciones del catálogo para pelota, deslizante, TRX o banda; la elección de cabezas por ejercicio (faltan estudios con desglose por músculo); la relevancia de la posición del tobillo en curl tumbado frente a sentado.

## 9. Limitaciones

Una búsqueda principal; solo resúmenes; un solo revisor; no es una revisión sistemática; EMG de superficie con crosstalk entre cabezas; T2 y ecografía no son hipertrofia; muestras pequeñas; participantes mayoritariamente varones jóvenes.

## 10. Confirmaciones

Sin coeficientes calculados ni propuestos. Sin modificación de catálogo, seed, motor, backend, base de datos, Android ni documentos oficiales. Revisión independiente: **pendiente (no realizada)**.
