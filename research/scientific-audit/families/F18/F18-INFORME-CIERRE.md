# F18 — Sentadilla bilateral: informe de cierre

Fecha: 2026-12-17. Estado: **cerrada documentalmente** (investigación documental propia; **sin revisión independiente**).

RESUMEN-CIFRAS: ejercicios=8 relaciones=184 A=3 B=24 C=157

## 1. Identificación y alcance

Familia F18 del mapa (nivel P1, estado previo «Sin iniciar»). 8 ejercicios y 23 músculos de la taxonomía propuesta: 184 relaciones, todas revisadas una a una. Se investigó junto con las otras dos familias de la tanda (F18, F19 y F20) en una sola búsqueda; ver `../F18/F18-F20-REGISTRO-BUSQUEDAS.md`.

| exerciseId | Nombre | Nivel | Implemento | Rasgo técnico |
|---|---|---|---|---|
| `squat` | Sentadilla Trasera con Barra | Referencia | Barra trasera | Barra sobre la espalda |
| `front-squat` | Sentadilla Frontal | Independiente | Barra frontal | Torso más vertical y más rodilla |
| `pause-squat` | Sentadilla con Pausa | Variante | Barra | Pausa en el fondo |
| `zercher-squat` | Sentadilla Zercher | Independiente | Barra en los codos | Carga delante, en los codos |
| `smith-machine-squat` | Sentadilla en Máquina Smith | Independiente | Máquina Smith | Trayectoria guiada y pies adelantados |
| `goblet-squat` | Sentadilla Goblet | Variante | Mancuerna o kettlebell | Carga frontal ligera |
| `db-squat` | Sentadilla con Mancuernas | Variante | Mancuernas | Mancuernas a los lados |
| `bodyweight-squat` | Sentadilla con Peso Corporal | Variante | Sin carga externa | Sin carga externa |

Sin duplicados ni omisiones respecto del mapa. Ejes que impiden extrapolar: implemento (barra, mancuerna, máquina), profundidad, postura, trayectoria guiada o libre, carga unilateral o bilateral. El catálogo actual solo se usó como hipótesis, no como evidencia.

## 2. Hipótesis iniciales y resultado

Hipótesis: Cuádriceps (recto femoral y vastos), glúteo mayor, aductor mayor, isquios y erectores. Se sostienen para la sentadilla trasera, frontal y Smith la participación y el crecimiento de los vastos; el recto femoral es contradictorio; los isquios no crecen y los aductores y el glúteo mayor dependen de la profundidad y la condición. Pausa y Zercher no tienen estudios.

## 3. Evaluación crítica de los estudios clave

| Estudio | Diseño y muestra | Qué aporta | Límite principal |
|---|---|---|---|
| REF-0004 (Kubo 2019) | Ensayo, 17 varones, 10 semanas, RM | Sentadilla completa frente a media: vastos +4,9 %, aductores +6,2 %, glúteo mayor +6,7 % con la completa; recto femoral e isquios sin cambio | Dato de aductores en conjunto; n pequeña |
| REF-0003 (Plotkin 2023) | Ensayo, 34 no entrenados, RM | Sentadilla frente a empuje de cadera: cuádriceps y aductores a favor de la sentadilla; glúteo similar | No entrenados; 9 semanas |
| REF-0023 y REF-0143 | Ensayos con sentadilla en máquina Smith | Vasto lateral crece; recto femoral crece poco o nada | Mujeres no entrenadas; ecografía |
| REF-0131 | EMG cruzado, n = 6 | Sentadilla libre activa más gastrocnemio, bíceps femoral y vasto medial que la Smith | n = 6 |
| REF-0133, REF-0134, REF-0137, REF-0138 | EMG y biomecánica | La frontal activa los músculos del muslo de forma comparable a la trasera | Muestras de 10 a 18; resúmenes |
| REF-0141 | EMG, 10 levantadores | La contribución relativa del glúteo mayor aumenta con la profundidad | Solo cuatro músculos |

**Observado, interpretación de los autores, interpretación propia.** Lo observado son las diferencias de EMG, tamaño o momentos citadas; los autores interpretan los momentos como demanda muscular y el EMG como activación, lo que aquí se mantiene como inferencia y no como contribución; la matriz solo recoge lo observado. **No** se extrapola entre barra, mancuerna y máquina, entre unilateral y bilateral, ni entre profundidades.

## 4. Resultado: relaciones, A/B/C y evidencia

| Ejercicio | A | B | C | Total |
|---|---|---|---|---|
| `squat` | 1 | 10 | 12 | 23 |
| `front-squat` | 1 | 7 | 15 | 23 |
| `pause-squat` | 0 | 0 | 23 | 23 |
| `zercher-squat` | 0 | 0 | 23 | 23 |
| `smith-machine-squat` | 1 | 3 | 19 | 23 |
| `goblet-squat` | 0 | 3 | 20 | 23 |
| `db-squat` | 0 | 1 | 22 | 23 |
| `bodyweight-squat` | 0 | 0 | 23 | 23 |
| **Total** | 3 | 24 | 157 | 184 |

| Estado de evidencia | Relaciones |
|---|---|
| Evidencia directa consistente | 3 |
| Evidencia directa limitada | 21 |
| Evidencia indirecta | 3 |
| Evidencia insuficiente | 3 |
| Resultados contradictorios o dependientes de la técnica | 3 |
| Sin estudios directos localizados | 151 |

| Tipo de evidencia presente | Relaciones |
|---|---|
| EMG | 24 |
| Hipertrofia | 14 |
| Biomecánica | 1 |

Equivalencia A/B/C del protocolo v0.5 §17: A = escenario 1, B = escenarios 2 y 3, C = escenarios 4 y 5; estados de cierre documental, no una escala científica nueva. Las 151 relaciones «Sin estudios directos localizados» son C por definición.

## 5. Relaciones de alta incertidumbre y huecos

- **`pause-squat`** y **`zercher-squat`**: ningún estudio localizado; 23 relaciones C cada una. La pausa no se infiere de la sentadilla trasera ni de la sentadilla a caja (McBride 2010 compara con sentadilla a caja y no se usa).
- **`bodyweight-squat`**: solo evidencia indirecta de una progresión de varios ejercicios (3 relaciones, C).
- **`goblet-squat`** y **`db-squat`**: pocos datos de EMG; ninguno de hipertrofia.
- **Recto femoral, glúteo mayor y aductores en la trasera**: resultados contradictorios o dependientes de la profundidad y de la técnica.
- **Isquios**: sin crecimiento a nivel de grupo; no se separan cabezas.

## 6. Revisión crítica de coherencia (única)

Contrastada la matriz con los resúmenes leídos. Correcciones: se retiraron referencias sin uso, se cambió el estado de la sentadilla con peso corporal y de la pistol a indirecto y se evitó asignar a mancuernas o barra los resultados de la sentadilla búlgara sin implemento indicado. Ver `../F18/F18-F20-HISTORIAL-DE-CAMBIOS.md`.

## 7. Decisiones que no pueden tomarse todavía

Cualquier modificación de contribuciones del catálogo para los ejercicios sin estudios; el reparto entre cabezas o porciones; la elección entre implementos.

## 8. Limitaciones

Una búsqueda principal; solo resúmenes; un solo revisor; no es revisión sistemática; EMG no es hipertrofia; muestras pequeñas y sobre todo jóvenes; en varios estudios no consta el implemento.

## 9. Confirmaciones

Sin coeficientes calculados ni propuestos. Sin modificación de catálogo, seed, motor, backend, base de datos, Android ni documentos oficiales. Revisión independiente: **pendiente (no realizada)**.
