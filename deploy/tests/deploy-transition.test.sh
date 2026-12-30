#!/usr/bin/env bash
# Pruebas de la transición de versión del helper de despliegue (trazo-deploy-root.sh): ventanas de arranque, rollback, diario e interrupciones.
# Ejecuta las funciones REALES del helper (los bloques entre marcadores) en un sandbox temporal con servicio, curl y systemd-run SIMULADOS;
# las señales (INT, TERM, HUP, KILL) se envían a procesos bash reales. No toca ningún servidor ni systemd. Requiere Linux (enlaces simbólicos).
set -uo pipefail
root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
script="$root/deploy/scripts/trazo-deploy-root.sh"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
failures=0
pass() { echo "ok   - $1"; }
fail() { echo "FAIL - $1"; failures=$((failures + 1)); }
check() { local name="$1"; shift; if "$@"; then pass "$name"; else fail "$name"; fi; }

extract() { sed -n "/# BEGIN $1/,/# END $1/p" "$script" | tr -d '\r'; }

# Genera el arnés de un caso y lo lanza en segundo plano. Variables de control (entorno): ver los stubs.
# Uso: start_case NOMBRE MODO [VAR=valor ...]   (MODO: deploy | first | recover)
start_case() {
  local name="$1" mode="$2"; shift 2
  local sb="$work/$name"; mkdir -p "$sb"
  {
    echo 'set -Eeuo pipefail'
    echo "SB='$sb'; MODE='$mode'"
    for kv in "$@"; do printf 'export %q\n' "$kv"; done
    cat <<'HARNESS'
SERVICE=trazo.service; SERVICE_USER=trazo; ENV_FILE=/nonexistent; DOTNET_BIN=/nonexistent
APP_ROOT="$SB/opt"; RELEASES="$APP_ROOT/releases"; CURRENT="$APP_ROOT/current"; WEB_ROOT="$SB/www/trazo"; WEB_RELEASES="$SB/www/releases"
PUBLIC_HOST=example.test; LOCAL_URL=http://127.0.0.1:1; SMOKE_DIR="$SB/smoke"
VERSION=v2; TARGET="$RELEASES/v2"; WEB_TARGET="$WEB_RELEASES/v2"; NEXT="$APP_ROOT/.current-v2"; WEB_NEXT="$SB/www/.trazo-v2"
PREVIOUS=""; PREVIOUS_WEB=""; ACTIVATION_STARTED=0
mkdir -p "$RELEASES/v1" "$RELEASES/v2" "$WEB_RELEASES/v1" "$WEB_RELEASES/v2" "$SMOKE_DIR" "$SB/state"
if [[ "$MODE" != "first" && ! -L "$CURRENT" ]]; then ln -s "$RELEASES/v1" "$CURRENT"; ln -s "$WEB_RELEASES/v1" "$WEB_ROOT"; fi
[[ -L "$CURRENT" ]] && { PREVIOUS="$(readlink -f "$CURRENT")"; PREVIOUS_WEB="$(readlink -f "$WEB_ROOT")"; }
source <(sed -n '/# BEGIN deploy-cleanup/,/# END deploy-cleanup/p' "$SCRIPT" | tr -d '\r')
source <(sed -n '/# BEGIN deploy-journal/,/# END deploy-journal/p' "$SCRIPT" | tr -d '\r')
source <(sed -n '/# BEGIN startup-wait/,/# END startup-wait/p' "$SCRIPT" | tr -d '\r')
source <(sed -n '/# BEGIN engine-ready-check/,/# END engine-ready-check/p' "$SCRIPT" | tr -d '\r')
source <(sed -n '/# BEGIN engine-functional-smoke/,/# END engine-functional-smoke/p' "$SCRIPT" | tr -d '\r')
source <(sed -n '/# BEGIN deploy-transition/,/# END deploy-transition/p' "$SCRIPT" | tr -d '\r')
STATE_DIR="$SB/state"; STATE_FILE="$STATE_DIR/state"; LOG_FILE="$STATE_DIR/deploy.log"
TARGET_CREATED="${T_TARGET_CREATED:-0}"; FUNC_SMOKE_RETRY_SECONDS=0
POLL_SECONDS=1; STARTUP_MAX_SECONDS=${T_STARTUP:-30}; READY_POLLS=3; ROLLBACK_START_SECONDS=${T_ROLLBACK_START:-10}

# ---- simulados
count() { local f="$SB/$1"; [[ -f "$f" ]] && cat "$f" || echo 0; }
bump()  { echo $(( $(count "$1") + 1 )) > "$SB/$1"; }
sleep() { bump polls; bump polls_since_restart; command sleep "${SLEEP_REAL:-0}"; }
journalctl() { :; }
web_curl() { local out=""; while (($#)); do [[ "$1" == "-o" ]] && out="$2"; shift; done
  case "$out" in *index.html) echo '<trazo-root>' > "$out";; *setup.json) echo '{"setupRequired":false}' > "$out";; esac; return 0; }
healthy_now() { # versión nueva: restart nº1; rollback: restart nº2
  local n; n=$(count restarts_total); local after
  if (( n <= 1 )); then after="${NEW_HEALTH_AFTER:-0}"; else after="${OLD_HEALTH_AFTER:-0}"; fi
  [[ "$after" == "never" ]] && return 1
  (( $(count polls_since_restart) >= after ))
}
systemctl() {
  case "$1" in
    restart) bump restarts_total; echo 0 > "$SB/polls_since_restart"; echo "restart" >> "$SB/events"; command sleep "${RESTART_PAUSE:-0}";;
    stop) echo "stop" >> "$SB/events"; echo inactive > "$SB/stopped";;
    enable|status) :;;
    is-active) [[ ! -f "$SB/stopped" ]];;
    show)
      if [[ "$*" == *ActiveState* ]]; then
        if [[ -f "$SB/stopped" ]]; then echo inactive
        elif (( $(count restarts_total) <= 1 )) && [[ -n "${NEW_FAILED_AFTER:-}" ]] && (( $(count polls_since_restart) >= NEW_FAILED_AFTER )); then echo failed
        else echo active; fi
      else
        if (( $(count restarts_total) <= 1 )) && [[ -n "${NEW_CRASHLOOP_AFTER:-}" ]] && (( $(count polls_since_restart) >= NEW_CRASHLOOP_AFTER )); then echo 3; else echo 0; fi
      fi;;
  esac
}
DEFAULT_READY='{"status":"ready","database":"available","engine":{"status":"valid","configId":1,"source":"Activation","contributionSet":1,"priorityModel":0,"selectionRule":0,"expectedHashes":"matched"}}'
curl() { local url="" out=""; while (($#)); do case "$1" in -o) out="$2"; shift;; http*) url="$1";; esac; shift; done
  case "$url" in
    */health) healthy_now || return 22; echo '{"status":"healthy","service":"trazo-api"}' > "$out";;
    */health/ready) echo "${READY_BODY:-$DEFAULT_READY}" > "$out";;
    */exercises*) echo '{"totalCount":1}' > "$out";;
  esac; return 0; }
