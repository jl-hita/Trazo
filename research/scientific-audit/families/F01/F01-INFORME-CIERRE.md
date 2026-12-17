# F01 — Press de pecho en banco: informe de cierre

Fecha: 2026-12-17. Estado: **cerrada documentalmente** (investigación documental propia; **sin revisión independiente**).

RESUMEN-CIFRAS: ejercicios=9 relaciones=81 A=4 B=29 C=48

## 1. Identificación y alcance

Familia F01 del mapa (nivel P1, estado previo «Sin iniciar»). 9 ejercicios y 9 músculos de la taxonomía propuesta (`PEC-MAYOR`, `PEC-CLAV`, `PEC-ESTCOS`, `DEL-ANT`, `TRI`, `TRI-LARGA`, `TRI-LAT`, `TRI-MED`, `SER`): 81 relaciones, todas revisadas una a una. Se investigó junto con las otras cuatro familias de tren superior en una sola búsqueda; ver `../F01/F01-F09-REGISTRO-BUSQUEDAS.md`. El conjunto de músculos es propio de la familia, no los 23 de la parte inferior; las filas de músculo completo (`PEC-MAYOR`, `TRI`) acogen los resultados que no separan cabezas.

| exerciseId | Nombre | Nivel | Implemento | Rasgo técnico |
|---|---|---|---|---|
| `bench-press` | Press de Banca con Barra | Referencia | Barra | Press plano con barra |
| `db-bench-press` | Press de Banca con Mancuernas | Variante | Mancuernas | Mayor recorrido y menor estabilidad |
| `paused-bench-press` | Press de Banca con Pausa | Variante | Barra | Pausa en el pecho |
| `smith-machine-bench-press` | Press de Banca en Máquina Smith | Variante | Máquina Smith | Trayectoria guiada fija |
| `chest-press-machine` | Press de Pecho en Máquina | Variante | Máquina de pecho | Trayectoria y perfil de resistencia propios |
| `incline-bench-press` | Press en Banco Inclinado con Barra | Independiente | Barra | Banco inclinado |
| `incline-db-press` | Press con Mancuernas en Banco Inclinado | Independiente | Mancuernas | Inclinado con mancuernas |
| `smith-machine-incline-bench-press` | Press Inclinado en Máquina Smith | Independiente | Máquina Smith | Inclinado guiado |
| `close-grip-bench-press` | Press de Banca con Agarre Cerrado | Independiente | Barra | Agarre cerrado |

Sin duplicados ni omisiones respecto del mapa. Ejes que impiden extrapolar: implemento (barra, mancuerna, máquina, banda, polea), ángulo del banco, agarre, recorrido y posición. El catálogo actual solo se usó como hipótesis, no como evidencia.

## 2. Hipótesis iniciales y resultado

Hipótesis: Pectoral clavicular y esternocostal, deltoides anterior, cabezas del tríceps y serrato anterior. Resultado: Se sostiene la participación del pectoral mayor, del deltoides anterior y del tríceps en el press de banca con barra y del pectoral con mancuernas; las porciones del pectoral y el agarre cerrado dependen de la técnica; la pausa, el Smith inclinado y el serrato carecen de estudios.

## 3. Evaluación crítica de los estudios clave

| Estudio | Diseño y muestra | Qué aporta | Límite principal |
|---|---|---|---|
| REF-0009 | Ensayo de 10 semanas, 13 entrenados y 11 controles, RM | Press de banca: aumentó el área del pectoral mayor, el menor, el deltoides anterior y el tríceps | Un solo ensayo; el implemento no consta en el resumen |
| REF-0166 | EMG cruzado, 10 culturistas | Cabeza clavicular mayor en inclinado y menor en máquina; esternocostal mayor en plano; tríceps mayor en plano | EMG; muestra pequeña |
| REF-0162, REF-0163 | EMG cruzado, 30 y 14 entrenados | Porción superior del pectoral máxima a 30°; deltoides anterior máximo a 60° | El implemento de REF-0162 no consta |
| REF-0164, REF-0165 | EMG con ecografía aguda y EMG de alta densidad | La región activa se desplaza de esternocostal a clavicular al inclinar el banco | Efecto agudo; sin hipertrofia crónica |
| REF-0168, REF-0169 | EMG cruzado | Smith frente a peso libre: deltoides medio menor en Smith; deltoides anterior mayor en Smith tras series hasta el fallo | Diseños y fatiga distintos |
| REF-0170, REF-0171, REF-0172, REF-0167, REF-0173 | EMG sobre agarres y ángulos | Agarres estrechos elevan el tríceps; el pectoral cambia poco | Isométrico en REF-0172; definiciones de «agarre cerrado» distintas |
| REF-0174, REF-0175 | Ensayos de 8 y 10 semanas | Grosor del pectoral por sitios con press inclinado y de mancuernas | No separan cabezas; no entrenados en REF-0174 |
| REF-0178, REF-0176 | EMG cruzado | Mancuernas plano e inclinado en mujeres; máquina de pecho | Poblaciones distintas |

