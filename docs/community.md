# TRAZO Comunidad (v1)

Estado: implementado, **desactivado por defecto** (`Community:Enabled`). Antes de activarlo faltan los textos legales (sección 12).
Sustituye en varios puntos al diseño previo de [community-groups-design.md](community-groups-design.md) (sección 13).

## 1. Explicado sin tecnicismos

Comunidad permite formar un grupo pequeño y privado para mantener la constancia en compañía.

- Se entra solo con un enlace de invitación que sirve **una vez** y caduca a los **7 días**. No hay búsqueda de grupos ni de personas.
- En cada grupo eliges el nombre que verán los demás. No se muestran tu nombre de cuenta ni tu correo.
- Compartir es voluntario y se decide por grupo. Si lo activas, el grupo ve **qué días registraste un entrenamiento** y tus hitos
  (10, 25, 50, 100 y 200 días), solo desde ese momento.
- Con un permiso aparte («Mostrar también qué he entrenado», apagado por defecto y solo sobre el anterior) se ven los **músculos y los nombres de los ejercicios** de cada día, desde que se activa. Al apagarlo desaparecen también de lo ya mostrado.
- **Nunca** se ven pesos, repeticiones, series, notas, dolor, lesiones, datos corporales o de salud, programas ni duraciones.
- Si lo desactivas, tu actividad desaparece del grupo en el acto y se borran los ánimos que recibiste. Volver a activarlo no recupera lo anterior.
- Puedes dar un «ánimo» a la actividad de otra persona (uno por actividad, y retirarlo). No hay comentarios ni mensajes.
- Cada mes el grupo puede ponerse un reto conjunto. Suma el grupo; no hay clasificación y descansar no resta.
- Puedes salir cuando quieras, bloquear a alguien y denunciar un grupo o a una persona.

## 2. Arquitectura

| Capa | Dónde |
|---|---|
| Entidades | `src/Trazo.Domain/Community/` |
| Reglas y casos de uso | `src/Trazo.Infrastructure/Community/` (`CommunityRules`, `CommunityService`, `CommunityEraser`, `CommunitySettings`) |
| API de la app | `src/Trazo.Api/Endpoints/CommunityEndpoints.cs`, `CommunityNotifier.cs` |
| Moderación | `AdminCommunityEndpoints.cs` y la sección «Comunidad» del panel |
| Página del enlace | `GET /invite/group/{código}` (`ReferralEndpoints.cs`), sin consultar la base de datos |
| Android | `data/community/` y `ui/community/` |

La actividad compartida **no se almacena**: se calcula al leer a partir de `workout_logs`. Un entrenamiento cuenta si tiene al menos una
serie completada, no está marcado como no realizado, no es futuro y se hizo después de activar el compartir. El cliente nunca calcula
resultados. No hay dependencias ni servicios nuevos y el motor de entrenamiento no cambia.

## 3. Modelo de datos

Migración `20261229180000_CommunityV1`, solo aditiva (9 tablas `community_*`), y `20261230100000_CommunityWorkoutDetail` (columna nula `SharingDetailSince`).

| Tabla | Contenido | Restricciones principales |
|---|---|---|
| `community_profiles` | normas aceptadas, avisos, suspensión | una por cuenta |
| `community_groups` | nombre y descripción | |
| `community_memberships` | alias, rol, `SharingSince`, `SharingDetailSince`, silencio | única por grupo y cuenta |
| `community_invites` | hash SHA-256 del código, caducidad, uso, revocación | hash único |
| `community_bans` | expulsados | única por grupo y cuenta |
| `community_kudos` | un ánimo | única por emisor y actividad |
| `community_blocks` | bloqueos | única por par de cuentas |
| `community_reports` | denuncias | sin clave ajena al grupo, para sobrevivirle |
| `community_challenges` | reto del mes y resultado | única por grupo, mes y tipo |

## 4. API (`/api/v1/community`, con sesión)

| Ruta | Quién |
|---|---|
| `GET ""`, `POST /accept`, `GET/PUT /settings` | la cuenta |
| `POST /groups` | cuenta con normas aceptadas |
| `GET /groups/{g}`, `GET /groups/{g}/activity`, `PUT/DELETE /groups/{g}/activity/{a}/kudos` | miembro |
| `PUT/DELETE /groups/{g}/me` (alias, compartir, `detail`, silenciar, salir) | miembro |
| `POST /groups/{g}/members/{m}/block`, `DELETE /blocks/{b}`, `POST /groups/{g}/reports` | miembro / la cuenta |
| `PUT/DELETE /groups/{g}`, `DELETE /groups/{g}/members/{m}`, `POST /groups/{g}/members/{m}/admin` | administrador del grupo |
| `GET/POST/DELETE /groups/{g}/invites` | administrador del grupo |
| `POST /invites/preview`, `/invites/accept`, `/invites/decline` | cuenta con el código |
| `GET /groups/{g}/challenges/{c}` | miembro |
| `POST/DELETE /groups/{g}/challenges` | administrador del grupo |

