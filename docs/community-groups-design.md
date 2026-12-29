# Grupos privados (diseño)

> Implementado después como [TRAZO Comunidad](community.md), que sustituye parte de este diseño (su sección 13). Este documento se conserva como antecedente.

Estado: **diseño con decisiones aprobadas (sección 12), sin autorización para implementar todavía.** Nada de este documento está implementado: no hay tablas, rutas, pantallas ni cambios de texto legal.

Parte de la decisión D-157: grupos solo por invitación, con un objetivo cooperativo, que comparten únicamente recuentos. Nunca cargas, medidas, ejercicios, dolor ni salud.

## 1. Qué es y qué no es

- **Es:** un grupo pequeño (pareja de entreno, amigos, un equipo) que suma entre todos los días entrenados en la semana.
- **No es:** ni red social ni clasificación. No hay perfiles públicos, búsqueda de personas, seguidores, mensajes, comentarios, fotos, reacciones ni ranking.

## 2. Reglas del producto

| Tema | Propuesta |
|---|---|
| Acceso | Solo con invitación. Ningún grupo se puede buscar ni listar. |
| Tamaño | De 2 a 8 personas. Máximo 3 grupos por cuenta. |
| Objetivo | Días entrenados por el grupo en la semana (lunes a domingo). |
| Compromiso | Cada persona elige su aportación semanal, de 1 a 6 días. El objetivo es la suma. |
| Tope | Los días por encima del compromiso propio no suman: no se premia entrenar de más. |
| Qué cuenta | Fechas distintas con al menos un entreno registrado, con la fecha local que ya usa el diario. Dos entrenos el mismo día cuentan uno. |
| Fallar | No hay rachas ni penalización. No se muestra ni se notifica quién «no ha entrenado»: descansar o estar lesionado no se expone. |
| Premium | Gratuito. No usa el motor y depende de que entren personas sin Premium. |

## 3. Qué ve cada persona

| Dato | Quién lo ve | Por defecto |
|---|---|---|
| Alias dentro del grupo | El grupo | Obligatorio; se propone vacío, no el nombre de la cuenta |
| Compromiso semanal | El grupo | Visible |
| Progreso conjunto (p. ej. 9 de 14) | El grupo | Solo con 3 personas o más |
| Días propios esta semana | El grupo | **Oculto**; cada persona puede activarlo por grupo |

Nunca se comparten correo, identificador de cuenta, fechas concretas, horas, ejercicios, series, volumen, récords, medidas, dolor, preparación ni datos del plan.

**Límite que hay que decir en pantalla:** en grupos pequeños el total permite deducir datos. Con dos personas, «total menos lo mío» es lo de la otra; por eso el total exige tres. Con tres o más sigue siendo posible deducir algo observando cambios. Antes de entrar, la app lo explica.

La semana anterior se conserva como «conseguido / no conseguido». No hay histórico por persona.

## 4. Invitaciones

- Código de 8 caracteres con el mismo alfabeto sin ambigüedades que los referidos, pero **independiente** de ellos: invitar a un grupo no da recompensa ni atribuye nada.
- Caduca a los 7 días, se puede revocar y deja de valer al llenarse el grupo.
- Solo crea invitaciones quien administra el grupo.
- Al abrirla se ve el nombre del grupo, cuántas personas hay y qué se compartirá. Entrar exige aceptar de forma explícita.
- Intentos limitados por cuenta y por IP. Código inexistente, caducado, revocado y bloqueado responden igual.

## 5. Seguridad y moderación

