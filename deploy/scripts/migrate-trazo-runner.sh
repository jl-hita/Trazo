#!/usr/bin/env bash
set -Eeuo pipefail

# Mueve el runner de GitHub Actions de TRAZO del usuario "joso" (con sudo y los
# datos personales) a un usuario propio, "trazo-runner", sin privilegios.
# Ejecutar una sola vez como root, con el repositorio ya actualizado:
#   sudo bash deploy/scripts/migrate-trazo-runner.sh
# Si algo falla, deshace el cambio de usuario del servicio.
[[ "$(id -u)" -eq 0 ]] || { echo "ERROR: ejecutar como root." >&2; exit 1; }

REPO="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
RUNNER_USER="trazo-runner"
RUNNER_DIR="/opt/actions-runner-trazo"
UNIT_NAME="actions.runner.jl-hita-Trazo.weirdfish-trazo.service"
UNIT="/etc/systemd/system/$UNIT_NAME"

[[ -f "$UNIT" && -d "$RUNNER_DIR" ]] || { echo "ERROR: no encuentro $UNIT o $RUNNER_DIR." >&2; exit 1; }
grep -q '^User=' "$UNIT" || { echo "ERROR: la unidad no tiene User=." >&2; exit 1; }
if pgrep -f '/usr/local/sbin/trazo-deploy' >/dev/null; then
  echo "ERROR: hay un despliegue en curso; espera a que termine." >&2
  exit 1
fi

OLD_USER="$(sed -n 's/^User=//p' "$UNIT" | head -n1)"
echo ">> Usuario actual del runner: $OLD_USER"

# 1. Usuario sin privilegios (la regla sudoers se cambia al final, cuando el
# runner ya funciona con él).
if ! getent passwd "$RUNNER_USER" >/dev/null; then
  useradd --create-home --shell /bin/bash --comment "GitHub Actions runner de TRAZO" "$RUNNER_USER"
fi
for g in wheel sudo; do
  if getent group "$g" | grep -qw "$RUNNER_USER"; then
    echo "ERROR: $RUNNER_USER no debe pertenecer a $g." >&2
    exit 1
  fi
done

# 2. Parar el runner, traspasarlo y arrancarlo con el usuario nuevo.
systemctl stop "$UNIT_NAME"
rollback() {
  echo "ERROR: restaurando el usuario $OLD_USER del runner." >&2
  sed -i "s/^User=.*/User=$OLD_USER/" "$UNIT"
  chown -R "$OLD_USER:$OLD_USER" "$RUNNER_DIR"
  systemctl daemon-reload
  systemctl start "$UNIT_NAME" || true
}
trap 'rollback' ERR

chown -R "$RUNNER_USER:$RUNNER_USER" "$RUNNER_DIR"
printf '%s\n' "/usr/local/bin:/usr/bin" > "$RUNNER_DIR/.path"
chown "$RUNNER_USER:$RUNNER_USER" "$RUNNER_DIR/.path"
# Restos de despliegues anteriores, que pertenecían al usuario antiguo.
rm -rf /tmp/trazo-backend /tmp/trazo-frontend /tmp/trazo-publish
sed -i "s/^User=.*/User=$RUNNER_USER/" "$UNIT"
command -v restorecon >/dev/null 2>&1 && restorecon -RF "$RUNNER_DIR" || true
systemctl daemon-reload
systemctl start "$UNIT_NAME"
sleep 5
systemctl is-active --quiet "$UNIT_NAME"

# 3. Helper de despliegue y sudoers limitados al usuario nuevo (sustituye la
# regla de joso). Si falla, se vuelve al usuario anterior.
bash "$REPO/deploy/scripts/provision-trazo-deploy.sh" "$REPO/deploy/scripts/trazo-deploy-root.sh"
trap - ERR

echo ">> Runner en marcha como $RUNNER_USER:"
systemctl --no-pager --lines=5 status "$UNIT_NAME" || true
echo ">> Siguiente: lanza un despliegue (Actions → Deploy TRAZO → Run workflow) y comprueba que termina bien."
echo ">> Después, retira \"joso\" de trazo-deploy-atomic.sh y trazo-deploy-root.sh."
