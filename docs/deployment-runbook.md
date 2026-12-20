# Runbook de despliegue de TRAZO en weirdfish

Despliegue del backend, **solicitado de forma explícita** (ver [ci-and-deployment.md](ci-and-deployment.md)), con el mismo patrón que DietoExpress: un runner self-hosted de GitHub Actions compila, prueba y publica; un helper root con sudoers acotado activa la release de forma atómica y hace rollback automático si falla el smoke test.

```
Run workflow «Deploy TRAZO» (commit de main validado por Backend CI) → Actions (runner en weirdfish) → /tmp/trazo-backend + /tmp/trazo-frontend (Angular)
   → sudo trazo-deploy <sha> → /opt/trazo/releases/<sha> ← /opt/trazo/current
   → systemd trazo.service (127.0.0.1:5001) ← Nginx :80/:443 (sirve /var/www/trazo; envía a la API /api, /health y sus páginas públicas) ← Internet
```

Alcance: el workflow despliega el API y el frontend Angular de administración (incluye el asistente de primer arranque), servido por Nginx desde `/var/www/trazo`.

## Tareas únicas (las haces tú en weirdfish y en el router)

### 1. DNS
Crea el subdominio `trazo` en DuckDNS apuntando a la misma IP pública que `jlhitap`. El router ya reenvía 80/443 a weirdfish; **no** abras el 5001. Comprueba: `nslookup trazostrength.duckdns.org`.

Si prefieres otro hostname, cámbialo en `deploy/scripts/trazo-deploy-root.sh` (`PUBLIC_HOST`), `deploy/nginx/trazo*.conf`, `deploy/scripts/install-trazo-nginx.sh` y `AllowedHosts` del env.

### 2. PostgreSQL (rol y base exclusivos)
```bash
sudo -u postgres psql -c "CREATE ROLE trazo_app LOGIN PASSWORD 'UNA_CONTRASEÑA_LARGA'"
sudo -u postgres psql -c "CREATE DATABASE trazo OWNER trazo_app"
```

### 3. Runtime .NET
`/usr/bin/dotnet --list-runtimes` debe listar `Microsoft.AspNetCore.App 10.x` (ya requerido por DietoExpress si usa .NET 10).

### 4. Bootstrap del servidor
```bash
git clone https://github.com/jl-hita/Trazo.git ~/trazo-bootstrap
cd ~/trazo-bootstrap
sudo bash deploy/scripts/bootstrap-trazo-server.sh
```
Crea el usuario `trazo`, `/opt/trazo`, `/var/lib/trazo/data-protection-keys`, `/etc/trazo/trazo.env` (con JWT e import key aleatorios), la unidad systemd, el vhost Nginx y el helper `/usr/local/sbin/trazo-deploy` con su regla sudoers. Revisa los scripts antes de ejecutarlos como root. También instala Java 17 y las Android Command-line Tools oficiales (con SHA-256 fijado), configura R8 Retrace en `/opt/android-sdk/cmdline-tools/latest/bin/retrace`, crea el directorio privado `/var/lib/trazo/r8-mappings` y añade a `trazo.env` `Diagnostics__MappingsPath`, `Diagnostics__RetraceExecutable` y una `Diagnostics__MappingUploadKey` aleatoria. El bootstrap conserva los valores que ya existan.

Después edita `/etc/trazo/trazo.env` solo para la contraseña de BD. Google, SMTP y la cuenta superadmin se configuran desde el asistente de primer arranque del frontend (ver `docs/configuration-and-deployment.md`, sección 3.1): complétalo **inmediatamente** tras el primer despliegue, porque quien llegue primero a la URL pública se queda con la instalación.

### 5. Runner de GitHub Actions
Es un runner **por repositorio**: el de DietoExpress no sirve para TRAZO. Instala otro, en su propio directorio y con su propio servicio, como el usuario sin privilegios `trazo-runner` (lo crea `provision-trazo-deploy.sh`; no pertenece a `wheel` ni tiene sudo general):

1. GitHub → `jl-hita/Trazo` → Settings → Actions → Runners → **New self-hosted runner** → Linux x64. GitHub muestra los comandos y el token de registro (caduca en 1 hora).
2. ```bash
   sudo install -d -o trazo-runner -g trazo-runner /opt/actions-runner-trazo && cd /opt/actions-runner-trazo   # en /opt, no en /home: con SELinux Enforcing systemd no ejecuta runsvc.sh desde user_home_t
   # descargar y extraer según las instrucciones de GitHub, luego:
   ./config.sh --url https://github.com/jl-hita/Trazo --token <TOKEN> --name weirdfish-trazo
   sudo ./svc.sh install trazo-runner && sudo ./svc.sh start
   ```
   Las etiquetas por defecto (`self-hosted`, `Linux`, `X64`) coinciden con el workflow.

3. En GitHub → `jl-hita/Trazo` → Settings → Secrets and variables → Actions, crea el secret `TRAZO_DIAGNOSTICS_UPLOAD_KEY` con el mismo valor de `Diagnostics__MappingUploadKey` de `/etc/trazo/trazo.env`. No lo pegues en issues ni en el repositorio. Sin ese secret la release Android se publica, pero el paso de subida del mapping se omite y los tickets de esa versión seguirán ofuscados.
4. Requisitos: `git`, `curl`, `rsync`, `python3` y salida a Internet (descarga el SDK .NET).