systemd-run() { [[ -z "${FUNC_EXIT:-}" ]] || exit "$FUNC_EXIT"; local a path=""; for a in "$@"; do case "$a" in StandardOutput=truncate:*) path="${a#StandardOutput=truncate:}";; esac; done
  if [[ -n "$path" ]]; then echo '{ "passed": true }' > "$path"; else echo '{ "passed": true }'; fi; return "${FUNC_CODE:-0}"; }

trap cleanup EXIT
case "$MODE" in
  deploy|first) recover_interrupted; activate_and_verify; exit 0;;
  recover) recover_interrupted; echo "no-recovery-needed"; exit 0;;
esac
HARNESS
  } > "$sb/harness.sh"
  SCRIPT="$script" bash "$sb/harness.sh" > "$sb/out.txt" 2>&1 &
  echo $! > "$sb/pid"
}
pid_of() { cat "$work/$1/pid"; }
finish() { wait "$(pid_of "$1")" 2>/dev/null; echo $? > "$work/$1/code"; }       # espera y guarda el código de salida
code_of() { cat "$work/$1/code"; }
phase_of() { sed -n 's/^phase=//p' "$work/$1/state/state" 2>/dev/null | head -n 1; }
link_of() { readlink "$work/$1/opt/current" 2>/dev/null | sed "s#.*/##"; }
web_of() { readlink "$work/$1/www/trazo" 2>/dev/null | sed "s#.*/##"; }
events_of() { tr '\n' ' ' < "$work/$1/events" 2>/dev/null; }
out_has() { grep -Fq -- "$2" "$work/$1/out.txt" "$work/$1/state/deploy.log" 2>/dev/null; }
wait_phase() { local n=0; until [[ "$(phase_of "$1")" == "$2" ]]; do sleep 0.05; n=$((n+1)); (( n < 200 )) || return 1; done; }
wait_file() { local n=0; until [[ -e "$1" ]]; do sleep 0.05; n=$((n+1)); (( n < 200 )) || return 1; done; }

