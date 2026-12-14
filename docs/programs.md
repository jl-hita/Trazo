# Programas prediseñados

Un programa es **un perfil ya preparado para el mismo generador** (`ProgramLibrary`): no hay un segundo motor. El material,
las limitaciones y las exclusiones del usuario siguen decidiendo los ejercicios, y el plan resultante se personaliza como
cualquier plan generado ([plan-customisation.md](plan-customisation.md)). Niveles, duraciones y prioridades son
**decisiones de producto**, no recomendaciones demostradas.

| Id | Programa | Objetivo | Nivel mínimo | Reparto | Días | Min | Énfasis |
|---|---|---|---|---|---|---|---|
| `beginner-2` | Iniciación · 2 días | Hipertrofia | Principiante | Cuerpo completo | 2 | 45 | |
| `full-body-3` | Cuerpo completo · 3 días | Hipertrofia | Principiante | Cuerpo completo | 3 | 60 | |
| `strength-3` | Fuerza · 3 días | Fuerza | Intermedio | Cuerpo completo | 3 | 60 | |
| `upper-lower-4` | Torso/pierna · 4 días | Hipertrofia | Intermedio | Torso/pierna | 4 | 60 | |
| `upper-lower-5` | Torso/pierna en rotación · 5 días | Hipertrofia | Intermedio | Torso/pierna en rotación | 5 | 60 | |
| `push-pull-legs-6` | Empuje/tirón/pierna · 6 días | Hipertrofia | Intermedio | PPL | 6 | 45 | |
| `muscle-focus-4` | Especialización · 4 días | Hipertrofia | Intermedio | Torso/pierna | 4 | 75 | De 1 a 3 músculos a elegir |
| `advanced-hybrid-5` | Hipertrofia avanzada · 5 días | Hipertrofia | Avanzado | Híbrido | 5 | 75 | |
| `low-volume-2` | Bajo volumen · 2 días | Hipertrofia | Intermedio | Cuerpo completo | 2 | 45 | Todos los grupos principales en mantenimiento |
| `intermediate-density-3` | Densidad intermedia · 3 días | Hipertrofia | Intermedio | Cuerpo completo | 3 | 45 | Superseries compatibles, sin sesgo de selección avanzado |
| `advanced-density-3` | Densidad avanzada · 3 días | Hipertrofia | Avanzado | Cuerpo completo | 3 | 35 | Dosis normal, con superseries |

Todos son de 12 semanas. Densidad avanzada permite sesiones desde 30 minutos; densidad intermedia desde 40; el resto conserva el mínimo general de 35. El reparto híbrido (torso, pierna, empuje, pierna, tirón) no se ofrece como opción
suelta para no mostrar un valor sin nombre en apps anteriores. Los minutos son el **máximo** elegido: la ficha dice cuánto
duran de verdad las sesiones con el material de la persona.

**Programas densos (decisión D-P21, 2026-12-14).** Sus sesiones pueden estimarse más largas que el máximo elegido, porque se
planifican sin las series de aproximación ni el segundo lado de los unilaterales y no se recortan para cuadrar el tiempo. El
servidor los marca (`sessionsMayExceedMaximum`) y la app distingue el máximo elegido de la duración estimada y avisa cuando la
supera. Sus descripciones no dan minutos.

## Programas retirados (2026-11-30)

`express-hypertrophy-3` (muy poco volumen en 25 minutos), `full-body-4` (casi igual a Torso/pierna 4),
`push-pull-legs-3` (casi todo una vez por semana y sin deltoides ni isquiotibiales con solo barra) y las tres
especializaciones fijas, unidas en `muscle-focus-4`. Los planes ya empezados no cambian: cada uno guarda sus columnas y su
copia de las reglas (los de Express conservan su mínimo de 25 minutos). Sus nombres siguen traducidos.

## Especialización

La persona manda en `musclePriorities` de una a tres entradas `emphasize`; el resto de prioridades enviadas se ignoran. Sin
elegir ninguna se puede leer la ficha, pero no empezar. Solo se lista a las apps que declaran
`X-Client-Capabilities: program-muscles-1`: una app anterior no podría empezarlo.

