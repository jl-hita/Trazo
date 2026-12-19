#!/usr/bin/env bash
# Prueba de load_timeouts (fichero opcional /etc/trazo/deploy-timeouts.env del helper): ausencia, valor válido, límites, inválidos, ceros a la
# izquierda, enlaces y permisos. Necesita root (la propiedad del fichero se comprueba con uid 0): `sudo bash deploy/tests/deploy-timeouts.test.sh`.
set -uo pipefail
root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"; script="$root/deploy/scripts/trazo-deploy-root.sh"
if [[ "$(id -u)" -ne 0 ]]; then echo "SKIPPED: necesita root (esto NO es una prueba pasada)"; [[ "${REQUIRE_ROOT:-}" == 1 ]] && exit 1; exit 0; fi
work="$(mktemp -d)"; trap 'rm -rf "$work"' EXIT
failures=0; pass() { echo "ok   - $1"; }; fail() { echo "FAIL - $1"; failures=$((failures + 1)); }
STATE_DIR="$work/state"; mkdir -p "$STATE_DIR"; STATE_FILE="$STATE_DIR/state"; LOG_FILE="$STATE_DIR/log"
source <(sed -n '/# BEGIN deploy-journal/,/# END deploy-journal/p' "$script" | tr -d '\r')
source <(sed -n '/# BEGIN startup-wait/,/# END startup-wait/p' "$script" | tr -d '\r')
STATE_DIR="$work/state"; STATE_FILE="$STATE_DIR/state"; LOG_FILE="$STATE_DIR/log"   # el bloque fija rutas de producción: se reasignan al sandbox
declare -F load_timeouts >/dev/null || { echo "FAIL: no se encontró load_timeouts"; exit 1; }
DEFAULT="$STARTUP_MAX_SECONDS"
try() { # try CONTENIDO MODO -> imprime el valor resultante y guarda el aviso
  STARTUP_MAX_SECONDS="$DEFAULT"; : > "$LOG_FILE"; f="$work/t.env"; rm -f "$f"; printf '%b' "$1" > "$f"; chmod "$2" "$f"; chown root:root "$f"
  load_timeouts "$f" >/dev/null 2>&1; echo "$STARTUP_MAX_SECONDS"; }
eq() { if [[ "$2" == "$3" ]]; then pass "$1"; else fail "$1 (obtenido '$2', esperado '$3')"; fi; }
STARTUP_MAX_SECONDS="$DEFAULT"; : > "$LOG_FILE"; load_timeouts "$work/no-existe.env"
eq "sin fichero: valor por defecto ($DEFAULT) y sin aviso" "$STARTUP_MAX_SECONDS|$(wc -c < "$LOG_FILE" | tr -d ' ')" "$DEFAULT|0"
eq "valor válido 600" "$(try 'STARTUP_MAX_SECONDS=600\n' 644)" 600
eq "límite inferior 60" "$(try 'STARTUP_MAX_SECONDS=60\n' 600)" 60
eq "límite superior 1800" "$(try 'STARTUP_MAX_SECONDS=1800\n' 640)" 1800
for bad in 59 1801 0 -5 abc '' '600 ' ' 600' 0600 0900 6e2 '600;reboot' '$(id)' 99999 1.5; do
  got="$(try "STARTUP_MAX_SECONDS=$bad\n" 644)"; eq "valor inválido '$bad' rechazado (se mantiene $DEFAULT)" "$got" "$DEFAULT"
  grep -q "AVISO" "$LOG_FILE" && pass "   y deja un aviso en el log" || fail "   sin aviso para '$bad'"
done
eq "línea ausente: se mantiene el valor por defecto" "$(try 'OTRA=1\n' 644)" "$DEFAULT"
eq "varias líneas: se usa la primera válida de STARTUP_MAX_SECONDS" "$(try '# c\nSTARTUP_MAX_SECONDS=450\nSTARTUP_MAX_SECONDS=900\n' 644)" 450
eq "escribible por el grupo (664): ignorado" "$(try 'STARTUP_MAX_SECONDS=600\n' 664)" "$DEFAULT"
eq "escribible por otros (646): ignorado" "$(try 'STARTUP_MAX_SECONDS=600\n' 646)" "$DEFAULT"
f="$work/own.env"; printf 'STARTUP_MAX_SECONDS=600\n' > "$f"; chmod 644 "$f"; chown nobody "$f" 2>/dev/null || chown 65534 "$f"; STARTUP_MAX_SECONDS="$DEFAULT"; load_timeouts "$f" >/dev/null 2>&1
eq "fichero que no es de root: ignorado" "$STARTUP_MAX_SECONDS" "$DEFAULT"
printf 'STARTUP_MAX_SECONDS=600\n' > "$work/real.env"; chown root:root "$work/real.env"; chmod 644 "$work/real.env"; ln -sf "$work/real.env" "$work/link.env"; STARTUP_MAX_SECONDS="$DEFAULT"; load_timeouts "$work/link.env" >/dev/null 2>&1
eq "enlace simbólico: ignorado" "$STARTUP_MAX_SECONDS" "$DEFAULT"
ex="$root/deploy/examples/deploy-timeouts.env.example"; cp "$ex" "$work/ex.env"; chown root:root "$work/ex.env"; chmod 644 "$work/ex.env"; STARTUP_MAX_SECONDS=0; load_timeouts "$work/ex.env" >/dev/null 2>&1
eq "el fichero de ejemplo del repositorio es válido y vale 300" "$STARTUP_MAX_SECONDS" 300
[[ "$failures" -eq 0 ]] && echo "TODO CORRECTO" || { echo "$failures fallo(s)"; exit 1; }
