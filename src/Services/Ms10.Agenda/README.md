# MS-10 · Agenda y citas

> **Estado:** API construida para el flujo 2 de CU-08 (SCRUM-42) el recordatorio del flujo 3 (SCRUM-45) y la atención y el cierre (SCRUM-46), según [PLA-04](../../../Documentacion/Complementarios/planes/prompt-backend-por-epicas.md).

El Personal de agencia publica sus horarios; MS-02 los consulta y reserva, reprograma o confirma la cita, y el asesor del lead le programa un recordatorio. Ficha en [SAD-03, sección 2](../../../Documentacion/Arquitectura/3-vista-de-desarrollo/microservicios-july.md#2-tabla-resumen-de-microservicios).

| Campo | Valor |
|---|---|
| Esquema de Oracle | `ms10`: `AGENCIA`, `HORARIO_AGENCIA`, `CITA`, `ASESOR_LEAD`, `OUTBOX`, `INBOX` |
| Eventos | `CitaReservada`, `CitaReprogramada`, `CitaConfirmada`, `CitaAtendida` (`ms10.cita-…`), `RecordatorioVencido`, `RecordatorioSinRespuesta` y `EnviarAviso` al rol AGENCIA, con el código de la agencia, al reservar, reprogramar y confirmar. Consume `AsesorAsignado` y `LeadCerrado` |
| Contratos | [openapi](../../Contracts/openapi/ms10-agenda/openapi.yaml), [asyncapi](../../Contracts/asyncapi/ms10-agenda/asyncapi.yaml) |
| Desplegable | imagen `ms10-agenda`, host `July.Services.Agenda.Api` |
| Responsable | Backend |

## Endpoints

| Endpoint | Quién | Qué devuelve |
|---|---|---|
| `PUT /v1/agencias/{codigo}` {`nombre`, `activa`} | ADMINISTRADOR | La agencia. Código: hasta 10 de `A-Z0-9_-` |
| `GET /v1/agencias` | MS-02, ADMINISTRADOR, AGENCIA | Las activas |
| `POST /v1/agencias/{codigo}/horarios` {`horarios`} | AGENCIA, solo la de su claim `agencia` | Entre 1 y 200, futuros, con zona y sin repetir el instante; los ya publicados no cambian |
| `GET /v1/agencias/{codigo}/horarios?desde=&hasta=` | MS-02 | Libres y futuros, por fecha, hasta 20; `hasta` es opcional (A14) |
| `POST /v1/citas` {`idCita`, `idLead`, `agencia`, `fechaHora`} | MS-02 | RESERVADA; repetir devuelve la cita |
| `GET /v1/citas/{id}` | MS-02 | La cita |
| `GET /v1/citas?lead={id}` | MS-02, o el ASESOR del lead | Las del lead, por fecha (U `Las_citas_de_un_lead_salen_por_fecha`; E `C1_a_C3…`, `Listar_sin_lead_es_400`; I `C1_a_C3_la_agenda…`) |
| `POST /v1/citas/{id}/reprogramacion` {`fechaHora`} | MS-02 | REPROGRAMADA; libera el horario anterior |
| `POST /v1/citas/{id}/confirmacion` | MS-02 | CONFIRMADA; corta el ciclo del recordatorio y avisa a la agencia (paso 35). Repetir no avisa otra vez |
| `GET /v1/citas?desde=&hasta=` | ASESOR | Las de sus leads en el rango, hasta 200 (BFF del panel; E `El_asesor_lista_en_un_rango_solo_las_citas_de_sus_leads`, I `Las_citas_de_un_asesor_salen_de_Oracle`) |
| `GET /v1/citas?agencia=&desde=&hasta=` | AGENCIA, solo la suya | Las de la agencia en el rango, por fecha, hasta 200 |
| `POST /v1/citas/{id}/atencion` | AGENCIA, solo sus citas | ATENDIDA desde la hora de la cita; publica `CitaAtendida` con el `sub` como `idColaborador` (403 `MS10.SIN_COLABORADOR` si no identifica a uno); repetir no cambia nada |
| `PUT /v1/citas/{id}/recordatorio` {`fecha`} | El ASESOR del lead (`sub`) | La cita; fecha futura y anterior a la cita; la misma fecha no cambia nada |

Errores: 400 `MS10.VALIDACION`; 403 `MS10.SIN_COLABORADOR`, `MS10.OTRA_AGENCIA`, `MS10.NO_ES_SU_LEAD`; 404 `MS10.AGENCIA_NO_ENCONTRADA` (desconocida o inactiva), `MS10.CITA_NO_ENCONTRADA`; 409 `MS10.CITA_EXISTENTE`, `MS10.HORARIO_NO_PUBLICADO`, `MS10.HORARIO_PASADO`, `MS10.HORARIO_OCUPADO`, `MS10.RECORDATORIO_NO_VALIDO`, `MS10.CITA_ATENDIDA`, `MS10.CITA_NO_ATENDIBLE`, `MS10.CAMBIO`.

Una cita ATENDIDA no se reprograma ni se confirma. Las citas de un lead cerrado dejan de recordarse, aunque `LeadCerrado` llegue antes que la asignación.

## Recordatorio (flujo 3, pasos 25 a 32e)

`RecordatorioJob` (cada 5 s) recorre `PROXIMO_AVISO_EN`. A la fecha publica `RecordatorioVencido`; pasado `Agenda:PlazoRespuesta` sin confirmación, `RecordatorioSinRespuesta`, y se rearma hasta que la cita pase o se confirme. `VERSION` hace que con dos réplicas salga una sola vez. Reprogramar borra el recordatorio. El asesor del lead es el último `AsesorAsignado` (`ASESOR_LEAD`).

Un horario publicado admite una sola cita: lo garantizan la clave foránea de `CITA` a `HORARIO_AGENCIA` y el índice único (agencia, fecha y hora). Las fechas se guardan en UTC; el aviso muestra la hora de Ecuador (`America/Guayaquil`).

## Configuración

| Clave | Qué es |
|---|---|
| `ConnectionStrings:ms10`, `ConnectionStrings:rabbitmq` | Oracle y RabbitMQ |
| `JwtInterno:Autoridad`, `JwtInterno:Audiencia` | JWT interno |
| `Agenda:PlazoRespuesta` | 24 h por defecto |

En `Development` el servicio aplica sus migraciones al arrancar.

## Función, prueba y criterio

C1: usa los horarios que publica el Personal de agencia. C2: se puede reservar, confirmar y reprogramar. C3: se publican `CitaReservada` y `CitaReprogramada`.

Clases de prueba: `CitaTests`, `ManejadoresTests`, `RecordatorioTests` (unitarias), `AgendaIntegracionTests` (integración), `AgendaApiTests` (extremo a extremo), `DependenciasTests`. Pacto con MS-02 en `tests/Contrato/`.

| Función | Prueba | Criterio |
|---|---|---|
| `Cita.Reservar`, `Reprogramar`, `ActualizarEstado` | `C2_se_reserva…`, `No_se_reserva…`, `C2_reprogramar_y_confirmar…`, `Aqui_solo_se_confirma` | C2 |
| Confirmar (paso 35), atender, listar por agencia y por asesor, cierre del lead | `CierreTests`, `Pasos_36_a_38_la_agencia…`, `El_lead_cerrado_llega_por_el_broker…`, los pactos de `ContratosCierreTests` | SCRUM-46 C1 |
| `FechaConZona.Leer`, `Agencia`, `HorarioAgencia` | `Las_zonas…`, `Sin_zona…`, `La_agencia_y_el_horario…` | C1 |
| `PublicarAgenciaManejador`, `ListarAgenciasManejador` | `El_catalogo_de_agencias…` | C1 |
| `PublicarHorariosManejador` y validador | `C1_publicar_horarios…`, `No_publica_horarios…`, `C1_solo_publica_en_la_agencia…`, `Publicar_en_otra_agencia…`, `Los_horarios_publicados…`, `Se_publican_de_1_a_200…`, `Dos_publicaciones_simultaneas…` | C1 |
| `ConsultarAgendaManejador` | `C1_la_agenda_da_los_libres…` | C1 |
| `ReservarCitaManejador` | `C2_y_C3_reservar…`, `Repetir_el_identificador…`, `C1_no_reserva…`, `Un_horario_ocupado…`, `Si_otra_peticion…`, `Ante_choques…`, `Dos_reservas_simultaneas…`, `La_misma_reserva…` | C1, C2, C3 |
| `ReprogramarCitaManejador`, `ConfirmarCitaManejador`, `ObtenerCitaManejador` | `C2_y_C3_reprogramar…`, `No_reprograma…`, `Reprogramar_y_confirmar_releen…`, `Dos_reprogramaciones_simultaneas…`, `La_misma_reprogramacion_o_confirmacion…` | C2, C3 |
| Endpoints, permisos y validadores | `C1_a_C3_el_recorrido_completo…`, `Un_cuerpo_no_valido…`, `Consultar_con_un_rango…`, `Lo_que_no_existe…`, `Sin_token…`, `Los_endpoints_coinciden…`, `Los_demas_validadores…` | — |
| Recordatorio, su trabajo y `AsesorAsignado` | `RecordatorioTests`, `Paso_25_el_asesor…`, `Dos_replicas_publican_el_recordatorio…`, `El_asesor_que_asigna_MS12…` | — |
| `AgenciaRepositorio`, `CitaRepositorio`, migración | `C1_a_C3_la_agenda_va_y_vuelve…`, `La_base_no_admite…`, `La_migracion…` | C1, C2, C3 |

`Program.cs` no tiene prueba automática.

## Pendiente para Arquitectura

- `HORARIO_AGENCIA` no está en DAT-02. `CITA` añade `VERSION` (concurrencia), `RECORDATORIO_ENVIADO_EN` y `PROXIMO_AVISO_EN`, y `ASESOR_LEAD` no está en DAT-02. `ASESOR_LEAD.CERRADO_EN` tampoco. No hay operación para cancelar una cita.
- Atender antes de la hora de la cita no se admite (decisión de esta historia). Reprogramar borra el recordatorio: el asesor tiene que programarlo de nuevo.
- El claim `agencia` debe traer el código de la agencia (lo emite Identity Server, SCRUM-62). Sigue sin haber operación para retirar un horario.
- El paso 84 avisa «fecha, hora y prospecto»: el contrato de `EnviarAviso` prohíbe datos personales, así que el aviso lleva agencia, fecha y hora.
- `idLead` no se comprueba contra MS-05 y nada limita cuántas citas tiene un lead.
- Desactivar una agencia no cancela sus citas, pero ya no se pueden reprogramar.
- `Cita.reservar()` de CLS-01 recibe aquí además el `idCita` (lo elige quien llama) y la hora actual.
- La API y los eventos son contratos propuestos.