# ---- 1. tiempos normales
start_case normal deploy; finish normal
check "arranque normal: despliegue correcto (exit 0), diario done, enlaces a v2" bash -c "[[ $(code_of normal) == 0 && '$(phase_of normal)' == done && '$(link_of normal)' == v2 && '$(web_of normal)' == v2 ]]"

# ---- 2. arranque lento: el proceso vive y tarda 12 intentos; ventana de 30 -> no es un fallo
start_case slow deploy NEW_HEALTH_AFTER=12; finish slow
check "arranque lento (migración larga) dentro de la ventana: NO hay rollback" bash -c "[[ $(code_of slow) == 0 && '$(phase_of slow)' == done && '$(link_of slow)' == v2 ]] && [[ \"$(events_of slow)\" == 'restart ' ]]"

# ---- 3. agotar la ventana con el proceso vivo: rollback inequívoco y mensaje claro
start_case timeout deploy NEW_HEALTH_AFTER=never T_STARTUP=8; finish timeout
check "ventana agotada con el proceso vivo: exit 1, rollback a v1, diario rolled-back" bash -c "[[ $(code_of timeout) == 1 && '$(phase_of timeout)' == rolled-back && '$(link_of timeout)' == v1 && '$(web_of timeout)' == v1 ]]"
check "ventana agotada: el motivo dice que el proceso sigue arrancando" out_has timeout "sigue arrancando"
check "ventana agotada: se espera de verdad la ventana (8 sondeos) y no 12×5 s fijos" bash -c "[[ $(cat "$work/timeout/polls") -ge 7 ]]"

# ---- 4. fallo definitivo: bucle de reinicios -> no espera la ventana completa
start_case crashloop deploy NEW_HEALTH_AFTER=never NEW_CRASHLOOP_AFTER=2 T_STARTUP=30; finish crashloop
check "bucle de reinicios: fallo definitivo (exit 1), rollback, sin esperar la ventana entera" bash -c "[[ $(code_of crashloop) == 1 && '$(phase_of crashloop)' == rolled-back && '$(link_of crashloop)' == v1 && $(cat "$work/crashloop/polls") -lt 15 ]]"
check "bucle de reinicios: el motivo lo dice" out_has crashloop "no arranca"
start_case failedstate deploy NEW_HEALTH_AFTER=never NEW_FAILED_AFTER=1; finish failedstate
check "unidad en estado failed: fallo definitivo y rollback" bash -c "[[ $(code_of failedstate) == 1 && '$(phase_of failedstate)' == rolled-back && '$(link_of failedstate)' == v1 ]]"

# ---- 5. readiness estricta fallida -> rollback; el rollback usa el smoke histórico y vuelve a v1
start_case notready deploy READY_BODY='{"status":"ready","database":"available","engine":{"status":"valid","configId":1,"expectedHashes":"notconfigured"}}'; finish notready
check "hashes no configurados (notconfigured): el despliegue nuevo NO se da por bueno y se revierte" bash -c "[[ $(code_of notready) == 1 && '$(phase_of notready)' == rolled-back && '$(link_of notready)' == v1 ]]"

# ---- 6. rollback que también falla y primer despliegue: servicio parado + diario failed
start_case bothfail deploy NEW_HEALTH_AFTER=never OLD_HEALTH_AFTER=never T_STARTUP=4 T_ROLLBACK_START=4; finish bothfail
check "la versión anterior tampoco arranca: servicio parado y diario failed (REQUIERE INTERVENCIÓN)" bash -c "[[ $(code_of bothfail) == 1 && '$(phase_of bothfail)' == failed && \"$(events_of bothfail)\" == *stop* ]]"
check "diario failed: el mensaje pide intervención" out_has bothfail "REQUIERE INTERVENCIÓN"
start_case first first NEW_HEALTH_AFTER=never T_STARTUP=4; finish first
check "primer despliegue sin versión anterior: servicio parado y diario failed" bash -c "[[ $(code_of first) == 1 && '$(phase_of first)' == failed && \"$(events_of first)\" == *stop* ]]"

