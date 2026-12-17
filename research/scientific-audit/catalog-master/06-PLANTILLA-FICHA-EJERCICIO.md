# 06 · Plantilla de ficha individual de ejercicio

> Plantilla vacía. Copiar a `families/<familia>/fichas/<exercise_id>.md` y rellenar solo con lo investigado. Cada apartado separa **datos observados** (lo que dice la fuente) de **interpretación** (lo que se concluye). Un apartado sin investigar se deja como «No investigado», nunca se rellena por inferencia.

**Reglas de la ficha**

- No presentar los coeficientes del seed como evidencia.
- No mezclar categorías: hipertrofia, EMG, biomecánica, cinemática/cinética, fuerza y anatomía van en apartados distintos.
- Toda extrapolación entre variantes se declara con su nivel de aplicabilidad (`exact`, `close`, `contextual`, `anatomical_theoretical`).
- Toda conclusión es provisional hasta la revisión crítica independiente.

---

## 1. Identidad exacta del ejercicio

| Campo | Valor (del seed) |
|---|---|
| `exercise_id` | |
| Nombre (es / en) | |
| Fuente / versión del seed | |
| Activo | |
| Familia principal y etiquetas | |
| Patrón, parte del cuerpo, mecánica | |
| Equipamiento principal y requerido | |
| Unilateral / peso corporal / modo de carga | |
| Commit y hash del seed utilizado | |

## 2. Descripción de la variante

Técnica, posición, agarre, amplitud, carga y tempo **según el seed y la fuente utilizada**. Indicar qué parte procede del seed y cuál de la bibliografía. Datos que no se pueden determinar: «No determinado».

## 3. Diferencias frente a variantes cercanas

| Variante cercana (`exercise_id`) | Diferencia relevante | Impide extrapolar directamente (sí/no, por qué) |
|---|---|---|

## 4. Grupos musculares declarados por el seed

| Grupo del motor | Estructuras candidatas de anclaje (14) | Primario/secundario | Contribución del seed | Función del seed | ID de relación |
|---|---|---|---|---|---|

Los valores de contribución son parámetros del modelo, **no** evidencia.

## 5. Cribado de posibles estructuras omitidas

| Estructura (`structure_id`) | Estado de cribado | Relevancia evaluada | Justificación | ID de relación nueva (si procede) |
|---|---|---|---|---|

Se examinan las estructuras de [13-TAXONOMIA-ANATOMICA.csv](13-TAXONOMIA-ANATOMICA.csv) (cribado anatómico) y, por continuidad, los 20 grupos del motor. Los descartados se justifican; los no examinados siguen como `not_screened`.

## 6. Evidencia por estructura anatómica y dominio

Se registra a la resolución que informa cada estudio. Un resultado de una agrupación no se atribuye a sus componentes.

| Estructura | Hipertrofia | EMG | Biomecánica | Cinemática y cinética | Fuerza y rendimiento | Anatomía (contexto) | Aplicabilidad | Confianza | Estudios (`study_id`) |
|---|---|---|---|---|---|---|---|---|---|

## 7. Resultados de hipertrofia

**Datos observados** (por estudio): población, intervención, variante exacta, medida, resultado con intervalo de confianza.

**Interpretación:** …

## 8. Resultados EMG

**Datos observados**: músculo y región, electrodos, normalización, fase del movimiento, intensidad/carga, población, resultado.

**Interpretación y limitaciones de interpretación:** …

## 9. Resultados biomecánicos

**Datos observados**: modelo, supuestos, variables de salida, valor absoluto o relativo.

**Interpretación:** …

## 10. Resultados de fuerza y rendimiento

**Datos observados** y **interpretación**.

## 11. Discrepancias entre estudios

Descripción de resultados incompatibles y posibles causas (población, técnica, carga, método).

## 12. Limitaciones

Búsqueda (bases, fechas, límites), acceso a textos, calidad de los estudios, cohortes compartidas, aplicabilidad.

## 13. Conclusiones provisionales

Una por estructura anatómica, con sus estados de evidencia por dominio, su confianza y la extrapolación realizada. **Provisional, sin revisión independiente.** Sin coeficientes.

## 14. Pendientes

Búsquedas, textos por leer, verificaciones y puntos para la revisión crítica.

## 15. Referencias

`study_id` de [05-REGISTRO-FUENTES.csv](05-REGISTRO-FUENTES.csv), con su nivel de lectura.

---

**Control**

| Campo | Valor |
|---|---|
| Estado de la ficha | `not_started` / `in_progress` / `provisional` / `critically_reviewed` / `closed` |
| Investigado por / fecha | |
| Revisión crítica por / fecha | |
| Cambios registrados en 08 | |
