# F07 — Elevaciones laterales: informe de cierre

Fecha: 2026-12-17. Estado: **cerrada documentalmente** (investigación documental propia; **sin revisión independiente**).

RESUMEN-CIFRAS: ejercicios=5 relaciones=20 A=1 B=4 C=15

## 1. Identificación y alcance

Familia F07 del mapa (nivel P1, estado previo «Sin iniciar»). 5 ejercicios y 4 músculos de la taxonomía propuesta (`DEL-ANT`, `DEL-LAT`, `DEL-POST`, `TRAP-SUP`): 20 relaciones, todas revisadas una a una. Se investigó junto con las otras cuatro familias de tren superior en una sola búsqueda; ver `../F01/F01-F09-REGISTRO-BUSQUEDAS.md`. El conjunto de músculos es propio de la familia, no los 23 de la parte inferior; las filas de músculo completo (`PEC-MAYOR`, `TRI`) acogen los resultados que no separan cabezas.

| exerciseId | Nombre | Nivel | Implemento | Rasgo técnico |
|---|---|---|---|---|
| `lateral-raise` | Elevaciones Laterales con Mancuernas | Referencia | Mancuernas | De pie |
| `seated-dumbbell-lateral-raise` | Elevaciones Laterales Sentado con Mancuernas | Variante | Mancuernas | Sentado |
| `band-lateral-raise` | Elevación Lateral con Banda | Variante | Banda | Banda |
| `cable-lateral-raise` | Elevaciones Laterales en Polea | Independiente | Polea | Polea unilateral |
| `single-arm-plate-loaded-lateral-raise` | Elevaciones Laterales a un Brazo en Máquina de Discos | Independiente | Máquina de discos | Máquina unilateral |

Sin duplicados ni omisiones respecto del mapa. Ejes que impiden extrapolar: implemento (barra, mancuerna, máquina, banda, polea), ángulo del banco, agarre, recorrido y posición. El catálogo actual solo se usó como hipótesis, no como evidencia.

## 2. Hipótesis iniciales y resultado

Hipótesis: Deltoides lateral y trapecio superior. Resultado: El deltoides lateral en la elevación lateral con mancuernas está respaldado por hipertrofia y EMG; la polea solo por hipertrofia; las demás variantes carecen de estudios.

## 3. Evaluación crítica de los estudios clave

| Estudio | Diseño y muestra | Qué aporta | Límite principal |
|---|---|---|---|
| REF-0010 | Ensayo de 8 semanas, 24 entrenados, ecografía | Grosor del deltoides lateral +3,3 a 4,6 % con mancuernas y con polea, sin diferencia | Un solo ensayo; sin EMG |
| REF-0016 | EMG cruzado, 10 culturistas | Elevación lateral neutra con la mayor activación del deltoides medio; la rotación interna eleva el deltoides posterior y el trapecio superior | EMG; n pequeña |
| REF-0015 | Revisión sistemática de EMG | Abducciones activan más el deltoides medio | Promedia protocolos distintos |

**Observado, interpretación de los autores, interpretación propia.** Lo observado son las diferencias de EMG, tamaño o fuerza estimada citadas; los autores interpretan la EMG como activación, lo que aquí se mantiene como inferencia y no como contribución. No se extrapola entre barra, mancuernas, máquina, banda y polea, entre ángulos de banco ni entre agarres. En esta tanda una relación se cierra como **A** solo si hay evidencia directa concordante de tamaño y de activación del mismo músculo para el mismo ejercicio; la EMG regional por sí sola (cabezas del pectoral, cabezas del tríceps) se cierra como **B** porque no hay hipertrofia por cabeza.

## 4. Resultado: relaciones, A/B/C y evidencia

| Ejercicio | A | B | C | Total |
|---|---|---|---|---|
| `lateral-raise` | 1 | 3 | 0 | 4 |
| `seated-dumbbell-lateral-raise` | 0 | 0 | 4 | 4 |
| `band-lateral-raise` | 0 | 0 | 4 | 4 |
| `cable-lateral-raise` | 0 | 1 | 3 | 4 |
| `single-arm-plate-loaded-lateral-raise` | 0 | 0 | 4 | 4 |
| **Total** | 1 | 4 | 15 | 20 |

| Estado de evidencia | Relaciones |
|---|---|
| Evidencia directa consistente | 1 |
| Evidencia directa limitada | 2 |
| Resultados contradictorios o dependientes de la técnica | 2 |
| Sin estudios directos localizados | 15 |

| Tipo de evidencia presente | Relaciones |
|---|---|
| EMG | 4 |
| Hipertrofia | 2 |

Equivalencia A/B/C del protocolo v0.5 §17: A = escenario 1, B = escenarios 2 y 3, C = escenarios 4 y 5; estados de cierre documental, no una escala científica nueva. Las 15 relaciones «Sin estudios directos localizados» son C por definición.

## 5. Relaciones de alta incertidumbre y huecos

- **`seated-dumbbell-lateral-raise`, `band-lateral-raise` y `single-arm-plate-loaded-lateral-raise`**: ningún estudio localizado.
- **Deltoides posterior y trapecio superior en la elevación lateral**: dependen de la rotación del húmero; sin niveles de la neutra.
- **Polea**: solo hipertrofia del deltoides lateral; sin EMG.

## 6. Revisión crítica de coherencia (única)

Contrastada la matriz con los resúmenes leídos. Correcciones: se retiró el pectoral y el deltoides anterior de los fondos por no constar en el resumen, se pasó a modelado el pájaro con mancuernas y el face pull, y se evitó asignar a Smith, mancuernas o barra los resultados de estudios sin implemento indicado. Ver `../F01/F01-F09-HISTORIAL-DE-CAMBIOS.md`.

## 7. Decisiones que no pueden tomarse todavía

Cualquier modificación de contribuciones del catálogo; el reparto entre cabezas del pectoral y del tríceps; la correspondencia de `PEC-CLAV`, `PEC-ESTCOS`, `TRI-*` y `DEL-*` con grupos del motor (pendiente del responsable del producto).

## 8. Limitaciones

Una búsqueda principal; solo resúmenes; un solo revisor; no es revisión sistemática; EMG no es hipertrofia; muestras pequeñas y sobre todo varones jóvenes; en varios estudios no consta el implemento, la posición o la anchura del agarre.

## 9. Confirmaciones

Sin coeficientes calculados ni propuestos. Sin modificación de catálogo, seed, motor, backend, base de datos, Android ni documentos oficiales. Revisión independiente: **pendiente (no realizada)**.
