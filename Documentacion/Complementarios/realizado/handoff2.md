# Handoff · Backend del flujo 1 (épica SCRUM-8)

**ID:** REA-05 · **Versión:** 1.0 · **Fecha:** 2026-12-24 · **Estado:** Borrador  
**Deriva de:** [PLA-04 · Prompt para desarrollar el backend por épicas](../planes/prompt-backend-por-epicas.md)

Resumen para retomar el trabajo del 2026-12-24.

## 1. Objetivo

Construir y probar el backend de la primera épica de PLA-04, SCRUM-8 (flujo 1 de CU-08, atracción y primer contacto): MS-01 a MS-05.

Decisiones del usuario:

- Solo backend, con cada función probada. Nada en `main`, sin push, sin pull request y sin cambios en Jira.
- Opus dirige, `implementer` (Sonnet) escribe y `Explore` (Haiku) lee.
- Los dos archivos sin versionar de `Documentacion/Complementarios/negocio/` no se agregan nunca: tienen datos personales y el repositorio es público. El `git stash` del usuario no se toca.
- El 2026-12-24 autorizó el paquete `StackExchange.Redis` **para MS-01**. Ningún SAD nombra un cliente de Redis, así que PLA-04 no lo cubría.

## 2. Dónde me quedé

**La épica está terminada.** Las cinco historias están construidas y probadas.

| Historia | Servicio | Estado | Commit |
|---|---|---|---|
| SCRUM-35 | MS-04 Prospectos | Terminada | `2e84c94` |
| SCRUM-36 | MS-05 Leads | Terminada | `fa7ae7f` |
| SCRUM-34 | MS-03 Comprensión | Terminada, con un modelo de lenguaje simulado | `098e6a8`, `4819be3` |
| SCRUM-32 | MS-01 Canales | Terminada, con WhatsApp simulado; la firma del webhook es SCRUM-59 | `9d62871` |
| SCRUM-33 | MS-02 Conversación | Terminada | `4641e97` |
| Cierre | Contratos y flujo completo | Terminado | `42696e5` |

SCRUM-34 se confirmó antes que SCRUM-32, al revés que en la sección 2 de PLA-04: SCRUM-32 esperaba el permiso para el cliente de Redis.

**Git.** Rama local `SCRUM-8-backend-flujo-1`, creada desde `SCRUM-87-prototipo-paneles` (`d1540dc`), porque `origin/main` (`3019dda`) no contenía ese commit. Último commit de código: `42696e5`; después solo va el de este handoff. Sin push ni fusión. Sin confirmar solo quedan los dos archivos de `Complementarios/negocio/`.

Para subirla, lo ejecuta el usuario:

```bash
git push -u origin SCRUM-8-backend-flujo-1
```

**Comprobaciones del cierre**, sobre el contenido de `42696e5`:

| Comprobación | Resultado |
|---|---|
| `dotnet csharpier check .` | 260 archivos, correcto |
| `dotnet build July.slnx -p:TreatWarningsAsErrors=true` | 0 avisos, 0 errores |
| `dotnet test --solution July.slnx` | **610 pruebas: 610 correctas, 0 fallidas, 0 omitidas** |
| De ellas, `tests/Contrato` y `tests/E2E` | 10 y 6; repetidas dos veces más sin fallos |
| `make trazabilidad` | V1 a V10, V14 y V15 en OK |
| `docker build` de MS-01 a MS-05 | Correcto en los cinco |

`make check` no se corrió como tal: se corrieron sus pasos dentro de Docker, porque no hay SDK de .NET en el equipo.

## 3. Archivos modificados

| Área | Archivos (con su ID) |
|---|---|
| Servicios | [`src/Services/`](../../../src/Services/README.md): `Ms01.Canales`, `Ms02.Conversacion`, `Ms03.Comprension`, `Ms04.Prospectos`, `Ms05.Leads` (proyecto, `.Api`, `Dockerfile` y `README.md` con su tabla función → prueba → criterio) y `Shared/July.Services.Shared` |
| Base común | [`src/BuildingBlocks/`](../../../src/BuildingBlocks/README.md): mensajería, persistencia y seguridad; `src/Aspire/` (AppHost y ServiceDefaults) |
| Contratos propuestos | [`src/Contracts/`](../../../src/Contracts/README.md): `openapi` de MS-01 a MS-05 y la lectura de líneas de MS-08; `asyncapi` de MS-01 a MS-05, MS-09, MS-12 y MS-13 |
| Pruebas | `tests/Services/Ms01.Canales` a `Ms05.Leads`, `tests/BuildingBlocks`, `tests/Shared`, [`tests/Contrato/`](../../../tests/Contrato/README.md), [`tests/E2E/`](../../../tests/E2E/README.md) |
| Solución | `July.slnx`, `Directory.Packages.props` |
| Documentación | PLA-04 y REA-05 (este documento), con su registro en [`README.md`](../../README.md) |

