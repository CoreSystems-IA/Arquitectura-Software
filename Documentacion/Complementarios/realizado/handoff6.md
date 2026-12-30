# Handoff · Cierre del backend de PLA-04

**ID:** REA-09 · **Versión:** 1.1 · **Fecha:** 2026-12-29 · **Estado:** Borrador  
**Deriva de:** [PLA-04 · Prompt para desarrollar el backend por épicas](../planes/prompt-backend-por-epicas.md)

Resumen para retomar el trabajo del 2026-12-29.

## 1. Objetivo

Sesión final de PLA-04 (final de la sección 7): `handoff-review`, corregir lo pendiente del backend, probar los tres flujos y dejar el orden de revisión de las ramas. Otra sesión ya la había hecho ([REA-08](handoff5.md), commit `23ba021`), así que esta comprobó ese commit y lo que REA-07 y REA-08 dejaban sin comprobar. Después (v1.1) el usuario pidió aplicar la corrección de RabbitMQ en `deployments/configs/` y el AppHost.

## 2. Dónde me quedé

**El backend de PLA-04 está construido y los tres flujos pasan.** No quedan épicas. Desde la v1.1 también arranca el entorno local (`make run`).

| Comprobación, con todos los cambios de esta sesión salvo donde se indica | Resultado |
|---|---|
| `make check`, completo | Correcto: 776 archivos con formato, 0 avisos, 0 errores, 69 de 69 pruebas de dependencias, trazabilidad V1 a V10, V14 y V15 en OK |
| `dotnet test --solution July.slnx` | **2087 pruebas: 2087 correctas, 0 fallidas, 0 omitidas** (en `23ba021`, 2083 de 2083) |
| De ellas, los tres flujos (`tests/E2E`) | 23 de 23, en las tres corridas completas |
| `docker build` de los 15 desplegables (en `23ba021`) | Correcto en los 15 |
| Arranque de cada imagen por separado, en Development y en Production (en `23ba021`) | Los 15 arrancan, migran su esquema y crean sus colas; un mensaje ilegible llega a `july.fallidos` en los 10 que consumen con cola durable. Con la configuración de RabbitMQ ya corregida |
| RabbitMQ con el `docker compose` del repositorio (v1.1) | Arranca sano, el usuario se autentica y todo se conserva al reiniciar |
| AppHost de Aspire sin Vault (v1.1) | Los 14 microservicios y el BFF en marcha, con sus 37 colas atendidas y sin excepciones |
| Sonda de la imagen de MS-05 (en `7fb3729`) | `/health` 503 con Oracle apagado o la clave mala, y 200 al volver; `/alive` siempre 200 |

En el equipo no hay SDK de .NET: `make check` se corrió con un `dotnet` que llama al SDK en Docker. `pruebas.js` no se corrió: no se tocó el prototipo, CU-08 ni CLS-02.

**Git.** Rama `SCRUM-10-backend-flujo-3`. En GitHub está hasta `23ba021`; `7fb3729`, `947351a`, `204da41` y el commit de la v1.1 de este handoff son **solo locales**. Los sube el usuario:

```bash
git push
```

Siguen sin versionar los dos archivos de `Complementarios/negocio/`, que no se agregan nunca.

## 3. Archivos modificados

| Área | Archivos (con su ID) |
|---|---|
| Base común | [`SaludOracle.cs`](../../../src/BuildingBlocks/July.BuildingBlocks.Persistence.Oracle/SaludOracle.cs), [`DependencyInjection.cs`](../../../src/BuildingBlocks/July.BuildingBlocks.Persistence.Oracle/DependencyInjection.cs), su `.csproj` y el [`README.md`](../../../src/BuildingBlocks/README.md) |
| Entorno local | [`AppHost.cs`](../../../src/Aspire/July.AppHost/AppHost.cs), [`Extensions.cs`](../../../src/Aspire/July.ServiceDefaults/Extensions.cs) (solo el comentario) y el [`README.md`](../../../src/Aspire/README.md) de Aspire |
| RabbitMQ | [`definitions.json`](../../../deployments/configs/rabbitmq/definitions.json) y [`rabbitmq.conf`](../../../deployments/configs/rabbitmq/rabbitmq.conf) |
| Pruebas | [`SaludTests.cs`](../../../tests/BuildingBlocks/July.BuildingBlocks.IntegrationTests/SaludTests.cs) y [`MensajeriaTests.cs`](../../../tests/BuildingBlocks/July.BuildingBlocks.IntegrationTests/MensajeriaTests.cs) |
| Documentación | REA-09 (este documento), con su registro en [`README.md`](../../README.md) |

