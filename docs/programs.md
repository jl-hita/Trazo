# Programas prediseñados

Un programa es **un perfil ya preparado para el mismo generador** (`ProgramLibrary`): no hay un segundo motor. El material,
las limitaciones y las exclusiones del usuario siguen decidiendo los ejercicios, y el plan resultante se personaliza como
cualquier plan generado ([plan-customisation.md](plan-customisation.md)). Niveles, duraciones y prioridades son
**decisiones de producto**, no recomendaciones demostradas.

| Id | Programa | Nivel mínimo | Reparto | Días | Min | Énfasis |
|---|---|---|---|---|---|---|
| `full-body-3` | Cuerpo completo · 3 días | Principiante | Cuerpo completo | 3 | 60 | |
| `full-body-4` | Cuerpo completo · 4 días | Intermedio | Cuerpo completo | 4 | 60 | |
| `upper-lower-4` | Torso/pierna · 4 días | Intermedio | Torso/pierna | 4 | 60 | |
| `upper-lower-5` | Torso/pierna · 5 días | Intermedio | Torso/pierna en rotación | 5 | 60 | |
| `push-pull-legs-3` | Empuje/tirón/pierna · 3 días | Principiante | PPL | 3 | 60 | |
| `push-pull-legs-6` | Empuje/tirón/pierna · 6 días | Intermedio | PPL | 6 | 60 | |
| `chest-focus` | Especialización en pecho | Intermedio | Torso/pierna | 4 | 75 | Pecho |
| `back-focus` | Especialización en espalda | Intermedio | Torso/pierna | 4 | 75 | Dorsales, espalda alta |
| `arms-shoulders-focus` | Especialización en brazos y hombros | Intermedio | Torso/pierna | 4 | 75 | Bíceps, tríceps, deltoides |
| `advanced-hybrid-5` | Hipertrofia avanzada · 5 días | Avanzado | Híbrido | 5 | 75 | |
| `express-hypertrophy-3` | Hipertrofia exprés · 3 días | Intermedio | Cuerpo completo | 3 | 25 | Bíceps, tríceps, deltoides y gemelos en mantenimiento |
| `low-volume-2` | Bajo volumen · 2 días | Intermedio | Cuerpo completo | 2 | 45 | Todos los grupos principales en mantenimiento |
| `advanced-density-3` | Densidad avanzada · 3 días | Avanzado | Cuerpo completo | 3 | 35 | Dosis normal, con superseries |

Todos son de hipertrofia y de 12 semanas. Express permite sesiones desde 25 minutos y Densidad avanzada desde 30; el resto conserva el mínimo general de 35 minutos. El reparto híbrido (torso, pierna, empuje, pierna, tirón) no se ofrece como opción
suelta para no mostrar un valor sin nombre en apps anteriores.


## Hipertrofia exprés

`express-hypertrophy-3` es un programa intermedio de cuerpo completo, tres sesiones semanales y 25 minutos por sesión. Para que el tiempo sea viable, fija bíceps, tríceps, deltoides y gemelos en mantenimiento (objetivo reducido; el trabajo indirecto cuenta) y deja crecer al resto de grupos configurables. El generador sigue seleccionando ejercicios según material y limitaciones, distribuye las series dentro del límite temporal y solo puede aplicar superseries o técnicas en aislamientos compatibles cuando ahorran tiempo. No se promete que 25 minutos permitan alcanzar el volumen de un programa convencional: es una opción de menor volumen y mayor eficiencia temporal.

El mínimo de 25 minutos es una excepción del programa. Los planes generados normales siguen exigiendo 35 minutos como mínimo; la validación específica se aplica tanto a la ficha como al inicio del programa.

## Bajo volumen

`low-volume-2` ofrece dos sesiones de cuerpo completo de 45 minutos. Todos los grupos musculares configurables reciben el objetivo reducido de mantenimiento del planificador (la mitad aproximada de la dosis predeterminada, con el suelo interno existente). Es una opción de menor volumen y frecuencia, no un protocolo HIT: no cambia la prescripción de RIR para llevar todas las series al fallo ni obliga a utilizar técnicas intensivas.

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
sin objetivos aprendidos, y cada traza de mesociclo la registra en `strategy` (esquema 4, que añade `strategy.density` y, en planes densos,
`supersets`). Hoy las reglas son la
duración mínima de sesión, que también limita el cambio de duración del plan, y la densidad.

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
| `GET /api/v1/plans/programs` | Los trece, traducidos; `locked` si falta Premium |
| `POST /api/v1/plans/programs/{id}/sheet` | Ficha para el material, limitaciones y duración enviados (cuerpo como el de crear plan, todo opcional). Devuelve la duración elegida y el mínimo admitido por ese programa. No guarda nada |
| `POST /api/v1/plans/programs/{id}` | Crea el plan (Premium). El programa fija objetivo, reparto, modo y prioridades; el usuario puede indicar nivel (igual o superior al mínimo), días (tantos como sesiones), minutos, semanas, material, limitaciones, exclusiones y fecha |

El plan toma el nombre del programa.

## Límites conocidos

- Con poco material algunos programas pierden variedad o no se pueden generar: la respuesta explica por qué.
- En 3 días, los isquiotibiales quedan en torno a 4 series semanales en cuerpo completo y PPL; es lo que reparte hoy el motor.
- Sin revisión por un entrenador (D8) ni traducciones revisadas por hablantes nativos.
- La pantalla de la app no se ha probado en un dispositivo.
