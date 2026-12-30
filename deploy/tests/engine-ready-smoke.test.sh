#!/usr/bin/env bash
# Prueba del smoke estricto de la configuración del motor (engine_ready_ok de trazo-deploy-root.sh) con cuerpos SINTÉTICOS de /health/ready.
# No toca ningún servidor ni arranca nada: extrae la función del script de despliegue y la ejecuta sobre ficheros temporales.
set -uo pipefail
root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
script="$root/deploy/scripts/trazo-deploy-root.sh"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

# shellcheck disable=SC1090
source <(sed -n '/# BEGIN engine-ready-check/,/# END engine-ready-check/p' "$script" | tr -d '\r')
declare -F engine_ready_ok >/dev/null || { echo "FAIL: no se encontró engine_ready_ok entre los marcadores"; exit 1; }

failures=0
expect() { # expect ok|fail "nombre" 'cuerpo'
  local want="$1" name="$2" body="$3"
  printf '%s' "$body" > "$work/body.json"
  if engine_ready_ok "$work/body.json"; then got=ok; else got=fail; fi
  if [[ "$got" == "$want" ]]; then echo "ok   - $name"; else echo "FAIL - $name (esperado $want, obtenido $got)"; failures=$((failures + 1)); fi
}

valid='{"status":"ready","database":"available","engine":{"status":"valid","configId":1,"source":"Activation","contributionSet":1,"priorityModel":0,"selectionRule":0,"expectedHashes":"matched"}}'
expect ok   "configuración válida con hashes coincidentes" "$valid"
expect fail "hashes esperados sin configurar (not-configured no es verificación)" "${valid/matched/notconfigured}"
expect fail "hashes esperados a medias (partial)" "${valid/matched/partial}"
expect fail "configuración sin identificar (sin configId numérico)" "${valid/\"configId\":1/\"configId\":null}"
expect fail "configuración no válida" "${valid/\"status\":\"valid\"/\"status\":\"invalid\"}"
expect fail "versión anterior sin bloque engine" '{"status":"ready","database":"available"}'
expect fail "503 de configuración ausente" '{"status":"unavailable","database":"available","reason":"engine-configuration-missing"}'
expect fail "503 de hash de contribuciones incorrecto" '{"status":"unavailable","database":"available","reason":"engine-configuration-contribution-hash-mismatch"}'
expect fail "cuerpo vacío" ''

# El smoke estricto solo se exige a la versión recién desplegada; el rollback a la anterior usa el smoke histórico.
strict_calls="$(grep -c 'smoke_test strict' "$script")"
plain_calls="$(grep -cE '^\s*if smoke_test "" ' "$script")"
[[ "$strict_calls" -ge 1 ]] && echo "ok   - el despliegue nuevo usa smoke_test strict" || { echo "FAIL - el despliegue nuevo no usa smoke_test strict"; failures=$((failures + 1)); }
[[ "$plain_calls" -eq 1 ]] && echo "ok   - el rollback usa el smoke histórico (no exige el bloque engine a la versión anterior)" || { echo "FAIL - el rollback no usa smoke_test sin modo"; failures=$((failures + 1)); }
# Un smoke fallido del despliegue nuevo debe terminar en rollback (que sale con 1).
grep -Eq 'smoke_test strict \|\| \{.*rollback ' "$script" && echo "ok   - un smoke estricto fallido invoca rollback" || { echo "FAIL - el smoke estricto fallido no invoca rollback"; failures=$((failures + 1)); }

