# F05 — Press vertical de hombro: informe de cierre

Fecha: 2026-12-17. Estado: **cerrada documentalmente** (investigación documental propia; **sin revisión independiente**).

RESUMEN-CIFRAS: ejercicios=8 relaciones=64 A=0 B=12 C=52

## 1. Identificación y alcance

Familia F05 del mapa (nivel P1, estado previo «Sin iniciar»). 8 ejercicios y 8 músculos de la taxonomía propuesta (`DEL-ANT`, `DEL-LAT`, `DEL-POST`, `TRI`, `TRI-LARGA`, `TRI-LAT`, `TRI-MED`, `TRAP-SUP`): 64 relaciones, todas revisadas una a una. Se investigó junto con las otras cuatro familias de tren superior en una sola búsqueda; ver `../F01/F01-F09-REGISTRO-BUSQUEDAS.md`. El conjunto de músculos es propio de la familia, no los 23 de la parte inferior; las filas de músculo completo (`PEC-MAYOR`, `TRI`) acogen los resultados que no separan cabezas.

| exerciseId | Nombre | Nivel | Implemento | Rasgo técnico |
|---|---|---|---|---|
| `ohp` | Press Militar con Barra | Referencia | Barra | De pie con barra |
| `seated-barbell-overhead-press` | Press Militar Sentado con Barra | Variante | Barra | Sentado con respaldo |
| `dumbbell-shoulder-press` | Press de Hombros con Mancuernas | Variante | Mancuernas | Trayectoria libre |
| `machine-shoulder-press` | Press de Hombros en Máquina | Variante | Máquina | Máquina guiada |
| `band-shoulder-press` | Press de Hombros con Banda Elástica | Variante | Banda | Resistencia creciente |
| `z-press` | Z Press | Variante | Barra | Sentado en el suelo sin apoyo |
| `push-press` | Push Press | Independiente | Barra | Impulso de piernas |
| `arnold-press` | Press Arnold | Independiente | Mancuernas | Rotación del antebrazo |

Sin duplicados ni omisiones respecto del mapa. Ejes que impiden extrapolar: implemento (barra, mancuerna, máquina, banda, polea), ángulo del banco, agarre, recorrido y posición. El catálogo actual solo se usó como hipótesis, no como evidencia.

## 2. Hipótesis iniciales y resultado

Hipótesis: Deltoides anterior, lateral y posterior, cabezas del tríceps y trapecio superior. Resultado: Solo hay EMG limitada del press frontal con barra y de mancuernas; la máquina no tiene niveles legibles; banda, Z press, push press y Arnold press carecen de estudios.

## 3. Evaluación crítica de los estudios clave

| Estudio | Diseño y muestra | Qué aporta | Límite principal |
|---|---|---|---|
| REF-0017, REF-0018 | EMG cruzado, 8 y 14 varones | Press frontal con barra: deltoides anterior y pectoral mayores y deltoides medio, posterior, trapecio superior y tríceps menores que en el trasnuca | Variantes poco usuales; sin hipertrofia |
| REF-0177, REF-0178 | EMG cruzado | Deltoides anterior con mancuernas; trapecio superior mayor en el press de hombros | Pequeñas; REF-0178 solo mujeres |
| REF-0179 | EMG cruzado, 6 levantadores | El recorrido más amplio aumenta la EMG del press militar sentado | n = 6; implemento no indicado |
| REF-0185 | EMG, 31 adultos sin entrenamiento | Máquina de hombros: efecto del foco de atención | Sin niveles absolutos |

**Observado, interpretación de los autores, interpretación propia.** Lo observado son las diferencias de EMG, tamaño o fuerza estimada citadas; los autores interpretan la EMG como activación, lo que aquí se mantiene como inferencia y no como contribución. No se extrapola entre barra, mancuernas, máquina, banda y polea, entre ángulos de banco ni entre agarres. En esta tanda una relación se cierra como **A** solo si hay evidencia directa concordante de tamaño y de activación del mismo músculo para el mismo ejercicio; la EMG regional por sí sola (cabezas del pectoral, cabezas del tríceps) se cierra como **B** porque no hay hipertrofia por cabeza.

## 4. Resultado: relaciones, A/B/C y evidencia

| Ejercicio | A | B | C | Total |
|---|---|---|---|---|
| `ohp` | 0 | 5 | 3 | 8 |
| `seated-barbell-overhead-press` | 0 | 5 | 3 | 8 |
| `dumbbell-shoulder-press` | 0 | 2 | 6 | 8 |
| `machine-shoulder-press` | 0 | 0 | 8 | 8 |
| `band-shoulder-press` | 0 | 0 | 8 | 8 |
| `z-press` | 0 | 0 | 8 | 8 |
| `push-press` | 0 | 0 | 8 | 8 |
| `arnold-press` | 0 | 0 | 8 | 8 |
| **Total** | 0 | 12 | 52 | 64 |

| Estado de evidencia | Relaciones |
|---|---|
| Evidencia directa limitada | 12 |
| Evidencia insuficiente | 5 |
| Sin estudios directos localizados | 47 |

| Tipo de evidencia presente | Relaciones |
|---|---|
| EMG | 17 |

Equivalencia A/B/C del protocolo v0.5 §17: A = escenario 1, B = escenarios 2 y 3, C = escenarios 4 y 5; estados de cierre documental, no una escala científica nueva. Las 47 relaciones «Sin estudios directos localizados» son C por definición.

## 5. Relaciones de alta incertidumbre y huecos

- **`band-shoulder-press`, `z-press`, `push-press` y `arnold-press`**: ningún estudio localizado de EMG ni hipertrofia.
- **Cabezas del tríceps**: sin estudios por cabeza en el press de hombros.
- **Máquina de hombros**: solo un estudio sin niveles absolutos ni porciones.
- **Deltoides**: la posición (de pie o sentado) de los estudios del press frontal no consta en los resúmenes.

## 6. Revisión crítica de coherencia (única)

Contrastada la matriz con los resúmenes leídos. Correcciones: se retiró el pectoral y el deltoides anterior de los fondos por no constar en el resumen, se pasó a modelado el pájaro con mancuernas y el face pull, y se evitó asignar a Smith, mancuernas o barra los resultados de estudios sin implemento indicado. Ver `../F01/F01-F09-HISTORIAL-DE-CAMBIOS.md`.

## 7. Decisiones que no pueden tomarse todavía

Cualquier modificación de contribuciones del catálogo; el reparto entre cabezas del pectoral y del tríceps; la correspondencia de `PEC-CLAV`, `PEC-ESTCOS`, `TRI-*` y `DEL-*` con grupos del motor (pendiente del responsable del producto).

## 8. Limitaciones

Una búsqueda principal; solo resúmenes; un solo revisor; no es revisión sistemática; EMG no es hipertrofia; muestras pequeñas y sobre todo varones jóvenes; en varios estudios no consta el implemento, la posición o la anchura del agarre.

## 9. Confirmaciones

Sin coeficientes calculados ni propuestos. Sin modificación de catálogo, seed, motor, backend, base de datos, Android ni documentos oficiales. Revisión independiente: **pendiente (no realizada)**.
