# Criterios de la batería C01–C20

Los casos están en [casos.md](casos.md) y se ejecutan en
[ScenarioBatteryTests](../../tests/Trazo.UnitTests/Planning/ScenarioBatteryTests.cs).

**La batería es una herramienta de regresión y consistencia del producto. No es una validación científica**: pasarla no demuestra que
una decisión sea buena, solo que no incumple lo que aquí bloquea. La validez de los criterios requiere revisar la evidencia de forma
independiente y, cuando corresponda, criterio profesional. Ningún entrenador los ha validado todavía, y las referencias citadas se han
consultado a nivel de resumen.

## Dos clases de comprobación

- **Bloqueante:** seguridad, integridad de datos, coherencia entre lo ocurrido y lo decidido, y límites que la persona declaró. Hace
  fallar la prueba.
- **Informativa:** calidad de la programación. Señala desviaciones y se compara con una referencia. Nunca hace fallar la prueba.

Apoyo de cada criterio: **E** evidencia para la dirección (la cifra es elección nuestra) · **I** inferencia práctica · **S** seguridad ·
**P** decisión de producto.

## Bloqueantes

### Planes (C01–C08), en todas las semanas del bloque

| Criterio | Apoyo |
|---|---|
| Tantas sesiones por semana como días elegidos; ninguna vacía; sin ejercicio ni orden repetidos | Integridad |
| Series, repeticiones, descanso y RIR con valores posibles; ejercicios que existen en el catálogo | Integridad |
| Duración estimada dentro del tiempo declarado | Límite declarado |
| Solo material disponible | Límite declarado |
| Ningún ejercicio vetado por las limitaciones | S |
| Con limitación de hombro, presses con 6 repeticiones o más y RIR 2 o más | S / P |
| Un músculo con prioridad declarada (crecer o mantener) tiene trabajo, si el material, el nivel y las limitaciones lo permiten | Límite declarado |
| Los patrones que el caso pide expresamente están presentes, si es posible entrenarlos. Hoy solo C08: sentadilla, bisagra y press horizontal | Límite declarado |
| Principiantes: no todas las series de una semana al fallo (RIR 0) | **P**: criterio de programación mientras se aprende a juzgar el esfuerzo. No es una prohibición científica de entrenar al fallo |
| C07: lo priorizado recibe más y lo que solo se mantiene, menos, que sin prioridades (solo la dirección) | Límite declarado |

El objetivo de fuerza por sí solo no obliga a ningún patrón: un plan centrado en un levantamiento o limitado por material puede no
llevar sentadilla. Su ausencia se informa.

### Volumen entre bloques (C09–C15)

Parten de 13 series. Ninguna de estas reglas usa un porcentaje de adherencia.

| Se bloquea | Apoyo |
|---|---|
| Proponer cero series | Integridad |
| Superar el techo que el propio plan fija para ese músculo | Límite del sistema |
| Subir con dolor o molestias en el último bloque | S |
| Subir con señales de fatiga | Coherencia |
| Subir más con trabajo sin hacer de lo que se habría subido haciéndolo todo, con la misma evidencia. Mantener o bajar nunca se bloquea por esto | Coherencia |

Subir el volumen con trabajo sin hacer, cuando también habría subido haciéndolo todo, **se informa y no se bloquea**.

Lo que los datos permiten distinguir: series hechas frente a prescritas, señales de fatiga, molestias, dolor y respuestas sobre el
estímulo. **No permiten distinguir** en esta capa la falta de tiempo, la falta de motivación ni un problema de la prescripción: la
observación semanal no guarda el motivo por el que no se entrenó, salvo la fatiga.

### Descarga (C16)

| Se bloquea | Apoyo |
|---|---|
| Omitirla con dolor o con señales de fatiga | S |

### Cargas (C17–C20)

Se aplica a cargas externas, donde más peso es más difícil. No hay un porcentaje máximo universal.

| Se bloquea | Apoyo |
|---|---|
| Proponer cero o menos | Integridad |
| Una carga que el material no puede montar: ni la diferencia con la anterior ni la propia carga son múltiplos de su salto | Límite del material |
| Subir con dolor | S |
| Subir sin haber llegado al máximo del rango | Contradicción con la progresión doble |
| Superar el techo escrito para el ejercicio, si lo tiene | Límite de la prescripción |
| Subir más de un salto del material; o, si la reserva sobrante muestra que la carga es muy baja, más de ese salto y del 10 % | Límite del sistema de progresión |
| Usar la carga antigua tras una pausa larga | S |

Una subida de más del 5 % que respeta lo anterior (carga ligera, salto grande de la máquina, calibración) es válida y solo se informa.

C19 y C20 se comprueban además a través del servicio, con lo que la sesión muestra: un único dato de 100 kg tras 40 kg no pide más
de 42,5 kg, y tras ocho meses no aparece ninguna carga. El resto de cargas se comprueba en la capa de adaptación, y la bajada de C18
no se sigue hasta la sesión.

Las pruebas introducen a propósito una decisión incorrecta por cada regla de C09–C20 y comprueban que se detecta, y variantes válidas
que no deben bloquearse.

## Informativos

Se juzga la semana 3 del primer bloque. Cada cifra es una guía para mirar el plan, **no una regla universal**.

