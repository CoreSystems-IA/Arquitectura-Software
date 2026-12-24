# MS-05 · Leads

> **Estado:** **construido** para el flujo 1 y el paso 68 (SCRUM-36) según [PLA-04](../../../Documentacion/Complementarios/planes/prompt-backend-por-epicas.md). MS-09 (precalificación), MS-11 y MS-12 aún no existen.

Crea el lead y es el único que cambia su estado (`EstadoLead`). Recibe comandos y eventos de MS-09 (precalificación), MS-11 (prioridad e `idCRM`) y MS-12 (asesor), y publica `LeadPrecalificado`, que activa la entrega en MS-11.

| Campo | Valor |
|---|---|
| Ficha completa | [SAD-03, sección 2](../../../Documentacion/Arquitectura/3-vista-de-desarrollo/microservicios-july.md#2-tabla-resumen-de-microservicios) |
| Tipo | Núcleo |
| Capacidad | 1.2 Primer contacto · 3.2 Asignación y seguimiento |
| Datos propios | `lead` |
| Esquema de Oracle | `ms05` |
| Sistemas externos | — (CRM por MS-11) |
| Eventos que publica | `LeadRegistrado`, `LeadPrecalificado`, `LeadAsignado`, `LeadCerrado` |
| Desplegable | imagen `ms05-leads`, host `July.Services.Leads.Api` ([SAD-07, sección 6](../../../Documentacion/Complementarios/planes/plan-organizacion-monorepositorio.md#6-un-desplegable-por-microservicio)) |
| Responsable | Backend ([SAD-06, sección 11](../../../Documentacion/Arquitectura/3-vista-de-desarrollo/vista-de-desarrollo-july.md#11-reparto-del-trabajo)) |

## Qué hay en esta carpeta

```text
Ms05.Leads/
├── July.Services.Leads/
│   ├── Lead/          Models, Features/<Caso>/v1, Contracts, Data, Dtos/v1
│   └── Shared/        Data (DbContext, migraciones), Extensions
├── July.Services.Leads.Api/   host: solo compone
└── Dockerfile         docker build -f src/Services/Ms05.Leads/Dockerfile .
```

Los espacios de nombres omiten el segmento `Lead` para no chocar con la clase. Pruebas en `tests/Services/Ms05.Leads/`; contratos en `src/Contracts/openapi/ms05-leads/` y `src/Contracts/asyncapi/ms05-leads/`.

## API y eventos

| Operación | Quién | Cuerpo | Respuesta y errores |
|---|---|---|---|
| `POST /v1/leads` | JWT interno con `azp` = `ms02-conversacion` | `idProspecto`, `idConversacion`, `linea` (≤ 20), `necesidad` (≤ 2000) | `idLead`, `numeroSeguimiento`, `estado`; 400 `MS05.VALIDACION`, 409 `MS05.CONVERSACION_DE_OTRO_PROSPECTO` |

- Publica `LeadRegistrado` (sin la necesidad ni el número de seguimiento) y `LeadPrecalificado`, que activa MS-11.
- Consume `PrecalificacionEmitida` (contrato propuesto en `src/Contracts/asyncapi/ms09-precalificacion/`), con cualquier resultado. MS-11 solo entrega APTO y A_REVISAR. Un lead ASIGNADO o posterior no cambia y queda en el log; si el lead no existe o falta el resultado, el mensaje va a `july.fallidos`.
- El envío del número de seguimiento **por el canal del prospecto (CA4) no está probado**: aquí se entrega a MS-02 en la respuesta y se probará al construir MS-02.

## Configuración

| Clave | Qué es |
|---|---|
| `ConnectionStrings:ms05`, `ConnectionStrings:rabbitmq` | Oracle y RabbitMQ |
| `JwtInterno:Autoridad`, `JwtInterno:Audiencia` | JWT interno |

En `Development` el servicio aplica sus migraciones al arrancar.

## Función, prueba y criterio

CA1: MS-05 es el único que escribe `Lead` y `EstadoLead`. CA2: publica `LeadRegistrado`. CA3: con `PrecalificacionEmitida` pasa a PRECALIFICADO y publica `LeadPrecalificado`. CA4: el prospecto recibe el número de seguimiento.

Clases de prueba: `LeadTests`, `ManejadoresTests` (unitarias), `LeadsIntegracionTests` (integración), `LeadsApiTests` (extremo a extremo), `DependenciasTests` (dependencias).

| Función | Prueba | CA |
|---|---|---|
| `Lead.Registrar` | `Paso_32_el_lead_nace_NUEVO…`, `Paso_33_el_numero_de_seguimiento…`, `Registrar_admite_los_largos_maximos`, `Registrar_rechaza_datos_no_validos` | CA1, CA4 |
| `Lead.Precalificar` | `Paso_68_pasa_a_PRECALIFICADO`, `Un_lead_que_ya_paso_de_etapa_no_retrocede` | CA3 |
| Propiedades de `Lead` sin escritura externa; nadie más toca `LEAD` | `Nada_de_Lead_se_escribe_desde_fuera`, `Ningun_otro_servicio_toca…`, `La_busqueda_de_accesos…` | CA1 |
| `RegistrarLeadManejador` | `Paso_32_y_33_…`, `Repetir_la_conversacion…`, `La_conversacion_de_otro_prospecto…`, `Si_otra_peticion_gana…`, `Si_el_numero_de_seguimiento_choca…`, `Tras_tres_choques…`, `Dos_registros_simultaneos…`, `Una_colision_del_numero…` | CA1, CA2, CA4 |
| `RegistrarLeadValidador` | `El_validador_de_registro` | CA1 |
| Endpoint `POST /v1/leads` | `Registrar_devuelve_el_numero…`, `La_conversacion_de_otro_prospecto_es_409…`, `Una_peticion_no_valida…`, `Sin_token_es_401…`, `Los_endpoints_coinciden…` | CA1, CA4 |
| `PrecalificarLeadManejador` | `Paso_68_precalifica…`, `Una_precalificacion_tardia…`, `Precalificar_un_lead_que_no_existe…` | CA3 |
| `PrecalificacionEmitidaConsumidor` | `PrecalificacionEmitida_entregada_dos_veces…`, `Una_precalificacion_tardia_se_confirma…`, `Sin_lead_o_sin_resultado…` | CA3 |
| `LeadRegistrado` en el broker | `LeadRegistrado_sale_al_broker` | CA2 |
| `LeadRepositorio.ObtenerAsync`, `BuscarPorConversacionAsync`, `Agregar`, `GuardarAsync` | `Todas_las_columnas…`, `Una_restriccion_unica_rechaza…` | CA1 |
| `LeadsDbContext` (migración, restricciones) | `La_migracion_queda_aplicada…`, `Las_restricciones_de_DAT_02…` | CA1 |
| `AddLeads` | todo `LeadsIntegracionTests` compone el servicio con ella | — |

`Program.cs` no tiene prueba automática.

## Concurrencia

No hay control de versión. La única transición es hacia PRECALIFICADO, así que dos `PrecalificacionEmitida` simultáneas dejan el mismo estado (cada una publica su `LeadPrecalificado`, que son dos precalificaciones distintas). Cuando exista otro escritor del estado (`asignar()`, `cerrar()`), `ESTADO` debe pasar a ser token de concurrencia: si no, una precalificación en curso podría devolver atrás un lead recién asignado.

## Pendiente para Arquitectura

- `Lead` cambia a PRECALIFICADO con un método que CLS-01 atribuye a `SolicitudCredito.precalificar()`.
- `LeadPrecalificado`, `LeadRegistrado` y `PrecalificacionEmitida` son contratos propuestos.
- `NECESIDAD` es texto libre sin cifrar, como en DAT-02; puede llevar datos personales.
- Solo están las columnas que usa esta historia; `LINEA_CODIGO` no se valida contra el catálogo de MS-08.
