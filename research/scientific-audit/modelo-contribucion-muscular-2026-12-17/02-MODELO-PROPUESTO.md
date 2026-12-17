# 02 · Propuesta de modelo de contribución muscular para TRAZO

Fecha: 2026-12-17. **Propuesta de diseño; nada está implementado.** Se apoya en el expediente (veredicto «apto con reservas», `01-REVISION-METODOLOGICA.md`) y en la auditoría del motor (`03-AUDITORIA-MOTOR.md`). No asigna ni propone ningún coeficiente nuevo.

## 1. Qué debe representar un coeficiente

Se evaluaron cuatro interpretaciones. Un único valor no puede ser todas a la vez.

| Interpretación | ¿La sostiene la evidencia? | ¿La necesita el motor? | Veredicto |
|---|---|---|---|
| Participación muscular (el músculo se activa) | Solo como «sí/no/depende»; la EMG de superficie normalizada por músculo no permite comparar magnitudes entre músculos | No | Registrar como dato, no como coeficiente |
| Contribución al estímulo hipertrófico | Solo donde hay medida de tamaño del mismo músculo con el mismo ejercicio: 13 de las 19 relaciones A y poco más | No directamente | Registrar como evidencia de tamaño |
| Participación relativa frente a otros músculos | No: ningún estudio localizado compara reparto relativo entre músculos con una medida común | No | Descartada |
| **Serie efectiva operativa** (cuánto cuenta una serie para el objetivo semanal de un grupo del motor) | **No es una afirmación fisiológica**: es una convención. El único apoyo externo es que contar las series indirectas como fracción ajustó mejor que contarlas enteras o ignorarlas (Pelland 2026, citado en `docs/exercise-muscle-contributions.md`) | **Sí**: es lo que usan reparto, techos y selección (`03-AUDITORIA-MOTOR.md` §4) | **Es lo que el coeficiente significa y lo que debe seguir significando** |

**Decisión de diseño:** el coeficiente seguirá siendo una convención de recuento. Participación y tamaño se registran en otra parte, nunca dentro del mismo número.

## 2. Alternativas evaluadas

| Alternativa | Descartada porque |
|---|---|
| Solo clasificación cualitativa | El reparto de series, los techos y la selección necesitan un número por músculo |
| Escala numérica continua derivada de EMG (% MVIC) | EMG no es contribución; normalizaciones distintas entre estudios y músculos; falsa precisión |
| Ampliar a 0, 0,25, 0,5, 0,75 y 1 | El código ya la admite (`TrainingPrescription.cs:231`) pero **ninguna evidencia distingue esos escalones**; 693 de 909 relaciones no tienen estudio; cambiaría umbrales de selección (`TrainingProgramGenerator.cs:99,222`) y todo el golden |
| Número + confianza + procedencia | La confianza («muy baja»/«baja»/«media») no tiene regla reproducible (M1); procedencia sí se acepta |
| Convertir A/B/C en coeficientes | Prohibido por el encargo y sin fundamento: A/B/C es un estado de cierre documental |
| Modificadores por técnica (agarre, ángulo, rango) | Se necesitaría un valor por condición; la evidencia es de un estudio, de resumen, con implementos no siempre indicados. El catálogo ya trabaja a nivel de variante |
| Granularidad fina (cabezas, regiones) como grupos del motor | No hay evidencia que permita repartir series entre ellas; multiplicaría objetivos y prioridades |

## 3. Modelo recomendado (híbrido de dos capas más un registro)

```
Capa 1 · Recuento operativo   (lo que ya existe; lo lee el motor)
   ejercicio × 20 grupos del motor → 0 / 0,5 / 1
Capa 2 · Funciones            (lo que ya existe; cobertura sin sumar series)
   ejercicio × 7 funciones → Direct / Partial
Registro · Evidencia          (NUEVO; lo lee la persona, no el motor)
   ejercicio × estructura anatómica → participación, tamaño, procedencia
```

El registro de evidencia **no alimenta** el reparto de volumen. Su función es dejar escrito *por qué* cada valor de las capas 1 y 2 tiene el respaldo que tiene, detectar contradicciones y decidir revisiones con criterio.

## 4. Definición de cada dimensión

