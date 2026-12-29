# MS-11 · Entrega de oportunidades

> **Estado:** **construida** la ficha del lead y la prioridad (SCRUM-43) según [PLA-04](../../../Documentacion/Complementarios/planes/prompt-backend-por-epicas.md). La sincronización con el CRM es SCRUM-44.

Se activa con `LeadPrecalificado`: arma la ficha del lead, calcula su prioridad con la regla del jefe comercial y publica `FichaGenerada` y `PrioridadCalculada`.

| Campo | Valor |
|---|---|
| Ficha completa | [SAD-03, sección 2](../../../Documentacion/Arquitectura/3-vista-de-desarrollo/microservicios-july.md#2-tabla-resumen-de-microservicios) |
| Tipo | Núcleo |
| Capacidad | 3.1 Entrega de oportunidades |
| Datos propios | `FICHA_LEAD` (modelo de lectura, identidad cifrada) y `regla_negocio` de tipo PRIORIDAD |
| Esquema de Oracle | `ms11` |
| Sistemas externos | — (el CRM llega con SCRUM-44) |
| Eventos que publica | `FichaGenerada`, `PrioridadCalculada`; comando `EnviarAviso` al jefe comercial si falta la regla |
| Desplegable | imagen `ms11-entrega`, host `July.Services.Entrega.Api` ([SAD-07, sección 6](../../../Documentacion/Complementarios/planes/plan-organizacion-monorepositorio.md#6-un-desplegable-por-microservicio)) |
| Responsable | Backend ([SAD-06, sección 11](../../../Documentacion/Arquitectura/3-vista-de-desarrollo/vista-de-desarrollo-july.md#11-reparto-del-trabajo)) |

## Qué hay en esta carpeta

```text
Ms11.Entrega/
├── July.Services.Entrega/
│   ├── FichaLead/      Models, Features/<Caso>/v1, Contracts, Data, Dtos/v1
│   ├── ReglaNegocio/   Models, Features/<Caso>/v1, Contracts, Data, Dtos/v1
│   └── Shared/         Clients (MS-04, 05, 06, 07), Data (DbContext, migraciones), Extensions
├── July.Services.Entrega.Api/   host: solo compone
└── Dockerfile          docker build -f src/Services/Ms11.Entrega/Dockerfile .
```

Pruebas en `tests/Services/Ms11.Entrega/`; contratos en `src/Contracts/openapi/ms11-entrega/` y `src/Contracts/asyncapi/ms11-entrega/`.

## API y eventos

| Operación | Quién | Respuesta y errores |
|---|---|---|
| `POST /v1/reglas-prioridad` {`idRegla`, `parametros`} | JEFE_COMERCIAL | La versión `v1`, `v2`…; 400 `MS11.VALIDACION`, 409 `MS11.REGLA_EXISTENTE` o `MS11.REGLA_CAMBIO` |
| `GET /v1/reglas-prioridad/vigente` | JEFE_COMERCIAL, ADMINISTRADOR, ms12 | La vigente; 404 `MS11.SIN_REGLA` |
| `GET /v1/fichas/{idLead}` | JEFE_COMERCIAL, o el ASESOR asignado | La ficha armada; 404 `MS11.FICHA_NO_ENCONTRADA` |

Parámetros de la regla: `caliente` y `tibio` son listas por comas de `APTO`, `NO_APTO` o `A_REVISAR`, cada una con `+CITA` opcional; `maxReactivaciones` de 0 a 10. Se evalúa caliente, luego tibio; el resto es FRIO.

Consume `LeadPrecalificado`, `CitaReservada`, `CitaReprogramada` y `AsesorAsignado`. Los consumidores solo anotan y dejan la ficha pendiente; `FichaJob` (cada 5 s) la arma leyendo MS-04, MS-05, MS-06 y MS-07. Un NO_APTO no se entrega; sin consentimiento no hay ficha y se borran identidad y necesidad; si un servicio no responde, reintenta (30 s que se duplican hasta 1 h).

## Configuración

| Clave | Qué es |
|---|---|
| `ConnectionStrings:ms11`, `ConnectionStrings:rabbitmq` | Oracle y RabbitMQ |
| `JwtInterno:Autoridad`, `JwtInterno:Audiencia` | JWT interno |
| `Cifrado:Llaves:1`, `Cifrado:LlaveIndice` | llaves AES-256 en base64 |

En `Development` el servicio aplica sus migraciones al arrancar.

## Función, prueba y criterio

C1: se activa con `LeadPrecalificado`. C2: la prioridad sale de la regla publicada. C3: publica `FichaGenerada` y `PrioridadCalculada`.

Clases de prueba: `FichaLeadTests` (con `ReglaNegocioTests`), `ManejadoresTests`, `ClientesHttpTests` (unitarias), `EntregaIntegracionTests`, `EntregaApiTests`, `DependenciasTests`; pactos en `tests/Contrato/`.

| Función | Prueba | Criterio |
|---|---|---|
| `FichaLead` y sus transiciones | `FichaLeadTests` | C1 |
| `ReglaNegocio.Publicar`, `Valida`, `Calcular` | `ReglaNegocioTests` | C2 |
| Recibir eventos, generar la ficha, publicar y consultar la regla, consultar la ficha, reintentos | `ManejadoresTests` | C1, C2, C3 |
| Clientes de MS-04, 05, 06 y 07 | `ClientesHttpTests`, pactos `MS0x_cumple_el_pacto_con_MS11` | C1 |
| Endpoints, permisos y errores | `EntregaApiTests` | C1, C2 |
| Cifrado, regla vigente única, restricciones, dos réplicas, broker | `EntregaIntegracionTests` | C1, C2, C3 |
| Eventos con otros servicios | `MS05_publica_LeadPrecalificado_como_MS11…`, `MS10_publica_CitaReservada_como_MS11…`, `MS11_publica_PrioridadCalculada_como_MS05…` | C1, C3 |

`Program.cs` y `FichaJob` se prueban solo al componer el servicio en `EntregaIntegracionTests`.

## Pendiente

- CRM (`LeadSincronizado`, `SincronizacionFallida`, `idCRM`): SCRUM-44. Antes de enviar debe volver a comprobar el consentimiento.
- Retirar el consentimiento después de armada la ficha no la borra: MS-11 no consume `ConsentimientoRetirado`.
- El historial de la conversación es de MS-02: la ficha guarda `idConversacion`.
- Publicar una regla no recalcula los leads ya priorizados.
- Sin regla publicada la ficha se entrega sin prioridad y se avisa una vez.
- El token de servicio hacia MS-04, 05, 06 y 07 es de Seguridad (SCRUM-62): sin él responden 401 y la ficha queda pendiente.
- La API y los eventos son contratos propuestos.
