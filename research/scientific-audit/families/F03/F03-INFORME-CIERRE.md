# F03 — Fondos en paralelas: informe de cierre

Fecha: 2026-12-17. Estado: **cerrada documentalmente** (investigación documental propia; **sin revisión independiente**).

RESUMEN-CIFRAS: ejercicios=2 relaciones=18 A=0 B=1 C=17

## 1. Identificación y alcance

Familia F03 del mapa (nivel P1, estado previo «Sin iniciar»). 2 ejercicios y 9 músculos de la taxonomía propuesta (`PEC-MAYOR`, `PEC-CLAV`, `PEC-ESTCOS`, `PEC-COST`, `DEL-ANT`, `TRI`, `TRI-LARGA`, `TRI-LAT`, `TRI-MED`): 18 relaciones, todas revisadas una a una. Se investigó junto con las otras cuatro familias de tren superior en una sola búsqueda; ver `../F01/F01-F09-REGISTRO-BUSQUEDAS.md`. El conjunto de músculos es propio de la familia, no los 23 de la parte inferior; las filas de músculo completo (`PEC-MAYOR`, `TRI`) acogen los resultados que no separan cabezas.

| exerciseId | Nombre | Nivel | Implemento | Rasgo técnico |
|---|---|---|---|---|
| `parallel-bar-dips` | Fondos en Paralelas | Referencia | Paralelas | Peso corporal |
| `weighted-dip` | Fondos con Lastre | Variante | Paralelas y lastre | Misma mecánica con lastre |

Sin duplicados ni omisiones respecto del mapa. Ejes que impiden extrapolar: implemento (barra, mancuerna, máquina, banda, polea), ángulo del banco, agarre, recorrido y posición. El catálogo actual solo se usó como hipótesis, no como evidencia.

## 2. Hipótesis iniciales y resultado

Hipótesis: Pectoral (porción inferior), tríceps y deltoides anterior. Resultado: Solo hay un estudio de EMG con el tríceps en el fondo en barra; el pectoral no tiene datos legibles y los fondos con lastre carecen de estudios.

## 3. Evaluación crítica de los estudios clave

| Estudio | Diseño y muestra | Qué aporta | Límite principal |
|---|---|---|---|
| REF-0184 | EMG y cinemática, 13 varones experimentados | Pico de tríceps 1,04 mV en el fondo en barra frente a 0,83 mV en el de banco | Señal sin normalizar; no se leyó el texto completo |

**Observado, interpretación de los autores, interpretación propia.** Lo observado son las diferencias de EMG, tamaño o fuerza estimada citadas; los autores interpretan la EMG como activación, lo que aquí se mantiene como inferencia y no como contribución. No se extrapola entre barra, mancuernas, máquina, banda y polea, entre ángulos de banco ni entre agarres. En esta tanda una relación se cierra como **A** solo si hay evidencia directa concordante de tamaño y de activación del mismo músculo para el mismo ejercicio; la EMG regional por sí sola (cabezas del pectoral, cabezas del tríceps) se cierra como **B** porque no hay hipertrofia por cabeza.

## 4. Resultado: relaciones, A/B/C y evidencia

| Ejercicio | A | B | C | Total |
|---|---|---|---|---|
| `parallel-bar-dips` | 0 | 1 | 8 | 9 |
| `weighted-dip` | 0 | 0 | 9 | 9 |
| **Total** | 0 | 1 | 17 | 18 |

| Estado de evidencia | Relaciones |
|---|---|
| Evidencia directa limitada | 1 |
| Evidencia insuficiente | 5 |
| Sin estudios directos localizados | 12 |

| Tipo de evidencia presente | Relaciones |
|---|---|
| EMG | 6 |

Equivalencia A/B/C del protocolo v0.5 §17: A = escenario 1, B = escenarios 2 y 3, C = escenarios 4 y 5; estados de cierre documental, no una escala científica nueva. Las 12 relaciones «Sin estudios directos localizados» son C por definición.

## 5. Relaciones de alta incertidumbre y huecos

- **`weighted-dip`**: ningún estudio localizado; no se hereda de los fondos con peso corporal.
- **Pectoral y deltoides anterior en los fondos**: el resumen leído no nombra otros músculos y el texto completo no pudo leerse; no se infiere contribución.
- **Porción inferior del pectoral**: sin estudios.

## 6. Revisión crítica de coherencia (única)

Contrastada la matriz con los resúmenes leídos. Correcciones: se retiró el pectoral y el deltoides anterior de los fondos por no constar en el resumen, se pasó a modelado el pájaro con mancuernas y el face pull, y se evitó asignar a Smith, mancuernas o barra los resultados de estudios sin implemento indicado. Ver `../F01/F01-F09-HISTORIAL-DE-CAMBIOS.md`.

## 7. Decisiones que no pueden tomarse todavía

Cualquier modificación de contribuciones del catálogo; el reparto entre cabezas del pectoral y del tríceps; la correspondencia de `PEC-CLAV`, `PEC-ESTCOS`, `TRI-*` y `DEL-*` con grupos del motor (pendiente del responsable del producto).

## 8. Limitaciones

Una búsqueda principal; solo resúmenes; un solo revisor; no es revisión sistemática; EMG no es hipertrofia; muestras pequeñas y sobre todo varones jóvenes; en varios estudios no consta el implemento, la posición o la anchura del agarre.

## 9. Confirmaciones

Sin coeficientes calculados ni propuestos. Sin modificación de catálogo, seed, motor, backend, base de datos, Android ni documentos oficiales. Revisión independiente: **pendiente (no realizada)**.
