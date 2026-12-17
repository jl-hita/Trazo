# F01 · Preparación (sin iniciar)

17-12-2026 · Revisor 1. **La investigación científica de F01 no ha comenzado y requiere autorización expresa.** Este documento solo fija el alcance, los ejercicios y la planificación. No se ha buscado bibliografía, no se ha registrado ninguna referencia nueva y no se han modificado la taxonomía ni las reglas de correspondencia.

## 1. Identificación
- **Familia:** F01 · Press de pecho en banco (barra, mancuernas, máquina). Prioridad P1, tanda 1, posición 6 de la planificación de `PRIORIZACION-INVESTIGACION.md`, que la agrupa con F03 (fondos).
- **Nota de orden:** esa planificación sitúa F26, F18-F20 y F05/F07/F09 antes que F01 en la tanda 1, y F22 antes que F23. F01 se prepara porque así se ha indicado; el orden aprobado de las demás no se modifica y la elección de la familia que se investiga primero queda para la autorización.
- **Estado en el mapa:** «Sin iniciar» (9 de 9 ejercicios).

## 2. Ejercicios (9)
| exerciseId | Nombre | Nivel | Primarios actuales | Secundarios actuales | Diferencia relevante |
|---|---|---|---|---|---|
| `bench-press` | Press de Banca con Barra | Referencia | Chest | Triceps | press plano con barra; referencia de la familia |
| `db-bench-press` | Press de Banca con Mancuernas | Variante | Chest | Triceps | mancuernas: mayor recorrido y menor estabilidad |
| `paused-bench-press` | Press de Banca con Pausa | Variante | Chest | Triceps | pausa en el pecho: elimina el rebote; misma posición |
| `smith-machine-bench-press` | Press de Banca en Máquina Smith | Variante | Chest | Triceps | trayectoria guiada fija |
| `chest-press-machine` | Press de Pecho en Máquina | Variante | Chest | Triceps | máquina: trayectoria y perfil de resistencia propios |
| `incline-bench-press` | Press en Banco Inclinado con Barra | Independiente | Chest | Triceps | banco inclinado: cambia la porción del pectoral y el deltoides anterior |
| `incline-db-press` | Press con Mancuernas en Banco Inclinado | Independiente | Chest | Triceps | inclinado con mancuernas: inclinación y estabilidad |
| `smith-machine-incline-bench-press` | Press Inclinado en Máquina Smith | Independiente | Chest | Triceps | inclinado guiado |
| `close-grip-bench-press` | Press de Banca con Agarre Cerrado | Independiente | Triceps|Chest | — | agarre cerrado: eleva la demanda del tríceps; hoy cuenta Tríceps 1 |

Referencia de la familia: `bench-press`. Ocho de los nueve ejercicios comparten la firma de auditoría S02 con las tres flexiones (F02), y el agarre cerrado (S20) con los dos fondos (F03); esos ejercicios de otras familias quedan **fuera** del alcance, aunque su firma sea común. Fuera de frontera: flexiones y variantes (F02), fondos (F03) y aperturas (F04).

## 3. Hipótesis de músculos a evaluar (de la ficha del mapa)
Pectoral clavicular y esternocostal; deltoides anterior; cabezas del tríceps; serrato anterior (lista completa en `musculosAEvaluarHipotesis` del mapa). Las regiones del pectoral y las cabezas del tríceps no tienen correspondencia con grupos del motor definida: se tratarán con el mismo registro de correspondencias que F23.

## 4. Ejes que impiden extrapolar directamente
Inclinación del banco, agarre, recorrido, estabilidad, trayectoria guiada y pausa. Niveles previstos: referencia 1 (`bench-press`), variantes 4 (mancuernas, pausa, Smith y máquina de pecho: solo diferencias), independientes 4 (inclinado con barra, con mancuernas, inclinado en Smith y agarre cerrado).

## 5. Planificación propuesta (para la autorización)
1. Una investigación bibliográfica principal por familia (§17 del protocolo), con las cadenas registradas desde el inicio; incluir cadenas específicas de mancuernas y de máquina sin términos obligatorios de otra variante (lección de R-IND-01).
2. Registro de referencias nuevas con el esquema actual (42 columnas, incluidas cohortes y acceso).
3. Fichas ejercicio-músculo (dimensiones A, B y C separadas), matriz de cobertura y revisión relación a relación con estado de cierre A/B/C.
4. Una revisión crítica de calidad y coherencia; correcciones materiales; informe de cierre.
5. Validador y pruebas del expediente adaptados solo si hace falta.

## 6. Qué no se hace
No se asignan coeficientes; no se modifican seed, catálogo, motor, backend, base de datos ni Android; no se fusiona ninguna PR; no se cambian versiones ni políticas de publicación.
