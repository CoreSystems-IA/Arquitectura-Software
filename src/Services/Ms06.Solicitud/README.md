# MS-06 · Solicitud de crédito

> **Estado:** **construido** para el flujo 2 (SCRUM-37) según [PLA-04](../../../Documentacion/Complementarios/planes/prompt-backend-por-epicas.md). La orquestación que lo usa desde la conversación es de MS-02 (SCRUM-38). Los documentos y la resolución del flujo 3, SCRUM-46.

Guarda lo que declara el prospecto (monto, plazo, destino, ingresos y actividad) y lo valida con las reglas de la línea de MS-08. La identidad no se guarda aquí: se lee de MS-04. Guarda también el escenario elegido entre los de MS-07 (SCRUM-39). Guarda también el resultado que MS-09 calcula y publica (SCRUM-41). En el flujo 3 registra los documentos recibidos y la resolución del Comité.

| Campo | Valor |
|---|---|
| Ficha completa | [SAD-03, sección 2](../../../Documentacion/Arquitectura/3-vista-de-desarrollo/microservicios-july.md#2-tabla-resumen-de-microservicios) |
| Tipo | Núcleo |
| Capacidad | 2.1 Perfilamiento |
| Datos propios | `solicitud_credito`, `solicitud_factor`, `solicitud_documento` y la copia `asesor_lead` |
| Esquema de Oracle | `ms06` |
| Sistemas externos | — (lee MS-04, MS-07 y MS-08) |
| Eventos que publica | `SolicitudConfirmada`, `EscenarioElegido`, `SolicitudEnResolucion`, `SolicitudResuelta`; comando `EnviarAviso` al rol COMITE_CREDITO |
| Desplegable | imagen `ms06-solicitud`, host `July.Services.Solicitud.Api` ([SAD-07, sección 6](../../../Documentacion/Complementarios/planes/plan-organizacion-monorepositorio.md#6-un-desplegable-por-microservicio)) |
| Responsable | Backend ([SAD-06, sección 11](../../../Documentacion/Arquitectura/3-vista-de-desarrollo/vista-de-desarrollo-july.md#11-reparto-del-trabajo)) |

## Qué hay en esta carpeta

```text
Ms06.Solicitud/
├── July.Services.Solicitud/
│   ├── SolicitudCredito/  Models, ValueObjects, Features/<Caso>/v1, Contracts, Data, Dtos/v1
│   └── Shared/            Clients (MS-04, MS-07, MS-08), Data (DbContext, migraciones), Extensions
├── July.Services.Solicitud.Api/   host: solo compone
└── Dockerfile             docker build -f src/Services/Ms06.Solicitud/Dockerfile .
```

Los espacios de nombres son `July.Services.Solicitudes.*`, sin el segmento `SolicitudCredito`, para no chocar con la clase. Pruebas en `tests/Services/Ms06.Solicitud/`; contratos en `src/Contracts/openapi/ms06-solicitud/` y `src/Contracts/asyncapi/ms06-solicitud/`.

## API y eventos

| Operación | Quién | Respuesta y errores |
|---|---|---|
| `POST /v1/solicitudes` {`idSolicitud`, `idLead`, `idProspecto`, `linea`} | MS-02 | La solicitud; la del lead si ya existe. 409 `MS06.LINEA_NO_VIGENTE`, `MS06.SOLICITUD_EXISTENTE` |
| `GET /v1/solicitudes/revision?estado&lead`, `GET /v1/solicitudes/{id}/revision` | COMITE_CREDITO, ASESOR | Sin datos del prospecto; el comité ve EN_RESOLUCION, APROBADA y NEGADA, el asesor solo sus leads; hasta 100; 404 `MS06.SOLICITUD_NO_ENCONTRADA` (E `La_lectura_de_colaboradores_…`, I `La_bandeja_por_estado_y_por_asesor_sale_de_Oracle`) |
| `GET /v1/solicitudes/{id}` | MS-02, MS-09 | Lo guardado, con el resultado de la precalificación y sus factores, sin llamar a otros; 404 `MS06.SOLICITUD_NO_ENCONTRADA` |
| `GET …/{id}/campo-pendiente` | MS-02 | `campoPendiente` o nulo |
| `PUT …/{id}/datos` {`datos`: [{`campo`, `valor`}]} | MS-02 | `errores` por campo y `campoPendiente`. 400 si el campo es de identidad, repetido o desconocido; 409 `MS06.SOLICITUD_CONFIRMADA` |
| `GET …/{id}/resumen` | MS-02 | `resumen`; 409 `MS06.CAPTURA_INCOMPLETA` con el campo que falta |
| `POST …/{id}/confirmacion` | MS-02 | La solicitud CONFIRMADA; publica `SolicitudConfirmada` una vez |
| `PUT …/{id}/linea` {`linea`} | MS-02 | `solicitud` y `motivo` (solo si está confirmada y algo no cabe) |
| `PUT …/{id}/simulacion-elegida` {`idSimulacion`} | MS-02 | La solicitud; publica `EscenarioElegido` una vez por elección. 409 `MS06.SOLICITUD_SIN_CONFIRMAR`, `MS06.SIMULACION_NO_VALIDA` (no es de la solicitud y su línea); cambiar de línea la borra. Elegir otra o cambiar de línea borra también el resultado |
| `POST …/{id}/documentos` {`documento`} | El ASESOR del lead (`sub`) | `idSolicitud`, `idLead`, `estado` y `documentos`; solo CONFIRMADA; repetir uno recibido no cambia nada |
| `POST …/{id}/resolucion/envio` | El ASESOR del lead | EN_RESOLUCION; publica `SolicitudEnResolucion` y avisa al Comité. Solo si es APTO o A_REVISAR (409 `MS06.SIN_PRECALIFICACION`); repetir no |
| `POST …/{id}/resolucion` {`estado`} | COMITE_CREDITO | APROBADA o NEGADA; publica `SolicitudResuelta`. Otra distinta: 409 `MS06.SOLICITUD_YA_RESUELTA`; sin enviar: 409 `MS06.SOLICITUD_NO_EN_RESOLUCION` |

El estado solo avanza. Desde EN_RESOLUCION no cambian la línea (409 `MS06.SOLICITUD_EN_RESOLUCION`) ni la precalificación. 403 `MS06.NO_ES_SU_LEAD` si el `sub` no es el asesor que asignó MS-12 y 403 `MS06.SIN_COLABORADOR` si el del Comité no identifica a un colaborador. `SolicitudEnResolucion` y `SolicitudResuelta` llevan `idColaborador` para la bitácora.

**Consume** `AsesorAsignado` (un aviso viejo no pisa al nuevo).

**Consume** `PrecalificacionEmitida` (cola `ms06-solicitud.ms09.precalificacion-emitida`): guarda resultado, capacidad, condición, versión de la regla, número de caso y sustituye los factores. Ignora, con un registro, el de una simulación que ya no es la elegida y el que no es posterior al guardado. Solicitud desconocida: a la cola de fallidos.

Si MS-07 no responde: 503 `MS06.SIMULACIONES_NO_DISPONIBLE`. Si MS-04 o MS-08 no responden: 503 `MS06.PROSPECTOS_NO_DISPONIBLE` o `MS06.CATALOGO_NO_DISPONIBLE`, sin guardar nada. 409 `MS06.SOLICITUD_CAMBIO` si tres escrituras seguidas chocan.

- A MS-04 solo se le pregunta cuando monto, plazo y destino ya están.
- El dinero admite «5000», «$5.000», «5,000.50», «1.400,50», «5000 dólares» y «5 mil»; el plazo, «24», «24 meses» y «2 años». Lo dudoso no se adivina: se devuelve el motivo.
- Todo lo que cambia es token de concurrencia: quien llega segundo relee.

## Configuración

| Clave | Qué es |
|---|---|
| `ConnectionStrings:ms06`, `ConnectionStrings:rabbitmq` | Oracle y RabbitMQ |
| `JwtInterno:Autoridad`, `JwtInterno:Audiencia` | JWT interno |

MS-04, MS-07 y MS-08 se resuelven por descubrimiento de servicios (`https+http://ms04-prospectos`, `…ms07-simulacion`, `…ms08-catalogo`). En `Development` el servicio aplica sus migraciones al arrancar.

## Función, prueba y criterio

C1: formatos y rangos se validan con las reglas de la línea en MS-08. C2: la cédula se valida en el core a través de MS-04 (la que MS-04 guarda ya pasó por el core; aquí no se registra). C3: se publica `SolicitudConfirmada`.

Clases de prueba: `LecturaValoresTests`, `SolicitudCreditoTests`, `ManejadoresTests`, `ClientesHttpTests` (unitarias), `SolicitudIntegracionTests` (integración), `RegistrarPrecalificacionTests` (unitarias), `SolicitudApiTests` (extremo a extremo), `DependenciasTests`; pactos en `tests/Contrato/`.

| Función | Prueba | Criterio |
|---|---|---|
| `LecturaValores.Dinero`, `Plazo` | `Lee_el_dinero`, `No_adivina_el_dinero`, `Lee_el_plazo`, `No_adivina_el_plazo` | C1 |
| `SolicitudCredito.Iniciar` | `Paso_2_abre_en_captura` | — |
| `SolicitudCredito.CampoPendiente` | `Pasos_4_12_y_22…` | — |
| `SolicitudCredito.RegistrarDatoAsync` | `Pasos_8_9_26_y_27…`, `A2_…`, `Los_textos…`, `C1_monto_y_plazo…`, `La_identidad_no…` | C1, C2 |
| `SolicitudCredito.Resumir` | `Paso_28_resume…`, `No_resume_una_captura…` | — |
| `SolicitudCredito.ActualizarEstado` | `Paso_32_confirma…`, `No_confirma_incompleta…` | C3 |
| `SolicitudCredito.CambiarLinea` | `A9_en_captura…`, `A9_confirmada…` | C1 |
| Documentos, envío y resolución: modelo, manejadores, endpoints, repositorio y consumidor de `AsesorAsignado` | `ResolucionTests`, `Pasos_40_a_48…`, `El_flujo_3_exige_el_rol…`, `Los_documentos_y_la_resolucion…`, `El_asesor_que_asigna_MS12…`, `ContratosCierreTests` | SCRUM-46 |
| `SolicitudCredito.Elegir` | `Elegir_exige_confirmada…` | — |
| `ElegirSimulacionManejador`, validador y endpoint | `ElegirSimulacionTests`, `Elegir_responde_404_409_y_503`, `El_recorrido_completo…` | SCRUM-39 (paso 50) |
| `SimulacionesHttp` | `Lee_la_simulacion_de_MS07_o_nada`; `MS07_cumple_el_pacto_con_MS06` | — |
| `IniciarSolicitudManejador` y validador | `Paso_2_inicia…`, `El_mismo_identificador…`, `No_inicia…`, `Iniciar_relee…`, `El_validador_de_inicio` | C1 |
| Consultas (solicitud, campo pendiente, resumen) | `Las_consultas…404`, `Obtener_no_llama…`, `Paso_4_…`, `Paso_28_…`, `No_resume_incompleta…` | C2 |
| `RegistrarDatosManejador` y validador | `Paso_8_…`, `Paso_32d_…`, `Sin_linea_vigente…`, `Si_MS04_o_MS08…`, `Registrar_relee…`, `El_validador_de_datos…`, `Registrar_datos_guarda_contra_Oracle` | C1 |
| `ConfirmarSolicitudManejador` | `C3_confirmar…`, `Dos_confirmaciones…`, `No_confirma…`, `Una_confirmada…`, `Tras_varios_choques…` | C3 |
| `CambiarLineaManejador` y validador | `A9_…`, `La_misma_linea…`, `El_validador_de_linea` | C1 |
| Endpoints, permisos y errores | `El_recorrido_completo…`, `Un_cuerpo_no_valido…`, `…no_existe_es_404`, `Los_conflictos…`, `Si_MS08_o_MS04…503`, `Sin_token…`, `MS09_solo_puede_leer…`, `Los_endpoints_coinciden…` | C1, C3 |
| `ProspectosHttp`, `CatalogoLineasHttp` | `ClientesHttpTests`; `MS04_cumple_el_pacto_con_MS06`, `MS08_cumple_el_pacto_con_MS06` | C1, C2 |
| `SolicitudRepositorio` | `Todas_las_columnas…`, `Un_lead_una_solicitud…`, `Nadie_escribe…` | — |
| `SolicitudCredito.RegistrarPrecalificacion` | `Guarda_el_resultado_y_sustituye_los_factores`, `Ignora_lo_que_no_es_de_la_elegida…` | SCRUM-41 C2 |
| Borrado del resultado (`Elegir`, `CambiarLinea`) | `Cambiar_de_escenario_o_de_linea_borra_el_resultado` | SCRUM-41 |
| `RegistrarPrecalificacionManejador` y consumidor | `El_manejador_guarda…`, `PrecalificacionEmitida_se_guarda_una_vez…`, `…desconocida_va_a_fallidos`, `MS09_publica_PrecalificacionEmitida_como_MS06_la_espera` | SCRUM-41 C2, C4 |
| Restricciones de la precalificación | `Las_restricciones_de_la_precalificacion_se_aplican` | — |
| `SolicitudDbContext` (migración, restricciones) | `La_migracion…`, `Las_restricciones_de_DAT_02…` | — |
| `SolicitudConfirmada` por outbox | `Dos_confirmaciones_simultaneas_publican_un_solo_evento` | C3 |
| `AddSolicitud` | `AddSolicitud_registra…` y todo `SolicitudIntegracionTests` | — |

`Program.cs` no tiene prueba automática.

## Pendiente para Arquitectura

- `ID_PROSPECTO` y `LINEA_CODIGO` no están en DAT-02; CLS-01 guarda la línea en el Lead. `solicitud_credito` no tiene claves foráneas a otros esquemas y todavía solo las columnas de esta historia.
- `elegir()` es de `Simulacion` en CLS-01; aquí es `SolicitudCredito.Elegir` con `ID_SIMULACION_ELEGIDA` (SAD-06), sin clave foránea a MS-07. `EscenarioElegido` es un contrato propuesto.
- MS-06 no guarda identidad (DAT-02 la pone en el prospecto): `campoPendiente()` y `resumir()` la leen de MS-04, y `registrarDato()` no admite esos campos.
- `iniciar(lead)` de CLS-01 recibe aquí los identificadores, y **no pasa el lead a EN_CAPTURA**: lo coordina MS-02 (SCRUM-38).
- `asesor_lead` no está en DAT-02. CU-08 no pide un mínimo de documentos para enviar a resolución: no se exige. `registrarDocumento()` no publica evento, así que MS-14 no lo ve.
- El Comité no tiene todavía una consulta para leer la solicitud que resuelve: solo recibe el aviso con los identificadores.
- El cambio de línea (A9) no está en CLS-01; el dato de monto y plazo no vuelve a validarse al confirmar si el catálogo cambió después.
- 503 es un tipo de error nuevo (`TipoError.NoDisponible`) en `BuildingBlocks.Core`.
- `VERSION_REGLAS` y `SIMULACION_ELEGIDA_EN` no están en DAT-02. La primera la pide SCRUM-41 C2; la segunda permite a MS-09 volver a publicar cuando se regresa a un escenario cuyo resultado se había borrado. `id_regla_precalificacion` no tiene clave foránea (es de MS-09).
- La API y `SolicitudConfirmada` son contratos propuestos.
- El token de servicio hacia MS-04 y MS-08 es de Seguridad (SCRUM-62): sin él esas llamadas responden 401 y MS-06 devuelve 503.
