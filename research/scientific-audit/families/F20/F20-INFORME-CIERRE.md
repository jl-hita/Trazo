# F20 — Zancadas y trabajo unilateral de pierna: informe de cierre

Fecha: 2026-12-17. Estado: **cerrada documentalmente** (investigación documental propia; **sin revisión independiente**).

RESUMEN-CIFRAS: ejercicios=7 relaciones=161 A=0 B=21 C=140

## 1. Identificación y alcance

Familia F20 del mapa (nivel P1, estado previo «Sin iniciar»). 7 ejercicios y 23 músculos de la taxonomía propuesta: 161 relaciones, todas revisadas una a una. Se investigó junto con las otras dos familias de la tanda (F18, F19 y F20) en una sola búsqueda; ver `../F18/F18-F20-REGISTRO-BUSQUEDAS.md`.

| exerciseId | Nombre | Nivel | Implemento | Rasgo técnico |
|---|---|---|---|---|
| `bulgarian-split-squat` | Sentadilla Búlgara | Referencia | Mancuernas | Sentadilla búlgara con mancuernas |
| `barbell-bulgarian-split-squat` | Sentadilla Búlgara con Barra | Variante | Barra | Con barra |
| `reverse-lunge` | Zancada Inversa con Mancuernas | Variante | Mancuernas | Paso atrás |
| `bodyweight-reverse-lunge` | Zancada Inversa con Peso Corporal | Variante | Sin carga externa | Paso atrás sin carga |
| `walking-lunge` | Zancada Caminando con Mancuernas | Independiente | Mancuernas | Avance y desaceleración |
| `step-ups` | Subidas al Escalón | Independiente | Cajón o escalón | Altura y concéntrico dominante |
| `pistol-squat` | Sentadilla a una Pierna (Pistol) | Independiente | Peso corporal | Control de equilibrio a una pierna |

Sin duplicados ni omisiones respecto del mapa. Ejes que impiden extrapolar: implemento (barra, mancuerna, máquina), profundidad, postura, trayectoria guiada o libre, carga unilateral o bilateral. El catálogo actual solo se usó como hipótesis, no como evidencia.

## 2. Hipótesis iniciales y resultado

Hipótesis: Glúteo mayor y medio, cuádriceps, aductor mayor e isquios. El glúteo mayor y el glúteo medio se sostienen en las variantes con EMG; el aductor mayor no tiene estudios en este grupo; la zancada inversa y la pistol sin estudios directos.

## 3. Evaluación crítica de los estudios clave

| Estudio | Diseño y muestra | Qué aporta | Límite principal |
|---|---|---|---|
| REF-0150, REF-0151, REF-0154 | EMG cruzado | Glúteo mayor, vasto lateral y bíceps femoral en la sentadilla con pie trasero elevado | Implemento no indicado; muestras pequeñas |
| REF-0153, REF-0152, REF-0026 | Biomecánica y modelado | El momento extensor de cadera por pierna es mayor que en la sentadilla trasera; ejercicio dominante de cadera | Sin EMG; n = 8 |
| REF-0156, REF-0155, REF-0161, REF-0160 | EMG en zancada | Glúteo mayor, glúteo medio y cuádriceps en la zancada caminando | Cargas y poblaciones distintas |
| REF-0157 y REF-0107 | EMG y revisión | La subida al escalón activa mucho el glúteo mayor, el bíceps femoral y el semitendinoso | Revisión no independiente |
| REF-0158, REF-0159 | EMG | Sentadillas a una pierna «modificadas»; indirecta para la pistol | No es la sentadilla pistol |

**Observado, interpretación de los autores, interpretación propia.** Lo observado son las diferencias de EMG, tamaño o momentos citadas; los autores interpretan los momentos como demanda muscular y el EMG como activación, lo que aquí se mantiene como inferencia y no como contribución; la matriz solo recoge lo observado. **No** se extrapola entre barra, mancuerna y máquina, entre unilateral y bilateral, ni entre profundidades.

## 4. Resultado: relaciones, A/B/C y evidencia

| Ejercicio | A | B | C | Total |
|---|---|---|---|---|
| `bulgarian-split-squat` | 0 | 5 | 18 | 23 |
| `barbell-bulgarian-split-squat` | 0 | 5 | 18 | 23 |
| `reverse-lunge` | 0 | 0 | 23 | 23 |
| `bodyweight-reverse-lunge` | 0 | 0 | 23 | 23 |
| `walking-lunge` | 0 | 7 | 16 | 23 |
| `step-ups` | 0 | 4 | 19 | 23 |
| `pistol-squat` | 0 | 0 | 23 | 23 |
| **Total** | 0 | 21 | 140 | 161 |

| Estado de evidencia | Relaciones |
|---|---|
| Evidencia directa limitada | 21 |
| Evidencia indirecta | 2 |
| Sin estudios directos localizados | 138 |

| Tipo de evidencia presente | Relaciones |
|---|---|
| EMG | 23 |
| Modelado | 4 |
| Biomecánica | 2 |
| Revisión | 1 |

Equivalencia A/B/C del protocolo v0.5 §17: A = escenario 1, B = escenarios 2 y 3, C = escenarios 4 y 5; estados de cierre documental, no una escala científica nueva. Las 138 relaciones «Sin estudios directos localizados» son C por definición.

## 5. Relaciones de alta incertidumbre y huecos

- **`reverse-lunge`** y **`bodyweight-reverse-lunge`**: ningún estudio de EMG ni de hipertrofia localizado de la zancada inversa; las 46 relaciones son C.
- **Sentadilla búlgara (mancuernas y barra)**: los resúmenes no indican el implemento; se aplica solo como sentadilla búlgara en general y no se distingue mancuernas de barra.
- **`pistol-squat`**: solo evidencia indirecta de sentadillas a una pierna modificadas.
- **Aductor mayor, isquios por cabeza y cuádriceps por músculo**: sin estudios en este grupo.

## 6. Revisión crítica de coherencia (única)

Contrastada la matriz con los resúmenes leídos. Correcciones: se retiraron referencias sin uso, se cambió el estado de la sentadilla con peso corporal y de la pistol a indirecto y se evitó asignar a mancuernas o barra los resultados de la sentadilla búlgara sin implemento indicado. Ver `../F18/F18-F20-HISTORIAL-DE-CAMBIOS.md`.

## 7. Decisiones que no pueden tomarse todavía

Cualquier modificación de contribuciones del catálogo para los ejercicios sin estudios; el reparto entre cabezas o porciones; la elección entre implementos.

## 8. Limitaciones

Una búsqueda principal; solo resúmenes; un solo revisor; no es revisión sistemática; EMG no es hipertrofia; muestras pequeñas y sobre todo jóvenes; en varios estudios no consta el implemento.

## 9. Confirmaciones

Sin coeficientes calculados ni propuestos. Sin modificación de catálogo, seed, motor, backend, base de datos, Android ni documentos oficiales. Revisión independiente: **pendiente (no realizada)**.