| Dimensión | Unidad | Definición exacta | Vocabulario | Quién la fija | ¿Mantenible? |
|---|---|---|---|---|---|
| **Recuento operativo** | ejercicio × grupo del motor | Cuánto cuenta una serie de trabajo para el volumen semanal del grupo. No mide activación ni crecimiento | 0, 0,5, 1 | Responsable del producto, por regla de rol (motor principal = 1, secundario dinámico con carga = 0,5, resto = 0) | Sí: ya existe y está validado |
| **Función cubierta** | ejercicio × función | Si el movimiento está construido alrededor de una parte del grupo (`Direct`) o la trabaja de forma real sin justificar que cubra la función (`Partial`) | `Direct`, `Partial` | Responsable del producto | Sí: ya existe |
| **Participación documentada** | ejercicio × estructura anatómica | Qué dicen los estudios sobre si el músculo se activa o participa en ese ejercicio | «Documentada», «Documentada y dependiente de la técnica», «No documentada» | Derivada del expediente | Sí, si se deriva de las columnas EMG y biomecánica |
| **Evidencia de tamaño** | ejercicio × estructura anatómica | Si hay medida longitudinal de tamaño de ese músculo con ese ejercicio | «Consistente», «Limitada», «Contradictoria», «Sin estudios» | Derivada del expediente (columna de hipertrofia) | Sí |
| **Evidencia de participación** | ejercicio × estructura anatómica | Calidad de la evidencia de activación | Los mismos cuatro valores | Derivada (columna EMG) | Sí |
| **Procedencia** | ejercicio × estructura anatómica | Referencias, tipos de estudio, acceso al texto, fecha, versión del expediente, si existe revisión independiente | Identificadores y texto cerrado | Derivada | Sí: ya existe como matriz y registro |
| **Variante** | ejercicio | La unidad es el `exerciseId`. Agarre, ángulo, implemento y rango no son parámetros: son otro ejercicio o una nota de procedencia | — | Catálogo | Sí |

Dimensiones **descartadas**: confianza (M1), modificadores técnicos, magnitud de participación y escala numérica de evidencia.

**Qué ocurre con A/B/C:** el modelo no los usa. Se resuelve así el defecto D1 de la revisión: en lugar de un solo A que significa cosas distintas, el registro guarda las dos subetiquetas (participación y tamaño) que ya existen como columnas. A/B/C se conserva solo como estado de cierre documental de cada familia.

## 5. Reglas de asignación a partir de la evidencia

El principio: **la evidencia puede respaldar, matizar o poner en duda un valor; no lo calcula.**

| Situación | Qué permite | Qué no permite | Estado del valor (`base`) |
|---|---|---|---|
| Evidencia directa consistente de **tamaño y participación** | Respaldar que el músculo debe contar (> 0). Elegir 0,5 o 1 sigue siendo regla de rol | Calcular el valor; subir a 1 un secundario | `Respaldado` |
| Evidencia directa consistente solo de **participación** (EMG) | Registrar «documentada». Puede justificar la función `Partial` | Cambiar el recuento | `Convención` + nota «participación documentada, tamaño sin estudios» |
| Evidencia directa limitada | Mantener el valor y marcarlo | Cambiarlo | `Provisional` |
| Contradictoria o dependiente de la técnica | Mantener y anotar «depende de» (ángulo, agarre, fase) | Elegir un lado | `Provisional` |
| Biomecánica o modelizada | Información de contexto | Aparecer como medida | `Provisional` (sin respaldo directo) |
| Indirecta | Nada | Heredar el valor a otro ejercicio | `Convención` |
| Sin estudios directos localizados | Conservar el valor actual como convención declarada | Rellenar con el de un ejercicio parecido; interpretar como cero | `Convención` |

Cuándo un valor **debe permanecer sin cuantificar**: nunca queda «vacío» en la capa 1 (el motor necesita un número); lo que queda sin cuantificar es la **evidencia**: se registra «sin estudios» y el número es una convención declarada.

Cuándo se **podría plantear un cambio**: solo si hay evidencia directa consistente de **tamaño** (no solo EMG) que contradiga el valor actual. En el expediente actual eso ocurre en **una** relación (ver §6, caso 1).

