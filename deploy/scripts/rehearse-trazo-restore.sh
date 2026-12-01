#!/usr/bin/env bash
set -Eeuo pipefail
umask 077

# Ensayo de restauración de la última copia de TRAZO sin tocar producción.
# Descarga la última copia de Drive, la descifra, la restaura en la base de prueba
# "trazo_restore_test", la compara con la base viva, comprueba que las claves de
# Data Protection de la copia son las que usa el servidor y mide cada paso.
# Al terminar borra la base de prueba, los ficheros extraídos (llevan secretos en
# claro) y la clave privada que se le pasó.
#
#   scp trazo-backup.key joso@servidor:/dev/shm/trazo-backup.key      # tmpfs: no toca disco
#   ssh -t joso@servidor 'sudo bash ~/trazo-repo/deploy/scripts/rehearse-trazo-restore.sh /dev/shm/trazo-backup.key'
#
# No arranca la API contra la copia: con los secretos de producción enviaría
# avisos y consultaría servicios reales. La comprobación de las claves es por contenido.
[[ "$(id -u)" -eq 0 ]] || { echo "ERROR: ejecutar como root." >&2; exit 1; }
identity="${1:-}"
[[ -f "$identity" ]] || { echo "Uso: sudo bash $0 /ruta/a/la/clave-privada-age" >&2; exit 2; }

DB="trazo_restore_test"
LIVE_DB="trazo"
KEYS_DIR="/var/lib/trazo/data-protection-keys"
workdir="$(mktemp -d /var/tmp/trazo-rehearsal.XXXXXX)"
report=()
failed=0

cleanup() {
  local status=$?
  runuser -u postgres -- psql -q -c "DROP DATABASE IF EXISTS \"$DB\"" >/dev/null 2>&1 || true
  rm -rf -- "$workdir"
  shred -u "$identity" 2>/dev/null || rm -f -- "$identity"
  echo ">> Limpieza hecha: base de prueba borrada, ficheros extraídos y clave privada eliminados."
  exit "$status"
}
trap cleanup EXIT

now() { date +%s; }
step() { echo; echo "== $*"; }
note() { report+=("$*"); }

T0="$(now)"

step "1. Descargar, descifrar y restaurar la última copia"
t="$(now)"
/usr/local/bin/trazo-restore --identity "$identity" --from-drive latest --workdir "$workdir" --db "$DB"
note "Restauración (descarga, descifrado y pg_restore): $(( $(now) - t )) s"
copy="$(ls "$workdir"/trazo-*.tar.age | head -n1)"
note "Copia: $(basename "$copy"), $(du -h "$copy" | cut -f1)"

step "2. Comparar la base restaurada con la base viva (filas por tabla)"
counts_sql="SELECT table_name || ' ' || (xpath('/row/c/text()', query_to_xml(format('select count(*) as c from %I.%I', table_schema, table_name), false, true, '')))[1]::text
            FROM information_schema.tables WHERE table_schema='public' AND table_type='BASE TABLE' ORDER BY 1"
runuser -u postgres -- psql -tA -d "$LIVE_DB" -c "$counts_sql" > "$workdir/live.counts"
runuser -u postgres -- psql -tA -d "$DB" -c "$counts_sql" > "$workdir/restored.counts"
live_tables="$(wc -l < "$workdir/live.counts")"
restored_tables="$(wc -l < "$workdir/restored.counts")"
echo "Tablas: viva $live_tables, restaurada $restored_tables"
note "Tablas: viva $live_tables, restaurada $restored_tables"
[[ "$live_tables" == "$restored_tables" ]] || { failed=1; note "FALLO: distinto número de tablas"; }
# Una copia es de hace horas: la viva puede tener más filas, nunca menos de lo razonable.
while read -r table live_rows; do
  restored_rows="$(awk -v t="$table" '$1==t {print $2}' "$workdir/restored.counts")"
  if [[ -z "$restored_rows" ]]; then
    failed=1; note "FALLO: falta la tabla $table en la copia"
  elif [[ "$restored_rows" != "$live_rows" ]]; then
    echo "  $table: viva $live_rows, copia $restored_rows"
    note "Diferencia en $table: viva $live_rows, copia $restored_rows"
    (( restored_rows <= live_rows )) || { failed=1; note "FALLO: $table tiene más filas en la copia que en la base viva"; }
  fi
done < "$workdir/live.counts"
users_live="$(runuser -u postgres -- psql -tA -d "$LIVE_DB" -c 'select count(*) from users' 2>/dev/null || echo '?')"
users_copy="$(runuser -u postgres -- psql -tA -d "$DB" -c 'select count(*) from users' 2>/dev/null || echo '?')"
note "Usuarios: viva $users_live, copia $users_copy"

step "3. Claves de Data Protection de la copia frente a las del servidor"
copy_keys="$workdir/payload/files/var/lib/trazo/data-protection-keys"
if [[ -d "$copy_keys" ]]; then
  ( cd "$KEYS_DIR" && sha256sum -- *.xml 2>/dev/null | sort -k2 ) > "$workdir/live.keys" || true
  ( cd "$copy_keys" && sha256sum -- *.xml 2>/dev/null | sort -k2 ) > "$workdir/copy.keys" || true
  live_n="$(wc -l < "$workdir/live.keys")"; copy_n="$(wc -l < "$workdir/copy.keys")"
  missing="$(comm -23 "$workdir/live.keys" "$workdir/copy.keys" | wc -l)"
  echo "Claves: servidor $live_n, copia $copy_n, sin copia $missing"
  note "Claves de Data Protection: servidor $live_n, copia $copy_n, ausentes en la copia $missing"
  [[ "$copy_n" -gt 0 && "$missing" == 0 ]] || { failed=1; note "FALLO: la copia no contiene todas las claves del servidor"; }
else
  failed=1; note "FALLO: la copia no incluye data-protection-keys"
fi
[[ -f "$workdir/payload/files/etc/trazo/trazo.env" ]] && note "trazo.env presente en la copia" || { failed=1; note "FALLO: falta trazo.env en la copia"; }

TOTAL=$(( $(now) - T0 ))
step "Resultado"
printf '%s\n' "${report[@]}"
echo "Tiempo total: $TOTAL s"
if (( failed )); then echo "ENSAYO FALLIDO"; exit 1; fi
echo "ENSAYO CORRECTO"
