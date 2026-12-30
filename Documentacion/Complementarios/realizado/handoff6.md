# Handoff · Cierre del backend de PLA-04

**ID:** REA-09 · **Versión:** 1.0 · **Fecha:** 2026-12-29 · **Estado:** Borrador  
**Deriva de:** [PLA-04 · Prompt para desarrollar el backend por épicas](../planes/prompt-backend-por-epicas.md)

Resumen para retomar el trabajo del 2026-12-29.

## 1. Objetivo

Sesión final de PLA-04 (final de la sección 7): `handoff-review`, corregir lo pendiente del backend, probar los tres flujos y dejar el orden de revisión de las ramas. Otra sesión ya la había hecho ([REA-08](handoff5.md), commit `23ba021`), así que esta comprobó ese commit y lo que REA-07 y REA-08 dejaban sin comprobar. El usuario no tomó decisiones nuevas.

## 2. Dónde me quedé

**El backend de PLA-04 está construido y los tres flujos pasan.** No quedan épicas. Queda un fallo de infraestructura local que no es del backend (sección 5).

| Comprobación, con el cambio de esta sesión | Resultado |
|---|---|
| `make check`, completo | Correcto: 776 archivos con formato, 0 avisos, 0 errores, 69 de 69 pruebas de dependencias, trazabilidad V1 a V10, V14 y V15 en OK |
| `dotnet test --solution July.slnx` | **2085 pruebas: 2085 correctas, 0 fallidas, 0 omitidas** (en `23ba021`, 2083 de 2083) |
| De ellas, los tres flujos (`tests/E2E`) | 23 de 23, en las dos corridas |
| `docker build` de los 15 desplegables (en `23ba021`) | Correcto en los 15 |
| Arranque de cada imagen por separado, en Development y en Production (en `23ba021`) | Los 15 arrancan, migran su esquema y crean sus colas; un mensaje ilegible llega a `july.fallidos` en los 10 que consumen con cola durable. Con la configuración de RabbitMQ **corregida** de la sección 5 |
| Sonda de la imagen de MS-05 con el cambio | `/health` 503 con Oracle apagado o la clave mala, y 200 al volver; `/alive` siempre 200 |

En el equipo no hay SDK de .NET: `make check` se corrió con un `dotnet` que llama al SDK en Docker. `pruebas.js` no se corrió: no se tocó el prototipo, CU-08 ni CLS-02.

**Git.** Rama `SCRUM-10-backend-flujo-3`. En GitHub está hasta `23ba021`; `7fb3729` y el commit de este handoff son **solo locales**. Los sube el usuario:

```bash
git push
```

Siguen sin versionar los dos archivos de `Complementarios/negocio/`, que no se agregan nunca.

## 3. Archivos modificados

| Área | Archivos (con su ID) |
|---|---|
| Base común | [`SaludOracle.cs`](../../../src/BuildingBlocks/July.BuildingBlocks.Persistence.Oracle/SaludOracle.cs), [`DependencyInjection.cs`](../../../src/BuildingBlocks/July.BuildingBlocks.Persistence.Oracle/DependencyInjection.cs), su `.csproj` y el [`README.md`](../../../src/BuildingBlocks/README.md) |
| Hosts | [`Extensions.cs`](../../../src/Aspire/July.ServiceDefaults/Extensions.cs), solo el comentario |
| Pruebas | [`SaludTests.cs`](../../../tests/BuildingBlocks/July.BuildingBlocks.IntegrationTests/SaludTests.cs) |
| Documentación | REA-09 (este documento), con su registro en [`README.md`](../../README.md) |

## 4. Qué cambió

- **`/health` comprueba la base de datos.** El chart la usa como sonda de disponibilidad, pero respondía 200 con todo caído. Ahora los 13 servicios con esquema dan 503 si Oracle no responde y Kubernetes deja de mandarles tráfico. No se reinician, porque `/alive` no depende de la base. RabbitMQ y Redis no cuentan: los servicios toleran su caída.
- Se revisó el código de REA-07 v1.1 (`ad9b29f` y `1d0238b`), posterior a la revisión de la épica: sin errores.