## 6. Ejemplos con ejercicios reales de los expedientes

El «valor actual» sale del seed (`exercise-catalog.json`); la evidencia, de las matrices.

| # | Ejercicio | Valor actual | Evidencia del expediente | Cómo se representaría | Observación |
|---|---|---|---|---|---|
| 1 | `bench-press` | `Chest 1`, `Triceps 0,5`, `Deltoids 0`; función `AnteriorDeltoid` Partial | `PEC-MAYOR`, `TRI` y `DEL-ANT`: **A con tamaño y EMG** (REF-0009 y EMG) | Chest 1 `Respaldado`; Triceps 0,5 `Respaldado` (cuenta, el valor es de rol); Deltoids 0 con nota «tamaño del deltoides anterior documentado; el grupo no distingue porciones» | **Único conflicto con evidencia A de tamaño.** Es una decisión de reglas del grupo `Deltoids`, no un error de dato. Requiere decidir si basta la función `Partial` |
| 2 | `squat` | `Quadriceps 1`, `Glutes 1`, `Adductors 0,5`; sin isquios | `QUA-VAS` A con tamaño; `QUA-RF` contradictoria; isquios sin crecimiento (Kubo 2019, Plotkin 2023) | Quadriceps `Respaldado`; Hamstrings ausente coherente con la evidencia; recto femoral anotado como «depende de la profundidad» | Sin conflicto |
| 3 | `pause-squat` y `hack-squat` | Idéntico a `squat` | Sin estudios directos (23 relaciones C cada uno) | Todo `Convención`; evidencia «sin estudios» | Hereda el valor del ejercicio hermano **por convención declarada**, no por evidencia |
| 4 | `deadlift` | `Glutes 1`, `ErectorSpinae 0,5`, `Hamstrings 0,5`; sin cuádriceps | Cinco relaciones **A solo con EMG** (`ISQ-BFL`, `GLU-MAX`, `QUA-RF`, `QUA-VAS`, `ERE-LUM`); sin tamaño | Hamstrings 0,5 `Convención` con nota «participación documentada, tamaño sin estudios»; cuádriceps queda en 0 | La EMG no justifica subir cuádriceps. Es la asignación más incierta que ya reconoce `docs/exercise-muscle-contributions.md` |
| 5 | `leg-curl` y `nordic-hamstring-curl` | `Hamstrings 1` | `ISQ-BFL` y `ISQ-ST` A con tamaño | `Respaldado` | Ejemplo de caso ideal |
| 6 | `lateral-raise` | `Deltoids 1`; función `LateralDeltoid` Direct | `DEL-LAT` A (REF-0010 tamaño; EMG REF-0016) | `Respaldado`, y la función `Direct` respaldada | La EMG puede depender de un estudio solapado (D2) |
| 7 | `cable-lateral-raise` | `Deltoids 1`; `LateralDeltoid` Direct | Un ensayo de tamaño; sin EMG | `Provisional` | No se hereda de la mancuerna |
| 8 | `face-pull` | `Deltoids 1`, `UpperBack 1`; `PosteriorDeltoid` Direct | `DEL-POST`: una estimación por modelo | `Provisional` | Un modelo no es una medida |
| 9 | `incline-bench-press` | `Chest 1`, `Triceps 0,5` | `PEC-CLAV` contradictoria (depende del ángulo) | `Chest 1`; región anotada «depende de ángulo (30° frente a 45°)» | No se reparte el recuento entre cabezas del pectoral |
| 10 | `close-grip-bench-press` | `Triceps 1`, `Chest 1` (ambos primarios) | `TRI` contradictoria; `PEC-MAYOR` limitada | `Provisional`; nota «el agarre estrecho eleva el tríceps en EMG, no en tamaño» | Sin evidencia de tamaño que justifique tríceps = 1 |
| 11 | `parallel-bar-dips` | `Chest 1`, `Triceps 1` | `TRI` limitada (un estudio, señal sin normalizar); pectoral insuficiente | `Convención` | No se infiere del press |
| 12 | `incline-bench-y-raise` | `UpperBack 1` | Solo indirecta | `Convención` | — |

## 7. Granularidad anatómica

