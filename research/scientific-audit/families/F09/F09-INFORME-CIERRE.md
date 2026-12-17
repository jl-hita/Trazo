# F09 — Deltoides posterior y escápulas: informe de cierre

Fecha: 2026-12-17. Estado: **cerrada documentalmente** (investigación documental propia; **sin revisión independiente**).

RESUMEN-CIFRAS: ejercicios=6 relaciones=36 A=0 B=9 C=27

## 1. Identificación y alcance

Familia F09 del mapa (nivel P1, estado previo «Sin iniciar»). 6 ejercicios y 6 músculos de la taxonomía propuesta (`DEL-POST`, `TRAP-SUP`, `TRAP-MED`, `TRAP-INF`, `ROMB`, `MR-INF`): 36 relaciones, todas revisadas una a una. Se investigó junto con las otras cuatro familias de tren superior en una sola búsqueda; ver `../F01/F01-F09-REGISTRO-BUSQUEDAS.md`. El conjunto de músculos es propio de la familia, no los 23 de la parte inferior; las filas de músculo completo (`PEC-MAYOR`, `TRI`) acogen los resultados que no separan cabezas.

| exerciseId | Nombre | Nivel | Implemento | Rasgo técnico |
|---|---|---|---|---|
| `dumbbell-reverse-fly` | Pájaro con Mancuernas | Referencia | Mancuernas | Con mancuernas |
| `cable-reverse-fly` | Pájaro en Polea | Variante | Polea | Polea |
| `machine-reverse-fly` | Pájaro en Máquina | Variante | Máquina | Máquina |
| `face-pull` | Face Pull en Polea | Independiente | Polea y cuerda | Rotación externa y retracción |
| `band-pull-apart` | Band Pull-Apart | Independiente | Banda | Banda |
| `incline-bench-y-raise` | Elevaciones en Y en Banco Inclinado | Independiente | Mancuernas y banco inclinado | Trapecio inferior |

Sin duplicados ni omisiones respecto del mapa. Ejes que impiden extrapolar: implemento (barra, mancuerna, máquina, banda, polea), ángulo del banco, agarre, recorrido y posición. El catálogo actual solo se usó como hipótesis, no como evidencia.

## 2. Hipótesis iniciales y resultado

Hipótesis: Deltoides posterior, trapecio medio e inferior, romboides y manguito. Resultado: Hay EMG limitada en la máquina de pájaro y en el pull-apart con banda, estimaciones por modelo del deltoides posterior en el pájaro y el face pull, y solo evidencia indirecta para las elevaciones en Y; el romboides y la polea carecen de estudios.

## 3. Evaluación crítica de los estudios clave

| Estudio | Diseño y muestra | Qué aporta | Límite principal |
|---|---|---|---|
| REF-0181 | EMG cruzado, 19 entrenados | Máquina de pájaro: más deltoides posterior e infraespinoso con agarre neutro | Diferencia pequeña |
| REF-0180 | EMG cruzado, 10 varones | Pull-apart con banda: actividad de 15 a 73 % de la MVC en trapecios, infraespinoso y deltoides posterior | Origen en rehabilitación |
| REF-0182 | Modelado con 10 varones | Fuerza estimada del deltoides posterior similar en la elevación lateral inclinada y el face pull | Modelo; implementos no indicados |
| REF-0183 | EMG cruzado, 15 varones | Tres variantes de elevación en Y: trapecio inferior y superior | Variantes no descritas en el resumen |

**Observado, interpretación de los autores, interpretación propia.** Lo observado son las diferencias de EMG, tamaño o fuerza estimada citadas; los autores interpretan la EMG como activación, lo que aquí se mantiene como inferencia y no como contribución. No se extrapola entre barra, mancuernas, máquina, banda y polea, entre ángulos de banco ni entre agarres. En esta tanda una relación se cierra como **A** solo si hay evidencia directa concordante de tamaño y de activación del mismo músculo para el mismo ejercicio; la EMG regional por sí sola (cabezas del pectoral, cabezas del tríceps) se cierra como **B** porque no hay hipertrofia por cabeza.

## 4. Resultado: relaciones, A/B/C y evidencia

| Ejercicio | A | B | C | Total |
|---|---|---|---|---|
| `dumbbell-reverse-fly` | 0 | 1 | 5 | 6 |
| `cable-reverse-fly` | 0 | 0 | 6 | 6 |
| `machine-reverse-fly` | 0 | 2 | 4 | 6 |
| `face-pull` | 0 | 1 | 5 | 6 |
| `band-pull-apart` | 0 | 5 | 1 | 6 |
| `incline-bench-y-raise` | 0 | 0 | 6 | 6 |
| **Total** | 0 | 9 | 27 | 36 |

| Estado de evidencia | Relaciones |
|---|---|
| Evidencia directa limitada | 7 |
| Evidencia biomecánica/modelizada específica | 2 |
| Evidencia indirecta | 2 |
| Sin estudios directos localizados | 25 |

| Tipo de evidencia presente | Relaciones |
|---|---|
| EMG | 9 |
| Modelado | 2 |

Equivalencia A/B/C del protocolo v0.5 §17: A = escenario 1, B = escenarios 2 y 3, C = escenarios 4 y 5; estados de cierre documental, no una escala científica nueva. Las 25 relaciones «Sin estudios directos localizados» son C por definición.

## 5. Relaciones de alta incertidumbre y huecos

- **`cable-reverse-fly`**: ningún estudio localizado.
- **Romboides**: sin estudios en ningún ejercicio de la familia.
- **Pájaro con mancuernas y face pull**: solo estimaciones por modelo del deltoides posterior; la equivalencia de nombres en el pájaro no está confirmada.
- **Elevaciones en Y en banco inclinado**: solo evidencia indirecta; las variantes del estudio no se describen en el resumen.

## 6. Revisión crítica de coherencia (única)

Contrastada la matriz con los resúmenes leídos. Correcciones: se retiró el pectoral y el deltoides anterior de los fondos por no constar en el resumen, se pasó a modelado el pájaro con mancuernas y el face pull, y se evitó asignar a Smith, mancuernas o barra los resultados de estudios sin implemento indicado. Ver `../F01/F01-F09-HISTORIAL-DE-CAMBIOS.md`.

## 7. Decisiones que no pueden tomarse todavía

Cualquier modificación de contribuciones del catálogo; el reparto entre cabezas del pectoral y del tríceps; la correspondencia de `PEC-CLAV`, `PEC-ESTCOS`, `TRI-*` y `DEL-*` con grupos del motor (pendiente del responsable del producto).

## 8. Limitaciones

Una búsqueda principal; solo resúmenes; un solo revisor; no es revisión sistemática; EMG no es hipertrofia; muestras pequeñas y sobre todo varones jóvenes; en varios estudios no consta el implemento, la posición o la anchura del agarre.

## 9. Confirmaciones

Sin coeficientes calculados ni propuestos. Sin modificación de catálogo, seed, motor, backend, base de datos, Android ni documentos oficiales. Revisión independiente: **pendiente (no realizada)**.