# ---- smoke funcional del motor (engine_functional_smoke_ok), con systemd-run SIMULADO: nada se ejecuta de verdad.
# shellcheck disable=SC1090
source <(sed -n '/# BEGIN engine-functional-smoke/,/# END engine-functional-smoke/p' "$script" | tr -d '\r')
declare -F engine_functional_smoke_ok >/dev/null || { echo "FAIL: no se encontró engine_functional_smoke_ok entre los marcadores"; exit 1; }
SERVICE_USER=trazo; CURRENT=/opt/trazo/current; ENV_FILE=/etc/trazo/trazo.env; DOTNET_BIN=/usr/bin/dotnet
FUNC_SMOKE_RETRY_SECONDS=0
say() { printf '%s\n' "$*" >> "$work/say.log"; }
functional() { # functional ok|fail "nombre" exit_code 'salida'
  local want="$1" name="$2" code="$3" body="$4"
  # La salida del motor va donde diga la llamada: al fichero de StandardOutput (estilo principal) o a la salida estándar (--pipe).
  systemd-run() {
    local a path=""
    for a in "$@"; do case "$a" in StandardOutput=truncate:*) path="${a#StandardOutput=truncate:}";; esac; done
    if [[ -n "$path" ]]; then printf '%s' "$body" > "$path"; else printf '%s' "$body"; fi
    return "$code"
  }
  if engine_functional_smoke_ok "$work/functional.json" >/dev/null 2>&1; then got=ok; else got=fail; fi
  if [[ "$got" == "$want" ]]; then echo "ok   - $name"; else echo "FAIL - $name (esperado $want, obtenido $got)"; failures=$((failures + 1)); fi
}
functional ok   "smoke funcional correcto (exit 0 y passed=true)" 0 '{ "passed": true, "checks": [] }'
functional fail "un check fallido (exit 1, passed=false)" 1 '{ "passed": false, "checks": [] }'
functional fail "no pudo ejecutarse (exit 2)" 2 '{"passed":false,"error":"SqlException"}'
functional fail "exit 0 pero sin passed=true (salida inesperada)" 0 'Hello'
functional fail "exit 0 con passed=false" 0 '{ "passed": false }'
functional fail "systemd-run agotado o ausente (exit 1, sin salida)" 1 ''
# ---- reintentos y diagnóstico ante un fallo de LANZAMIENTO de systemd-run (el fallo "Connection reset by peer" del despliegue del 2026-12-20).
# Mock programable: calls = nº de llamadas; styles = estilo de cada una (--pipe o salida a fichero); launch_fail_until = las N primeras no lanzan.
retry_case() { # retry_case ok|fail "nombre" launch_fail_until calls_esperadas 'cuerpo_si_lanza'
  local want="$1" name="$2" fail_until="$3" want_calls="$4" body="$5"
  calls=0; styles=""; : > "$work/say.log"
  systemd-run() {
    calls=$((calls + 1)); local a path="" pipe=no
    for a in "$@"; do case "$a" in StandardOutput=truncate:*) path="${a#StandardOutput=truncate:}";; --pipe) pipe=yes;; esac; done
    [[ "$pipe" == yes ]] && styles="$styles pipe" || styles="$styles file"
    if (( calls <= fail_until )); then echo "Failed to start transient service unit: Connection reset by peer"; return 1; fi
    if [[ "$pipe" == yes ]]; then printf '%s' "$body"; else printf '%s' "$body" > "$path"; fi
    return 0
  }
  if engine_functional_smoke_ok "$work/functional.json" >/dev/null 2>&1; then got=ok; else got=fail; fi
  if [[ "$got" == "$want" && "$calls" -eq "$want_calls" ]]; then echo "ok   - $name"; else echo "FAIL - $name (esperado $want con $want_calls llamadas; obtenido $got con $calls: $styles)"; failures=$((failures + 1)); fi
}
retry_case ok   "fallo de lanzamiento una vez: el segundo intento (salida a fichero) pasa" 1 2 '{ "passed": true }'
retry_case ok   "fallo de lanzamiento dos veces: el tercer intento usa --pipe y pasa" 2 3 '{ "passed": true }'
retry_case fail "tres fallos de lanzamiento: fallo definitivo tras 3 intentos" 3 3 '{ "passed": true }'
[[ "$styles" == " file file pipe" ]] && echo "ok   - los intentos son fichero, fichero y pipe (en ese orden)" || { echo "FAIL - estilos de intento: $styles"; failures=$((failures + 1)); }
grep -Fq "Connection reset by peer" "$work/say.log" && echo "ok   - el aviso conserva el mensaje de systemd-run también en estilo fichero" || { echo "FAIL - se perdió el mensaje de systemd-run"; failures=$((failures + 1)); }
[[ "$(grep -c 'DIAGNÓSTICO systemd-run: uid=' "$work/say.log")" -eq 3 ]] && echo "ok   - cada fallo de lanzamiento deja su diagnóstico en el log (3)" || { echo "FAIL - diagnósticos registrados: $(grep -c 'DIAGNÓSTICO systemd-run: uid=' "$work/say.log")"; failures=$((failures + 1)); }
retry_case fail "un check fallido (passed=false) es definitivo: NO se reintenta (1 llamada)" 0 1 '{ "passed": false }'
retry_case fail "el motor respondió con error (passed=false, error): NO se reintenta" 0 1 '{"passed":false,"error":"SqlException"}'
retry_case ok   "sin fallos de lanzamiento: una sola llamada" 0 1 '{ "passed": true }'
# El diagnóstico no filtra secretos: solo variables de sesión de una lista fija; nunca el contenido del entorno ni del fichero de entorno.
export SECRETO_DE_PRUEBA="valor-secreto-123"; retry_case fail "diagnóstico con una variable secreta en el entorno" 3 3 '{ "passed": true }'
grep -Fq "valor-secreto-123" "$work/say.log" && { echo "FAIL - el diagnóstico filtró una variable del entorno"; failures=$((failures + 1)); } || echo "ok   - el diagnóstico no vuelca el entorno (solo una lista fija de variables de sesión)"
# Un intento largo ya se ejecutó: no es un fallo de lanzamiento y no se reintenta.
slow_case() { calls=0; systemd-run() { calls=$((calls + 1)); sleep 2; return 1; }; FUNC_SMOKE_LAUNCH_MAX_SECONDS=1; engine_functional_smoke_ok "$work/functional.json" >/dev/null 2>&1; local rc=$?; FUNC_SMOKE_LAUNCH_MAX_SECONDS=10
  [[ "$rc" -ne 0 && "$calls" -eq 1 ]] && echo "ok   - un intento que tarda más que la ventana de lanzamiento no se reintenta" || { echo "FAIL - intento largo: rc=$rc llamadas=$calls"; failures=$((failures + 1)); }; }
