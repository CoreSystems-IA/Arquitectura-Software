# deployments/docker-compose

> **Estado:** Ya tiene una primera versión, escrita y compilada antes de tiempo; queda **en pausa** hasta su etapa y se revisa entonces. Le corresponde la **etapa 0-B (configuración)** ([SAD-07, sección 10](../../Documentacion/Complementarios/planes/plan-organizacion-monorepositorio.md#10-plan-de-migración-por-etapas)).

`docker-compose.infrastructure.yaml` (Oracle Free, RabbitMQ, Redis y Vault; WSO2 en el perfil `wso2`) y, desde la etapa 1, `docker-compose.services.yaml`. Solo plantillas `.env.sample`; los `.env` reales no se versionan. Responsable: Seguridad.

## Oracle local · SCRUM-51

Desde la raíz, completar `deployments/docker-compose/.env` a partir de `.env.sample` si aún no existe. Con la imagen predeterminada del equipo se usa `make infra-up`. Si la instalación ya usa **23-slim**, pasar siempre el override indicado abajo. El objetivo espera hasta 900 segundos y comprueba las conexiones cuando todos los servicios están sanos. Usar únicamente una red local de desarrollo protegida. El Compose compartido publica puertos en todas las interfaces.

En el equipo donde falló `23-slim-faststart` con ORA-01122, ORA-01110 y ORA-01200 sobre `sysaux01.dbf`, se conserva el volumen funcional con `23-slim`. La causa original sigue sin confirmar. No alternar imágenes sobre ese volumen, arrancar Aspire en paralelo ni usar `down -v`.

```powershell
$override = Join-Path $env:TEMP 'july-oracle-local.override.yaml'
if (!(Test-Path -LiteralPath $override)) {
    "services:`n  oracle:`n    image: gvenzl/oracle-free:23-slim" |
        Set-Content -LiteralPath $override -Encoding ascii
}
$compose = @('-f', 'deployments/docker-compose/docker-compose.infrastructure.yaml',
             '-f', $override, '--env-file', 'deployments/docker-compose/.env')
$imagen = docker compose @compose config --images oracle
if ($LASTEXITCODE -ne 0 -or $imagen -ne 'gvenzl/oracle-free:23-slim') { throw 'Revisar override' }
docker compose @compose up -d --no-recreate --wait --wait-timeout 900 oracle
if ($LASTEXITCODE -ne 0) { throw 'Oracle no está listo' }
Get-Content -Raw scripts/verificar-oracle.sh | docker compose @compose exec -T oracle bash -s
if ($LASTEXITCODE -ne 0) { throw 'Falló la comprobación de esquemas' }
```

Con GNU Make y Bash, `make infra-up OVERRIDE_INF="/ruta/al/override.yaml"` incluye también RabbitMQ, Redis y Vault. Un fallo del broker impide completar el objetivo. En DBeaver usar `localhost:1521/FREEPDB1` como servicio. Reservar SYSTEM para administración. Ver la [guía de permisos y pruebas](../../Documentacion/Complementarios/realizado/oracle-local.md).
