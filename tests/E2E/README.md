# tests/E2E · pruebas de punta a punta

> **Estado:** los tres flujos de CU-08 en el backend ([SAD-07, sección 10](../../Documentacion/Complementarios/planes/plan-organizacion-monorepositorio.md#10-plan-de-migración-por-etapas)). Playwright sobre las interfaces llega en su etapa.

`July.Flujos.Tests`: MS-01 a MS-14 y el BFF del panel, compuestos como sus `Program.cs`, en un proceso, contra un solo Oracle (un esquema por servicio; MS-03 no guarda nada, ni el BFF) y RabbitMQ y Redis reales (necesita Docker). Las tres clases comparten la plataforma (colección `plataforma`) y por eso corren en serie; cada prueba de los flujos 2 y 3 usa su teléfono y su agencia.

- Los datos de partida se publican por las API, con el rol que exigen: guion y plantilla `RETOMA` (ADMINISTRADOR), tasas (propone ADMINISTRADOR, aprueba PRODUCTOS_CREDITO), líneas (PRODUCTOS_CREDITO), regla de precalificación (COMITE_CREDITO), reglas de prioridad y enrutamiento (JEFE_COMERCIAL), colaboradores (ADMINISTRADOR), plantillas `RECORDATORIO` y `REACTIVACION`, agencias (ADMINISTRADOR) y horarios (AGENCIA). La campaña de MS-01 es la única fila insertada.
- Core, LLM, WhatsApp, CRM y servicio de notificaciones son los simulados de cada servicio. El token de servicio de las llamadas entre servicios lo pone la prueba (SCRUM-62). El de un colaborador lleva como audiencias el BFF y los servicios que este llama, como tendrá que emitirlo WSO2.
- Corren los trabajos de Quartz de MS-10 a MS-13 (uno por host, con nombre de planificador propio); para no esperar plazos, la prueba mueve la fecha en Oracle. El de abandono de MS-02 no se registra: se dispara con `VencerPlazoComando` tras envejecer la actividad de esa conversación.

| Prueba del flujo 1 | Caso de CU-08 flujo 1 |
|---|---|
| `Web_del_primer_mensaje_al_numero_de_seguimiento` | Principal por la web (origen directo y campaña), A10 |
| `WhatsApp_con_campana_consulta_socio_no_duplica…` | Principal por WhatsApp, mensajes repetidos, aceptación del lead (llega a la cita para que MS-12 asigne), teléfono nunca en claro |
| `El_rechazo_del_aviso_deja_el_menu_basico…` | Rechazo del aviso: sin lead y sin texto a MS-03 |
| `El_asesor_ve_el_historial_acepta…` | A6, derivación a un asesor |
| `El_retiro_del_consentimiento…` | A11 |

| Prueba del flujo 2 (`FlujoDosTests`) | Caso de CU-08 flujo 2 |
|---|---|
| `Principal_por_WhatsApp…` | Principal, de «Iniciar mi solicitud» a la cita, con sus eventos y el aviso a la agencia |
| `No_apto_la_alternativa_elegida…` | NO_APTO, alternativa y nueva precalificación |
| `A_revisar_da_numero_de_caso…` | A_REVISAR, número de caso y `CasoRevisionAbierto` |
| `Cambiar_de_linea_borra…` | A9: borra elección y resultado y simula con la nueva |
| `Un_horario_que_otra_persona_toma…` | A14 |
| `Abandono_una_sola_plantilla…` | A5 |
| `Un_mensaje_repetido_no_duplica…` | Webhook y evento de MS-01 repetidos |
| `La_cedula_el_telefono_y_el_correo…` | Sin cédula, teléfono ni correo en claro en Oracle, Redis, broker ni registros; nada de identidad ni ingresos a MS-03 |

| Prueba del flujo 3 (`FlujoTresTests`) | Caso de CU-08 flujo 3 |
|---|---|
| `Principal_del_lead_precalificado_al_desembolso` | Pasos 1 a 55: ficha, CRM, asignación, recordatorio, confirmación, atención, resolución, cierre y recorrido verificable en MS-14 |
| `Si_vence_el_plazo_se_reasigna…` | El plazo de atención vence: otro asesor, y el primero deja de ver el lead |
| `Con_el_CRM_caido…` | A3: pendiente, aviso al jefe y reintento sin duplicar |
| `El_prospecto_cambia_la_cita…` | A7 |
| `Sin_respuesta_recordatorio_reactivacion…` | Reactivación y agotadas, sin plantillas de más |
| `Cierre_PERDIDO_no_divulga_el_motivo…` | Motivo fuera de broker, avisos y registros; sin más recordatorios; conversación nueva |
| `Los_datos_personales_no_quedan_en_claro…` | Sin cédula, teléfono ni correo en claro; por el panel solo los ve completos el asesor asignado |
| `En_tiempo_real_el_asesor_recibe…` | SignalR: cada asesor solo lo de sus leads |

Quedan en claro, y la última prueba del flujo 2 lo comprueba: los ingresos (columna de MS-06, DAT-02) y los nombres tal como se escriben en el chat (`mensaje.contenido` de MS-02).

A8 (línea que deja de estar vigente) no se prueba aquí: no hay operación que retire una línea; lo cubren las pruebas de MS-02 y MS-06.

El guion con los números de paso es el prototipo PRO-01 (`Documentacion/Complementarios/prototipo/`).
