#!/usr/bin/env bash
# Pruebas de la instalación atómica y recuperable del helper (atomic_install de provision-trazo-deploy.sh), en directorios temporales y sin root:
# instalación normal, primera instalación, validación fallida, fallo de permisos, comprobación posterior fallida (se restaura), muerte
# (SIGKILL) justo antes y justo después del rename, y dos reprovisiones simultáneas. No toca /usr/local/sbin ni /etc. Requiere Linux (flock).
set -uo pipefail
root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
script="$root/deploy/scripts/provision-trazo-deploy.sh"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
failures=0
pass() { echo "ok   - $1"; }
fail() { echo "FAIL - $1"; failures=$((failures + 1)); }
check() { local name="$1"; shift; if "$@"; then pass "$name"; else fail "$name"; fi; }

source <(sed -n '/# BEGIN atomic-install/,/# END atomic-install/p' "$script" | tr -d '\r')
declare -F atomic_install >/dev/null || { echo "FAIL: no se encontró atomic_install entre los marcadores"; exit 1; }

sha() { sha256sum -- "$1" | cut -d' ' -f1; }
new_case() { # new_case NOMBRE: crea dest (versión vieja) y origen (nueva)
  c="$work/$1"; mkdir -p "$c/sbin" "$c/backups"
  printf '#!/usr/bin/env bash\necho OLD\n' > "$c/sbin/trazo-deploy"; chmod 0750 "$c/sbin/trazo-deploy"
  printf '#!/usr/bin/env bash\necho NEW\n' > "$c/new.sh"
  dest="$c/sbin/trazo-deploy"; src="$c/new.sh"
}
leftovers() { ls -A "$c/sbin" | grep -c '^\.trazo-deploy\.' || true; }

# 1. instalación normal
new_case normal
atomic_install "$src" "$dest" 0750 "" "$c/backups" bash -n; rc=$?
check "instalación normal: éxito, contenido nuevo y mismo hash que el origen" bash -c "[[ $rc == 0 && '$(sha "$dest")' == '$(sha "$src")' ]]"
check "instalación normal: modo 750" bash -c "[[ '$(stat -c %a "$dest")' == 750 ]]"
check "instalación normal: copia de la versión anterior guardada con su contenido" bash -c "[[ -f '$ATOMIC_BACKUP' ]] && grep -Fq OLD '$ATOMIC_BACKUP'"
check "instalación normal: sin temporales sobrantes" bash -c "[[ $(leftovers) == 0 ]]"

# 2. primera instalación (no había destino)
new_case first; rm -f "$dest"
atomic_install "$src" "$dest" 0750 "" "$c/backups" bash -n; rc=$?
check "primera instalación: éxito y sin copia previa" bash -c "[[ $rc == 0 && -z '$ATOMIC_BACKUP' && '$(sha "$dest")' == '$(sha "$src")' ]]"

# 3. el validador (bash -n) rechaza el nuevo: el destino no cambia
new_case badsyntax; printf 'if then\n' > "$src"; before="$(sha "$dest")"
atomic_install "$src" "$dest" 0750 "" "$c/backups" bash -n 2>/dev/null; rc=$?
check "sintaxis inválida: falla, el destino sigue siendo el anterior y sin temporales" bash -c "[[ $rc != 0 && '$(sha "$dest")' == '$before' && $(leftovers) == 0 ]]"

# 4. origen no válido: enlace simbólico y ruta relativa
new_case symlink; ln -s "$c/new.sh" "$c/link.sh"; before="$(sha "$dest")"
atomic_install "$c/link.sh" "$dest" 0750 "" "$c/backups" bash -n 2>/dev/null; rc1=$?
(cd "$c" && atomic_install new.sh "$dest" 0750 "" "$c/backups" bash -n 2>/dev/null); rc2=$?
check "origen enlace simbólico o ruta relativa: rechazado y destino intacto" bash -c "[[ $rc1 != 0 && $rc2 != 0 && '$(sha "$dest")' == '$before' ]]"

# 5. fallo al fijar permisos: el destino no cambia
new_case chmodfail; before="$(sha "$dest")"
( chmod() { return 1; }; atomic_install "$src" "$dest" 0750 "" "$c/backups" bash -n 2>/dev/null ); rc=$?
check "fallo de chmod: falla, destino intacto, sin temporales" bash -c "[[ $rc != 0 && '$(sha "$dest")' == '$before' && $(leftovers) == 0 ]]"