Panel (`/api/v1/admin/community`): `GET /settings` y `GET /reports`, `POST /reports/{id}/resolve` (personal); `PUT /settings` (superadministrador).

Límites de frecuencia: 120 peticiones por minuto; 15 por minuto en las rutas que reciben un código.

## 5. Autorización y privacidad

- Toda operación parte de la pertenencia del solicitante, comprobada en el servidor. Un grupo ajeno responde igual que uno inexistente.
- Antes de aceptar una invitación solo se ve el nombre del grupo y cuántas personas tiene.
- Código de 10 caracteres aleatorios; se guarda solo su hash. Inexistente, caducado, usado, revocado, rechazado, expulsado o bloqueado
  responden igual (`community_invite_invalid`). Única excepción: quien entró con ese código y sigue en el grupo recibe
  `community_already_member`.
- El código se consume con una actualización condicional dentro de una transacción con bloqueo: dos personas no entran con el mismo.
- Los ánimos solo se aceptan sobre actividad que el solicitante puede ver; el identificador recibido no se da por bueno.
- El consentimiento social es independiente del de analítica y del de salud.
- Un bloqueo oculta la actividad en ambos sentidos, borra los ánimos cruzados e impide entrar en grupos de la otra persona.
- Nombres: sin caracteres de control, enlaces ni correos.
- Las notificaciones pasan por los servidores de Google: llevan solo su tipo, sin nombres, grupo ni datos de entrenamiento.

## 6. Ciclo de vida

**Grupo.** Lo crea una persona, que queda como administradora. De 2 a 8 miembros (configurable, 2–20), 3 grupos por cuenta (1–10) y
3 creaciones al día. Hay un administrador; puede traspasar el cargo. Si sale, pasa al miembro más antiguo. Sin miembros, se borra.
Eliminar el grupo borra invitaciones, ánimos, retos y expulsiones.

**Invitación.** Activa → usada, revocada, rechazada o caducada. Máximo 10 activas y 20 al día por grupo. Al salir, las que creaste y no
se usaron se borran. Quien es expulsado (por el administrador o por moderación) no puede volver con otra invitación.

## 7. Actividad y ánimos

Tipos: entrenamiento registrado, hito, incorporación y reto conseguido. Se muestran los últimos 30 días, paginados
(`/activity`). El historial completo se lee mes a mes (`/history?month=aaaa-mm`), con lo que cada miembro ha compartido desde que activó el
interruptor y los mismos filtros; los ánimos solo se pueden dar sobre los últimos 30 días.
La actividad de entrenamiento puede llevar `workout` (códigos de músculo principales y secundarios y nombres de ejercicio en el idioma de quien mira), calculado al leer: ejercicios con alguna serie completada, varios entrenos del día en una tarjeta, sin ejercicios que ya no estén en el catálogo. No tiene campos para cifras. El título de la sesión no se envía (en un plan manual es texto libre). Se puede ver quién dio ánimos. Aviso de ánimos: como máximo uno cada 12 horas.

## Retos globales

Los publica el superadministrador desde la consola (Comunidad) para todas las cuentas que hayan aceptado las normas; no hace falta pertenecer a un grupo.

- **Contenido:** nombre y descripción en español e inglés (quien use otro idioma ve el inglés), una insignia (motivo y color de un catálogo que dibuja la app; no se suben imágenes), fechas (hasta un año) y de uno a tres objetivos (bronce, plata, oro).
- **Qué se mide:** días de entrenamiento, semanas activas (con N días de entreno), días de cardio, minutos de cardio o kilómetros de cardio. Un día cuenta una vez; de cardio suma como máximo 120 minutos o 100 km al día. No hay retos de kilos levantados.
- **Participación:** voluntaria, sin clasificación y sin que nadie más vea el progreso. Cuentan los registros del periodo, aunque se apunte más tarde; los registrados más de 3 días después de terminar no cuentan.
- **Insignias:** se guardan al alcanzar un nivel y no se pierden al dejar el reto ni al terminar. Se borran al eliminar la cuenta y salen en la exportación de datos.
- **Cambios:** con personas apuntadas solo se pueden cambiar los textos y la insignia; un reto con insignias conseguidas no se puede borrar.
- **Rutas:** `GET /global`, `POST`/`DELETE /global/{c}/me`; administración en `/api/v1/admin/community/challenges`.
- Sin avisos push al publicar ni al conseguirlo.

