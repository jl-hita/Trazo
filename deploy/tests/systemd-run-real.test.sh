#!/usr/bin/env bash
# Prueba REAL de la invocación del smoke funcional con systemd-run (engine_functional_smoke_ok de trazo-deploy-root.sh), con systemd de verdad.
# Pensada para un runner desechable de CI (sudo, systemd como PID 1). Solo crea unidades transitorias propias (trazo-g3test-*, trazo-functional-smoke-*),
# un usuario de prueba y ficheros bajo /opt/trazo-g3test-*; NUNCA toca trazo.service ni ninguna unidad, usuario o ruta de TRAZO. El "dotnet" es un
# script de prueba (no la API): lo que se prueba es la invocación (usuario, entorno, endurecimiento, código de salida, tiempo, limpieza), no el motor.
# Uso: sudo REQUIRE_SYSTEMD=1 bash deploy/tests/systemd-run-real.test.sh      (sin REQUIRE_SYSTEMD, si no hay systemd real, se omite y lo dice)
set -uo pipefail
root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
script="$root/deploy/scripts/trazo-deploy-root.sh"
failures=0
pass() { echo "ok   - $1"; }
fail() { echo "FAIL - $1"; failures=$((failures + 1)); }
check() { local name="$1"; shift; if "$@"; then pass "$name"; else fail "$name"; fi; }

if [[ "$(id -u)" -ne 0 || ! -d /run/systemd/system ]] || ! command -v systemd-run >/dev/null; then
  echo "SKIPPED: hace falta root y systemd real (PID 1); esto NO es una prueba pasada."
  [[ "${REQUIRE_SYSTEMD:-}" == "1" ]] && { echo "FAIL - REQUIRE_SYSTEMD=1 y no hay systemd real"; exit 1; }
  exit 0
fi

base="$(mktemp -d /opt/trazo-g3test-XXXXXX)"; chmod 0755 "$base"
user="trazog3test"
cleanup() {
  systemctl stop trazo-g3test-main.service 2>/dev/null || true
  for u in $(systemctl list-units --all --plain --no-legend 'trazo-functional-smoke-*' | awk '{print $1}'); do systemctl stop "$u" 2>/dev/null || true; done
  userdel "$user" 2>/dev/null || true
  rm -rf "$base" /etc/trazo-g3-probe /usr/local/trazo-g3-probe
}
trap cleanup EXIT
useradd --system --no-create-home --shell /usr/sbin/nologin "$user" 2>/dev/null || true

# "release" falsa y "dotnet" de prueba, legibles por el usuario de prueba
mkdir -p "$base/current"; : > "$base/current/Trazo.Api.dll"
printf 'FAKE_FOO=bar\nFAKE_MODE=ok\n' > "$base/trazo.env"
cat > "$base/fake-dotnet" <<'FAKE'
#!/usr/bin/env bash
case "${FAKE_MODE:-ok}" in
  ok)      printf '{ "passed": true, "env": "%s", "uid": "%s", "cmd": "%s" }\n' "${FAKE_FOO:-}" "$(id -un)" "$*";;
  fail)    echo '{ "passed": false }'; exit 1;;
  crash)   echo 'unhandled' >&2; exit 2;;
  hang)    sleep 300;;
  write)   { echo x > /etc/trazo-g3-probe; } 2>/dev/null && w1=yes || w1=no
           { echo x > /usr/local/trazo-g3-probe; } 2>/dev/null && w2=yes || w2=no
           { echo x > "$HOME/probe"; } 2>/dev/null && w3=yes || w3=no
           printf '{ "passed": true, "wrote": "%s%s%s" }\n' "$w1" "$w2" "$w3";;
esac
FAKE
chmod 0755 "$base/fake-dotnet"; chmod 0644 "$base/trazo.env"