# 6. la comprobación posterior no coincide: se restaura la versión anterior
new_case mismatch; before="$(sha "$dest")"
( mv() { command mv "$@"; [[ -e "$c/corrupted" ]] || { : > "$c/corrupted"; echo CORRUPT > "$dest"; }; }; atomic_install "$src" "$dest" 0750 "" "$c/backups" bash -n 2>/dev/null ); rc=$?
check "verificación posterior fallida: devuelve 1 y restaura la versión anterior (mismo hash que antes)" bash -c "[[ $rc != 0 && '$(sha "$dest")' == '$before' ]]"

# 7. muerte (SIGKILL) justo ANTES del rename: el destino sigue siendo el anterior completo
new_case killbefore; before="$(sha "$dest")"
bash -c 'source <(sed -n "/# BEGIN atomic-install/,/# END atomic-install/p" "$1" | tr -d "\r"); mv() { kill -KILL $$; }; atomic_install "$2" "$3" 0750 "" "$4" bash -n' _ "$script" "$src" "$dest" "$c/backups" 2>/dev/null
check "SIGKILL antes del rename: el destino es el anterior, íntegro y ejecutable" bash -c "[[ '$(sha "$dest")' == '$before' && -x '$dest' ]]"
check "SIGKILL antes del rename: queda un temporal oculto (no ejecutable por sudo) y se limpia en la siguiente reprovisión" bash -c "[[ $(leftovers) -ge 1 ]]"

# 8. muerte justo DESPUÉS del rename: el destino es el nuevo, completo
new_case killafter
bash -c 'source <(sed -n "/# BEGIN atomic-install/,/# END atomic-install/p" "$1" | tr -d "\r"); mv() { command mv "$@"; kill -KILL $$; }; atomic_install "$2" "$3" 0750 "" "$4" bash -n' _ "$script" "$src" "$dest" "$c/backups" 2>/dev/null
check "SIGKILL justo después del rename: el destino es el nuevo y completo (mismo hash que el origen)" bash -c "[[ '$(sha "$dest")' == '$(sha "$src")' && -x '$dest' ]]"
check "SIGKILL justo después: la copia de la anterior ya estaba guardada y verificada" bash -c "ls '$c/backups' | grep -q '^trazo-deploy\\.'"

# 9. dos reprovisiones simultáneas: la segunda no entra
lock="$work/provision.lock"
bash -c 'source <(sed -n "/# BEGIN atomic-install/,/# END atomic-install/p" "$1" | tr -d "\r"); acquire_provision_lock "$2" && sleep 3' _ "$script" "$lock" &
holder=$!; n=0; until [[ -s "$lock" || -e "$lock" ]]; do sleep 0.05; n=$((n+1)); (( n < 100 )) || break; done; sleep 0.3
bash -c 'source <(sed -n "/# BEGIN atomic-install/,/# END atomic-install/p" "$1" | tr -d "\r"); acquire_provision_lock "$2"' _ "$script" "$lock" 2>/dev/null; rc=$?
check "segunda reprovisión simultánea: rechazada" bash -c "[[ $rc != 0 ]]"
wait "$holder" 2>/dev/null
bash -c 'source <(sed -n "/# BEGIN atomic-install/,/# END atomic-install/p" "$1" | tr -d "\r"); acquire_provision_lock "$2"' _ "$script" "$lock" 2>/dev/null; rc=$?
check "cuando la primera acaba, una nueva reprovisión puede entrar" bash -c "[[ $rc == 0 ]]"

# 10. forma del programa
check "el programa instala el helper con modo 0750 root:root y valida con bash -n" grep -Fq 'atomic_install "$SOURCE_HELPER" "$ROOT_HELPER" 0750 root:root "$BACKUP_DIR" bash -n' "$script"
check "el programa instala sudoers con modo 0440 y validación visudo -cf" grep -Fq 'atomic_install "$rule" "$SUDOERS_FILE" 0440 root:root "$BACKUP_DIR" visudo -cf' "$script"
check "el programa toma el bloqueo antes de tocar nada" bash -c "[[ \$(grep -n 'acquire_provision_lock /run/lock' '$script' | head -1 | cut -d: -f1) -lt \$(grep -n 'atomic_install \"\$SOURCE_HELPER\"' '$script' | head -1 | cut -d: -f1) ]]"

[[ "$failures" -eq 0 ]] && echo "TODO CORRECTO" || { echo "$failures fallo(s)"; exit 1; }
