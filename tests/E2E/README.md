# tests/E2E · pruebas de punta a punta

> **Estado:** flujos 1 y 2 de CU-08 en el backend ([SAD-07, sección 10](../../Documentacion/Complementarios/planes/plan-organizacion-monorepositorio.md#10-plan-de-migración-por-etapas)). El flujo 3, y Playwright sobre las interfaces, llegan en sus etapas.

`July.Flujos.Tests`: MS-01 a MS-10 compuestos como sus `Program.cs`, en un proceso, contra un solo Oracle (un esquema por servicio; MS-03 no guarda nada) y RabbitMQ y Redis reales (necesita Docker). Las dos clases comparten la plataforma (colección `plataforma`) y por eso corren en serie; cada prueba del flujo 2 usa su teléfono y su agencia.

- Los datos de partida se publican por las API, con el rol que exigen: guion y plantilla `RETOMA` (ADMINISTRADOR), tasas (propone ADMINISTRADOR, aprueba PRODUCTOS_CREDITO), líneas (PRODUCTOS_CREDITO), regla de precalificación (COMITE_CREDITO), agencias (ADMINISTRADOR) y horarios (AGENCIA). La campaña de MS-01 es la única fila insertada.
- MS-12 es un evento publicado por la prueba; core, LLM y WhatsApp son los simulados de cada servicio. El token de servicio de las llamadas entre servicios lo pone la prueba (SCRUM-62).
- El temporizador de Quartz no se registra: el abandono se dispara con `VencerPlazoComando` tras envejecer la actividad de esa conversación.

| Prueba del flujo 1 | Caso de CU-08 flujo 1 |
|---|---|
| `Web_del_primer_mensaje_al_numero_de_seguimiento` | Principal por la web (origen directo y campaña), A10 |
| `WhatsApp_con_campana_consulta_socio_no_duplica…` | Principal por WhatsApp, mensajes repetidos, aceptación del lead, teléfono nunca en claro |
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

Quedan en claro, y la última prueba lo comprueba: los ingresos (columna de MS-06, DAT-02) y los nombres tal como se escriben en el chat (`mensaje.contenido` de MS-02).

A8 (línea que deja de estar vigente) no se prueba aquí: no hay operación que retire una línea; lo cubren las pruebas de MS-02 y MS-06.

El guion con los números de paso es el prototipo PRO-01 (`Documentacion/Complementarios/prototipo/`).