## 8. Retos mensuales

| Tipo | Objetivo | Medida contra el acaparamiento |
|---|---|---|
| Días en equipo | 6, 8, 10 o 12 días por miembro, sumados | cada persona suma como máximo 16 |
| Semanas constantes | N personas entrenan en 3 semanas distintas | cuenta personas, no días |
| Meta compartida | todos los que comparten llegan a 4–12 días | mínimo dos personas |

Máximo 2 por mes y grupo; hacen falta 2 miembros. Solo se ofrecen (y se admiten) los objetivos que aún pueden cumplirse entrenando todos
los días que quedan. El resultado se fija al conseguirse, o 3 días después de acabar el mes, y ya no cambia
aunque alguien salga. No hay obligación diaria ni ranking.

## 9. Notificaciones

Alguien se une (al administrador), ánimos recibidos, objetivo conseguido y reto a punto de acabar (una vez, en los últimos 5 días, a
quien comparte, si aún puede cumplirse). `CommunityChallengeWorker` revisa cada hora lo que ninguna petición envía. Se desactivan por tipo en los ajustes de Comunidad y por grupo
con «silenciar». No se piden permisos nuevos.

Cada denuncia nueva avisa al personal verificado por push y correo, sin decir quién, a quién ni qué grupo (una repetida mientras sigue
abierta no vuelve a avisar).

## 10. Moderación y baja de cuenta

Denuncias con motivo cerrado, visibles para el personal sin correos. Acciones: descartar, expulsar (con veto), suspender en Comunidad o
cerrar el grupo. Las denuncias de más de 12 meses se borran cada día (`CommunityRetentionWorker`), además de al listarlas o crear otra.

Salir, apagar el interruptor o estar suspendido nunca impide borrar la cuenta. La baja elimina perfil, pertenencias, ánimos, bloqueos y
vetos, y desvincula invitaciones y denuncias (que pierden el alias). La exportación de datos incluye la parte propia sin identificar a
terceros.

## 11. Decisiones de producto

- Los grupos básicos son gratuitos; Comunidad no cambia las reglas comerciales. Propuestas para estudiar, sin implementar: más grupos o
  miembros, historial de retos y retos personalizados con Premium.
- Sin perfiles públicos, búsqueda, seguidores, feed público, comentarios, chat, publicación de entrenamientos ni clasificaciones.
- El catálogo de ejercicios deja de ser pestaña y sigue accesible desde Plan y Cuenta, además de los flujos donde ya se usaba.

## 12. Antes de activar (responsabilidad del propietario)

1. Condiciones de uso: normas de convivencia, moderación y plazo de respuesta (el diseño previo proponía 72 horas).
2. Política de privacidad: qué ve el grupo, plazos de conservación y baja.
3. Google Play: formulario de seguridad de los datos y requisitos de contenido generado por usuarios (normas aceptadas, denuncia,
   bloqueo y moderación ya existen en el producto). Revisar la clasificación de contenido por la interacción entre usuarios.
4. Validar la declaración de edad mínima (16 años), que no se verifica.
5. Decidir quién atiende las denuncias.
6. Activar el interruptor en el panel.

Textos (ya en las páginas, se publican al desplegar) y respuestas para Play: [community-legal-drafts.md](community-legal-drafts.md).

## 13. Cambios respecto al diseño previo

Se sustituyen: el objetivo semanal con compromiso individual (ahora retos mensuales), la ausencia de ánimos, avisos y pestaña propia
(ahora existen) y mostrar solo el total con 3 o más personas (ahora la actividad lleva alias y fecha, para quien decide compartir).
Se mantienen: solo por invitación, alias por grupo, 2–8 miembros, 3 grupos, gratuito, 16 años, denuncia y bloqueo, interruptor apagado.

## 14. Limitaciones conocidas

- No hay aviso de «invitación recibida» (las invitaciones son enlaces fuera de la app).
- En los últimos días del mes puede no ofrecerse ningún reto, y la app no explica por qué.
- El aviso de fin de reto se envía entre las 9 y las 19 h UTC, no según la zona de cada persona.
- Con el interruptor apagado no se ven los grupos, así que no se puede salir desde la app; mientras tanto no se muestra nada a nadie.
- La actividad se calcula al leer; si los grupos crecieran mucho habría que materializarla.
- Las páginas públicas de funciones, privacidad y condiciones no se han modificado.