| Indicador | Guía | Apoyo | Notas |
|---|---|---|---|
| Cobertura mínima por músculo principal | 4 series semanales o más, en cualquier contexto | **P** | Suelo del producto para detectar músculos casi olvidados. No hay evidencia que fije 4 |
| Dosis por músculo principal | 10 series o más, con 3 o más días y nivel no principiante | **E** en la dirección, **P** como umbral | Más volumen se asocia a más hipertrofia con rendimientos decrecientes (Pelland 2026; ACSM 2026). No es un mínimo obligatorio y depende de experiencia, prioridad, recuperación y tiempo |
| Frecuencia directa | 2 sesiones o más con un ejercicio que cuenta 1 serie para el músculo | **I** | A igual volumen la frecuencia influye poco en hipertrofia; sirve para repartir |
| Frecuencia contando indirecta | 2 sesiones o más con una aportación de 0,5 o más | **I** | Los coeficientes indirectos son juicio de catálogo, no medidas |
| Series por músculo y sesión | Alerta por encima de 12 | **I** | Remmert 2025 es una prepublicación. No es un techo demostrado |
| Series por músculo y semana | Alerta por encima de 20 | **P** | La evidencia no marca un techo |
| Concentración | Alerta con 10 o más series semanales de un mismo ejercicio | **P** | Es para revisar el reparto, no un error en sí |
| Esfuerzo | RIR fuera de 1–4 | **E/I** | Acercarse al fallo ayuda sin necesidad de alcanzarlo (Robinson 2024; Refalo 2023) |
| Principiantes | Más de 4 series en un ejercicio, o alguna serie al fallo | **P** | |
| Músculo principal sin trabajo y sin prioridad declarada | Alerta | **P** | |
| Repeticiones en hipertrofia | Fuera de 5–30 | **E** en la dirección | Hipertrofia similar en un rango amplio de cargas (Lopez 2021) |
| Fuerza | Apertura con 6 repeticiones o menos, 3 series o más y 180 s o más; sentadilla, bisagra y press presentes y alguno pesado | **E** en la dirección, **P** en las cifras | Más fuerza con cargas altas (Lopez 2021) |

La tabla de series y sesiones directas e indirectas por músculo acompaña siempre a las alertas.

### Decisiones de bloque y cargas

Parten de 13 series semanales de pecho y dos bloques de 4 semanas. Fuera del intervalo, el informe lo dice; no falla.

| Caso | Respuesta habitual | Apoyo | Comentario |
|---|---|---|---|
| C09 progresa | 13 series | **I** | Mantener lo que funciona |
| C10 estancado, le sabe a poco | 13–15 series | **I** | Ni prescripción universal ni solución demostrada: que más volumen medio dé más hipertrofia en grupos no prueba que resuelva el estancamiento de una persona. Cambiar otra cosa también es razonable |
| C11 estancado, sin respuestas | 13 series | **P** | Prudencia del producto, no evidencia. Preguntar o ajustar otra variable también sería válido |
| C12 baja con fatiga | 10–12 series | **I** | Subir se bloquea; reducir es lo habitual |
| C13 molestias leves | 11–13 series | **I** | |
| C14 hace el 65 % | 11–13 series | **I** | |
| C15 dolor | 11–13 series | **I** | |
| C16 descarga tras buen bloque | Omitirla | **P** | La evidencia sobre descargas es escasa (Coleman 2024; consenso Bell 2023) |
| C17 tope dos veces | 61–63 kg | **E/I** | Subir carga o repeticiones valen ambas (Plotkin 2022) |
| C18 bajo el mínimo dos veces | 72–78 kg | **I** | |
| C19 cifra aislada | 40–42,5 kg | **I** | |

## Qué no puede detectar

- Varios bloqueos usan las propias reglas del motor como referencia: ejercicios vetados por limitación, material disponible, duración
  estimada, techo de volumen del plan y señal de fatiga. Detectan que un plan las incumpla, **no que la regla esté mal**.
- El salto del material (2,5 kg) y el margen de calibración (10 %) están escritos en la prueba; si el motor cambia, hay que revisarlos.
- Las reglas de carga son para cargas externas con progresión doble. **No cubren cargas asistidas ni con peso corporal.**
- Los planes se generan con una sola semilla y un solo primer bloque por caso.

## Cómo comparar dos versiones del motor

```
TRAZO_BATTERY_REPORT=informe.txt dotnet test tests/Trazo.UnitTests --filter FullyQualifiedName~ScenarioBattery
```

El informe lista las cifras por caso y las alertas nuevas y desaparecidas respecto a `ReferenceAlerts`. Esa lista solo sirve para
comparar: actualizarla es opcional y no cambia qué falla.

## Desviaciones de la referencia (motor 0.28.0, catálogo de `main` en `b7997af`)

- **C05** (2 días de 40 minutos): isquios por debajo de 4 series; isquios y hombro con una sola sesión.
- **C06** (mancuernas): isquios por debajo de 10 series.
- **C08:** algún ejercicio acumula 10 series semanales.

## Casos mal planteados o incompletos

- **C02** da peso y altura, que el motor no usa. O se quitan del caso o se declara como carencia.
- **C08** no dice qué movimiento molesta. Un entrenador preguntaría; el caso debería admitirlo como respuesta.
- **C09–C15** juzgan un solo músculo y solo la capa entre bloques. No ejercitan las reacciones dentro del bloque (series, descarga
  reactiva). Faltan casos para eso.
- **C16** no define cuántas semanas lleva sin descargar ni el historial anterior.

## Necesita revisión humana

La calidad de las rutinas (C01–C08): selección y orden de ejercicios, reparto entre sesiones y uso del tiempo. También las decisiones
sin respuesta única (C10, C11, C12, C16). Un plan puede cumplir todos los indicadores y estar mal construido.