## Fuerza e iniciación

Usan las reglas ya existentes del generador para su objetivo y nivel; no tienen reglas propias. Fuerza pide nivel intermedio
porque en el catálogo la sentadilla, el peso muerto y el press militar con barra no son de principiante; no prescribe
trabajo directo de gemelos. Iniciación deja más repeticiones en reserva y, con dos días cortos, tampoco incluye gemelos.

## Material insuficiente

La ficha devuelve `untrainedMuscles`: los grupos principales a los que ningún ejercicio de la semana aporta nada. Ocurre
sobre todo a principiantes con solo barra (deltoides e isquiotibiales). No se ha cambiado el nivel de ningún ejercicio del
catálogo: es una decisión de entrenador pendiente (D8). Sin ningún material no se genera ningún programa.

## Densidad intermedia

`intermediate-density-3`: tres sesiones de cuerpo completo para nivel intermedio, 45 minutos por defecto y 40 como mínimo.
Usa el mismo generador, asignador de volumen y catálogo que los demás programas. Activa las superseries compatibles
antes de repartir las series para que el tiempo ahorrado entre en el presupuesto de sesión. A diferencia de densidad
avanzada, **no sesga la selección de los ejercicios principales hacia variantes emparejables**: se elige por adecuación
al perfil, objetivo y material. Mantiene el límite de dos accesorios densos por sesión y no exige técnicas intensivas;
las técnicas automáticas intermedias siguen siendo ocasionales y sujetas a las reglas generales. El programa no promete
más volumen por minuto en todos los gimnasios: con material limitado puede no encontrar parejas y se comporta como un
plan normal de hipertrofia con un límite de tiempo.

## Densidad avanzada

`advanced-density-3`: tres sesiones de cuerpo completo para nivel avanzado, 35 minutos por defecto y 30 como mínimo propio.
Usa el mismo generador, asignador de volumen, catálogo y técnicas; su estrategia activa la regla `density`, que cambia solo
esto (las cifras son **decisiones de producto**):

- **Superseries decididas antes de repartir las series** (`TrainingSupersetPairing`), así el tiempo que liberan forma parte
  del presupuesto de la sesión. En estos programas `TechniquePlanner` no añade otra.
- **Qué se puede unir:** ejercicios en los que el catálogo admite alguna técnica; de los compuestos, solo empujes y tirones
  de torso que admiten drop set (guiados o apoyados). Nunca sentadilla, bisagra, unilateral de pierna, press con barra ni
  dominada.
- **Compatibilidad:** ningún músculo cuenta media serie o más en los dos; dos compuestos solo como empuje y tirón. Orden de
  preferencia: empuje + tirón, aislamientos antagonistas, aislamientos independientes, compuesto + aislamiento independiente.
- **Descansos:** 15 s entre ejercicios y, tras la ronda, el descanso mayor de los dos menos 30 s (mínimo 60).
- **Selección:** en los empujes y tirones de torso, entre candidatos casi igual de buenos se prefiere uno emparejable. Hasta
  dos accesorios regulares (uno en un plan normal de hasta 40 min); con más, se quitan series a los compuestos. El accesorio
  de gemelos puede tener prioridad aunque la sesión no pase de 45 min.
- **Dolor:** los ejercicios con dolor reciente no se emparejan; con la señal que retira las cargas de referencia no hay
  ninguna superserie en ese bloque y las sesiones se ajustan al tiempo con series normales.
- **Técnicas:** la matriz de [prescription-techniques.md](prescription-techniques.md) sin cambios (solo aislamientos
  admitidos, fuera de superserie, dos por sesión). Como los emparejamientos ocupan muchos aislamientos y el tiempo se llena,
  aparecen **poco**: no se fuerzan.
- Las superseries se generan aunque la app no declare `techniques-1` (sin ella no recibe las rondas); las técnicas, no.