# ---- 7. smoke funcional fallido -> rollback; salida inesperada tras activar -> rollback
start_case funcfail deploy FUNC_CODE=1; finish funcfail
check "smoke funcional fallido: rollback a v1 y diario rolled-back" bash -c "[[ $(code_of funcfail) == 1 && '$(phase_of funcfail)' == rolled-back && '$(link_of funcfail)' == v1 ]]"

start_case unexpected deploy FUNC_EXIT=7; finish unexpected
check "salida inesperada (exit 7) con la versión nueva activa y sin verificar: rollback automático" bash -c "[[ $(code_of unexpected) == 1 && '$(phase_of unexpected)' == rolled-back && '$(link_of unexpected)' == v1 ]]"

# ---- 7b. la release fallida se retira tras un rollback correcto (para poder redesplegar el mismo SHA); la anterior no se toca
start_case rmfail deploy FUNC_CODE=1 T_TARGET_CREATED=1; finish rmfail
check "rollback correcto: la release fallida (v2) se retira y la anterior (v1) se conserva" bash -c "[[ $(code_of rmfail) == 1 && '$(phase_of rmfail)' == rolled-back && ! -e '$work/rmfail/opt/releases/v2' && ! -e '$work/rmfail/www/releases/v2' && -d '$work/rmfail/opt/releases/v1' && -d '$work/rmfail/www/releases/v1' ]]"
start_case keepfail deploy FUNC_CODE=1; finish keepfail
check "sin TARGET_CREATED (carpeta no creada por este despliegue) el rollback no borra nada" bash -c "[[ -d '$work/keepfail/opt/releases/v2' ]]"

# ---- 7c. limpieza de una salida con error ANTES de activar: solo borra lo que este despliegue creó
cleanup_case() { # cleanup_case NOMBRE TARGET_CREATED  -> deja en $work/NOMBRE si la carpeta sigue
  local d="$work/$1"; mkdir -p "$d/rel/v9" "$d/web/v9"
  bash -c '
    set +e; source <(sed -n "/# BEGIN deploy-cleanup/,/# END deploy-cleanup/p" "$1" | tr -d "\r")
    TARGET="$2/rel/v9"; WEB_TARGET="$2/web/v9"; NEXT="$2/.n"; WEB_NEXT="$2/.w"; SMOKE_DIR="$2/smoke"; ACTIVATION_STARTED=0; TARGET_CREATED="$3"
    (exit 1); cleanup' _ "$script" "$d" "$2" >/dev/null 2>&1
}
cleanup_case cl0 0; cleanup_case cl1 1
check "salida con error por \"la versión ya existe\" (TARGET_CREATED=0): NO se borra la release existente" bash -c "[[ -d '$work/cl0/rel/v9' && -d '$work/cl0/web/v9' ]]"
check "salida con error tras crear la release (TARGET_CREATED=1): se limpia lo creado" bash -c "[[ ! -e '$work/cl1/rel/v9' && ! -e '$work/cl1/web/v9' ]]"
check "TARGET_CREATED=1 se fija solo después de comprobar que la versión no existe" bash -c "l1=\$(grep -n 'ya existe; no se sobrescriben' '$script' | head -1 | cut -d: -f1); l2=\$(grep -n '^TARGET_CREATED=1' '$script' | head -1 | cut -d: -f1); [[ -n \"\$l1\" && -n \"\$l2\" && \$l1 -lt \$l2 ]]"

# ---- 8. señales durante la verificación: el helper las ignora y termina el trabajo (done)
for sig in INT TERM HUP; do
  start_case "sig$sig" deploy RESTART_PAUSE=2 NEW_HEALTH_AFTER=2
  wait_phase "sig$sig" verifying; kill -"$sig" "$(pid_of "sig$sig")" 2>/dev/null; finish "sig$sig"
  check "SIG$sig durante la verificación: no interrumpe; despliegue completado (done, v2)" bash -c "[[ $(code_of "sig$sig") == 0 && '$(phase_of "sig$sig")' == done && '$(link_of "sig$sig")' == v2 ]]"
