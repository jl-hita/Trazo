# F19 — Prensa y hack: informe de cierre

Fecha: 2026-12-17. Estado: **cerrada documentalmente** (investigación documental propia; **sin revisión independiente**).

RESUMEN-CIFRAS: ejercicios=3 relaciones=69 A=1 B=9 C=59

## 1. Identificación y alcance

Familia F19 del mapa (nivel P1, estado previo «Sin iniciar»). 3 ejercicios y 23 músculos de la taxonomía propuesta: 69 relaciones, todas revisadas una a una. Se investigó junto con las otras dos familias de la tanda (F18, F19 y F20) en una sola búsqueda; ver `../F18/F18-F20-REGISTRO-BUSQUEDAS.md`.

| exerciseId | Nombre | Nivel | Implemento | Rasgo técnico |
|---|---|---|---|---|
| `leg-press` | Prensa de Piernas | Referencia | Máquina de prensa | Prensa de piernas |
| `horizontal-leg-press` | Prensa de Piernas Horizontal | Independiente | Prensa horizontal | Ángulo de cadera distinto |
| `hack-squat` | Hack Squat | Independiente | Máquina hack | Trayectoria guiada y torso apoyado |

Sin duplicados ni omisiones respecto del mapa. Ejes que impiden extrapolar: implemento (barra, mancuerna, máquina), profundidad, postura, trayectoria guiada o libre, carga unilateral o bilateral. El catálogo actual solo se usó como hipótesis, no como evidencia.

## 2. Hipótesis iniciales y resultado

Hipótesis: Cuádriceps, glúteo mayor y aductor mayor. Los vastos, el glúteo mayor y el aductor mayor se sostienen en la prensa; el recto femoral se activa pero crece poco. Hack squat sin estudios.

## 3. Evaluación crítica de los estudios clave

| Estudio | Diseño y muestra | Qué aporta | Límite principal |
|---|---|---|---|
| REF-0021 (Kinoshita 2026) | Ensayo de 12 semanas, 17 no entrenados, RM y EMG | Prensa: vastos comparables a la extensión, glúteo mayor +15,4 %, aductor mayor +6,2 %, recto femoral +1,1 % | n = 17; un solo estudio con desglose por músculo |
| REF-0030 y REF-0031 | Ensayos de 8 semanas en entrenados | Vasto lateral favorece la prensa; el rango de rodilla no cambia la hipertrofia del cuádriceps | Medidas de grosor, no volumen |
| REF-0145 | Revisión sistemática de EMG | Vastos y recto femoral los más activados; bíceps femoral y gastrocnemio medial cerca de la extensión | Revisión; no mide hipertrofia |
| REF-0147, REF-0146 | EMG cruzado | Efecto del respaldo y de los pies; el vasto medial oblicuo es el más activado | Resúmenes |
| REF-0149, REF-0148 | EMG en prensa horizontal | Recto femoral y cuádriceps en prensa horizontal | Año 1998; volante inercial |

**Observado, interpretación de los autores, interpretación propia.** Lo observado son las diferencias de EMG, tamaño o momentos citadas; los autores interpretan los momentos como demanda muscular y el EMG como activación, lo que aquí se mantiene como inferencia y no como contribución; la matriz solo recoge lo observado. **No** se extrapola entre barra, mancuerna y máquina, entre unilateral y bilateral, ni entre profundidades.

## 4. Resultado: relaciones, A/B/C y evidencia

| Ejercicio | A | B | C | Total |
|---|---|---|---|---|
| `leg-press` | 1 | 7 | 15 | 23 |
| `horizontal-leg-press` | 0 | 2 | 21 | 23 |
| `hack-squat` | 0 | 0 | 23 | 23 |
| **Total** | 1 | 9 | 59 | 69 |

| Estado de evidencia | Relaciones |
|---|---|
| Evidencia directa consistente | 1 |
| Evidencia directa limitada | 8 |
| Evidencia insuficiente | 3 |
| Resultados contradictorios o dependientes de la técnica | 1 |
| Sin estudios directos localizados | 56 |

| Tipo de evidencia presente | Relaciones |
|---|---|
| Hipertrofia | 10 |
| EMG | 9 |

Equivalencia A/B/C del protocolo v0.5 §17: A = escenario 1, B = escenarios 2 y 3, C = escenarios 4 y 5; estados de cierre documental, no una escala científica nueva. Las 56 relaciones «Sin estudios directos localizados» son C por definición.

## 5. Relaciones de alta incertidumbre y huecos

- **`hack-squat`**: ningún estudio de EMG ni de hipertrofia localizado; 23 relaciones C.
- **`horizontal-leg-press`**: solo EMG aislado del recto femoral (1998) y un estudio con volante.
- **Recto femoral en la prensa**: EMG activo pero tamaño muscular casi sin cambio; dependiente de la técnica.
- **Glúteo mayor y aductor mayor**: un solo ensayo longitudinal (REF-0021).

## 6. Revisión crítica de coherencia (única)

Contrastada la matriz con los resúmenes leídos. Correcciones: se retiraron referencias sin uso, se cambió el estado de la sentadilla con peso corporal y de la pistol a indirecto y se evitó asignar a mancuernas o barra los resultados de la sentadilla búlgara sin implemento indicado. Ver `../F18/F18-F20-HISTORIAL-DE-CAMBIOS.md`.

## 7. Decisiones que no pueden tomarse todavía

Cualquier modificación de contribuciones del catálogo para los ejercicios sin estudios; el reparto entre cabezas o porciones; la elección entre implementos.

## 8. Limitaciones

Una búsqueda principal; solo resúmenes; un solo revisor; no es revisión sistemática; EMG no es hipertrofia; muestras pequeñas y sobre todo jóvenes; en varios estudios no consta el implemento.

## 9. Confirmaciones

Sin coeficientes calculados ni propuestos. Sin modificación de catálogo, seed, motor, backend, base de datos, Android ni documentos oficiales. Revisión independiente: **pendiente (no realizada)**.