source <(sed -n '/# BEGIN engine-functional-smoke/,/# END engine-functional-smoke/p' "$script" | tr -d '\r')
declare -F engine_functional_smoke_ok >/dev/null || { echo "FAIL: no se encontró engine_functional_smoke_ok"; exit 1; }
SERVICE_USER="$user"; CURRENT="$base/current"; DOTNET_BIN="$base/fake-dotnet"; ENV_FILE="$base/trazo.env"; FUNC_SMOKE_TIMEOUT=120
FUNC_SMOKE_RETRY_SECONDS=1
say() { printf '%s\n' "$*" >> "$base/say.log"; }
mode() { printf 'FAKE_FOO=bar\nFAKE_MODE=%s\n' "$1" > "$base/trazo.env"; }
out="$base/out.json"

# servicio "principal" de mentira para comprobar que nada lo toca
systemd-run --quiet --unit=trazo-g3test-main --property=Type=simple sleep 600
main_pid="$(systemctl show -p MainPID --value trazo-g3test-main.service)"; main_since="$(systemctl show -p ActiveEnterTimestampMonotonic --value trazo-g3test-main.service)"

# 1. ejecución correcta, con el usuario, el fichero de entorno y la salida del comando
mode ok; engine_functional_smoke_ok "$out"; rc=$?
check "ejecución correcta: exit 0 y passed=true" bash -c "[[ $rc == 0 ]] && grep -Eq '\"passed\":[[:space:]]*true' '$out'"
check "corre como el usuario del servicio (no como root)" grep -Fq "\"uid\": \"$user\"" "$out"
check "carga el EnvironmentFile (FAKE_FOO=bar)" grep -Fq '"env": "bar"' "$out"
check "el comando recibido es --engine-functional-smoke" grep -Fq -- '--engine-functional-smoke' "$out"

# 1b. el estilo "fichero" (sin --pipe; salida directa a un fichero por StandardOutput=truncate:) también funciona con systemd real
mode ok; engine_functional_smoke_run "$out" file; rc=$?
check "estilo fichero: exit 0 y passed=true" bash -c "[[ $rc == 0 ]] && grep -Eq '\"passed\":[[:space:]]*true' '$out'"
check "estilo fichero: corre como el usuario del servicio con el EnvironmentFile" bash -c "grep -Fq '\"uid\": \"$user\"' '$out' && grep -Fq '\"env\": \"bar\"' '$out'"
mode write; engine_functional_smoke_run "$out" file
check "estilo fichero: mismo endurecimiento (no escribe en /etc, /usr/local ni HOME)" grep -Fq '"wrote": "nonono"' "$out"
mode fail; engine_functional_smoke_run "$out" file; rc=$?
check "estilo fichero: un check fallido da exit distinto de 0 y passed=false" bash -c "[[ $rc != 0 ]] && grep -Fq 'passed\": false' '$out'"
mode ok

# 2. propagación del código de salida y fallos
mode fail; engine_functional_smoke_ok "$out"; check "comando que falla (exit 1, passed=false): la función devuelve fallo" bash -c "[[ $? != 0 ]]"
mode crash; engine_functional_smoke_ok "$out"; check "comando que muere (exit 2): la función devuelve fallo" bash -c "[[ $? != 0 ]]"
systemd-run --quiet --wait --pipe --collect -p User="$user" /bin/bash -c 'exit 3' >/dev/null 2>&1
check "systemd-run propaga el código de salida real del comando (3)" bash -c "[[ $? == 3 ]]"

# 3. timeout: el comando que no acaba se mata y es un fallo (no una espera indefinida)
mode hang; FUNC_SMOKE_TIMEOUT=4; FUNC_SMOKE_LAUNCH_MAX_SECONDS=2; start=$SECONDS; engine_functional_smoke_ok "$out"; rc=$?; took=$((SECONDS - start)); FUNC_SMOKE_TIMEOUT=120; FUNC_SMOKE_LAUNCH_MAX_SECONDS=10
check "timeout: un comando colgado se corta (fallo) en el tiempo fijado, no antes ni indefinidamente" bash -c "[[ $rc != 0 && $took -ge 3 && $took -le 30 ]]"
check "timeout: no queda unidad viva" bash -c "[[ -z \"\$(systemctl list-units --all --plain --no-legend 'trazo-functional-smoke-*' | awk '{print \$1}')\" ]]"

