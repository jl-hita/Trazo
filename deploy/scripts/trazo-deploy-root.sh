#!/usr/bin/env bash
set -Eeuo pipefail
umask 022
PATH=/usr/sbin:/usr/bin:/sbin:/bin
export PATH

# Helper privilegiado instalado como root en /usr/local/sbin/trazo-deploy.
# Solo acepta una versión; todas las rutas y opciones son fijas.
# La regla sudoers decide quién puede llamar; esto es una segunda comprobación.
RUNNER="${SUDO_USER:-}"
[[ "$(id -u)" -eq 0 && "$RUNNER" == "trazo-runner" ]] || {
  echo "ERROR: este helper solo puede invocarlo trazo-runner mediante sudo." >&2
  exit 1
}
[[ "$#" -eq 1 ]] || { echo "ERROR: uso: trazo-deploy VERSION" >&2; exit 2; }

APP_ROOT="/opt/trazo"
RELEASES="$APP_ROOT/releases"
CURRENT="$APP_ROOT/current"
WEB_ROOT="/var/www/trazo"
WEB_RELEASES="/var/www/trazo-releases"
STAGE="/tmp/trazo-backend"
WEB_STAGE="/tmp/trazo-frontend"
SERVICE="trazo.service"
SERVICE_USER="trazo"
ENV_FILE="/etc/trazo/trazo.env"
DP_DIR="/var/lib/trazo/data-protection-keys"
PUBLIC_HOST="trazostrength.duckdns.org"      # Host que acepta AllowedHosts
LOCAL_URL="http://127.0.0.1:5001"
KEEP_RELEASES=5
LOCK_FILE="/run/lock/trazo-deploy.lock"
DOTNET_BIN="/usr/bin/dotnet"
VERSION="$1"

fail() { echo "ERROR: $*" >&2; exit 1; }
[[ "$VERSION" =~ ^[A-Za-z0-9._-]{7,80}$ ]] || fail "identificador de versión no válido."
for s in "$STAGE" "$WEB_STAGE"; do
  [[ -d "$s" && ! -L "$s" ]] || fail "falta el staging $s o es un enlace."
  [[ "$(stat -c '%U' "$s")" == "$RUNNER" ]] || fail "el staging $s debe pertenecer a $RUNNER."
  [[ -z "$(find "$s" -type l -print -quit)" ]] || fail "el staging $s no puede contener enlaces simbólicos."
done
[[ -f "$STAGE/Trazo.Api.dll" ]] || fail "falta Trazo.Api.dll en la publicación."
[[ -f "$STAGE/Seeds/exercise-catalog.json" ]] || fail "falta Seeds/exercise-catalog.json en la publicación."
[[ -f "$WEB_STAGE/index.html" ]] || fail "falta index.html en el frontend compilado."
command -v flock >/dev/null
command -v curl >/dev/null
command -v rsync >/dev/null

# Prerrequisitos provisionados una sola vez (bootstrap-trazo-server.sh).
getent passwd "$SERVICE_USER" >/dev/null || fail "no existe el usuario de servicio $SERVICE_USER (ejecuta bootstrap-trazo-server.sh)."
getent passwd nginx >/dev/null || fail "no existe el usuario nginx."
[[ -f "$ENV_FILE" ]] || fail "falta $ENV_FILE."
[[ -d "$DP_DIR" ]] || fail "falta el directorio Data Protection $DP_DIR."
[[ -f /etc/systemd/system/$SERVICE ]] || fail "falta la unidad systemd $SERVICE (ejecuta bootstrap-trazo-server.sh)."
[[ ! -L "$RELEASES" && ! -L "$WEB_RELEASES" ]] || fail "los directorios de releases no pueden ser enlaces."
[[ ! -e "$WEB_ROOT" || -L "$WEB_ROOT" ]] || fail "$WEB_ROOT existe y no es un enlace simbólico; muévelo antes de desplegar."

install -d -m 0755 /run/lock
exec 9>"$LOCK_FILE"
flock -n 9 || fail "ya hay otro despliegue activo."