### 6. Primer despliegue
Con todo lo anterior, el primer despliegue se solicita a mano: **Actions → Deploy TRAZO → Run workflow** con el id completo (40 caracteres) de un commit de `main` cuyo Backend CI haya terminado en verde. Fusionar en `main` ya **no** despliega. El despliegue aplica las migraciones EF y el seed al arrancar y solo se da por bueno si responden `/health`, `/health/ready` y `/api/v1/exercises`.

### 7. HTTPS
Con el DNS resuelto y el 80 abierto:
```bash
sudo certbot --nginx -d trazostrength.duckdns.org
```
Verifica desde fuera de tu red (p. ej. datos móviles):
```bash
curl https://trazostrength.duckdns.org/health
curl "https://trazostrength.duckdns.org/api/v1/exercises?pageSize=1"
```

### 8. Tras el primer arranque
- Si usaste `BootstrapAdmin__*` en lugar del asistente, comprueba que el superadmin inicia sesión y **borra** esas tres variables de `trazo.env`; `sudo systemctl restart trazo`.
- Haz copia de seguridad de la base `trazo`, `/var/lib/trazo/data-protection-keys` (sin esas claves se pierden los secretos 2FA) y `/var/lib/trazo/r8-mappings` (conserva los mappings históricos para poder reprocesar tickets pendientes).
- Compila Android con `-PapiScheme=https -PapiHost=trazostrength.duckdns.org -PapiPort=443`.

## nginx

El sitio está en el repo (`deploy/nginx/trazo-site.conf` y las cabeceras de seguridad). El despliegue automático **no** toca nginx.
Cuando cambie, o si el paso «Check public routes» del despliegue avisa, ejecuta en el servidor (no sirve la copia del
runner: al acabar el despliegue queda en la rama del catálogo):

```bash
git -C ~/trazo-repo pull --ff-only   # la primera vez: git clone https://github.com/jl-hita/Trazo.git ~/trazo-repo
sudo bash ~/trazo-repo/deploy/scripts/install-trazo-nginx.sh
```

Regenera `/etc/nginx/conf.d/trazo.conf` conservando las líneas de certbot, comprueba la configuración y las rutas públicas, y
restaura la anterior si algo falla (copias en `/var/backups/trazo-nginx`). No edites a mano la copia del servidor.

Para los App Links añade a `/etc/trazo/trazo.env` la huella SHA-256 del certificado de firma de Play (Play Console, Integridad de la
app) y, si instalas fuera de Play, la del certificado de subida, separadas por comas, y reinicia `trazo`:

```
AppLinks__Sha256Fingerprints=AA:BB:...,CC:DD:...
```

## Operación

| Acción | Comando |
|---|---|
| Estado / logs | `systemctl status trazo` · `journalctl -u trazo -f` |
| Release activa | `readlink -f /opt/trazo/current` |
| Rollback manual | `sudo ln -sfn /opt/trazo/releases/<sha-anterior> /opt/trazo/current && sudo systemctl restart trazo` |
| Cambiar configuración | Google/SMTP: pantalla Settings del admin (sin reinicio). Resto: editar `/etc/trazo/trazo.env` y `sudo systemctl restart trazo` |

Se conservan las 5 últimas releases. El rollback revierte el código, **no** el esquema: las migraciones deben ser compatibles hacia atrás con la release anterior, y conviene respaldar la BD antes de desplegar migraciones destructivas.

Backups diarios cifrados de la BD y los secretos a Google Drive, y cómo restaurarlos: [docs/backups.md](backups.md).

## Seguridad del diseño
- El runner (`trazo-runner`) no escribe en `/opt/trazo`; solo puede invocar `trazo-deploy` con un SHA validado, y no comparte usuario con ninguna persona.
- Un runner que ya corra como `joso` se traslada con `sudo bash deploy/scripts/migrate-trazo-runner.sh` (con el repositorio actualizado y sin despliegues en curso). Hecho en el servidor el 2026-12-01.
- El servicio corre como `trazo`, sin shell, con `ProtectSystem=strict` y escritura solo en `/var/lib/trazo`.
- Los secretos viven únicamente en `/etc/trazo/trazo.env` (0640 root:trazo); nada en el repositorio ni en el runner.
- Kestrel escucha solo en `127.0.0.1:5001`; Nginx es la única entrada pública.
- Los workflows se ejecutan en tu servidor: no permitas que PRs de terceros disparen jobs en el runner (el workflow de despliegue solo se activa de forma manual, desde la definición de `main`, y valida el commit antes de tocar nada).

## Monitor externo
El workflow `Uptime monitor` consulta cada 10 minutos, desde los runners de GitHub, `https://<host>/health/ready` (tres intentos) y la caducidad del certificado (aviso con menos de 14 días). Si falla, el trabajo queda en rojo y GitHub avisa por correo y en su app móvil. Para un aviso propio al móvil, crea el secret `MONITOR_NOTIFY_URL` (una URL a la que se hace POST, p. ej. un tema secreto de ntfy): solo se avisa al caer y al recuperarse. El host se cambia con la variable de repositorio `MONITOR_HOST` (por defecto `trazostrength.duckdns.org`). GitHub desactiva los workflows programados tras 60 días sin actividad en el repositorio.
