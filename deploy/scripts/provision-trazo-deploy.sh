#!/usr/bin/env bash
set -Eeuo pipefail

# Instala (o actualiza) el helper privilegiado de despliegue y su regla sudoers. Ejecutar como root, indicando el helper revisado:
#   sudo bash provision-trazo-deploy.sh /ruta/absoluta/trazo-deploy-root.sh
#
# La instalación es ATÓMICA y RECUPERABLE (ver atomic_install): el destino solo cambia con un rename sobre un fichero ya completo,
# verificado y con sus permisos; la versión anterior queda guardada y se restaura sola si la comprobación posterior falla.

# BEGIN atomic-install
# acquire_provision_lock FICHERO: un solo provisionador a la vez (flock no bloqueante; el descriptor 8 se mantiene hasta que acaba el proceso).
acquire_provision_lock() {
  exec 8>"$1" || return 1
  flock -n 8 || { echo "ERROR: ya hay otra reprovisión en curso." >&2; return 1; }
}

# atomic_install ORIGEN DESTINO MODO PROPIETARIO(user:group o "") DIRECTORIO_DE_COPIAS VALIDADOR...
#   1. ORIGEN: ruta absoluta de un fichero regular (no un enlace); se calcula su SHA-256.
#   2. Se copia a un temporal OCULTO EN EL MISMO DIRECTORIO que el destino (mismo sistema de archivos => el rename es atómico) y se
#      comprueba que lo copiado tiene el mismo SHA-256.
#   3. Se valida el temporal (VALIDADOR FICHERO: bash -n, visudo -cf...), se fijan MODO y PROPIETARIO y se comprueba que se aplicaron.
#   4. Se guarda una copia recuperable del destino actual (con su hash en el nombre) y se comprueba.
#   5. mv -T sustituye el destino de golpe: o queda el fichero anterior o el nuevo completo, nunca uno a medias.
#   6. Se vuelve a comprobar SHA-256, modo y propietario del instalado; si falla se restaura la copia anterior (también con rename).
# Deja en ATOMIC_BACKUP la ruta de la copia guardada ("" si no había destino). Devuelve 0 solo si el destino final es el esperado.
ATOMIC_BACKUP=""
atomic_install() {
  local src="$1" dest="$2" mode="$3" owner="$4" backup_dir="$5"; shift 5
  local dir base tmp want got stamp prev_hash restore
  ATOMIC_BACKUP=""
  [[ "$src" == /* && -f "$src" && ! -L "$src" ]] || { echo "ERROR: el origen debe ser una ruta absoluta a un fichero regular, no un enlace." >&2; return 1; }
  dir="$(dirname "$dest")"; base="$(basename "$dest")"
  [[ -d "$dir" ]] || { echo "ERROR: no existe $dir." >&2; return 1; }
  want="$(sha256sum -- "$src" | cut -d' ' -f1)"
  tmp="$(mktemp "$dir/.$base.new.XXXXXX")" || return 1
  if ! { cp -- "$src" "$tmp" \
      && [[ "$(sha256sum -- "$tmp" | cut -d' ' -f1)" == "$want" ]] \
      && "$@" "$tmp" \
      && chmod "$mode" "$tmp" \
      && { [[ -z "$owner" ]] || chown "$owner" "$tmp"; } \
      && [[ "$(stat -c '%a' "$tmp")" == "${mode#0}" || "$(stat -c '%a' "$tmp")" == "$mode" ]] \
      && { [[ -z "$owner" ]] || [[ "$(stat -c '%U:%G' "$tmp")" == "$owner" ]]; }; }; then
    rm -f -- "$tmp"; echo "ERROR: no se pudo preparar $base; el destino no se ha tocado." >&2; return 1
  fi
  sync -f "$tmp" 2>/dev/null || true

  if [[ -f "$dest" ]]; then
    prev_hash="$(sha256sum -- "$dest" | cut -d' ' -f1)"
    stamp="$(date -u +%Y%m%dT%H%M%SZ)"
    install -d -m 0700 "$backup_dir" 2>/dev/null || mkdir -p "$backup_dir"
    ATOMIC_BACKUP="$backup_dir/$base.$stamp.${prev_hash:0:12}"
    if ! { cp -p -- "$dest" "$ATOMIC_BACKUP" && [[ "$(sha256sum -- "$ATOMIC_BACKUP" | cut -d' ' -f1)" == "$prev_hash" ]]; }; then
      rm -f -- "$tmp" "$ATOMIC_BACKUP"; ATOMIC_BACKUP=""; echo "ERROR: no se pudo guardar una copia verificable de $base; el destino no se ha tocado." >&2; return 1
    fi
  fi

  mv -T -- "$tmp" "$dest" || { rm -f -- "$tmp"; echo "ERROR: no se pudo sustituir $base; el destino no se ha tocado." >&2; return 1; }

  got="$(sha256sum -- "$dest" | cut -d' ' -f1)"
  if [[ "$got" != "$want" ]] || { [[ -n "$owner" ]] && [[ "$(stat -c '%U:%G' "$dest")" != "$owner" ]]; } \
     || { [[ "$(stat -c '%a' "$dest")" != "${mode#0}" && "$(stat -c '%a' "$dest")" != "$mode" ]]; }; then
    echo "ERROR: la comprobación posterior de $base no coincide; se restaura la versión anterior." >&2
    if [[ -n "$ATOMIC_BACKUP" ]]; then
      restore="$(mktemp "$dir/.$base.restore.XXXXXX")" && cp -p -- "$ATOMIC_BACKUP" "$restore" && mv -T -- "$restore" "$dest" \
        || echo "CRITICAL: no se pudo restaurar $base; la copia anterior está en $ATOMIC_BACKUP." >&2
    else
      rm -f -- "$dest"
    fi
    return 1
  fi
  return 0
}

# atomic_restore DESTINO COPIA: devuelve una copia guardada al destino con un rename atómico.
atomic_restore() {
  local dest="$1" copy="$2" dir restore
  dir="$(dirname "$dest")"
  restore="$(mktemp "$dir/.$(basename "$dest").restore.XXXXXX")" && cp -p -- "$copy" "$restore" && mv -T -- "$restore" "$dest"
}
# END atomic-install

# Solo se ejecuta como programa; el test carga el bloque anterior con source.
if [[ "${BASH_SOURCE[0]}" == "$0" ]]; then
  [[ "$(id -u)" -eq 0 ]] || { echo "ERROR: ejecutar como root." >&2; exit 1; }
  [[ "$#" -eq 1 ]] || { echo "Uso: sudo bash provision-trazo-deploy.sh /ruta/trazo-deploy-root.sh" >&2; exit 2; }

  SOURCE_HELPER="$1"
  ROOT_HELPER="/usr/local/sbin/trazo-deploy"
  SUDOERS_FILE="/etc/sudoers.d/trazo-deploy"
  RUNNER_USER="trazo-runner"
  BACKUP_DIR="/var/lib/trazo-deploy/helper-backups"

  # Un solo provisionador a la vez.
  install -d -m 0755 /run/lock
  acquire_provision_lock /run/lock/trazo-provision.lock

  # Usuario propio del runner: sin sudo general, sin grupo wheel y sin acceso a los datos de ninguna persona.
  if ! getent passwd "$RUNNER_USER" >/dev/null; then
    useradd --create-home --shell /bin/bash --comment "GitHub Actions runner de TRAZO" "$RUNNER_USER"
    echo "Usuario creado: $RUNNER_USER"
  fi

  install -d -o root -g root -m 0755 /usr/local/sbin
  install -d -o root -g root -m 0700 /var/lib/trazo-deploy
  # Temporales que dejó una reprovisión que murió (SIGKILL): ocultos, no los ve sudo ni se ejecutan.
  rm -f -- /usr/local/sbin/.trazo-deploy.new.* /usr/local/sbin/.trazo-deploy.restore.* /etc/sudoers.d/.trazo-deploy.new.* /etc/sudoers.d/.trazo-deploy.restore.*

  # 1. El helper: bash -n del temporal, modo 0750 root:root, copia de la anterior, rename, comprobación.
  atomic_install "$SOURCE_HELPER" "$ROOT_HELPER" 0750 root:root "$BACKUP_DIR" bash -n
  HELPER_BACKUP="$ATOMIC_BACKUP"

  # 2. La regla sudoers: se genera, se valida con visudo -cf y se instala igual de atómica; después visudo -c global.
  rule="$(mktemp)"
  trap 'rm -f -- "$rule"' EXIT
  cat > "$rule" <<'RULE'
# El runner de TRAZO solo puede ejecutar el helper con un identificador de
# versión validado; no obtiene sudo para comandos genéricos.
trazo-runner ALL=(root) NOPASSWD: /usr/local/sbin/trazo-deploy ^[A-Za-z0-9._-]{7,80}$
RULE
  if atomic_install "$rule" "$SUDOERS_FILE" 0440 root:root "$BACKUP_DIR" visudo -cf && visudo -c >/dev/null; then
    :
  else
    echo "ERROR: la regla sudoers no es válida; se restaura la anterior y también el helper anterior." >&2
    [[ -z "$ATOMIC_BACKUP" ]] || atomic_restore "$SUDOERS_FILE" "$ATOMIC_BACKUP" || true
    [[ -z "$HELPER_BACKUP" ]] || atomic_restore "$ROOT_HELPER" "$HELPER_BACKUP" || true
    visudo -c >/dev/null || echo "CRITICAL: sudoers sigue inválido; revísalo a mano." >&2
    exit 1
  fi

  echo "Helper instalado: $ROOT_HELPER (sha256 $(sha256sum "$ROOT_HELPER" | cut -d' ' -f1))"
  echo "Regla sudoers instalada: $SUDOERS_FILE"
  [[ -z "$HELPER_BACKUP" ]] || echo "Copia del helper anterior: $HELPER_BACKUP"
fi