# BEGIN deploy-journal
# Diario del despliegue: dice SIEMPRE en qué punto está la transición de versión, aunque el helper muera (kill -9, corte de luz).
# Fases: activating -> verifying -> done | rolling-back -> rolled-back | failed.  Un diario en activating/verifying/rolling-back que
# nadie ha cerrado significa "transición interrumpida": el siguiente arranque del helper (bajo el mismo flock) la deshace antes que nada.
STATE_DIR="/var/lib/trazo-deploy"
STATE_FILE="$STATE_DIR/state"
LOG_FILE="$STATE_DIR/deploy.log"

# say: al terminal (que puede haber desaparecido) y al log persistente; nunca aborta el helper.
say() {
  printf '%s\n' "$*" >&2 || true
  printf '%s %s\n' "$(date -u +%Y-%m-%dT%H:%M:%SZ)" "$*" >> "$LOG_FILE" 2>/dev/null || true
}

# journal_write FASE: escritura atómica (fichero temporal + rename) con la versión y los destinos de recuperación.
journal_write() {
  local phase="$1" tmp="$STATE_FILE.tmp.$$"
  {
    printf 'phase=%s\n' "$phase"
    printf 'updated=%s\n' "$(date -u +%Y-%m-%dT%H:%M:%SZ)"
    printf 'version=%s\n' "$VERSION"
    printf 'previous=%s\n' "$PREVIOUS"
    printf 'previous_web=%s\n' "$PREVIOUS_WEB"
  } > "$tmp" && mv -Tf "$tmp" "$STATE_FILE"
}

# journal_field CLAVE: lee un campo sin ejecutar nada del fichero.
journal_field() { [[ -f "$STATE_FILE" ]] || return 0; sed -n "/^$1=/{s///;p;q;}" "$STATE_FILE" || true; }
# END deploy-journal

# BEGIN startup-wait
# Ventanas de tiempo, separadas por etapa (las migraciones y el arranque NO comparten la ventana del smoke):
#   STARTUP_MAX_SECONDS  proceso vivo que aún no responde (migraciones + captura + arranque de Kestrel): por defecto 300 s, 60..1800.
#   READY_POLLS          tras responder /health, readiness/catálogo: 12 intentos de 5 s (60 s).
#   ROLLBACK_START_SECONDS  arranque de la versión anterior tras un rollback: 120 s.
# Un proceso en bucle de reinicios o fallido NO espera: es un fallo definitivo. Un proceso vivo que sigue arrancando no es un fallo.
POLL_SECONDS=5
STARTUP_MAX_SECONDS=300
READY_POLLS=12
ROLLBACK_START_SECONDS=120
CRASH_RESTARTS=3
SMOKE_FAILURE=""

