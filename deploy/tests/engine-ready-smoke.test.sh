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
plain_calls="$(grep -cE '^\s*if smoke_test; then' "$script")"
[[ "$strict_calls" -ge 1 ]] && echo "ok   - el despliegue nuevo usa smoke_test strict" || { echo "FAIL - el despliegue nuevo no usa smoke_test strict"; failures=$((failures + 1)); }
[[ "$plain_calls" -eq 1 ]] && echo "ok   - el rollback usa el smoke histórico (no exige el bloque engine a la versión anterior)" || { echo "FAIL - el rollback no usa smoke_test sin modo"; failures=$((failures + 1)); }
# Un smoke fallido del despliegue nuevo debe terminar en rollback (que sale con 1).
grep -Eq 'smoke_test strict \|\| \{.*rollback ' "$script" && echo "ok   - un smoke estricto fallido invoca rollback" || { echo "FAIL - el smoke estricto fallido no invoca rollback"; failures=$((failures + 1)); }

[[ "$failures" -eq 0 ]] && echo "TODO CORRECTO" || { echo "$failures fallo(s)"; exit 1; }
