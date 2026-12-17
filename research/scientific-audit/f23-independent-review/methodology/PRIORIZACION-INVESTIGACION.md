# Priorización de la investigación de contribuciones musculares

16-12-2026 · Propuesta, no aprobada. Ordena **el trabajo de investigación**, no los cambios del catálogo. Cada familia está definida en `MAPA-FAMILIAS-EJERCICIOS-INVESTIGACION.csv` (39 familias, 153 ejercicios).

## 1. Criterios (cualitativos, sin puntuación numérica)

| Criterio | Qué se mira | De dónde sale |
|---|---|---|
| Impacto potencial en el volumen semanal | Cuántos ejercicios y cuántos músculos tocaría la decisión | Mapa de familias; recuentos del inventario [H] |
| Incertidumbre de la asignación actual | Si la propia documentación del proyecto la marca como dudosa; si hay desigualdades entre ejercicios parecidos | `docs/exercise-muscle-contributions.md` y hallazgos AUD-05 a AUD-09 [H] |
| Importancia en los programas | Uso por el generador; no se ha medido la frecuencia real de selección [NV]. Se usa el patrón de movimiento y `selectionPriority` del inventario como pista, no como medida | Auditoría §6 [H, pendiente de medir] |
| Posibilidad de hallar evidencia | Existencia previsible de estudios longitudinales o EMG/biomecánicos | Conocimiento general y citas del proyecto; **se confirmará en la búsqueda** [I] |
| Consecuencia de una clasificación incorrecta | Afecta a reparto de volumen, a avisos de recuperación, a alternativas | Dependencias del motor (auditoría §6.3) [H] |
| Dependencias del motor | Si el ejercicio alimenta reglas que solo miran primario/secundario | Auditoría; ver también VERIFICACION V-10 |

Prioridad **P1** (alta en varios criterios) · **P2** (media) · **P3** (baja; ejercicios aislados o sin impacto general) · **P4** (sin impacto en volumen o un solo ejercicio).

## 2. Orden de trabajo propuesto

### Fase 0 · Preparación (antes de empezar a puntuar nada)
1. Aprobar taxonomía de investigación y ficha (o ajustarlas).
2. Definir por escrito qué comprende «UpperBack», «Forearms» y «Abductors» [NV hoy].
3. Revisar y verificar las referencias que ya cita el proyecto (14 cargadas en el registro: 8 verificadas en una tarea previa, 5 nunca verificadas y 1 con referencia incompleta).
4. **Piloto:** F07 (elevaciones laterales, cuya literatura se espera abundante pero acotada) y F29 (aducción), para validar ficha, búsqueda y verificación con poco coste.

### Tanda 1 · P1 (63 ejercicios, 11 familias)
| Orden | Familia | Ejercicios | Por qué primero | Casos pedidos que cubre |
|---|---|---|---|---|
| 1 | **F22 Peso muerto** | 5 | Máxima incertidumbre reconocida por el proyecto: isquios y erectores 0,5 en convencional, 0 en rumano/buenos días; hexagonal y sumo tratados de forma distinta sin estudio comparativo; afecta a la selección de bisagras | Convencional, sumo, hexagonal; glúteos y aductores en multiarticulares |
| 2 | **F23 Bisagras con rodilla casi extendida** | 3 | Isquios 1 y erectores 0 hoy; decide el hueco de isquios en el generador | Rumano, buenos días, extensión de cadera, isquios en extensión de cadera |
| 3 | **F26 Curl femoral y flexión de rodilla** | 7 | Longitud muscular y posición de cadera cambian mucho la hipertrofia (hipótesis); 7 ejercicios con una sola firma | Isquios por cabeza |
| 4 | **F18 Sentadilla, F19 Prensa y hack, F20 Zancadas** | 8 + 3 + 7 | Aductores 0,5 en bilaterales y 0 en unilaterales (el propio documento lo marca); glúteos 1 en todas; 11 ejercicios con una firma | Aductores en sentadillas, prensas y unilateral; glúteos en multiarticulares |
| 5 | **F05 Press vertical, F07 Elevaciones laterales, F09 Deltoides posterior** | 8 + 5 + 6 | Deltoides vale 0 como secundario en 46 ejercicios; las tres cabezas ya son «funciones» sin coeficiente | Cabezas del deltoides |
| 6 | **F01 Press de pecho en banco, F03 Fondos** | 9 + 2 | Pecho y tríceps: tríceps 0,5 en press y 1 en agarre cerrado y fondos; regiones del pectoral sin representar | Regiones del pectoral; tríceps en variantes de press |

### Tanda 2 · P2 (50 ejercicios)
F02 (flexiones), F11-F13 (remos), F15-F16 (dominadas y jalones), F21 (extensión de rodilla), F24 (puentes y empuje de cadera), **F27 y F28 (gemelos)**, F29-F30 (aducción y abducción), F32 (tríceps).

| Casos pedidos | Familia |
|---|---|
| Gastrocnemio y sóleo | F27 (rodilla extendida) y F28 (rodilla flexionada) |
| Glúteos en abducción | F30 y F24 |
| Espalda alta y dorsal | F11-F13, F15-F16 |

### Tanda 3 · P3 (37 ejercicios)
F04, F06, F08, F10, F14, F17, F25, F31, F33-F36. Aislamiento y core; impacto menor sobre reparto semanal y menos dependencias.

### Tanda 4 · P4 (3 ejercicios)
F37 (tibial), F38 (cardio, contribuciones 0 por definición), F39 (paseo del granjero).

## 3. Observaciones sobre la prioridad
- **No limita la cobertura:** las cuatro tandas cubren los 153 ejercicios. La prioridad solo decide el orden.
- **Cada familia P1 puede resultar con evidencia insuficiente.** Eso es un resultado: se registra y se pasa a la siguiente.
- **La prioridad es provisional.** Debe revisarse tras el piloto y cuando se mida la frecuencia real de uso de cada ejercicio en los planes (hoy no medida).
- **El impacto en el motor no se evalúa aquí.** Que una familia sea P1 no significa que su cambio sea seguro o aprobado.

## 4. Decisiones que necesitan aprobación
1. Taxonomía de investigación (granularidad y definición de los grupos actuales sin definición escrita).
2. Escala de evidencia y confianza (§5 del protocolo).
3. Si se hace piloto y con qué familias.
4. Si en P1 hay doble revisión.
5. Cómo tratar «sin evidencia suficiente» a la hora de decidir ponderaciones (regla de la sección 9 del protocolo; posterior).
6. Qué hacer con la lectura de textos de pago (¿se aportan los PDF? ¿se admite solo resumen y se baja la confianza?).
7. Si el orden de tandas es el deseado.

---

## Adenda v0.2 (16-12-2026) · efecto del piloto
- El orden P1–P4 no cambia, pero **las familias F07, F29, F18 y F19 ya tienen un piloto**; sus conclusiones son provisionales y no sustituyen la investigación completa de P1.
- Antes de empezar P1 hay que cerrar los ajustes de `RESULTADO-PILOTO-Y-VALIDACION-METODOLOGIA.md` §5 y obtener la autorización expresa.
- Las referencias del registro pasan de 14 a 29 (24 V1, 4 V2, 1 V3). Una referencia de la lista original (REF-0013) no se localizó.

---

## Adenda v0.3 (17-12-2026)
Registro de fuentes: 38 referencias (32 V1, 5 V2, 1 V3; una retractada). Evaluación de preparación para P1: **Preparada con limitaciones** (ver `RESULTADO-PILOTO-Y-VALIDACION-METODOLOGIA.md`, adenda v0.3). **P1 no está autorizada.**