# Fichero opcional de root con el único ajuste operativo: el tiempo máximo de arranque (entero decimal sin ceros a la izquierda, 60..1800).
#   - sin fichero: se usan los valores por defecto (silencioso, es el caso normal);
#   - fichero presente pero inseguro (enlace simbólico, no es de root, escribible por grupo u otros) o con un valor inválido: se IGNORA con aviso;
#   - fichero seguro con valor válido: se aplica.
load_timeouts() {
  local file="$1" value mode
  [[ -e "$file" || -L "$file" ]] || return 0
  if [[ -L "$file" || ! -f "$file" || "$(stat -c '%u' "$file")" != "0" ]]; then
    say "AVISO: $file se ignora (debe ser un fichero regular, no un enlace, propiedad de root)."; return 0
  fi
  mode="$(stat -c '%a' "$file")"
  if (( (8#$mode & 8#022) != 0 )); then say "AVISO: $file se ignora (permisos $mode: no puede ser escribible por grupo ni otros)."; return 0; fi
  value="$(sed -n 's/^STARTUP_MAX_SECONDS=//p' "$file" | head -n 1)"
  if [[ "$value" =~ ^[1-9][0-9]{1,3}$ ]] && (( value >= 60 && value <= 1800 )); then STARTUP_MAX_SECONDS="$value"
  elif [[ -n "$value" ]]; then say "AVISO: STARTUP_MAX_SECONDS inválido en $file (se usa $STARTUP_MAX_SECONDS)."
  else say "AVISO: $file no define STARTUP_MAX_SECONDS (se usa $STARTUP_MAX_SECONDS)."; fi
}

# wait_for_start SEGUNDOS: 0 = responde; 1 = fallo definitivo (fallido, parado, bucle de reinicios); 2 = sigue vivo pero agotó la ventana.
wait_for_start() {
  local polls=$(( ${1:-$STARTUP_MAX_SECONDS} / POLL_SECONDS )) i state restarts
  (( polls >= 1 )) || polls=1
  for (( i = 1; i <= polls; i++ )); do
    state="$(systemctl show -p ActiveState --value "$SERVICE" 2>/dev/null || true)"
    restarts="$(systemctl show -p NRestarts --value "$SERVICE" 2>/dev/null || true)"
    [[ "$restarts" =~ ^[0-9]+$ ]] || restarts=0
    if [[ "$state" == "failed" || "$state" == "inactive" || "$state" == "deactivating" ]] || (( restarts >= CRASH_RESTARTS )); then
      SMOKE_FAILURE="el servicio no arranca (estado $state, $restarts reinicios automáticos)"
      return 1
    fi
    if [[ "$state" == "active" ]] && curl --fail --silent --show-error --max-time 5 \
         -H "Host: $PUBLIC_HOST" -H "X-Forwarded-Proto: https" "$LOCAL_URL/health" -o "$SMOKE_DIR/health.json" 2>/dev/null &&
       grep -Fq "trazo-api" "$SMOKE_DIR/health.json"; then
      return 0
    fi
    (( i == polls )) || sleep "$POLL_SECONDS"
  done
  SMOKE_FAILURE="el proceso sigue arrancando tras $(( polls * POLL_SECONDS )) s (migraciones o arranque lentos)"
  return 2
}
# END startup-wait

install -d -o root -g root -m 0700 "$STATE_DIR"
load_timeouts "/etc/trazo/deploy-timeouts.env"

TARGET="$RELEASES/$VERSION"
WEB_TARGET="$WEB_RELEASES/$VERSION"
NEXT="$APP_ROOT/.current-$VERSION"
WEB_NEXT="/var/www/.trazo-$VERSION"
ACTIVATION_STARTED=0
SMOKE_DIR="$(mktemp -d /run/trazo-deploy-smoke.XXXXXX)"

# BEGIN deploy-cleanup
VERIFIED=0
IN_ROLLBACK=0
TARGET_CREATED=0
cleanup() {
  local status=$?
  # Salida inesperada (set -e, error de un comando) con la versión nueva activa y sin verificar: nunca queda sin deshacer.
  if (( status != 0 && ACTIVATION_STARTED == 1 && VERIFIED == 0 && IN_ROLLBACK == 0 )); then
    trap '' INT TERM HUP PIPE
    rollback "salida inesperada del helper (código $status) con la versión nueva activa y sin verificar" || true
  fi
  if (( status != 0 && ACTIVATION_STARTED == 0 )); then
    # Solo se borran las carpetas que este despliegue creó (TARGET_CREATED=1, tras comprobar que no existían): una salida con error por
    # "la versión ya existe" no puede borrar una release anterior, y menos la activa.
    if [[ "${TARGET_CREATED:-0}" == 1 ]]; then rm -rf -- "$TARGET" "$WEB_TARGET" 2>/dev/null || true; fi
    rm -f -- "$NEXT" "$WEB_NEXT" 2>/dev/null || true
  fi
  rm -rf -- "$SMOKE_DIR" 2>/dev/null || true
  return "$status"
}
# END deploy-cleanup
trap cleanup EXIT

PREVIOUS=""
PREVIOUS_WEB=""
if [[ -L "$CURRENT" ]]; then
  PREVIOUS="$(readlink -f "$CURRENT")"
  [[ "$PREVIOUS" == "$RELEASES/"* && -d "$PREVIOUS" ]] || fail "el enlace current apunta fuera de releases."
fi
if [[ -L "$WEB_ROOT" ]]; then
  PREVIOUS_WEB="$(readlink -f "$WEB_ROOT")"
  [[ "$PREVIOUS_WEB" == "$WEB_RELEASES/"* && -d "$PREVIOUS_WEB" ]] || PREVIOUS_WEB=""
fi
[[ ! -e "$TARGET" && ! -L "$TARGET" && ! -e "$WEB_TARGET" && ! -L "$WEB_TARGET" ]] || fail "la versión $VERSION ya existe; no se sobrescriben releases."

# El runner nunca puede escribir en /opt/trazo ni en /var/www/trazo*.
TARGET_CREATED=1
install -d -o root -g root -m 0755 "$APP_ROOT" "$RELEASES" "$WEB_RELEASES" "$TARGET" "$WEB_TARGET"
rsync -a --delete "$STAGE/" "$TARGET/"
rsync -a --delete "$WEB_STAGE/" "$WEB_TARGET/"
chown -R root:root "$TARGET" "$WEB_TARGET"
find "$TARGET" "$WEB_TARGET" -type d -exec chmod 0755 {} +
find "$TARGET" "$WEB_TARGET" -type f -exec chmod 0644 {} +
if command -v restorecon >/dev/null 2>&1; then restorecon -RF "$TARGET" "$WEB_TARGET" || true; fi
runuser -u "$SERVICE_USER" -- test -r "$TARGET/Trazo.Api.dll" || fail "$SERVICE_USER no puede leer la publicación."
runuser -u nginx -- test -x /var/www || fail "nginx no puede atravesar /var/www."
runuser -u nginx -- test -x "$WEB_RELEASES" || fail "nginx no puede atravesar $WEB_RELEASES."
runuser -u nginx -- test -r "$WEB_TARGET/index.html" || fail "nginx no puede leer el frontend publicado."

# Peticiones locales a Nginx: --resolve evita depender del DNS/NAT y -L sigue la
# redirección a HTTPS que certbot añade, con el certificado real del dominio.
web_curl() {
  curl --fail --silent --show-error --location --max-time 8 \
    --resolve "$PUBLIC_HOST:80:127.0.0.1" --resolve "$PUBLIC_HOST:443:127.0.0.1" "$@"
}

# BEGIN engine-ready-check
# Readiness de la configuración del motor, leída del cuerpo de /health/ready (JSON compacto de la API).
# Exige: proceso preparado, configuración en vigor válida e identificada (configId numérico) y hashes esperados COINCIDENTES.
# "not-configured" o "partial" NO son una verificación: sin hashes esperados en el entorno el despliegue no se da por bueno.
# Solo se aplica a la versión nueva (modo strict); un rollback a una versión anterior, que no expone este bloque, no lo exige.
engine_ready_ok() {
  local body_file="$1"
  grep -Fq '"status":"ready"' "$body_file" &&
    grep -Fq '"engine":{"status":"valid"' "$body_file" &&
    grep -Eq '"configId":[0-9]+' "$body_file" &&
    grep -Fq '"expectedHashes":"matched"' "$body_file"
}
# END engine-ready-check

# BEGIN engine-functional-smoke
# Smoke funcional mínimo del motor, solo para la versión recién desplegada: resuelve la configuración en vigor, lee el catálogo y
# genera/cuenta con perfiles sintéticos (sin escrituras, sin migraciones, sin servidor; ver `--engine-functional-smoke` en Program.cs).
# Se ejecuta con el mismo usuario, entorno y endurecimiento que el servicio (systemd-run), no como root. Sale 0 solo si la salida
# declara passed=true; cualquier otra cosa (check fallido, no se pudo ejecutar, tiempo agotado) cuenta como fallo.
FUNC_SMOKE_TIMEOUT=120
FUNC_SMOKE_ATTEMPTS="${FUNC_SMOKE_ATTEMPTS:-3}"
FUNC_SMOKE_RETRY_SECONDS="${FUNC_SMOKE_RETRY_SECONDS:-3}"
FUNC_SMOKE_LAUNCH_MAX_SECONDS="${FUNC_SMOKE_LAUNCH_MAX_SECONDS:-10}"   # un intento que dura más ya llegó a ejecutarse: no es un fallo de lanzamiento

# Una sola llamada a systemd-run. Estilo "file" (el principal): la salida del motor va directa a un fichero (StandardOutput=truncate:), que se
# crea antes con modo 0666 para que PID 1 pueda abrirlo sea cual sea el usuario del servicio; lo que diga el propio systemd-run queda en
# "$out.launch". Estilo "pipe" (último recurso): --pipe reenvía la salida estándar. Con el runner del servidor, --pipe falla siempre con
# "Connection reset by peer" (causa probable, sin confirmar: SELinux al entregar las tuberías a systemd).
engine_functional_smoke_run() {
  local out="$1" style="$2" common
  common=(--quiet --wait --collect --unit="trazo-functional-smoke-$$-$RANDOM"
    -p User="$SERVICE_USER" -p Group="$SERVICE_USER" -p EnvironmentFile="$ENV_FILE"
    -p WorkingDirectory="$CURRENT" -p NoNewPrivileges=true -p PrivateTmp=true -p ProtectSystem=strict -p ProtectHome=true
    -p TimeoutStartSec="$FUNC_SMOKE_TIMEOUT" -p RuntimeMaxSec="$FUNC_SMOKE_TIMEOUT")
  if [[ "$style" == file ]]; then
    : > "$out"; chmod 0666 "$out" 2>/dev/null || true
    systemd-run "${common[@]}" -p StandardOutput="truncate:$out" -p StandardError="truncate:$out" \
      "$DOTNET_BIN" "$CURRENT/Trazo.Api.dll" --engine-functional-smoke < /dev/null > "$out.launch" 2>&1
  else
    systemd-run --pipe "${common[@]}" \
      "$DOTNET_BIN" "$CURRENT/Trazo.Api.dll" --engine-functional-smoke > "$out" 2>&1
  fi
}

# Datos NO sensibles del contexto en el que corre el helper, para entender un fallo de systemd-run que no se reproduce a mano (solo nombres y
# valores de sesión; nunca el contenido del entorno completo ni de $ENV_FILE). Nunca aborta ni bloquea el helper.
engine_smoke_diagnostics() {
  local v fd
  say "DIAGNÓSTICO systemd-run: uid=$(id -u) euid=$(id -u) gid=$(id -g) SELinux=$(id -Z 2>/dev/null || echo n/d) pid=$$ ppid=$PPID"
  say "DIAGNÓSTICO systemd-run: is-system-running=$(timeout 5 systemctl is-system-running 2>&1 | head -1) systemd=$(systemctl --version 2>/dev/null | head -1)"
  say "DIAGNÓSTICO systemd-run: cgroup=$(tr '\n' ' ' < /proc/$$/cgroup 2>/dev/null | cut -c1-200)"
  for v in XDG_RUNTIME_DIR DBUS_SESSION_BUS_ADDRESS DBUS_SYSTEM_BUS_ADDRESS XDG_SESSION_ID XDG_SESSION_TYPE SUDO_USER SUDO_UID SUDO_GID LANG HOME TERM; do
    say "DIAGNÓSTICO systemd-run: $v=${!v-<sin definir>}"
  done
  for fd in 0 1 2; do say "DIAGNÓSTICO systemd-run: fd$fd -> $(readlink "/proc/$$/fd/$fd" 2>/dev/null || echo n/d)"; done
  say "DIAGNÓSTICO systemd-run: bus system_bus_socket=$(ls -lZ /run/dbus/system_bus_socket 2>&1 | head -1 | cut -c1-120)"
  say "DIAGNÓSTICO systemd-run: sesiones logind: $(timeout 5 loginctl list-sessions --no-legend 2>&1 | tr '\n' ';' | cut -c1-300)"
  say "DIAGNÓSTICO systemd-run: unidad transitoria previa: $(systemctl list-units --all --no-legend 'trazo-functional-smoke-*' 2>/dev/null | wc -l)"
  return 0
}

# Éxito solo si la salida declara passed=true. Si el motor llegó a ejecutarse y respondió (la salida contiene "passed", correcta o no) el
# resultado es definitivo y NO se reintenta (un check fallido es un fallo real). Si systemd-run no llegó a lanzar la unidad (sin respuesta del
# motor) se registra el diagnóstico y se reintenta: los intentos 1..N-1 en estilo "file" y el último con --pipe.
engine_functional_smoke_ok() {
  local out="$1" attempt=1 style rc started elapsed
  while (( attempt <= FUNC_SMOKE_ATTEMPTS )); do
    if (( attempt < FUNC_SMOKE_ATTEMPTS )); then style=file; else style=pipe; fi
    rm -f "$out.launch"
    started=$SECONDS; rc=0; engine_functional_smoke_run "$out" "$style" || rc=$?; elapsed=$(( SECONDS - started ))
    if (( rc == 0 )) && grep -Eq '"passed":[[:space:]]*true' "$out" 2>/dev/null; then
      (( attempt == 1 )) || say "AVISO: el smoke funcional pasó en el intento $attempt/$FUNC_SMOKE_ATTEMPTS (estilo $style) tras fallos de lanzamiento de systemd-run."
      return 0
    fi
    if grep -Eq '"passed"[[:space:]]*:' "$out" 2>/dev/null; then return 1; fi
    if (( elapsed > FUNC_SMOKE_LAUNCH_MAX_SECONDS )); then say "ERROR: el smoke funcional se ejecutó $elapsed s sin dar un resultado (tiempo agotado o proceso muerto); no se reintenta."; return 1; fi
    say "AVISO: systemd-run no lanzó el smoke funcional en el intento $attempt/$FUNC_SMOKE_ATTEMPTS (estilo $style, código $rc): $(cat "$out.launch" "$out" 2>/dev/null | head -c 300 | tr '\n' ' ')"
    engine_smoke_diagnostics
    (( attempt >= FUNC_SMOKE_ATTEMPTS )) || sleep "$FUNC_SMOKE_RETRY_SECONDS"
    attempt=$(( attempt + 1 ))
  done
  return 1
}
# END engine-functional-smoke

# BEGIN deploy-transition
# smoke_test [strict] [SEGUNDOS_DE_ARRANQUE]: sin modo, el smoke histórico (vivo, preparado, catálogo, frontend). Con "strict", además la
# identidad de la configuración del motor y los hashes esperados (solo para la versión recién desplegada). Primero espera al arranque
# (wait_for_start, ventana propia); después aplica la ventana corta de readiness. Deja el motivo en SMOKE_FAILURE.
smoke_test() {
  local mode="${1:-}" start_seconds="${2:-$STARTUP_MAX_SECONDS}" attempt code=0
  wait_for_start "$start_seconds" || code=$?
  (( code == 0 )) || return "$code"
  for attempt in $(seq 1 "$READY_POLLS"); do
    if systemctl is-active --quiet "$SERVICE" &&
       curl --fail --silent --show-error --max-time 5 \
         -H "Host: $PUBLIC_HOST" -H "X-Forwarded-Proto: https" \
         "$LOCAL_URL/health/ready" -o "$SMOKE_DIR/ready.json" 2>/dev/null &&
       grep -Fq "ready" "$SMOKE_DIR/ready.json" &&
       { [[ "$mode" != "strict" ]] || engine_ready_ok "$SMOKE_DIR/ready.json"; } &&
       curl --fail --silent --show-error --max-time 5 \
         -H "Host: $PUBLIC_HOST" -H "X-Forwarded-Proto: https" \
         "$LOCAL_URL/api/v1/exercises?pageSize=1" -o "$SMOKE_DIR/exercises.json" 2>/dev/null &&
       grep -Fq "totalCount" "$SMOKE_DIR/exercises.json"; then
      break
    fi
    if [[ "$attempt" -ge "$READY_POLLS" ]]; then SMOKE_FAILURE="el servicio responde pero no está preparado (readiness, configuración del motor, hashes o catálogo)"; return 1; fi
    sleep "$POLL_SECONDS"
  done
  # Frontend servido por Nginx, fallback SPA en rutas profundas y proxy al API.
  web_curl "http://$PUBLIC_HOST/" -o "$SMOKE_DIR/index.html" 2>/dev/null || { SMOKE_FAILURE="Nginx no sirve el frontend"; return 1; }
  grep -Fqi "<trazo-root" "$SMOKE_DIR/index.html" || { SMOKE_FAILURE="el frontend servido no es el esperado"; return 1; }
  web_curl "http://$PUBLIC_HOST/setup" -o /dev/null 2>/dev/null || { SMOKE_FAILURE="fallback SPA roto"; return 1; }
  web_curl "http://$PUBLIC_HOST/api/v1/setup/status" -o "$SMOKE_DIR/setup.json" 2>/dev/null || { SMOKE_FAILURE="el proxy al API falla"; return 1; }
  grep -Fq "setupRequired" "$SMOKE_DIR/setup.json" || { SMOKE_FAILURE="el proxy al API no devuelve lo esperado"; return 1; }
  return 0
}

# rollback MOTIVO: solo de código (el esquema y el registro de activaciones NO se revierten). Siempre termina en exit 1, y deja el diario
# en rolled-back (la versión anterior responde) o failed (requiere intervención). Idempotente: no se anida (IN_ROLLBACK) y el flock impide
# dos a la vez.
rollback() {
  (( IN_ROLLBACK == 0 )) || return 0
  IN_ROLLBACK=1
  trap '' INT TERM HUP PIPE
  journal_write rolling-back || true
  say "ERROR: $1. Iniciando rollback de código (el esquema de BD NO se revierte)."
  if [[ -n "$PREVIOUS" && -d "$PREVIOUS" ]]; then
    rm -f -- "$NEXT" "$WEB_NEXT"
    if ln -s "$PREVIOUS" "$NEXT" && mv -Tf "$NEXT" "$CURRENT" &&
       { [[ -z "$PREVIOUS_WEB" ]] || { ln -s "$PREVIOUS_WEB" "$WEB_NEXT" && mv -Tf "$WEB_NEXT" "$WEB_ROOT"; }; }; then
      systemctl restart "$SERVICE" || true
      if smoke_test "" "$ROLLBACK_START_SECONDS"; then
        say "Rollback completado; vuelve a estar activa la versión anterior."
        journal_write rolled-back || true
        # La release fallida (creada por este despliegue, nunca la anterior ni la activa) se retira: si no, bloquearía redesplegar el mismo SHA.
        if [[ "${TARGET_CREATED:-0}" == 1 && "$TARGET" != "$PREVIOUS" && "$WEB_TARGET" != "$PREVIOUS_WEB" ]]; then
          rm -rf -- "$TARGET" "$WEB_TARGET" 2>/dev/null || true
        fi
      else
        say "CRITICAL: la versión anterior tampoco supera el smoke test ($SMOKE_FAILURE); se detiene el servicio. REQUIERE INTERVENCIÓN."
        systemctl stop "$SERVICE" || true
        journal_write failed || true
      fi
    else
      say "CRITICAL: no se pudo restaurar el enlace; se detiene el servicio. REQUIERE INTERVENCIÓN."
      systemctl stop "$SERVICE" || true
      journal_write failed || true
    fi
  else
    say "CRITICAL: no hay versión anterior (primer despliegue o diario sin versión previa). Se detiene el servicio. REQUIERE INTERVENCIÓN."
    systemctl stop "$SERVICE" || true
    journal_write failed || true
  fi
  journalctl -u "$SERVICE" -n 80 --no-pager || true
  exit 1
}

# Una transición anterior que nadie cerró (el helper murió: kill -9, corte de luz, reinicio): se deshace ANTES de aceptar otra versión.
# El diario dice a qué versión volver. No se despliega encima de un estado ambiguo: tras deshacerla el helper sale con 1.
recover_interrupted() {
  local PHASE
  PHASE="$(journal_field phase)"
if [[ "$PHASE" == "activating" || "$PHASE" == "verifying" || "$PHASE" == "rolling-back" ]]; then
  say "AVISO: el despliegue de $(journal_field version) quedó interrumpido en la fase '$PHASE'. Se deshace antes de continuar."
  PREVIOUS="$(journal_field previous)"; PREVIOUS_WEB="$(journal_field previous_web)"
  [[ "$PREVIOUS" == "$RELEASES/"* && -d "$PREVIOUS" ]] || PREVIOUS=""
  [[ "$PREVIOUS_WEB" == "$WEB_RELEASES/"* && -d "$PREVIOUS_WEB" ]] || PREVIOUS_WEB=""
  VERSION="$(journal_field version)"; NEXT="$APP_ROOT/.current-recovery"; WEB_NEXT="$(dirname "$WEB_ROOT")/.trazo-recovery"
  rollback "transición interrumpida en la fase $PHASE (se vuelve a la versión anterior registrada en el diario)"
elif [[ "$PHASE" == "failed" ]]; then
  say "AVISO: el último despliegue ($(journal_field version)) terminó en 'failed' y requería intervención; este despliegue continúa."
fi
}

activate_and_verify() {
  rm -f -- "$NEXT" "$WEB_NEXT"
  ln -s "$TARGET" "$NEXT"
  ln -s "$WEB_TARGET" "$WEB_NEXT"

  # PUNTO SIN RETORNO. Desde aquí una cancelación del job (SIGINT/SIGTERM del runner), el cierre del terminal (SIGHUP) o una tubería rota no
  # pueden dejar la versión nueva activa y sin verificar: se ignoran (la disposición "ignorada" la heredan los procesos hijos: curl, systemctl,
  # systemd-run) y el helper sigue hasta cerrar el diario en done, rolled-back o failed. Lo que no se puede ignorar (SIGKILL, corte de luz,
  # caída del kernel) deja el diario en activating/verifying: el siguiente arranque del helper lo deshace (ver más arriba).
  trap '' INT TERM HUP PIPE
  journal_write activating
  ACTIVATION_STARTED=1
  mv -Tf "$NEXT" "$CURRENT" || rollback "no se pudo activar el enlace current"
  mv -Tf "$WEB_NEXT" "$WEB_ROOT" || rollback "no se pudo activar el enlace del frontend"

  systemctl enable "$SERVICE" >/dev/null 2>&1 || true
  journal_write verifying
  systemctl restart "$SERVICE" || rollback "no se pudo reiniciar $SERVICE"
  smoke_test strict || { systemctl status "$SERVICE" --no-pager || true; rollback "falló el smoke test: ${SMOKE_FAILURE:-sin detalle}"; }
  engine_functional_smoke_ok "$SMOKE_DIR/functional.json" || { cat "$SMOKE_DIR/functional.json" >&2 || true; rollback "falló el smoke funcional del motor (configuración, selección, contribuciones, prioridades o dosis)"; }
  VERIFIED=1
  journal_write done
}
# END deploy-transition

recover_interrupted
activate_and_verify

# La versión anterior se conserva siempre.
prune() {
  local dir="$1" keep_path="$2" name path kept=0
  mapfile -t releases < <(find "$dir" -mindepth 1 -maxdepth 1 -type d -printf '%T@ %f\n' | sort -nr | cut -d' ' -f2-)
  for name in "${releases[@]}"; do
    path="$dir/$name"
    [[ "$path" == "$keep_path" ]] && continue
    if (( kept < KEEP_RELEASES - 1 )); then ((kept+=1)); else rm -rf -- "$path"; fi
  done
}
prune "$RELEASES" "$TARGET"
prune "$WEB_RELEASES" "$WEB_TARGET"

say "Despliegue correcto: $VERSION"
say "Backend activo:  $(readlink -f "$CURRENT")"
say "Frontend activo: $(readlink -f "$WEB_ROOT")"
