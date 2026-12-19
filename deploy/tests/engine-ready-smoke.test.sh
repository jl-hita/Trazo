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
functional() { # functional ok|fail "nombre" exit_code 'salida'
  local want="$1" name="$2" code="$3" body="$4"
  systemd-run() { printf '%s' "$body"; return "$code"; }
  if engine_functional_smoke_ok "$work/functional.json" >/dev/null 2>&1; then got=ok; else got=fail; fi
  if [[ "$got" == "$want" ]]; then echo "ok   - $name"; else echo "FAIL - $name (esperado $want, obtenido $got)"; failures=$((failures + 1)); fi
}
functional ok   "smoke funcional correcto (exit 0 y passed=true)" 0 '{ "passed": true, "checks": [] }'
functional fail "un check fallido (exit 1, passed=false)" 1 '{ "passed": false, "checks": [] }'
functional fail "no pudo ejecutarse (exit 2)" 2 '{"passed":false,"error":"SqlException"}'
functional fail "exit 0 pero sin passed=true (salida inesperada)" 0 'Hello'
functional fail "exit 0 con passed=false" 0 '{ "passed": false }'
functional fail "systemd-run agotado o ausente (exit 1, sin salida)" 1 ''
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