slow_case

# El smoke funcional se exige a la versión nueva y NUNCA al rollback; un fallo termina en rollback.
grep -Eq 'engine_functional_smoke_ok .* \|\| \{.*rollback ' "$script" && echo "ok   - un smoke funcional fallido invoca rollback" || { echo "FAIL - el smoke funcional fallido no invoca rollback"; failures=$((failures + 1)); }
func_calls="$(grep -c 'engine_functional_smoke_ok "' "$script")"
[[ "$func_calls" -eq 1 ]] && echo "ok   - el smoke funcional se invoca una sola vez (solo versión nueva)" || { echo "FAIL - el smoke funcional se invoca $func_calls veces"; failures=$((failures + 1)); }
# Orden: primero el smoke estricto de despliegue y después el funcional; el rollback sigue usando solo el smoke histórico.
strict_line="$(grep -n '^\s*smoke_test strict' "$script" | head -1 | cut -d: -f1)"; func_line="$(grep -n '^\s*engine_functional_smoke_ok "' "$script" | head -1 | cut -d: -f1)"
[[ -n "$strict_line" && -n "$func_line" && "$strict_line" -lt "$func_line" ]] && echo "ok   - el funcional va después del smoke estricto" || { echo "FAIL - orden smoke estricto/funcional"; failures=$((failures + 1)); }
# No debe poder ejecutar nada con permisos ampliados ni tocar el entorno de producción.
grep -Eq -- '-p NoNewPrivileges=true' "$script" && grep -Eq -- '-p User="\$SERVICE_USER"' "$script" && echo "ok   - corre como el usuario del servicio y con NoNewPrivileges" || { echo "FAIL - el funcional no corre como el usuario del servicio"; failures=$((failures + 1)); }

[[ "$failures" -eq 0 ]] && echo "TODO CORRECTO" || { echo "$failures fallo(s)"; exit 1; }