done
# señal durante la ventana de arranque lento (p. ej. cancelación mientras migra)
start_case sigmig deploy SLEEP_REAL=0.2 NEW_HEALTH_AFTER=10
wait_file "$work/sigmig/polls_since_restart"; sleep 0.5; kill -TERM "$(pid_of sigmig)" 2>/dev/null; kill -HUP "$(pid_of sigmig)" 2>/dev/null; finish sigmig
check "cancelación (TERM+HUP) mientras el proceso aún migra: el despliegue continúa y se completa" bash -c "[[ $(code_of sigmig) == 0 && '$(phase_of sigmig)' == done ]]"
# señal con despliegue que falla: el rollback también se completa
start_case sigfail deploy RESTART_PAUSE=2 NEW_HEALTH_AFTER=never T_STARTUP=4
wait_phase sigfail verifying; kill -TERM "$(pid_of sigfail)" 2>/dev/null; finish sigfail
check "SIGTERM con un despliegue que falla: el rollback se completa (rolled-back, v1)" bash -c "[[ $(code_of sigfail) == 1 && '$(phase_of sigfail)' == rolled-back && '$(link_of sigfail)' == v1 ]]"

# ---- 9. SIGKILL (no se puede ignorar): queda un diario abierto y el siguiente arranque lo deshace
start_case kill9 deploy RESTART_PAUSE=5 NEW_HEALTH_AFTER=never
wait_phase kill9 verifying; kill -KILL "$(pid_of kill9)" 2>/dev/null; wait "$(pid_of kill9)" 2>/dev/null
check "SIGKILL durante la verificación: el diario queda en 'verifying' y el enlace en v2 (estado ambiguo VISIBLE)" bash -c "[[ '$(phase_of kill9)' == verifying && '$(link_of kill9)' == v2 ]]"
# segundo arranque del helper sobre el mismo sandbox: recupera
sed -i "s/MODE='deploy'/MODE='recover'/; s/RESTART_PAUSE=5/RESTART_PAUSE=0/" "$work/kill9/harness.sh"
SCRIPT="$script" bash "$work/kill9/harness.sh" > "$work/kill9/out2.txt" 2>&1; echo $? > "$work/kill9/code2"
check "siguiente arranque: deshace la transición interrumpida (exit 1, v1, rolled-back)" bash -c "[[ $(cat "$work/kill9/code2") == 1 && '$(phase_of kill9)' == rolled-back && '$(link_of kill9)' == v1 && '$(web_of kill9)' == v1 ]]"
check "la recuperación deja constancia de la fase interrumpida" grep -Fq "quedó interrumpido en la fase 'verifying'" "$work/kill9/state/deploy.log"
# recuperación idempotente: un tercer arranque no encuentra nada que deshacer
SCRIPT="$script" bash "$work/kill9/harness.sh" > "$work/kill9/out3.txt" 2>&1
check "recuperación idempotente: sin diario abierto no hace nada" grep -Fq "no-recovery-needed" "$work/kill9/out3.txt"

# ---- 10. diario atómico y sin campos que ejecuten nada
check "el diario se escribe con fichero temporal + rename (journal_write)" grep -Eq 'mv -Tf "\$tmp" "\$STATE_FILE"' "$script"
check "el diario no se ejecuta con source (journal_field lo lee con sed)" bash -c "! grep -E '(source|\\.) +\"?\\\$STATE_FILE' '$script'"
check "una sola instancia a la vez: flock no bloqueante sobre el fichero de bloqueo" grep -Fq 'flock -n 9' "$script"
check "ventana de arranque: máximo configurable solo por un fichero de root con rango 60..1800" grep -Fq 'value >= 60 && value <= 1800' "$script"

if [[ "$failures" -ne 0 ]]; then   # diagnóstico: lo que dijeron los primeros arneses
  for d in normal slow timeout kill9; do echo "--- $d: $(cat "$work/$d/code" 2>/dev/null) phase=$(phase_of $d)"; head -25 "$work/$d/out.txt" 2>/dev/null; done; echo "--- kill9 recovery: code=$(cat "$work/kill9/code2" 2>/dev/null)"; cat "$work/kill9/out2.txt" 2>/dev/null | head -30; cat "$work/kill9/state/deploy.log" 2>/dev/null | head -10
fi
[[ "$failures" -eq 0 ]] && echo "TODO CORRECTO" || { echo "$failures fallo(s)"; exit 1; }
