# MS-11 · Entrega de oportunidades

> **Estado:** **construidos** la ficha del lead y la prioridad (SCRUM-43) la sincronización con el CRM, simulado (SCRUM-44) y el estado final al cerrar (SCRUM-46), según [PLA-04](../../../Documentacion/Complementarios/planes/prompt-backend-por-epicas.md). No hay todavía adaptador del CRM real.

Se activa con `LeadPrecalificado`: arma la ficha del lead, calcula su prioridad con la regla del jefe comercial publica `FichaGenerada` y `PrioridadCalculada` y lleva el lead al CRM sin duplicados.

| Campo | Valor |
|---|---|
| Ficha completa | [SAD-03, sección 2](../../../Documentacion/Arquitectura/3-vista-de-desarrollo/microservicios-july.md#2-tabla-resumen-de-microservicios) |
| Tipo | Núcleo |
| Capacidad | 3.1 Entrega de oportunidades |
| Datos propios | `FICHA_LEAD` (modelo de lectura, identidad cifrada) `SINCRONIZACION_CRM` (bandeja de salida e `idCRM`) y `regla_negocio` de tipo PRIORIDAD |
| Esquema de Oracle | `ms11` |
| Sistemas externos | CRM de la cooperativa (puerto `ICrmCooperativa`, simulado) |
| Eventos que publica | `FichaGenerada`, `PrioridadCalculada`, `LeadSincronizado`, `SincronizacionFallida`; comando `EnviarAviso` al jefe comercial si falta la regla o el CRM agota los reintentos |
| Desplegable | imagen `ms11-entrega`, host `July.Services.Entrega.Api` ([SAD-07, sección 6](../../../Documentacion/Complementarios/planes/plan-organizacion-monorepositorio.md#6-un-desplegable-por-microservicio)) |
| Responsable | Backend ([SAD-06, sección 11](../../../Documentacion/Arquitectura/3-vista-de-desarrollo/vista-de-desarrollo-july.md#11-reparto-del-trabajo)) |

## Qué hay en esta carpeta

```text
Ms11.Entrega/
├── July.Services.Entrega/
│   ├── FichaLead/      Models, Features/<Caso>/v1, Contracts, Data, Dtos/v1
│   ├── SincronizacionCrm/  lo mismo, para la bandeja del CRM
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
| `GET /v1/entregas?estado=` | JEFE_COMERCIAL | Hasta 100 envíos al CRM, los que cambiaron hace menos; 400 `MS11.VALIDACION` |
| `POST /v1/entregas/{idLead}/reintento` | JEFE_COMERCIAL | El envío; 404 `MS11.ENTREGA_NO_ENCONTRADA`, 409 `MS11.ENTREGA_CANCELADA` o `MS11.ENTREGA_CAMBIO` |

Parámetros de la regla: `caliente` y `tibio` son listas por comas de `APTO`, `NO_APTO` o `A_REVISAR`, cada una con `+CITA` opcional; `maxReactivaciones` de 0 a 10. Se evalúa caliente, luego tibio; el resto es FRIO.

Consume `LeadPrecalificado`, `CitaReservada`, `CitaReprogramada`, `CitaConfirmada`, `AsesorAsignado`, `ReactivacionesAgotadas`, `LeadCerrado` y `ConsentimientoRetirado`. Sin reactivaciones el lead queda FRIO (nueva prioridad y sincronización) hasta que el prospecto confirme la cita. Los consumidores solo anotan y dejan la ficha pendiente; `FichaJob` (cada 5 s) la arma leyendo MS-04, MS-05, MS-06 y MS-07. Un NO_APTO no se entrega; sin consentimiento no hay ficha y se borran identidad y necesidad; si un servicio no responde, reintenta (30 s que se duplican hasta 1 h).

## CRM (pasos 7 a 12, 8b y 10c a 12c)

Al armar la ficha, si cambió algo que el CRM guarda (se compara un HMAC), la fila de `SINCRONIZACION_CRM` queda pendiente. El mismo `FichaJob` reclama la fila (2 min, así dos réplicas no envían dos veces), comprueba el consentimiento en MS-04 antes de cada llamada, busca por cédula y teléfono si no hay `idCRM` y envía. Si el CRM falla, espera y duplica; agotados los intentos, `SincronizacionFallida` y aviso. Si MS-04 no responde, se pospone sin gastar intento. Lo que cambie con el envío en vuelo se envía después.

Al llegar `LeadCerrado` (paso 53) la ficha se rehace leyendo de MS-05 el estado final y el motivo (cifrado en `MOTIVO_CIERRE_CIFRADO`) y se envía con los mismos reintentos; confirmado el CRM, avisa al asesor una sola vez (paso 55).

## Configuración

| Clave | Qué es |
|---|---|
| `ConnectionStrings:ms11`, `ConnectionStrings:rabbitmq` | Oracle y RabbitMQ |
| `JwtInterno:Autoridad`, `JwtInterno:Audiencia` | JWT interno |
| `Cifrado:Llaves:1`, `Cifrado:LlaveIndice` | llaves AES-256 en base64 |
| `Crm:MaxIntentos`, `Crm:EsperaInicial` | 5 y 30 s |
| `Crm:Simulado:FallosIniciales`, `Crm:Simulado:FallarSiempre` | fallos del CRM simulado; en producción rechaza siempre |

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
| `SincronizacionCrm`, envío, reintento, lista, consentimiento y CRM simulado | `CrmTests`, `El_jefe_lista_los_envios…`, `Dos_replicas_no_envian_dos_veces…` | SCRUM-44 C1 a C4 |
| Cierre: estado final al CRM y aviso | `El_estado_final_llega_al_CRM…`, `El_cierre_llega_por_el_broker…`, `ContratosCierreTests` | SCRUM-46 C3 |
| Eventos con otros servicios | `MS05_publica_LeadPrecalificado_como_MS11…`, `MS10_publica_CitaReservada_como_MS11…`, `MS11_publica_PrioridadCalculada_como_MS05…` | C1, C3 |

`Program.cs` y `FichaJob` se prueban solo al componer el servicio en `EntregaIntegracionTests`.

## Pendiente

- **Para el Delegado de protección de datos:** al retirar el consentimiento se borran los datos de la ficha y se cancela el envío pendiente, pero lo que ya está en el CRM no se borra.
- Adaptador del CRM real: el puerto `ICrmCooperativa` no tiene más que el simulado, en memoria.
- Dos leads del mismo prospecto comparten registro en el CRM. `idCRM` es único (DAT-02): solo lo lleva el primero; el segundo publica `LeadSincronizado` sin `idCrm` y MS-05 no le anota `CRM_SINCRONIZADO_EN`. El registro queda con los datos del último enviado.
- `CERRADO_EN`, `MOTIVO_CIERRE_CIFRADO` y `CIERRE_AVISADO_EN` no están en DAT-02. Al retirar el consentimiento el motivo se borra de la ficha y el cierre ya no llega al CRM.
- `GET /v1/entregas` no pagina.
- El historial de la conversación es de MS-02: la ficha guarda `idConversacion`.
- Publicar una regla no recalcula los leads ya priorizados.
- Sin regla publicada la ficha se entrega sin prioridad y se avisa una vez.
- El token de servicio hacia MS-04, 05, 06 y 07 es de Seguridad (SCRUM-62): sin él responden 401 y la ficha queda pendiente.
- La API y los eventos son contratos propuestos.