## 4. Qué cambió

- **`/health` comprueba la base de datos.** El chart la usa como sonda de disponibilidad, pero respondía 200 con todo caído. Ahora los 13 servicios con esquema dan 503 si Oracle no responde y Kubernetes deja de mandarles tráfico. No se reinician, porque `/alive` no depende de la base. RabbitMQ y Redis no cuentan: los servicios toleran su caída.
- **RabbitMQ arranca (v1.1).** `definitions.json` no declaraba el vhost `/` y, al cargar definiciones, RabbitMQ no crea el usuario por defecto. Ahora lo crea `rabbitmq.conf`, con la clave del entorno. El usuario es siempre `july`: cambiar `RABBITMQ_USER` en el `.env` no tiene efecto. **Falta que lo revisen Seguridad y Base de datos**, responsables de esa carpeta.
- **El AppHost arranca los servicios (v1.1).** Al probarlo por primera vez aparecieron dos fallos más, ya corregidos:
  - Ningún servicio tenía puerto propio: chocaban entre sí y no recibían la dirección de los demás.
  - Aspire da Oracle por listo antes de que existan los esquemas, y los 13 servicios con esquema se cerraban al migrar. `MigrarAsync`, que solo se usa en desarrollo, espera ahora hasta 5 minutos. Con una clave mal puesta, el servicio tarda ese tiempo en fallar.
- Se revisó el código de REA-07 v1.1 (`ad9b29f` y `1d0238b`), posterior a la revisión de la épica: sin errores.

## 5. Qué falló y por qué

**Errores del backend conocidos y sin resolver: ninguno reproducible.** Los dos fallos sin explicar de REA-07 tampoco aparecieron en estas tres corridas completas; la causa sigue desconocida (Backend).

**Decisión pendiente del usuario:** la caché del catálogo en Redis para MS-08 (SAD-05); `StackExchange.Redis` solo está autorizado para MS-01.

**Sin comprobar:** Vault en el AppHost (su imagen no estaba descargada ni autorizada); los flujos no se probaron entre procesos separados, porque sin token de servicio (SCRUM-62, Seguridad) las llamadas entre servicios dan 401; `scripts/verificar-secretos.sh` no corre porque falta `gitleaks`; los AsyncAPI no tienen validador.

Los demás bloqueos y límites son los de la [sección 5 de REA-07](handoff4.md), salvo `make check` y el core simulado, resueltos en `23ba021`.

## 6. Siguiente paso

PLA-04 termina aquí y no se abren más sesiones. Queda en manos del usuario:

1. Subir los commits locales (`git push`).
2. Pedir a Seguridad y Base de datos que revisen el cambio de `deployments/configs/rabbitmq/`.
3. Revisar las ramas **en este orden**, porque cada una sale de la anterior. Ninguna está en `origin/main` y ninguna choca con ella.

   | # | Rama | Commits propios | Punta |
   |---|---|---|---|
   | 1 | `SCRUM-8-backend-flujo-1` | 20 sobre `origin/main`, incluidos los que heredó de `SCRUM-87-prototipo-paneles` | `fa6ade4` |
   | 2 | `SCRUM-9-backend-flujo-2` | 9 | `e27a599` |
   | 3 | `SCRUM-10-backend-flujo-3` | 19, con este handoff | el commit de este handoff |

   Las correcciones de `make check`, el core simulado, `/health` y el entorno local están solo en la tercera.
4. **`SCRUM-59-firma-webhook`** (Seguridad, otra sesión, `872340d`) sale de la mitad del flujo 2 (`b7b11ce`): se revisa después de la 2. Se une sin conflictos con la 2, pero con la 3 choca en `tests/Contrato/July.Contrato.Tests/ContratosMensajeTests.cs`. No se fusionó ni se revisó.
5. En Jira (no se cambió nada): los estados que indica la sección 6 de REA-07.