## 5. Qué falló y por qué

**Errores del backend conocidos y sin resolver: ninguno reproducible.** Los dos fallos sin explicar de REA-07 tampoco aparecieron en estas dos corridas completas; la causa sigue desconocida (Backend).

**Bloqueo: RabbitMQ no arranca con la configuración versionada.** Responsable: Seguridad y Base de datos, a cargo de `deployments/configs/`, que está fuera del alcance de PLA-04. No se tocó.

- **Efecto:** `make infra-up` no levanta RabbitMQ desde cero. `make run` monta los mismos archivos, así que debería fallar igual (no se arrancó). Las pruebas no lo ven porque usan RabbitMQ sin esos archivos. No basta con quitarlos: la política que manda los mensajes agotados a `july.fallidos` solo está ahí, y sin ella se pierden.
- **Causa:** `definitions.json` no declara el vhost `/` («Please create virtual host "/" prior to importing definitions») y, al cargar definiciones, RabbitMQ no crea el usuario por defecto.
- **Corrección probada** con `rabbitmq:4.1-management`; no deja claves en el repositorio:
  1. En `deployments/configs/rabbitmq/definitions.json`, añadir `"vhosts": [{ "name": "/" }],` como primera clave.
  2. En `deployments/configs/rabbitmq/rabbitmq.conf`, añadir:

     ```text
     default_users.july.vhost_pattern = .*
     default_users.july.tags = administrator
     default_users.july.password = $(RABBITMQ_DEFAULT_PASS)
     ```
  3. En `AppHost.cs`, pasar `july` como usuario a `AddRabbitMQ`: el de Aspire es otro por defecto. **Este paso no se probó.**

  El usuario queda fijo en `july`, que es el de `.env.sample`: cambiar `RABBITMQ_USER` dejaría de tener efecto.

**Decisión pendiente del usuario:** la caché del catálogo en Redis para MS-08 (SAD-05); `StackExchange.Redis` solo está autorizado para MS-01.

**Sin comprobar:** el AppHost de Aspire no se arrancó; los flujos no se probaron entre procesos separados, porque sin token de servicio (SCRUM-62, Seguridad) las llamadas entre servicios dan 401; `scripts/verificar-secretos.sh` no corre porque falta `gitleaks`; los AsyncAPI no tienen validador.

Los demás bloqueos y límites son los de la [sección 5 de REA-07](handoff4.md), salvo `make check` y el core simulado, resueltos en `23ba021`.

## 6. Siguiente paso

PLA-04 termina aquí y no se abren más sesiones. Queda en manos del usuario:

1. Subir los commits locales (`git push`).
2. Decidir quién aplica la corrección de RabbitMQ de la sección 5.
3. Revisar las ramas **en este orden**, porque cada una sale de la anterior. Ninguna está en `origin/main` y ninguna choca con ella.

   | # | Rama | Commits propios | Punta |
   |---|---|---|---|
   | 1 | `SCRUM-8-backend-flujo-1` | 20 sobre `origin/main`, incluidos los que heredó de `SCRUM-87-prototipo-paneles` | `fa6ade4` |
   | 2 | `SCRUM-9-backend-flujo-2` | 9 | `e27a599` |
   | 3 | `SCRUM-10-backend-flujo-3` | 17, con este handoff | el commit de este handoff |

   Las correcciones de `make check`, el core simulado y `/health` están solo en la tercera.
4. **`SCRUM-59-firma-webhook`** (Seguridad, otra sesión, `872340d`) sale de la mitad del flujo 2 (`b7b11ce`): se revisa después de la 2. Se une sin conflictos con la 2, pero con la 3 choca en `tests/Contrato/July.Contrato.Tests/ContratosMensajeTests.cs`. No se fusionó ni se revisó.
5. En Jira (no se cambió nada): los estados que indica la sección 6 de REA-07.