## 4. Qué cambió

**Servicios**

- **MS-01 Canales.** Webhook de WhatsApp y widget web con un solo formato de mensaje. Deduplicación y cola de entrada en Redis, aviso de espera en los picos, campaña de origen y respuestas al widget por WebSocket. El `wamid` de WhatsApp lleva el teléfono codificado; por eso `idExterno` es su huella SHA-256.
- **MS-02 Conversación.** Máquina de estados sobre `ultimo_paso`. Antes del consentimiento, ningún texto sale hacia MS-03 (regla R1). El guion, el aviso y los menús los publica el Administrador con `POST /v1/plantillas`: sin ellos July no puede saludar, porque no inventa el texto del aviso.
- **MS-03 Comprensión.** Quita correos, teléfonos y cédulas antes de llamar al modelo, y valida su respuesta contra el texto y el catálogo.
- **MS-04 Prospectos.** Consentimiento, identidad cifrada y consulta de socio, con el core simulado.
- **MS-05 Leads.** Un lead por conversación, con número de seguimiento `PJL-` y 8 caracteres.

**Base común**

- El consumidor idempotente reintenta tres veces antes de mandar un mensaje a fallidos y se vuelve a suscribir si RabbitMQ cae. Antes, un fallo pasajero perdía el mensaje y RabbitMQ caído tumbaba el servicio.
- Publicador directo para servicios sin base de datos (MS-03).
- Paquetes nuevos: `FluentValidation`, `Microsoft.EntityFrameworkCore.Design`, `Microsoft.Extensions.AI.Abstractions`, `PactNet` y `StackExchange.Redis`. Además se fijaron `Microsoft.Bcl.Cryptography` 10.0.16 y `YamlDotNet` 18.1.2, por vulnerabilidades de versiones transitivas (NU1903).

**Decisiones donde los documentos no alcanzan (para Arquitectura)**

- Los contratos son propuestas (SCRUM-28). El evento de MS-12 se llamó `ms12.asignacion-aceptada`: SAD-03 no nombra ninguno.
- No están en CLS-01: la enumeración `Intencion`, `Canal` en `Prospecto` y el método que precalifica el lead.
- El teléfono de WhatsApp se guarda al crear el prospecto, antes del consentimiento: hay que conciliarlo con R1.
- Se guarda `VERSION_AVISO` en lugar de la referencia a la plantilla (B-02).
- La derivación a un asesor se marca con `ultimo_paso = 1·26f` y la conversación sigue ACTIVA, porque DAT-02 exige un asesor para DERIVADA. `EN_COLA` no se usa: la cola está en MS-01.
- El formato del número de seguimiento y los textos fijos de July (confirmar línea, entregar número, derivar, retirar) no están definidos en ningún documento.
- `ms05.lead-precalificado` se publica con cualquier resultado; MS-11 decide cuáles entrega.
- `tests/E2E` tiene un proyecto .NET; SAD-07 prevé Playwright, que entra con las interfaces.

El detalle de cada servicio está en la sección «Pendiente» de su `README.md`.

## 5. Qué falló y por qué

**Errores del backend sin corregir** (Backend; empezar por aquí en `handoff-review`)

1. **MS-02: si MS-03 no responde, el retiro del consentimiento no se registra (regla R2).** `DetectarAsync`, en [`AtenderMensaje.cs`](../../../src/Services/Ms02.Conversacion/July.Services.Conversacion/Conversacion/Features/AtenderMensaje/v1/AtenderMensaje.cs), convierte cualquier fallo de MS-03 en intención DESCONOCIDA.
   - Con un asesor avisado o asignado (`1·26f` o DERIVADA), July no contesta nada y el retiro se pierde. En los demás pasos ofrece las líneas de crédito.
   - Se encontró al revisar la rama, después de la comprobación final. Ninguna prueba lo cubre: `Con_MS03_caido_se_ofrecen_las_lineas` solo prueba un pedido de crédito.
   - Corrección propuesta: que MS-02 reconozca el retiro sin MS-03 cuando este falla, con pruebas en `1·18`, `1·28g`, `1·26f` y DERIVADA.
2. **MS-04: dos altas simultáneas con el mismo identificador devuelven 500.** Falta tratar el choque de clave única, como hace MS-05. El reintento de quien llama lo resuelve, así que no se pierden datos.
3. **MS-02: `POST /v1/conversaciones/{id}/mensajes` no es idempotente.** Si el panel repite la petición, el prospecto recibe dos veces el mensaje del asesor.

**Pendiente de una decisión del usuario**