El alias y el nombre del grupo son texto escrito por usuarios y visible para otros. Se debe tratar como contenido de usuarios ante Google Play, que exige aceptar unas condiciones antes de crear contenido, poder **denunciar** y **bloquear** dentro de la app, y moderar ([política de contenido generado por usuarios](https://support.google.com/googleplay/android-developer/answer/9876937)). No he encontrado una excepción para grupos privados; hay que asumir que no la hay.

- **Salir:** siempre, en un toque, sin avisar al resto.
- **Expulsar:** quien administra. La persona expulsada no puede volver con otra invitación del mismo grupo.
- **Bloquear:** dos cuentas bloqueadas no pueden coincidir en un grupo nuevo; en uno común, quien bloquea deja de ver a la otra.
- **Denunciar:** grupo o miembro, con motivo de una lista cerrada. Llega al panel (rol `admin`), que puede renombrar o cerrar el grupo e impedir el uso de grupos a una cuenta.
- **Texto:** máximo 30 caracteres, sin enlaces ni correos.
- **Interruptor general:** ajuste en caliente, apagado por defecto.

## 6. Datos

Tablas nuevas (migración aditiva): `community_groups`, `community_memberships` (alias, compromiso, visibilidad, rol), `community_invites` (hash del código), `community_blocks`, `community_reports`.

Los recuentos **no se guardan**: se calculan al leer desde los entrenos, salvo el resultado sí/no de la semana cerrada.

| Caso | Comportamiento |
|---|---|
| Borrar la cuenta | Salida de sus grupos y borrado de membresías, invitaciones y bloqueos |
| Sale quien administra | Pasa a la persona más antigua; un grupo vacío se borra |
| Exportación de la cuenta | Parte nueva `groups` con lo propio; no identifica a otras personas. `AccountData.Exported` debe cubrir las tablas (hay prueba que lo exige) |
| Denuncias | Plazo de conservación por decidir; se propone 12 meses y desvincular la cuenta borrada |

## 7. API

Bajo `/api/v1/groups`, con sesión, límite de peticiones propio y 404 idéntico para un grupo ajeno o inexistente:

`GET /` · `POST /` · `GET /{id}` · `PUT /{id}/me` · `DELETE /{id}/me` · `POST /{id}/invites` · `DELETE /{id}/invites/{inviteId}` · `POST /invites/preview` · `POST /invites/accept` · `DELETE /{id}/members/{memberId}` · `POST /{id}/reports` · `POST /{id}/blocks`

`memberId` es el identificador de la membresía, nunca el de la cuenta. La app no calcula nada ni guarda en disco datos de otras personas.

## 8. Android

- Entrada desde Perfil, en la pestaña Progreso; no se añade una quinta pestaña.
- Pantallas: lista de grupos, detalle, crear, aceptar invitación (con el resumen de lo que se comparte), ajustes propios y denunciar o bloquear.
- Sin notificaciones en la primera versión.
- Invitación por enlace usando el mecanismo de App Links que ya existe para `/invite`, con otra ruta.
- Textos en los 29 idiomas. No requiere subir la versión mínima.

## 9. Antes de activarlo

1. Condiciones de uso con normas de contenido y política de privacidad actualizada en el sitio legal.
2. Formulario de seguridad de los datos de Google Play revisado.
3. Edad mínima decidida: no he encontrado ninguna en el repositorio. Aprobado: 16 años con declaración de la persona; el texto legal debe validarse antes de activar.
4. Alguien que atienda las denuncias, con un plazo de respuesta.

## 10. Fases

1. Backend con el interruptor apagado.
2. Moderación en el panel.
3. Android.
4. Textos legales y activación en la prueba cerrada.

Depende de Trazo#478 para contar los días igual que el diario.

**Pruebas imprescindibles:** nadie ajeno lee un grupo; los campos ocultos no salen en el JSON; el total no sale con menos de tres; el tope por compromiso; invitación caducada, revocada y llena; bloqueo y expulsión; borrado y exportación de cuenta; interruptor apagado.

## 11. Alternativas descartadas

- **Grupos sin texto libre** (nombres generados): reduce la moderación, pero obliga a generar nombres en 29 idiomas y la gente no reconoce a sus compañeros.
- **Contar series o volumen:** premia el exceso.
- **Clasificación entre miembros:** expone a quien descansa.
- **Grupos públicos o mensajería:** moderación desproporcionada.

## 12. Decisiones del propietario (aprobadas el 29-12-2026)

| # | Decisión | Aprobado |
|---|---|---|
| 1 | Gratis o Premium | Gratis |
| 2 | Edad mínima | 16 años |
| 3 | Alias y nombre de grupo libres | Sí, con denuncia, bloqueo y límites |
| 4 | Recuento individual | Oculto salvo activación |
| 5 | Quién modera y en qué plazo | Rol `admin`, 72 horas |
| 6 | Conservación de denuncias | 12 meses |
| 7 | Cuándo construirlo | Después de publicar el diario y medir su uso |