**Medido con el catálogo real** (semana 3, series efectivas sumadas de todos los músculos, frente al mismo perfil sin la
regla): con máquinas guiadas, unas 96 frente a 82 a 35 minutos (+18 %) y 79 frente a 70 a 30 (+12 %). Con solo barra o
mancuernas casi no hay empujes emparejables y la ganancia es nula.

**Límites:** no alcanza la dosis de un programa largo (los objetivos avanzados son 12-20 series; aquí brazos, hombros e isquiotibiales
quedan a menudo entre 4 y 9 y los gemelos en 0-4); el informe de calidad lo avisa. Con la zona lumbar limitada y sin
máquina de curl femoral, los isquiotibiales pueden quedarse sin ningún ejercicio. Las dos primeras semanas del primer
bloque quitan series y duran menos (unos 25-31 minutos). Un cambio de ejercicio hecho por el usuario conserva la superserie
aunque el sustituto no la admitiría.

## Estrategia de generación

Al empezar un programa, el plan guarda una copia de sus reglas (`ProgramStrategy`: id, versión y reglas) en
`training_plans."GenerationStrategyJson"`. Todos sus bloques se generan con esa copia (`ProfileOf`), incluido el reintento
sin objetivos aprendidos, y cada traza de mesociclo la registra en `strategy` (esquema 4, que añade `strategy.density`, la preferencia de selección de densidad y, en planes densos, `supersets`). Hoy las reglas son la duración mínima de sesión, que también limita el cambio de duración del plan, la densidad y la preferencia por ejercicios emparejables. Las estrategias antiguas de `advanced-density-3` sin ese campo conservan la preferencia avanzada por compatibilidad.

- La copia se escribe una vez: cambiar o retirar una receta no altera los planes ya empezados.
- Los planes manuales, los generados desde el perfil propio y los anteriores a la columna no tienen estrategia y se generan
  como siempre. La migración `PlanGenerationStrategy` se la da a los planes de Express que ya existían (por su nombre).
- Lo que el plan guarda en sus columnas (reparto, días, minutos, prioridades) no se repite en la copia: puede cambiar
  durante la vida del plan.

Para añadir una regla: una propiedad nueva en `ProgramStrategy` cuyo valor por defecto signifique «sin regla», fijarla en la
receta (subiendo `StrategyVersion` si cambia una ya publicada), pasarla del perfil al generador en `MesocycleGenerator` y
cubrirla en `ProgramStrategyTests`.

## Premium (D7, opción B, aprobada)

Los programas son Premium, como todo plan generado; no cambian permisos ni suscripciones. Antes de comprar se puede ver la
**ficha**: material, series semanales por músculo de una semana normal y **una** sesión de ejemplo. No se sirven más sesiones.

## API

| Operación | Efecto |
|---|---|
| `GET /api/v1/plans/programs` | Los programas, traducidos, con `goal` y `maximumChosenMuscles`; `locked` si falta Premium |
| `POST /api/v1/plans/programs/{id}/sheet` | Ficha para el material, limitaciones y duración enviados (cuerpo como el de crear plan, todo opcional). Devuelve la duración elegida y el mínimo admitido por ese programa, la sesión más corta de una semana normal y la más larga del primer bloque (`shortestSessionMinutes`, `longestSessionMinutes`), `sessionsMayExceedMaximum` y `untrainedMuscles`. No guarda nada |
| `POST /api/v1/plans/programs/{id}` | Crea el plan (Premium). El programa fija objetivo, reparto, modo y prioridades (en la especialización las elige la persona); el usuario puede indicar nivel (igual o superior al mínimo), días (tantos como sesiones), minutos, semanas, material, limitaciones, exclusiones y fecha |

El plan toma el nombre del programa.

## Límites conocidos

- Con poco material algunos programas pierden variedad o dejan músculos sin trabajar (ver arriba), o no se pueden generar.
- En 3 días, los isquiotibiales quedan bajos en cuerpo completo; es lo que reparte hoy el motor.
- Sin revisión por un entrenador (D8) ni traducciones revisadas por hablantes nativos.
- La pantalla de la app no se ha probado en un dispositivo.