Se distingue **músculo anatómico** (estructura de la taxonomía propuesta), **agrupación funcional** (función del motor) y **categoría del motor** (los 20 grupos).

| Zona | Categoría del motor hoy | Evidencia del expediente | Recomendación |
|---|---|---|---|
| Deltoides ant./lat./post. | `Deltoids` + 3 funciones | `DEL-LAT` A en elevación lateral; `DEL-ANT` A en press de banca; `DEL-POST` solo modelo y EMG limitada | **Mantener** grupo y funciones |
| Pectoral por regiones | `Chest` | Contradictoria; EMG regional contestada; sin tamaño por cabeza | **No subdividir.** Solo registro de evidencia |
| Tríceps por cabezas | `Triceps` | Un estudio por cabeza; sin tamaño por cabeza | **No subdividir.** Registro |
| Bíceps y braquial | `Biceps` | No investigado | Sin propuesta |
| Cuádriceps por componentes | `Quadriceps` | Recto femoral: contradictorio en la sentadilla (`QUA-RF`, B) y con evidencia regional por ejercicio en REF-0030 (Burke; el detalle debe confirmarse en el texto) | **Candidato a función nueva** del recto femoral (`Direct` solo en extensión de rodilla); decisión del responsable; nivel B |
| Isquios por músculos | `Hamstrings` + 2 funciones | `ISQ-BFL` e `ISQ-ST` A en curl y nórdico; semimembranoso y cabeza corta sin dato | **Mantener** funciones; resultados por músculo al registro |
| Glúteos | `Glutes` + 2 funciones | `GLU-MED` y `GLU-MIN` con evidencia escasa | **Mantener** |
| Gemelos y sóleo | `Calves` | No investigado | Sin propuesta |
| Aductores | `Adductors` | `ADD-MAG` B en sentadilla; el resto sin estudios | **Mantener** como grupo |
| Antebrazo y agarre | `Forearms` | No investigado | Sin propuesta |

Regla: no se propone más detalle del que el expediente puede mantener. Solo hay **una** subdivisión con respaldo suficiente para plantearse (recto femoral), y como función, no como grupo.

## 8. Ventajas, limitaciones y riesgos

**Ventajas.** No cambia lo que el motor genera; no obliga a migrar planes ni catálogo; separa afirmaciones que hoy se confunden; permite revisar con criterio el 76 % de convenciones sin estudio; reutiliza el almacén de funciones; coherente con lo que ya dice `docs/exercise-muscle-contributions.md` («they are counting conventions»).

**Limitaciones.** No mejora por sí solo la calidad del plan: el recuento sigue siendo convención. El registro solo es tan bueno como la investigación (resúmenes, sin revisión independiente, 41 % de cobertura). El 76 % de relaciones quedan «sin estudios».

**Riesgos.** (1) Que el registro se lea como precisión y se use después para derivar coeficientes: mitigación, regla escrita de que no se deriva. (2) Duplicar documentación y seed (ya hay una tabla que duplica el seed). (3) Mantenimiento: cada ejercicio nuevo exige entrada de evidencia o «sin estudios». (4) Presentarlo al usuario como respaldo científico sin que lo sea.

## 9. Requisitos para una futura implementación

1. Decisión del responsable sobre las subetiquetas de evidencia y la regla de A (apartado D1).
2. Almacén separado del catálogo (no ampliar `ExerciseCatalogItem` ni el seed del motor), con validador propio y sin lectura por el generador.
3. Documento y prueba de coherencia entre el registro y el seed (análoga a `ExerciseSeedAuditTests`), que además impida que un valor se marque `Respaldado` sin evidencia de tamaño consistente.
4. Si se cambia algún coeficiente (caso 1): versión minor del motor, golden nuevo, tabla de `docs/exercise-muscle-contributions.md` y seed a la vez, y una decisión sobre las estadísticas realizadas que leen el catálogo actual (`03-AUDITORIA-MOTOR.md` §6).
5. Revisión independiente de al menos las relaciones A y de una muestra de B y C antes de usar el registro para decidir (existe la muestra preparada).
6. Política de actualización: quién añade una familia o un estudio y cómo se declara la fecha.
7. Fuera de alcance y sin recomendar: ampliar la escala, subdividir grupos, mostrar evidencia en la app.