**Observado, interpretación de los autores, interpretación propia.** Lo observado son las diferencias de EMG, tamaño o fuerza estimada citadas; los autores interpretan la EMG como activación, lo que aquí se mantiene como inferencia y no como contribución. No se extrapola entre barra, mancuernas, máquina, banda y polea, entre ángulos de banco ni entre agarres. En esta tanda una relación se cierra como **A** solo si hay evidencia directa concordante de tamaño y de activación del mismo músculo para el mismo ejercicio; la EMG regional por sí sola (cabezas del pectoral, cabezas del tríceps) se cierra como **B** porque no hay hipertrofia por cabeza.

## 4. Resultado: relaciones, A/B/C y evidencia

| Ejercicio | A | B | C | Total |
|---|---|---|---|---|
| `bench-press` | 3 | 5 | 1 | 9 |
| `db-bench-press` | 1 | 3 | 5 | 9 |
| `paused-bench-press` | 0 | 0 | 9 | 9 |
| `smith-machine-bench-press` | 0 | 1 | 8 | 9 |
| `chest-press-machine` | 0 | 6 | 3 | 9 |
| `incline-bench-press` | 0 | 7 | 2 | 9 |
| `incline-db-press` | 0 | 3 | 6 | 9 |
| `smith-machine-incline-bench-press` | 0 | 0 | 9 | 9 |
| `close-grip-bench-press` | 0 | 4 | 5 | 9 |
| **Total** | 4 | 29 | 48 | 81 |

| Estado de evidencia | Relaciones |
|---|---|
| Evidencia directa consistente | 4 |
| Evidencia directa limitada | 23 |
| Evidencia insuficiente | 4 |
| Resultados contradictorios o dependientes de la técnica | 6 |
| Sin estudios directos localizados | 44 |

| Tipo de evidencia presente | Relaciones |
|---|---|
| EMG | 37 |
| Hipertrofia | 5 |

Equivalencia A/B/C del protocolo v0.5 §17: A = escenario 1, B = escenarios 2 y 3, C = escenarios 4 y 5; estados de cierre documental, no una escala científica nueva. Las 44 relaciones «Sin estudios directos localizados» son C por definición.

## 5. Relaciones de alta incertidumbre y huecos

- **`paused-bench-press`** y **`smith-machine-incline-bench-press`**: ningún estudio localizado; las 18 relaciones son C.
- **Serrato anterior**: sin estudios en ningún ejercicio de la familia.
- **Cabezas del tríceps**: pocos estudios, cada uno de una cabeza; sin hipertrofia por cabezas.
- **Porciones del pectoral**: resultados que dependen del ángulo del banco; no hay hipertrofia por cabezas.
- **Press en Smith y en máquina**: sin niveles legibles del pectoral; el deltoides anterior es contradictorio.
- **Agarre cerrado**: las anchuras estudiadas no coinciden con la definición del catálogo.

## 6. Revisión crítica de coherencia (única)

Contrastada la matriz con los resúmenes leídos. Correcciones: se retiró el pectoral y el deltoides anterior de los fondos por no constar en el resumen, se pasó a modelado el pájaro con mancuernas y el face pull, y se evitó asignar a Smith, mancuernas o barra los resultados de estudios sin implemento indicado. Ver `../F01/F01-F09-HISTORIAL-DE-CAMBIOS.md`.

## 7. Decisiones que no pueden tomarse todavía

Cualquier modificación de contribuciones del catálogo; el reparto entre cabezas del pectoral y del tríceps; la correspondencia de `PEC-CLAV`, `PEC-ESTCOS`, `TRI-*` y `DEL-*` con grupos del motor (pendiente del responsable del producto).

## 8. Limitaciones

Una búsqueda principal; solo resúmenes; un solo revisor; no es revisión sistemática; EMG no es hipertrofia; muestras pequeñas y sobre todo varones jóvenes; en varios estudios no consta el implemento, la posición o la anchura del agarre.

## 9. Confirmaciones

Sin coeficientes calculados ni propuestos. Sin modificación de catálogo, seed, motor, backend, base de datos, Android ni documentos oficiales. Revisión independiente: **pendiente (no realizada)**.