# 4. proceso que no llega a arrancar y contexto de ejecución imposible
mode ok; DOTNET_BIN="$base/no-existe"; engine_functional_smoke_ok "$out"; check "binario inexistente: fallo" bash -c "[[ $? != 0 ]]"; DOTNET_BIN="$base/fake-dotnet"
SERVICE_USER="usuario-que-no-existe-g3"; engine_functional_smoke_ok "$out"; check "usuario inexistente (el contexto no se puede crear): fallo" bash -c "[[ $? != 0 ]]"; SERVICE_USER="$user"
ENV_FILE="$base/no-existe.env"; engine_functional_smoke_ok "$out"; check "EnvironmentFile inexistente: fallo" bash -c "[[ $? != 0 ]]"; ENV_FILE="$base/trazo.env"

# 5. cancelación del proceso que invoca: la unidad huérfana termina sola (RuntimeMaxSec) y no queda residuo
mode hang; FUNC_SMOKE_TIMEOUT=6
bash -c 'source <(sed -n "/# BEGIN engine-functional-smoke/,/# END engine-functional-smoke/p" "$1" | tr -d "\r"); SERVICE_USER="$2"; CURRENT="$3"; DOTNET_BIN="$4"; ENV_FILE="$5"; FUNC_SMOKE_TIMEOUT=6; engine_functional_smoke_ok "$6"' _ "$script" "$user" "$base/current" "$base/fake-dotnet" "$base/trazo.env" "$out" &
inv=$!; n=0; until [[ -n "$(systemctl list-units --all --plain --no-legend 'trazo-functional-smoke-*' | awk '{print $1}')" ]]; do sleep 0.2; n=$((n+1)); (( n < 50 )) || break; done
kill -KILL "$inv" 2>/dev/null; wait "$inv" 2>/dev/null
n=0; until [[ -z "$(systemctl list-units --all --plain --no-legend 'trazo-functional-smoke-*' | awk '{print $1}')" ]]; do sleep 0.5; n=$((n+1)); (( n < 60 )) || break; done
check "cancelación del invocador (SIGKILL): la unidad huérfana termina sola por RuntimeMaxSec y no queda ninguna" bash -c "[[ -z \"\$(systemctl list-units --all --plain --no-legend 'trazo-functional-smoke-*' | awk '{print \$1}')\" ]]"
FUNC_SMOKE_TIMEOUT=120

# 6. limpieza tras una ejecución normal y ausencia de escrituras persistentes
mode ok; engine_functional_smoke_ok "$out"
check "tras una ejecución normal no queda unidad transitoria" bash -c "[[ -z \"\$(systemctl list-units --all --plain --no-legend 'trazo-functional-smoke-*' | awk '{print \$1}')\" ]]"
mode write; engine_functional_smoke_ok "$out"
check "ProtectSystem=strict + ProtectHome: el comando no puede escribir en /etc, /usr/local ni en el HOME (wrote=nonono)" grep -Fq '"wrote": "nonono"' "$out"
check "no se han creado ficheros de prueba fuera del sandbox" bash -c "[[ ! -e /etc/trazo-g3-probe && ! -e /usr/local/trazo-g3-probe ]]"

# 7. sin interferencia con el servicio principal
check "el servicio 'principal' sigue activo, con el mismo proceso y sin reinicios" bash -c "[[ \"\$(systemctl is-active trazo-g3test-main.service)\" == active && \"\$(systemctl show -p MainPID --value trazo-g3test-main.service)\" == '$main_pid' && \"\$(systemctl show -p ActiveEnterTimestampMonotonic --value trazo-g3test-main.service)\" == '$main_since' ]]"

[[ "$failures" -eq 0 ]] && echo "TODO CORRECTO" || { echo "$failures fallo(s)"; exit 1; }
