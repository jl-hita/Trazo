# TRAZO — Entrenamiento de fuerza, diseñado con criterio

*Guías de TRAZO · **Guía general**.*

**Strength, engineered.** · ADVANCED STRENGTH TRAINING

Este documento explica qué es TRAZO, cómo funciona y por qué hace lo que hace, sin necesidad de conocimientos técnicos. Está pensado para personas que entrenan, para profesionales del deporte, para quien quiera valorar el producto y para cualquiera que necesite entenderlo sin leer código. Describe lo que TRAZO **hace hoy** y dice con claridad lo que **no** hace.

Para la descripción técnica completa existe un documento hermano, *TRAZO — Arquitectura y funcionamiento técnico*. Este puede leerse sin él.

> **Cómo distinguimos las cosas.** En este texto se separan cuatro tipos de afirmación: lo que TRAZO **hace** (existe y funciona), lo que es una **convención** (una decisión de cuenta o de diseño, explicada), lo que es una **estimación** (una aproximación que puede equivocarse) y lo que es una **limitación** (algo que TRAZO no sabe o no pretende). Cuando algo es una idea para el futuro, se dice expresamente y no se describe como existente.

---

## Índice

1. [Qué es TRAZO](#1-qué-es-trazo)
2. [El problema del entrenamiento de fuerza](#2-el-problema-del-entrenamiento-de-fuerza)
3. [Cómo funciona](#3-cómo-funciona)
4. [Cómo elige los ejercicios](#4-cómo-elige-los-ejercicios)
5. [Cómo organiza el volumen](#5-cómo-organiza-el-volumen)
6. [Cómo se adapta](#6-cómo-se-adapta)
7. [El registro del entrenamiento](#7-el-registro-del-entrenamiento) · [Comunidad](#7-bis-comunidad)
8. [Fundamentos científicos](#8-fundamentos-científicos)
9. [Qué hace bien y qué no pretende hacer](#9-qué-hace-bien-y-qué-no-pretende-hacer)
10. [Filosofía del producto](#10-filosofía-del-producto)
11. [Glosario](#11-glosario)

---

## 1. Qué es TRAZO

### 1.1 En una frase

TRAZO es una aplicación de Android para entrenar fuerza con un plan hecho a medida, que se ajusta a lo que realmente haces y que sabe explicar —con honestidad— por qué te propone cada cosa.

### 1.2 A quién va dirigido

A personas adultas que entrenan, o quieren entrenar, con pesas y máquinas: desde quien empieza hasta quien lleva años. Funciona para tres objetivos: **ganar músculo (hipertrofia)**, **ganar fuerza** y **forma física general**. También sirve a quien entrena en casa con poco material.

### 1.3 En qué se diferencia de una planificación convencional

Un plan convencional (una hoja de cálculo, una rutina de revista, una plantilla) es **estático**: está escrito para «una persona media» y no cambia aunque tú sí. TRAZO se diferencia en cuatro cosas:

| Plan convencional | TRAZO |
|---|---|
| Igual para todos | Se genera a partir de tu objetivo, experiencia, días, tiempo, material y limitaciones |
| No se entera de lo que haces | Recoge cada serie que registras y reajusta las siguientes sesiones |
| Reparte el trabajo «a ojo» | Cuenta cuánto trabajo recibe cada músculo cada semana con un criterio explícito |
| No explica sus decisiones | Dice por qué eligió un ejercicio, qué pierdes al cambiarlo y qué ajustó y cuándo |

TRAZO no promete que el plan sea «el mejor posible para ti»: promete que está construido con criterios claros, que se pueden revisar y discutir.

### 1.4 Qué significa «Strength, engineered»

*Strength, engineered* se puede traducir como **«fuerza, diseñada con ingeniería»**. No quiere decir que haya fórmulas mágicas ni que se sustituya a la persona por una máquina. Significa que el entrenamiento se trata como algo que se **diseña**: con reglas escritas, decisiones justificadas, límites conocidos y resultados que se pueden comprobar. Lo opuesto a improvisar o a copiar.

### 1.5 Qué necesitas

Un móvil Android y una cuenta (correo y contraseña, o cuenta de Google). Los planes los genera un servidor propio de TRAZO: la aplicación recoge tus datos y muestra el plan, pero la inteligencia del plan está en el servidor. TRAZO es independiente de cualquier otra aplicación.

---

## 2. El problema del entrenamiento de fuerza

Entrenar fuerza bien es sencillo de describir y difícil de ejecutar. Los problemas habituales:

1. **Demasiado poco o demasiado.** Sin un criterio de cuánto trabajo necesita cada músculo, es fácil quedarse corto en unos y pasarse en otros. La ciencia indica que, en general, más trabajo semanal da más crecimiento pero con rendimientos cada vez menores, y que hay un punto donde más no añade y cuesta recuperación.
2. **Desequilibrios invisibles.** Un ejercicio de pecho también trabaja tríceps y hombro. Si no se cuenta eso, un día se trabaja un músculo sin saberlo y otro se descuida.
3. **Planes que no encajan con la vida.** Se te pasa un día, tienes 40 minutos en lugar de 75, no tienes un aparato. El plan perfecto en el papel se rompe.
4. **Progresar sin un plan de progresión.** ¿Cuándo subir peso? ¿Cuándo no? Sin regla, o se sube demasiado pronto o nunca.
5. **No saber por qué.** Muchas aplicaciones dicen «haz esto» y no explican por qué ese ejercicio, por qué ese número de series. Sin explicación no puedes juzgar si es razonable para ti.
6. **Datos que no significan lo que parecen.** Los «kilos totales levantados» parecen una medida de progreso, pero no son una medida de crecimiento muscular.

TRAZO intenta atacar estos problemas con un enfoque deliberadamente sobrio: pocas reglas, bien definidas y honestas sobre lo que saben y no saben.

---

## 3. Cómo funciona

### 3.1 El recorrido de una persona

```mermaid
flowchart LR
    A[Te registras] --> B[Cuentas tu objetivo,<br/>nivel, días, tiempo y material]
    B --> C[TRAZO genera tu plan]
    C --> D[Entrenas y registras<br/>peso, repeticiones, esfuerzo]
    D --> E[TRAZO ajusta<br/>las próximas sesiones]
    E --> D
    D --> F[Ves tu progreso]
```

1. **Registro y perfil.** Indicas tu objetivo (músculo, fuerza o forma general), tu experiencia (principiante, intermedio o avanzado), cuántos días puedes entrenar, cuánto tiempo tienes por sesión, qué material tienes (gimnasio completo, mancuernas en casa, etc.) y si tienes alguna limitación (rodilla, hombro, zona lumbar, muñeca, codo).
2. **Generación del plan.** El plan se crea **por bloques** de unas cuatro semanas. No se te da un plan de seis meses cerrado desde el primer día: sería inventar cosas que aún no se pueden saber. Cada bloque nuevo parte de lo que de verdad levantaste.
3. **El entrenamiento.** Abres la sesión del día, ves los ejercicios, las series, el rango de repeticiones, el esfuerzo objetivo, el descanso y una carga sugerida. Registras lo que haces.
4. **Ajuste.** Tras cada sesión registrada, TRAZO revisa lo que pasó y, si hay una razón clara y acotada, cambia las siguientes sesiones. Te informa de lo que cambió.
5. **Progreso.** Puedes ver tu diario de entrenamientos, tus mejores marcas, tu progresión en cada ejercicio y resúmenes por semana, mes y año.

La aplicación se organiza en cuatro apartados: **Plan**, **Progreso**, **Comunidad** y **Cuenta**. La lista de ejercicios se abre desde Plan y desde Cuenta. Durante el entrenamiento hay una calculadora de discos para los ejercicios con barra y, en los planes generados, una propuesta de cargas de calentamiento (es una ayuda de la aplicación, no una decisión del motor). Un *widget* de la pantalla de inicio muestra la próxima sesión.

### 3.2 Planes propios

Si prefieres hacer tú el plan, puedes **crear un plan manual**: eliges tú los ejercicios, series y repeticiones. Un plan manual es tuyo: TRAZO **nunca lo reescribe**; como mucho te da consejos de lectura. Crear y editar planes manuales es gratuito. También hay programas ya hechos para elegir.

### 3.3 Gratuito y Premium

Registrar entrenamientos, usar planes manuales, consultar tu progreso y participar en Comunidad no necesitan suscripción. Lo que necesita **Premium** es lo que consume el motor de TRAZO: generar planes a medida, la adaptación automática y las explicaciones de decisiones. La suscripción se gestiona mediante Google Play. Hay un periodo de prueba al registrarte. *El estado exacto de los precios y de los periodos de prueba lo fija el producto en cada momento y no se detalla aquí.*

### 3.4 Qué pasa si no tienes internet

Puedes entrenar y registrar sin conexión: la aplicación guarda tu sesión terminada y la envía cuando haya red, sin duplicarla ni perderla. El diario, el análisis, el perfil y Comunidad sí necesitan conexión.

### 3.5 Idiomas

La aplicación está traducida a 29 idiomas. Los textos que genera el servidor (por ejemplo, el motivo de un ajuste) también están traducidos a esos idiomas. La revisión por hablantes nativos de las traducciones está pendiente.

---

## 4. Cómo elige los ejercicios

### 4.1 Los criterios

Para cada sesión, TRAZO elige los ejercicios de un **catálogo revisado** (alrededor de 150 ejercicios activos, cada uno con su ficha completa). La elección sigue estas ideas:

- **Cubrir lo esencial.** Las sesiones se construyen alrededor de los grandes patrones de movimiento: empujar y tirar (en horizontal y en vertical), flexionar rodillas, bisagra de cadera, ejercicios de una pierna, y un trabajo de zona media.
- **Ejercicio principal y complementarios.** Cada sesión tiene uno o varios ejercicios **principales** (los grandes, que cargan más y a los que se les da más prioridad) y **complementarios** que rellenan lo que cada músculo aún necesita esa semana. Si buscas fuerza, la sesión se construye alrededor de un levantamiento principal.
- **Qué músculos y qué funciones.** Cada ejercicio declara qué músculos trabaja principalmente y cuáles de forma secundaria. Para ciertos músculos que no se dejan describir bien con un solo contador (por ejemplo, las tres partes del hombro), el catálogo también guarda **funciones**: qué parte concreta se trabaja. Las funciones sirven para comprobar la cobertura; **no son un segundo volumen** y no se suman.
- **Tu material y tus limitaciones.** Sólo se eligen ejercicios que puedas hacer con lo que tienes y que no choquen con las limitaciones que indicaste. Una limitación **no es un diagnóstico**: es una lista de zonas que prefieres proteger, y TRAZO evita los ejercicios que las cargan.
- **Que el plan sea el mismo si los datos son los mismos.** El proceso de elección no usa el azar sin control. Con el mismo perfil y la misma semilla, sale el mismo plan.
- **Equilibrio.** TRAZO prefiere un plan con tanto tirón como empuje y con isquiotibiales junto a cuádriceps. Es una preferencia de diseño, no una regla fisiológica con un umbral medido.

El tiempo que indicas es un **límite, no una meta**: una sesión que termina antes de lo previsto es correcta.

#### El orden, el ejercicio principal y quien empieza

*Cambio preparado y probado, todavía no activado en la aplicación. Afectará a los planes nuevos, no a los que ya tienes.*

- **Primero lo grande.** La sentadilla o el peso muerto irán antes que las zancadas. Los estudios indican que se gana más fuerza en lo que se hace primero, y no encuentran diferencias para ganar músculo. Poner delante el ejercicio a dos piernas, que admite más peso, es criterio nuestro.
- **En fuerza, el levantamiento de verdad.** El ejercicio principal será la sentadilla, el press de banca, el peso muerto o el press militar siempre que tu material lo permita, porque uno se hace más fuerte sobre todo en lo que practica. Quien es avanzado hará banca y sentadilla dos veces por semana; esto sirve para repartir el trabajo y practicar, no está demostrado que la frecuencia por sí sola dé más fuerza.
- **Quien empieza.** Sin una primera semana demasiado floja: al principio cuesta calcular cuántas repeticiones te quedan y lo habitual es quedarse corto.
- **Forma general también avanza.** Dentro de cada bloque el esfuerzo sube semana a semana y, si no eres principiante, la última semana añade alguna serie. Progresar poco a poco es un principio básico del entrenamiento; los escalones concretos son decisión nuestra.
- **Reparto automático.** Depende del número de días y solo se te ofrecen repartos que encajan con ellos. No cambia según si entrenas días seguidos: a igual cantidad de trabajo, los estudios no encuentran diferencias apreciables.
- **Ejercicios prioritarios.** Si buscas fuerza se te preguntan directamente. Si buscas ganar músculo, la pregunta queda plegada para quien además quiera subir sus marcas. Es una decisión de diseño.
- **Jalón en polea y dominadas.** En los planes generales TRAZO sigue prefiriendo el jalón: en muchas personas permite elegir mejor el peso, calentar y progresar. Es una elección de diseño.

### 4.2 Alternativas: equivalente, parecido o distinto

Puedes cambiar un ejercicio por otro. TRAZO te propone alternativas **sólo del catálogo revisado** y que encajen con tu objetivo, nivel y material. Cada alternativa se presenta con una etiqueta honesta:

| Etiqueta | Qué significa |
|---|---|
| **Equivalente** | Mantiene lo comparado: músculos, patrón de movimiento, capacidad de carga… |
| **Parecido** | Mantiene casi todo, con alguna diferencia que se te dice |
| **Parcial** | Mantiene algunas cosas y pierde otras |
| **Distinto** | Es otro ejercicio; cambia lo que se trabaja |

Para cada comparación se muestra qué se **mantiene**, qué se **pierde**, qué es **distinto** y qué TRAZO **no ha podido comparar**. Dos reglas importantes: una alternativa parcial nunca se presenta como equivalente, y lo que no se ha comparado nunca se anuncia como «conservado».

No se inventa una **nota global**: no existe «este cambio vale 87 sobre 100», porque ese número daría una precisión que no se tiene.

Al cambiar un ejercicio, TRAZO intenta conservar la carga con la que venías cuando tiene sentido, para que no empieces de cero.

---

## 5. Cómo organiza el volumen

### 5.1 Series y volumen

Una **serie** es un grupo de repeticiones seguidas sin descanso. El **volumen** que recibe un músculo en una semana es, simplificando, cuántas series «duras» le llegan en esos siete días. Un volumen razonable, repartido en varias sesiones, es una de las variables que más se asocian con el crecimiento muscular.

### 5.2 Un ejercicio trabaja más de un músculo

Un press de banca trabaja el pecho, pero también el tríceps y la parte delantera del hombro. Si sólo contaras el pecho, tendrías un cuadro incompleto. Pero si contaras como serie completa de tríceps cada press, te pasarías. TRAZO usa una regla simple de **contribución**:

| Contribución | Significa | Ejemplo |
|---|---|---|
| **1** | Músculo principal del ejercicio: cuenta como una serie | Pecho en el press de banca |
| **0,5** | Músculo secundario con trabajo real y con carga: cuenta como media serie | Tríceps en el press de banca |
| **0** | Participa, pero no se cuenta: estabiliza o interviene sin motivo para esperar crecimiento | Músculos que solo estabilizan, en cualquier ejercicio |

### 5.3 La serie equivalente

Sumando las contribuciones se obtiene la **serie equivalente**: la unidad en la que TRAZO cuenta el trabajo semanal de cada músculo. Si haces cuatro series de press de banca, el pecho recibe 4 series equivalentes y el tríceps, 2.

**Ejemplo.** En una semana haces 4 series de press de banca y 3 series de extensión de tríceps. Para el tríceps: 4 × 0,5 (secundario en el press) + 3 × 1 (principal en la extensión) = 5 series equivalentes. Para el pecho: 4 × 1 = 4 series equivalentes.

Con esa cuenta, TRAZO fija un **objetivo de series equivalentes por músculo y por semana** que depende de tu objetivo y de tu experiencia, y reparte el trabajo en varias sesiones sin cargar demasiado un músculo en un solo día. Hay también **techos**: ningún músculo recibe más de unas 20 series equivalentes por semana si no lo pides, y no más de 12 en una sola sesión.

### 5.4 Lo que NO significan esos números

Esto es importante y se repite a propósito:

- **Los coeficientes (1, 0,5, 0) son una convención de cuenta.** Son una decisión fundamentada en estudios y en razonamiento sobre cómo se mueven las articulaciones, para poder sumar y comparar. **No** son porcentajes de crecimiento. **No** miden cuánto se activa un músculo. **No** miden tu respuesta individual: dos personas distintas pueden crecer de forma distinta con las mismas series.
- Contar una serie indirecta como media está respaldado como **criterio general** (un análisis de 67 estudios comparó contarlas 1, 0,5 o 0 y la opción de 0,5 fue la que mejor encajó). **No** hay un estudio que diga que el tríceps recibe «exactamente la mitad» en un ejercicio concreto.
- Cuando TRAZO no sabe cuánto contribuye un músculo a un ejercicio, **no lo cuenta como cero** ni inventa un número: lo marca como «participa, sin magnitud estimada» o «participación desconocida» y no lo suma.
- Volumen **no** es lo mismo que **estímulo**. El estímulo real depende también de lo cerca del fallo que llegues, del rango de movimiento, de la técnica y de ti. TRAZO cuenta series, no mide estímulo.

---

## 6. Cómo se adapta

### 6.1 Principio: sólo ajustes reales y con motivo

TRAZO ajusta tus siguientes sesiones **sólo** cuando lo que registraste lo justifica con una regla concreta. No inventa ajustes para parecer inteligente. Y, además, un plan que tú hiciste a mano no se toca.

### 6.2 Qué ajusta, con ejemplos

| Lo que ocurre | Lo que hace TRAZO |
|---|---|
| Haces las repeticiones dentro del rango | Mantiene la carga y te sugiere una repetición más por serie |
| Llegas al máximo del rango dos veces con el mismo peso | Sugiere subir la carga (si no conoce una carga mayor disponible, lo dice sin inventar un número) |
| No llegas a las repeticiones mínimas dos veces con el mismo peso | Sugiere bajar la carga |
| Indicas dolor | Detiene la progresión de ese ejercicio y te avisa. **El dolor nunca se «resuelve» automáticamente**: es una decisión tuya o de un profesional |
| Varias sesiones seguidas terminas al límite en un ejercicio | Quita una serie de ese ejercicio durante las siguientes sesiones, y la devuelve después de tres sesiones limpias |
| Indicas mala recuperación en dos de las tres últimas sesiones | Te pide una repetición más «en reserva» (llegar un poco menos al límite) durante unas sesiones |
| Haces menos del 80 % de lo previsto | Pausa la subida de cargas una semana |
| Tres sesiones seguidas muy duras | Propone una semana de descarga: la mitad de series y más reserva |
| Entrenas de forma persistente menos días de los previstos | Te **propone** reorganizar tus días (tú aceptas o no; nada cambia sin tu respuesta) |

Todas estas cifras (80 %, tres sesiones…) son **criterios de producto** de TRAZO: reglas prudentes con un número, no umbrales médicos ni fisiológicos medidos.

**Cuando vuelves tras un parón.** Los primeros entrenos después de tres semanas sin entrenar (o los dos primeros, tras seis) suelen salir peor de lo que de verdad puedes. TRAZO escucha lo que le dices en ellos para ajustar las sesiones siguientes (si te cuesta demasiado, afloja), pero no los toma como tu nivel: no sirven para subir series ni para decidir que te has estancado, y en cuanto vuelves a entrenar con normalidad dejan de contar para tus cargas. Siguen apareciendo en tu historial, y el dolor se tiene siempre en cuenta. Que el rendimiento baja tras un descanso largo es algo conocido; cuántos días y cuántos entrenos se apartan es un criterio de producto.

Hay también aprendizaje con el paso de los bloques: si en el último bloque tu rendimiento bajó con señales de fatiga, TRAZO puede **reducir** una serie por músculo en el siguiente. Si no hay suficientes semanas fiables, se abstiene y deja el objetivo como estaba.

### 6.3 Lo que no es un ajuste

Una sesión que te saltas por agenda (no tuviste tiempo, no tenías el material) **no cuenta** como mala recuperación ni como fatiga: no se interpreta como una señal de tu cuerpo.

### 6.4 Cómo se explican los ajustes

- En la pantalla de ajustes ves **qué cambió** (una línea con las cifras) y **por qué** (el motivo del motor).
- Para la **elección de un ejercicio**, las explicaciones de Premium muestran con qué criterios se eligió, qué necesidad semanal cubría, qué alternativas había y qué se perdió si se cambió. Sólo se explica lo que **quedó registrado** cuando se tomó la decisión; si algo no se registró, TRAZO lo dice («no registrado») en vez de inventar una justificación.
- TRAZO **nunca** atribuye a la máquina una decisión que tomaste tú.

### 6.5 Qué no puede hacer el ajuste

TRAZO **no detecta** tu fatiga, tu recuperación fisiológica ni cómo te adaptas, más allá de lo que **tú le cuentas** (esfuerzo, recuperación que anotas, dolor, series que no pudiste hacer) y de lo que registras. No lleva sensores, no mide tu pulso, tu sueño ni tu estado hormonal. Sus reglas reaccionan a señales declaradas; **no demuestran** que el ajuste mejore tus resultados.

---

## 7. El registro del entrenamiento

### 7.1 Qué se registra

Por cada serie: ejercicio, peso, repeticiones, esfuerzo (cuántas repeticiones te quedaban «en el depósito») y si la completaste. Por cada sesión: cómo te recuperaste, el esfuerzo percibido y si hubo dolor.

### 7.2 La regla de «por lado»

Muchos ejercicios se hacen con un brazo o una pierna cada vez (remo a una mano, zancadas). Surge la duda: si hago 10 repeticiones con cada brazo, ¿escribo 10 o 20? En TRAZO:

- **En ejercicios de un lado cada vez, anota las repeticiones por lado.** Diez con cada brazo se escribe 10.
- **En ejercicios con los dos lados a la vez, anota las repeticiones normales.**
- El peso de una **mancuerna** es el peso de **una** mancuerna, no la suma de las dos.

TRAZO marca cada registro con la regla bajo la que se hizo. Así, aunque más adelante cambiaran las reglas, **los registros antiguos nunca se reinterpretan**: lo que se anotó antes de que existiera esta regla no se multiplica ni se corrige, porque no hay forma de saber qué quiso decir quien lo anotó.

### 7.3 Qué te muestra

Progreso tiene cuatro partes: **Resumen**, **Diario** (un calendario; cada entrenamiento se ve junto a la vez anterior de cada ejercicio), **Análisis** (un periodo comparado con el anterior equivalente) y **Perfil** (totales e hitos). Los hitos cuentan lo que se acumula: descansar nunca te quita ninguno. Puedes crear una **tarjeta para compartir**: tú eliges qué aparece y no se envía nada hasta que eliges una aplicación. Ver todo esto es gratuito.

**Traer tu historial.** Si vienes de **Strong** o **Hevy**, puedes importar desde Cuenta el archivo CSV que exportan esas aplicaciones. Antes de guardar ves cuántos entrenos hay y revisas los ejercicios que TRAZO no reconoce con seguridad. Lo importado aparece en tu Diario y en Progreso, pero **no cambia tu plan**: TRAZO sólo ajusta a partir de lo que entrenas con él. Puedes borrar todo lo importado cuando quieras. Es gratuito.

**Notas, historial y músculos.** En la ficha de cada ejercicio ves tu propio historial. Puedes dejar una nota corta por ejercicio (la altura del banco, el agarre) que volverá a aparecer la próxima vez; es solo tuya y TRAZO no la usa para tu plan, así que conviene no escribir en ella datos de salud. En el Diario, cada entreno dice cuántas series recibió cada músculo, contadas igual que en el volumen semanal.

- **El progreso por ejercicio**: tu mejor serie, tu 1RM estimado y los kilos totales de cada sesión.
- En los ejercicios **asistidos** (por ejemplo, dominadas con máquina de ayuda) el peso que anotas es la ayuda, así que más no es mejor: TRAZO no los marca como récord ni estima un máximo. El total de kilos todavía suma esa ayuda.
- **El 1RM estimado** es una **estimación** (con la fórmula de Epley) de cuánto levantarías una sola vez. Sólo se calcula con series de hasta 12 repeticiones. Es una orientación, no una medición.
- **Los kilos totales** (tonelaje) suman peso × repeticiones. Para ejercicios de un lado con mancuernas, TRAZO los calcula teniendo en cuenta los dos lados y las mancuernas, pero sólo cuando el registro lo permite sin ambigüedad. En los casos en los que no se puede calcular con seguridad (un registro antiguo, un ejercicio sin clasificar, el peso corporal), TRAZO no calcula un número en lugar de inventarlo.

### 7.4 Volumen realizado y volumen estimado

Hay dos cosas distintas que conviene no confundir:

| | Qué es | ¿Existe hoy? |
|---|---|---|
| **Volumen planificado** | Las series que TRAZO propone en tu plan | Sí |
| **Series realizadas por ejercicio** | Comparación entre lo que se proponía y lo que registraste: series previstas, hechas, que faltaron y extra, por ejercicio y por sesión | **Sí, versión inicial** en el servidor. La aplicación todavía no tiene una pantalla dedicada a esta comparación |
| **Volumen realizado por músculo** | Series equivalentes que de verdad recibió cada músculo | **No está disponible todavía** para la persona usuaria: el cálculo existe internamente pero no se muestra |
| **Volumen hipertrófico estimado** | Lo que el modelo supone que esas series aportan al crecimiento | Es una **estimación del modelo**, nunca una medición |

Los **kilos totales** no son estímulo de crecimiento: son trabajo mecánico externo.

---

## 7 bis. Comunidad

Comunidad sirve para mantener la constancia en compañía, en **grupos pequeños y privados** (hasta 8 personas, y hasta 3 grupos por cuenta).

- Se entra sólo con una **invitación** que sirve una vez y caduca a los 7 días. No se puede buscar grupos ni personas.
- En cada grupo eliges el nombre que ven los demás; no se muestran tu nombre de cuenta ni tu correo.
- **Compartir es voluntario** y se decide en cada grupo. Si lo activas, el grupo ve qué días registraste un entrenamiento y tus hitos, sólo desde ese momento. Si además activas «Mostrar también qué he entrenado» (aparte y apagado por defecto; *disponible desde el 30-12; sin probar todavía en un móvil*), ve los músculos y los ejercicios de cada día. **Nunca** ve pesos, repeticiones, series, notas, dolor, lesiones ni datos de salud. Si lo desactivas, tu actividad desaparece del grupo.
- Puedes dar un **ánimo** a otra persona y el grupo puede ponerse un **reto mensual** conjunto. No hay clasificación, comentarios ni mensajes.
- Puedes salir cuando quieras, bloquear a alguien y denunciar. La edad mínima es de 16 años, que se declara y no se comprueba.

Comunidad está activa desde el 29 de diciembre de 2026 y todavía no se ha probado con dos teléfonos reales.

---

## 8. Fundamentos científicos

### 8.1 En qué se apoya TRAZO

TRAZO se apoya en tres tipos de fundamento, y no los mezcla:

1. **Evidencia de estudios.** Metaanálisis y ensayos sobre cuántas series semanales dan más crecimiento, sobre cercanía al fallo, rangos de repeticiones y tiempo bajo tensión.
2. **Razonamiento biomecánico.** Cómo se mueven las articulaciones y qué músculos hacen el trabajo en cada ejercicio.
3. **Decisiones de producto.** Reglas prudentes que ningún estudio fija con un número, como el 80 % o las tres sesiones seguidas. Estas **se declaran como decisiones de producto**, no como ciencia.

Hay un expediente científico interno que reúne 28 referencias verificadas, con qué dice cada una, de qué tipo de estudio es y qué limitaciones tiene.

### 8.2 Lo que dice la ciencia, de forma sencilla

- Más series semanales por músculo se asocian con más hipertrofia, con **rendimientos decrecientes**; el efecto no es igual para todos los músculos ni todas las personas. (Schoenfeld, Ogborn y Krieger, 2017; Pelland y colaboradores, 2026.)
- En personas entrenadas, subir mucho el volumen no siempre añade más. (Baz-Valle y colaboradores, 2022; Heaselgrave y colaboradores, 2019.)
- Contar las series indirectas como la mitad es el esquema que mejor encajó en un análisis de 67 estudios. (Pelland y colaboradores.)
- Algunas relaciones concretas tienen estudios directos pero pequeños: por ejemplo, la sentadilla desarrolla el cuádriceps y los aductores, y no los isquiotibiales (Kubo, 2019; Plotkin, 2023); en un estudio pequeño, el curl de bíceps hizo crecer más los flexores del codo que el remo (Mannarino, 2021); un curl femoral sentado hace crecer más los isquiotibiales que uno tumbado (Maeo, 2021).
- En fuerza importa el orden y la especificidad: se mejora más en lo que se hace primero y en lo que se practica con cargas altas. (Nunes y colaboradores, 2021; Schoenfeld y colaboradores, 2017.)
- Entrenar un levantamiento más veces por semana ayuda sobre todo porque permite hacer más trabajo. (Grgic y colaboradores, 2018.)
- Para ganar músculo conviene acercarse al fallo; para la fuerza importa menos. Calcular cuánto te queda es difícil y suele mejorar con la experiencia. (Robinson y colaboradores, 2024; Steele y colaboradores, 2017.)
- La señal eléctrica del músculo (EMG) **no** es una buena medida para comparar ejercicios entre sí ni para predecir crecimiento. (Vigotsky y colaboradores, 2018.)

### 8.3 Los límites de esa evidencia

- La mayoría de estudios son pequeños, de pocas semanas y con hombres jóvenes. Hay poca evidencia para mujeres, personas mayores o con limitaciones.
- Para muchos músculos y ejercicios no hay estudios directos; el coeficiente es una convención razonable, no un dato medido.
- Las relaciones **más débiles** de TRAZO son, por ejemplo, el peso muerto sobre isquiotibiales (no hay estudio directo) y los aductores en las sentadillas a una pierna.
- Cosas que influyen y que el contador de series **no** recoge: lo cerca del fallo, la longitud a la que se trabaja el músculo, el rango de movimiento, la técnica, tu anatomía, tu genética.

### 8.4 Cómo se decide cambiar algo científico en TRAZO

Cualquier cambio en las reglas científicas (un coeficiente, una prioridad, un ejercicio nuevo) necesita **justificación por evidencia, necesidad de entrenamiento y consecuencias conocidas**. Se prepara como una versión nueva, se compara con la anterior sin afectar a nadie, se revisa, y sólo entonces se decide aparte si se activa. La configuración que está en uso está protegida frente a cambios accidentales y cada versión se identifica con una huella que permite comprobar que lo que corre es exactamente lo que se revisó.

---

## 9. Qué hace bien y qué no pretende hacer

### 9.1 Lo que hace bien

- Genera planes razonables, coherentes y repetibles a partir de tu perfil.
- Reparte el trabajo semanal por músculo con una cuenta explícita.
- Registra con cuidado lo que haces y no reinterpreta nunca tu histórico.
- Te deja ver tu historia y compartir, si quieres, sólo tu constancia.
- Ajusta con reglas simples, acotadas y registradas, y no toca lo que has hecho tú.
- Explica con datos lo que decidió y declara lo que no sabe.
- Funciona sin conexión y protege tus datos (puedes exportarlos y borrar tu cuenta cuando quieras).

### 9.2 Lo que no pretende

| TRAZO **no** | Por qué importa |
|---|---|
| **Mide el crecimiento muscular** | No hay forma de saberlo con series y kilos; para eso hace falta otra tecnología |
| **Conoce tu recuperación fisiológica** | Sólo lo que tú anotas; no tiene sensores |
| **Garantiza resultados** | Los resultados dependen de ti: constancia, alimentación, sueño, genética |
| **Sustituye a un profesional** | Ante dolor, lesiones, enfermedad, embarazo o cualquier condición médica, consulta con un profesional sanitario o con un entrenador cualificado |
| **Se adapta a todo** | Si un ajuste no cabe en sus reglas, no lo hace |
| **Ofrece un número mágico** | No hay «nota» global de ejercicios ni de planes |

### 9.3 Qué está pendiente

Para que no quede ninguna duda, esto **no existe todavía**: pantalla de volumen realizado por músculo; una pantalla en la aplicación para las decisiones de volumen por músculo; explicaciones de ajustes con la misma estructura que las de selección y traducidas a todos los idiomas; una etiqueta de confianza por cada contribución; la validación de las funciones más recientes en un teléfono físico. Las nuevas incorporaciones al catálogo se hacen con un procedimiento controlado y cada una requiere una decisión explícita antes de activarse.

---

## 10. Filosofía del producto

El principio que guía TRAZO se resume así: **«Ciencia rigurosa, entrenamiento excelente y software tan sencillo como sea posible».**

- **Rigor.** Cada regla tiene una razón y la razón está escrita. Se distingue entre lo que dice un estudio, lo que es razonamiento y lo que es una decisión de diseño.
- **Coherencia.** Lo que ves en la aplicación es lo que el servidor decidió, con las mismas cuentas en todas partes.
- **Explicabilidad.** Si TRAZO cambia algo, debe poder decir qué, cuándo y por qué; y si no lo sabe, lo dice.
- **Sencillez.** No se añade una regla, una pantalla ni una cifra si no resuelve un problema real. Una regla sencilla y honesta es mejor que una sofisticada que aparenta saber más de lo que sabe.
- **Transparencia sobre la incertidumbre.** Un coeficiente es una convención; una estimación es una estimación; un límite es un límite. TRAZO prefiere admitir que no sabe algo a rellenarlo con un número.
- **Respeto a tu historia.** Lo que has hecho no se reescribe.

---

## 11. Glosario

| Término | Significado |
|---|---|
| **Serie** | Grupo de repeticiones seguidas sin descanso |
| **Repetición** | Un movimiento completo del ejercicio |
| **RIR (repeticiones en reserva)** | Cuántas repeticiones más podrías haber hecho al terminar una serie. RIR 2 significa que te quedaban dos |
| **1RM** | El peso máximo que levantarías una sola vez. En TRAZO es una estimación, no una prueba |
| **Hipertrofia** | Aumento del tamaño del músculo |
| **Volumen** | Cantidad de trabajo, normalmente medida en series por músculo y semana |
| **Serie equivalente** | Unidad de cuenta de TRAZO: una serie que cuenta entera para un músculo es 1; una que cuenta la mitad, 0,5 |
| **Contribución** | Cuánto cuenta una serie de un ejercicio para un músculo concreto (1, 0,5 o 0) |
| **Convención de cuenta** | Regla acordada para poder sumar y comparar; no es una medida física |
| **Músculo principal / secundario** | El que hace la mayor parte del trabajo / el que ayuda con trabajo real |
| **Tonelaje (kilos totales)** | Peso × repeticiones sumado; no es estímulo de crecimiento |
| **Progresión de carga** | Subir poco a poco el peso o las repeticiones |
| **Doble progresión** | Primero subes repeticiones dentro de un rango; al llegar al máximo, subes el peso |
| **Descarga** | Una semana más ligera para recuperarte |
| **Bloque (mesociclo)** | Unas cuatro semanas de entrenamiento planificadas juntas |
| **Plan manual** | Plan que haces tú; TRAZO no lo reescribe |
| **Alternativa** | Ejercicio con el que puedes sustituir otro |
| **Catálogo** | Lista de ejercicios con ficha revisada que TRAZO puede proponer |
| **Unilateral** | Ejercicio que se hace con un lado cada vez |
| **Hash (huella)** | Código que identifica un contenido: si algo cambia, la huella cambia. Sirve para comprobar que una configuración es exactamente la revisada |
| **Premium** | Suscripción que desbloquea los planes generados, la adaptación automática y las explicaciones |
