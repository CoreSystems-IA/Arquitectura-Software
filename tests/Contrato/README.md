# tests/Contrato · pruebas de contrato

> **Estado:** flujos 1 y 2, con todas las llamadas y eventos entre MS-01 y MS-10, lo que MS-14 lee de cada emisor y el aviso que MS-13 recibe ([SAD-07, sección 10](../../Documentacion/Complementarios/planes/plan-organizacion-monorepositorio.md#10-plan-de-migración-por-etapas)). Responsable: Arquitectura de software, con Backend.

`July.Contrato.Tests`: PactNet entre consumidor y proveedor. El consumidor fija el pacto con su cliente o manejador real; el proveedor lo verifica con su API en Kestrel o con el mensaje que su código publica, con la forma del cable (`OutboxMessage.De`). Cada prueba genera su propio pacto en la salida de compilación: no se versionan, no hay Pact Broker y no dependen del orden. La telemetría de Pact queda desactivada desde el propio ejecutable.

| Consumidor | Proveedor | Operación | Pacto (prueba) |
|---|---|---|---|
| MS-02 | MS-03 | `POST /v1/intenciones`, con línea, sin línea y con condiciones del crédito | `MS02_fija…MS03 / MS03_cumple…MS02` |
| MS-02 | MS-04 | `POST /v1/prospectos` (WhatsApp y web), `GET /{id}`, consentimiento, consulta de socio, `PATCH /{id}/identidad` | `MS02_fija…MS04 / MS04_cumple…MS02` |
| MS-02 | MS-05 | `POST /v1/leads`, `POST /{id}/captura`, `PUT /{id}/linea` | `MS02_fija…MS05 / MS05_cumple…MS02` |
| MS-02 | MS-06 | Iniciar, campo pendiente, datos, resumen, confirmación | `MS02_fija…MS06 / MS06_cumple…MS02` |
| MS-02 | MS-06 | Lectura, cambio de línea y simulación elegida | `MS06_cumple_la_lectura_el_cambio_de_linea_y_la_eleccion` |
| MS-02 | MS-07 | Cálculo, lista, tabla y alternativa | `MS07_cumple_el_calculo_la_lista_la_tabla_y_la_alternativa` |
| MS-02 | MS-08 | Líneas vigentes y una línea | `MS02_fija…MS08 / MS08_cumple…MS02` |
| MS-02 | MS-08 | Tasa y nombre de las líneas, y requisitos | `MS08_cumple_los_requisitos_y_la_tasa` |
| MS-02 | MS-09 | `POST /v1/precalificaciones`, con y sin regla | `MS09_cumple_la_precalificacion_y_el_rechazo_sin_regla` |
| MS-02 | MS-10 | Agencias, horarios, reserva y citas de un lead | `MS10_cumple_las_agencias_los_horarios_y_las_citas` |
| MS-03 | MS-08 | `GET /v1/lineas-credito`, con palabras clave | `MS03_fija…MS08 / MS08_cumple…MS03` |
| MS-05 | MS-08 | `GET /v1/lineas-credito/{codigo}` | `MS05_fija…MS08 / MS08_cumple…MS05` |
| MS-06 | MS-04 | `GET /v1/prospectos/{id}` | `MS06_fija…MS04 / MS04_cumple…MS06` |
| MS-06 | MS-07 | `GET /v1/simulaciones/{id}` | `MS06_fija…MS07 / MS07_cumple…MS06` |
| MS-06 | MS-08 | Línea y condiciones | `MS06_fija…MS08 / MS08_cumple…MS06` |
| MS-07 | MS-08 | Línea y condiciones | `MS07_fija…MS08 / MS08_cumple…MS07` |
| MS-09 | MS-04 | Edad y condición del prospecto | `MS04_cumple_el_pacto_con_MS09` |
| MS-09 | MS-06 | `GET /v1/solicitudes/{id}` | `MS06_cumple_el_pacto_con_MS09` |
| MS-09 | MS-07 | `GET /v1/simulaciones/{id}` | `MS07_cumple_el_pacto_con_MS09` |
| MS-02 (consume) | MS-01 | `MensajeRecibido` (WhatsApp y web) | `MS01_publica_MensajeRecibido_como_MS02_lo_espera` |
| MS-01 (consume) | MS-02 | `EnviarMensaje` (WhatsApp y web) | `MS02_publica_EnviarMensaje_como_MS01_lo_espera` |
| MS-08 (consume) | MS-02 | `ValorPublicado` de una tasa | `MS02_publica_ValorPublicado_como_MS08_lo_espera` |
| MS-05 (consume) | MS-09 | `PrecalificacionEmitida` | `MS09_publica_PrecalificacionEmitida_como_MS05_la_espera` |
| MS-06 (consume) | MS-09 | `PrecalificacionEmitida`, con sus campos ampliados | `MS09_publica_PrecalificacionEmitida_como_MS06_la_espera` |
| MS-14 (consume) | MS-01 | `MensajeRecibido` | `MS01_publica_MensajeRecibido_como_MS14_lo_espera` |
| MS-14 (consume) | MS-02 | `ValorPublicado` | `MS02_publica_ValorPublicado_como_MS14_lo_espera` |
| MS-14 (consume) | MS-03 | `IntencionDetectada` | `MS03_publica_IntencionDetectada_como_MS14_la_espera` |
| MS-14 (consume) | MS-04 | `ConsentimientoAceptado` | `MS04_publica_ConsentimientoAceptado_como_MS14_lo_espera` |
| MS-14 (consume) | MS-05 | `LeadRegistrado` | `MS05_publica_LeadRegistrado_como_MS14_lo_espera` |
| MS-14 (consume) | MS-06 | `SolicitudConfirmada` | `MS06_publica_SolicitudConfirmada_como_MS14_la_espera` |
| MS-14 (consume) | MS-07 | `SimulacionCalculada` | `MS07_publica_SimulacionCalculada_como_MS14_la_espera` |
| MS-14 (consume) | MS-08 | `CatalogoPublicado` | `MS08_publica_CatalogoPublicado_como_MS14_lo_espera` |
| MS-14 (consume) | MS-09 | `PrecalificacionEmitida` | `MS09_publica_PrecalificacionEmitida_como_MS14_la_espera` |
| MS-14 (consume) | MS-10 | `CitaReservada` | `MS10_publica_CitaReservada_como_MS14_la_espera` |
| MS-14 (consume) | MS-13 | `NotificacionEnviada` | `MS13_publica_NotificacionEnviada_como_MS14_la_espera` |
| MS-13 (consume) | MS-02, MS-04, MS-09, MS-10, MS-11 | `EnviarAviso` (MS-10 con su agencia) | `MSnn_publica_EnviarAviso…como_MS13_lo_espera` |
| MS-12 (consume) | MS-11 | `LeadSincronizado` y `SincronizacionFallida` | `MS11_publica_…_como_MS12_…` |
| MS-12 (consume) | MS-10 | `CitaReservada` | `MS10_publica_CitaReservada_como_MS12_la_espera` |
| MS-05, MS-11 (consumen) | MS-12 | `AsesorAsignado` | `MS12_publica_AsesorAsignado_como_lo_esperan` |
| MS-02, MS-05, MS-14 (consumen) | MS-12 | `AsignacionAceptada` | `MS12_publica_AsignacionAceptada_como_…` |
| MS-02, MS-12 | MS-10 | `RecordatorioVencido`, `RecordatorioSinRespuesta` | `MS10_publica_Recordatorio…` |
| MS-11, MS-12 | MS-10 | `CitaConfirmada` | `MS10_publica_CitaConfirmada_como_la_esperan` |
| MS-02, MS-05, MS-11 | MS-12 | `ReactivacionSolicitada`, `ReactivacionesAgotadas` | `MS12_publica_Reactivaci…` |
| MS-10 | MS-12 | `AsesorAsignado` | `MS12_publica_AsesorAsignado_como_MS10_lo_espera` |
| MS-12 | MS-11 | HTTP: regla de prioridad vigente | `MS11_cumple_el_pacto_con_MS12` |
| MS-13 (consume) | MS-12 | `EnviarAviso` | `MS12_publica_EnviarAviso_como_MS13_lo_espera` |
| BFF del panel | MS-02, 05, 06, 08, 09, 10, 11, 12, 13, 14 | HTTP: una lectura por servicio (`ContratosPanelTests`) | `MSnn_…`; `Todo_destino_del_BFF_existe_en_el_contrato_de_su_servicio` cubre las demás rutas |
| BFF del panel (consume) | MS-02, 05, 06, 10, 11, 12 | Las 17 claves de `Reparto` (y el aviso a un colaborador), solo con los campos que lee | `El_publicador_cumple_lo_que_lee_el_reparto` |

No están las relaciones que aún no tienen emisor (`LeadCerrado`, SCRUM-46) ni los consumidores de los demás eventos; las claves que MS-14 no fija con pacto las cubre su prueba de traducción. Se añaden cuando se construya cada uno.
