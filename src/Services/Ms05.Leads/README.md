# MS-05 · Leads

> **Estado:** **construido** para el flujo 1 y el paso 68 (SCRUM-36) y la lectura y las decisiones del flujo 3 (SCRUM-43) según [PLA-04](../../../Documentacion/Complementarios/planes/prompt-backend-por-epicas.md). La asignación y la aceptación de MS-12, SCRUM-45. El cierre por el asesor, SCRUM-46.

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
│   └── Shared/        Clients, Data (DbContext, migraciones), Extensions
├── July.Services.Leads.Api/   host: solo compone
└── Dockerfile         docker build -f src/Services/Ms05.Leads/Dockerfile .
```

Los espacios de nombres omiten el segmento `Lead` para no chocar con la clase. Pruebas en `tests/Services/Ms05.Leads/`; contratos en `src/Contracts/openapi/ms05-leads/` y `src/Contracts/asyncapi/ms05-leads/`.

## API y eventos

| Operación | Quién | Cuerpo | Respuesta y errores |
|---|---|---|---|
| `POST /v1/leads` | JWT interno con `azp` = `ms02-conversacion` | `idProspecto`, `idConversacion`, `linea` (≤ 20), `necesidad` (≤ 2000) | `idLead`, `numeroSeguimiento`, `estado`; 400 `MS05.VALIDACION`, 409 `MS05.CONVERSACION_DE_OTRO_PROSPECTO` |
| `POST /v1/leads/{id}/captura` | `ms02-conversacion` | — | el lead; NUEVO pasa a EN_CAPTURA y repetir no cambia nada; 404, 409 `MS05.LEAD_CAMBIO` |
| `PUT /v1/leads/{id}/linea` | `ms02-conversacion` | `linea` (≤ 20) | el lead; 404, 409 `MS05.LINEA_NO_VIGENTE`, `MS05.LEAD_NO_EDITABLE` o `MS05.LEAD_CAMBIO`, 503 `MS05.CATALOGO_NO_DISPONIBLE` |
| `POST /v1/leads/{id}/cierre` | el ASESOR asignado (`sub`) | `estado` DESEMBOLSADO o PERDIDO, `motivo` (≤ 300, obligatorio en PERDIDO) | el lead con `motivoCierre`; solo desde EN_GESTION (409 `MS05.LEAD_NO_CERRABLE`); DESEMBOLSADO sin la solicitud aprobada por el Comité, 409 `MS05.SOLICITUD_NO_APROBADA`; repetir igual devuelve el lead, otro resultado 409 `MS05.LEAD_CERRADO`; el de otro asesor, 404. Publica `LeadCerrado` sin el motivo |

| `GET /v1/leads/{id}` | ms02, ms11, ms12, `bff-panel`; roles ASESOR (solo los suyos) y JEFE_COMERCIAL | — | datos del lead sin identidad; 404 `MS05.LEAD_NO_ENCONTRADO` |
| `GET /v1/leads?estado=&asesor=&despuesDe=` | roles ASESOR (solo los suyos) y JEFE_COMERCIAL | — | hasta 100, de lo más nuevo a lo más viejo (`despuesDe` = último `idLead` leído); 400 `MS05.VALIDACION` |

`elegirLinea` lee la línea vigente en MS-08 (su dirección sale del descubrimiento de servicios; el token de servicio es de SCRUM-62) y solo vale en NUEVO, EN_CAPTURA o PRECALIFICADO. Ninguna de las dos publica eventos.

- Publica `LeadRegistrado` (sin la necesidad ni el número de seguimiento) y `LeadPrecalificado`, que activa MS-11.
- Consume `PrecalificacionEmitida` (contrato propuesto en `src/Contracts/asyncapi/ms09-precalificacion/`), con cualquier resultado. MS-11 solo entrega APTO y A_REVISAR. Un lead ASIGNADO o EN_GESTION no retrocede (se publica `LeadPrecalificado` igual) y uno cerrado no cambia y queda en el log; si el lead no existe o falta el resultado, el mensaje va a `july.fallidos`.
- Consume `PrioridadCalculada` (MS-11): guarda `PRIORIDAD` e `ID_REGLA_PRIORIDAD`. Uno repetido o más viejo no cambia nada.
- Consume `AsesorAsignado` (MS-12): guarda `ID_ASESOR`, `ID_REGLA_ENRUTAMIENTO` y `FECHA_ASIGNACION`, deja el lead ASIGNADO y publica `LeadAsignado`. `AsignacionAceptada` lo pasa a EN_GESTION; si llega antes que la asignación la registra con su fecha y su regla. Los de una asignación anterior y los de un lead cerrado no cambian nada.
- Consume `ReactivacionSolicitada` (MS-12): guarda `INTENTOS_REACTIVACION`; uno repetido o menor no cambia nada.
- Consume `LeadSincronizado` (MS-11): guarda `ID_CRM` y `CRM_SINCRONIZADO_EN` (`Lead.vincularCRM`). Uno más viejo no pisa; sin `idCrm` no cambia nada.
- Consume `SolicitudResuelta` (MS-06): con APROBADA anota `SOLICITUD_APROBADA`, que el cierre como DESEMBOLSADO exige; NEGADA no cambia nada.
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
| `Lead.IniciarCaptura`, `IniciarCapturaManejador` y su endpoint | `Paso_2_iniciar_solo_pasa…`, `Paso_2_la_captura_guarda_una_vez…`, `Si_la_captura_pierde…`, `La_captura_o_la_linea_de_un_lead…`, `La_captura_y_la_linea_cambian…`, `Las_rutas_del_flujo_2…`, `La_captura_y_la_linea_quedan_guardadas…` | CA1 |
| `Lead.ElegirLinea`, `ElegirLineaManejador`, validador, `CatalogoLineasHttp` y endpoint | `Paso_58_la_linea_solo_cambia…`, `Elegir_una_linea_no_valida…`, `Paso_58_y_A8…`, `Si_elegir_la_linea_pierde…`, `Un_lead_ya_asignado…`, `El_validador_de_la_linea`, los pactos MS-05 → MS-08 | CA1 |
| `PrecalificacionEmitidaConsumidor` | `PrecalificacionEmitida_entregada_dos_veces…`, `Una_precalificacion_tardia_se_confirma…`, `Sin_lead_o_sin_resultado…` | CA3 |
| `LeadRegistrado` en el broker | `LeadRegistrado_sale_al_broker` | CA2 |
| `LeadRepositorio.ObtenerAsync`, `BuscarPorConversacionAsync`, `Agregar`, `GuardarAsync` | `Todas_las_columnas…`, `Una_restriccion_unica_rechaza…` | CA1 |
| `Lead.RegistrarPrioridad`, `RegistrarAsesor`, sus manejadores y consumidores | `La_prioridad_y_el_asesor_no_retroceden…`, `Las_decisiones_de_MS11_y_MS12…`, `PrioridadCalculada_y_AsesorAsignado_por_el_broker…`, `MS11_publica_PrioridadCalculada…` | SCRUM-43 |
| `Lead.AceptarAsignacion`, sus manejadores y `AsignacionAceptadaConsumidor` | `La_aceptacion_deja_el_lead_en_gestion…`, `Tras_reasignar_los_eventos_viejos…`, `La_aceptacion_adelantada_y_la_asignacion_por_el_broker…`, los pactos MS-12 → MS-05 | SCRUM-45 |
| Lecturas, endpoints y `ListarAsync` | `Las_consultas_limitan_al_asesor…`, `El_jefe_y_los_servicios_leen_todo…`, `Leer_sin_token_es_401…`, `MS05_cumple_el_pacto_con_MS11` | SCRUM-43 |
| `Lead.ActualizarEstado`, `CerrarLeadManejador`, validador y endpoint | `CierreTests`, `Paso_51_el_asesor_asignado…`, `El_cierre_y_su_motivo…`, `CK_LEAD_MOTIVO`, `ContratosCierreTests` | SCRUM-46 C2 |
| `Lead.RegistrarAprobacion`, `RegistrarResolucionManejador` y `SolicitudResueltaConsumidor` | `Sin_la_aprobacion_del_Comite_no_se_desembolsa`, `SolicitudResuelta_por_el_broker…`, `MS06_publica_el_envio_y_la_resolucion…` | SCRUM-46 |
| `Lead.VincularCrm`, su manejador y consumidor | `Paso_11_vincularCRM…`, `El_idCRM_de_MS11…`, `LeadSincronizado_por_el_broker…`, `MS11_publica_LeadSincronizado…` | SCRUM-44 |
| Orden y cursor de la lista | `La_lista_va_de_lo_mas_nuevo…` | SCRUM-43 |
| `LeadPrecalificado` con lo que dio MS-09 | `La_precalificacion_pasa_a_LeadPrecalificado…`, `MS05_publica_LeadPrecalificado_como_MS11_lo_espera` | SCRUM-43 |
| `LeadsDbContext` (migración, restricciones) | `La_migracion_queda_aplicada…`, `Las_restricciones_de_DAT_02…` | CA1 |
| `AddLeads` | todo `LeadsIntegracionTests` compone el servicio con ella | — |

`Program.cs` no tiene prueba automática.

## Concurrencia

`ESTADO` es token de concurrencia: si la captura, el cambio de línea o la precalificación se cruzan, la segunda escritura falla y relee (la API responde 409 tras tres choques; el consumidor reintenta). Dos cambios de línea a la vez sin cambio de estado dejan el último.

## Pendiente para Arquitectura

- `Lead` cambia a PRECALIFICADO con un método que CLS-01 atribuye a `SolicitudCredito.precalificar()`.
- `LeadPrecalificado`, `LeadRegistrado` y `PrecalificacionEmitida` son contratos propuestos.
- `NECESIDAD` es texto libre sin cifrar, como en DAT-02; puede llevar datos personales.
- Solo están las columnas que usa esta historia; al registrar, `LINEA_CODIGO` no se valida contra el catálogo de MS-08 (al cambiarla, sí).
- `IniciarCaptura()` no está en CLS-01.
- `PRIORIDAD_EN` no está en DAT-02: marca de la decisión guardada. La migración `PrioridadYAsesor` tiene un CHECK corregido a mano (comillas simples).
- MS-05 exige la solicitud APROBADA para DESEMBOLSADO por decisión del usuario del 2026-12-29; CU-08 no lo pide y deben confirmarlo Arquitectura y el Comité de crédito. `SOLICITUD_APROBADA` no está en DAT-02. La aprobación llega por evento, así que un cierre inmediato puede recibir 409 y basta repetirlo. Los leads cuya solicitud se aprobó antes de esta versión no la tienen marcada (no hay datos reales todavía).
- `MOTIVO_CIERRE` admite 300 caracteres y va sin cifrar, como en DAT-02.
- La migración `AsignacionDelLead` tiene un CHECK corregido a mano; falla si hubiera filas con asesor y sin regla (antes de MS-12 no podía haberlas fuera de pruebas).
- Un ASESOR solo ve sus leads; el diseño solo lo pedía para la lista.
