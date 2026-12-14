# Personalizar un plan generado (P2)

Estado: servidor y edición de sesión en la app implementados (sin probar en un dispositivo). La precedencia es la recomendación R6 del roadmap, **adoptada sin
aprobación expresa** (D6): conviene que el titular la confirme.

**Precedencia:** seguridad (dolor, limitaciones, ejercicios excluidos) > decisión del usuario > adaptación automática >
propuesta del motor.

## API

| Operación | Efecto |
|---|---|
| `PUT /api/v1/plans/current/sessions/{id}/exercises` | Reescribe una sesión pendiente de un plan generado: quitar, añadir, sustituir, reordenar, series, repeticiones, RIR, descanso, técnica y superseries. Mismo formato y validación que una rutina manual. `scope`: `session` (por defecto) o `plan` |
| `PUT /api/v1/plans/current/session-minutes` | Cambia el tiempo por sesión (35-180); con `applyToPendingWeeks`, también en las semanas escritas sin empezar |
| `POST /api/v1/plans/current/session-minutes/preview` | Qué cambiaría en las semanas sin empezar; no guarda nada |
| `POST /api/v1/plans/current/training-days/preview` | Qué cambiaría con otros días y reparto. No guarda nada |
| `PUT /api/v1/plans/current/training-days` | Cambia los días (2-6) y el reparto desde la semana siguiente |
| `DELETE /api/v1/plans/current/adjustments` | Olvida los cambios duraderos. Las sesiones ya escritas no cambian |

- Premium, como el resto del plan generado; los permisos no cambian. Los planes manuales usan su editor.
- Un ejercicio nuevo tiene que ser compatible con el perfil. Con técnicas o superseries hace falta `techniques-1`.
- La vista de sesión indica `customised` cuando tiene valores fijados por el usuario.

## Cambiar los días y el reparto

- Solo planes generados con calendario, que no vengan de un programa y no hayan terminado (`canChangeTrainingDays` en el plan).
- Cuerpo: `{ "days": ["Monday", "Thursday"], "split": "FullBody" }`. Sin `split` se mantiene el actual si admite esos días; si no,
  el recomendado. `Automatic` con 5 días es `Hybrid` y con 6 `PushPullLegs`, como al crear un plan.
- Se aplica desde la semana siguiente del plan (las semanas empiezan el día en que empezó el plan), o desde la primera si aún
  no ha empezado. Una semana con algo registrado u omitido, y las anteriores, no se tocan.
- Las sesiones pendientes de esas semanas se **generan de nuevo** dentro de la misma estructura de bloques. Con ello se pierden
  los autoajustes y los cambios puntuales que tuvieran; la vista previa dice cuántas son. Los cambios duraderos se vuelven a
  aplicar a las sesiones con el mismo título y la vista previa nombra los que se quedan sin sitio.
- La traza original del bloque es inmutable: cada regeneración añade su traza a `RegenerationsJson`.
- Se anota en `plan_adaptations` (`training_days`, origen `user`) y como propuesta de frecuencia aceptada (`user`): las
  pendientes se retiran, el ritmo se vuelve a medir contra los días nuevos y no se ofrece "volver" a los anteriores.
- Duración por sesión, prioridades, limitaciones y equipo se mantienen. Si no se puede generar, no cambia nada.
- Un registro hecho sin conexión sobre una sesión sustituida se rechaza (la sesión ya no existe).

## Qué se guarda

- La sesión se edita sobre su JSON: cargas objetivo y marcas de otras operaciones se conservan. `OriginalPrescriptionJson`
  sigue siendo la propuesta del motor y cada cambio queda en `plan_adaptations` con origen `user`.
- Solo se fija **lo que el usuario cambió**; cada ejercicio anota esos campos en `userFixed`.
- Con `scope: plan`, las decisiones se guardan por plan y título de sesión (`plan_session_adjustments`) y se aplican a las
  repeticiones pendientes y a cada bloque nuevo.

## Duración por sesión

El tiempo nuevo vale para todos los bloques que se generen después. Con `applyToPendingWeeks` llega además a las semanas ya
escritas que no han empezado. Sin ese campo (apps anteriores) no se toca ninguna sesión escrita.

**Semana empezada**: en un plan con calendario, la semana en curso y las anteriores; en cualquier plan, toda semana con una
sesión registrada u omitida, o con una sesión que la app declare en marcha (`startedSessionIds`: entreno abierto o registro
sin enviar), y las anteriores a ella. Se actualiza desde la semana siguiente a la última empezada.

- Cada sesión pendiente se **reescribe en su sitio**: mismo identificador, fecha, título y orden. No se crean ni se borran
  sesiones, así que un registro hecho sin conexión sigue valiendo. Todo se guarda a la vez o no se guarda nada.
- Cada bloque se vuelve a generar con las entradas que quedaron en su traza (ejercicios del bloque anterior, rotación y lo
  aprendido): lo que cambia es lo que exige el tiempo. No se toman decisiones de aprendizaje nuevas.
- Se quedan como están: las sesiones editadas a mano (salvo cambios guardados para las repeticiones, que se vuelven a
  aplicar), las aligeradas por dolor, fatiga o un parón, y aquellas a las que se quitó un ejercicio después de generarlas.
- Se conservan la carga propuesta de cada ejercicio que sigue y las reducciones de series o de esfuerzo hechas después.
- La prescripción original de cada sesión no cambia; el antes y el después quedan en el registro `session_duration`.
- Los planes manuales no se modifican nunca.
- En un bloque de un motor anterior a los roles se usan sus reglas; si con ellas no se respeta el tiempo, las actuales.

## Bloques nuevos

- Un ejercicio quitado no vuelve a esa sesión (salvo que la dejara vacía).
- Un ejercicio añadido o elegido ocupa el sitio de uno que haga su trabajo (mismo patrón y músculo principal) si el bloque
  eligió otro; si no lo hay, se añade. Una dosis fijada en un ejercicio que el bloque cambió lo recupera solo si puede
  sustituir a otro equivalente.
- En descargas y preparación se respeta qué ejercicios y en qué orden, **no** series, RIR, técnicas ni superseries.
- Una limitación o exclusión posterior gana: ese ejercicio no se recupera.
- Si cambian los días o el reparto y la sesión deja de existir con ese título, sus decisiones no se aplican.

## Adaptación automática

No cambia los valores fijados al reducir o devolver series, subir la reserva o con el feedback muscular; lo avisa con «Se han
respetado los valores que fijaste tú». Sí se aplican con **dolor pendiente** en el ejercicio, en las **descargas** y en la
vuelta tras una ausencia, que son protecciones.

## Pendiente

- En la app falta cambiar el tiempo por sesión.
- El aprendizaje longitudinal aún no distingue las dosis fijadas por el usuario de las del motor (solo puede bajar volumen).
- No se puede editar una sesión ya registrada ni crear sesiones nuevas.