4. **`CLAUDE.md` sigue diciendo «Por ahora solo organización (etapa 0-A)».** PLA-04 pide actualizar esa regla, pero el modo automático bloqueó la edición y no se intentó por otra vía. Texto propuesto para reemplazar ese punto:

   > **Etapas abiertas solo para el backend, según PLA-04** (`Documentacion/Complementarios/planes/prompt-backend-por-epicas.md`): 0-B, 0-C y 1 a 4 de SAD-07, dentro del alcance de su sección 5. Para lo demás (UI, WSO2, Vault, Jenkins, Helm) sigue la etapa 0-A: solo organización, sin añadir ni ampliar configuración ni código. La aprobación de 0-B y 0-C (SCRUM-26 y SCRUM-27) sigue siendo de Arquitectura.

5. **`StackExchange.Redis` está autorizado solo para MS-01.** SAD-05 pone la caché del catálogo de MS-08 en Redis: si SCRUM-40 lo necesita, hay que pedir permiso antes.

**Bloqueos y riesgos de otros roles**

| Qué | Efecto hoy | Responsable |
|---|---|---|
| Token de servicio entre microservicios (SCRUM-62) | MS-02 y MS-03 llaman sin token: fuera de las pruebas, MS-03, MS-04 y MS-05 responden 401 | Seguridad |
| Firma del webhook y verificación `hub.challenge` (SCRUM-59) | MS-01 rechaza todo webhook, salvo en Development con `Canales:OmitirFirmaWebhook` | Seguridad |
| Protección contra bots (SCRUM-60), inyección de instrucciones (SCRUM-61) y `azp` del gateway | Solo está el punto de conexión | Seguridad |
| Datos del core en la web | Quien escriba una cédula ajena hace que MS-04 complete su prospecto con datos de ese socio; MS-02 no los muestra | Seguridad y Arquitectura |
| Mensajes del asesor tras retirar el consentimiento | Se envían; falta definir la regla | Arquitectura |
| Migraciones de EF Core provisionales (PO-04, SCRUM-52) | Columnas que DAT-02 no tiene: en MS-02, `LINEA_PROPUESTA`, `NECESIDAD`, `NUMERO_SEGUIMIENTO`, `VERSION_AVISO` y `VERSION` | Base de datos |
| Mensajes sin cola | RabbitMQ descarta los eventos que nadie escucha todavía, como los avisos a MS-13 | Arquitectura (`deployments/`) |
| Redis en producción | La cola de entrada vive solo ahí: necesita AOF y `maxmemory-policy noeviction` | Arquitectura (`deployments/`) |

**No se comprobó**

- El AppHost de Aspire compila, pero no se arrancó.
- `scripts/verificar-secretos.sh` no corre porque `gitleaks` no está instalado; solo se hizo una búsqueda manual en el diff. Los hooks de Husky no están activos.
- Los contratos OpenAPI se comparan con los endpoints en las pruebas; los AsyncAPI no tienen validador.

**Fallos de la sesión ya resueltos**

- La prueba de base encontró vulnerabilidades transitivas (NU1903). Se fijaron versiones corregidas, sin desactivar la auditoría.
- Tres errores de la base común: el outbox cortaba los eventos en 2000 caracteres, un fallo al publicar tumbaba el servicio y las restricciones CHECK salían sin escapar en Oracle.

## 6. Siguiente paso

1. Ejecutar `handoff-review` en `SCRUM-8-backend-flujo-1`: corregir y probar los errores 1, 2 y 3 de la sección 5, y volver a correr la comprobación completa de la sección 6 de PLA-04.
2. Seguir con la épica **SCRUM-9 (flujo 2)**, etapa 2 de SAD-07: SCRUM-94 (MS-02) → 40 (MS-08) → 37 (MS-06) → 39 (MS-07) → 41 (MS-09) → 42 (MS-10) → 38 (MS-02). La rama `SCRUM-9-backend-flujo-2` sale de `origin/main` si esta rama ya se fusionó; si no, de `SCRUM-8-backend-flujo-1`. **Resultado verificable:** prueba del flujo 2 completo.
3. Cambiar estos dobles por el servicio real cuando exista:

   | Doble | Dónde | Servicio real |
   |---|---|---|
   | Catálogo de líneas `GET /v1/lineas-credito` | Pruebas de MS-02 y MS-03, y `tests/E2E` | MS-08 (SCRUM-40) |
   | Evento `ms09.precalificacion-emitida` | Pruebas de MS-05 | MS-09 (SCRUM-41) |
   | Evento `ms12.asignacion-aceptada` | Pruebas de MS-02 y `tests/E2E` | MS-12 (SCRUM-45) |
   | Comando `ms13.enviar-aviso` (se comprueba en el broker) | Pruebas de MS-02 y MS-04, y `tests/E2E` | MS-13 (SCRUM-47) |

   Core, WhatsApp y modelo de lenguaje siguen simulados detrás de su puerto. Con cada servicio nuevo hay que añadir sus pactos en `tests/Contrato`.
4. Para el usuario, en Jira: pasar SCRUM-32, 33, 34, 35 y 36 al estado de revisión que use el tablero. No se cambió nada en Jira. SCRUM-26, 27, 28 y 52 siguen abiertas.
