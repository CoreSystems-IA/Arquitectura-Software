# tests/E2E · pruebas de punta a punta

> **Estado:** etapa 1, flujo 1 de CU-08 en el backend ([SAD-07, sección 10](../../Documentacion/Complementarios/planes/plan-organizacion-monorepositorio.md#10-plan-de-migración-por-etapas)). Los flujos 2 y 3, y Playwright sobre las interfaces, llegan en sus etapas.

`July.Flujos.Tests`: MS-01 a MS-05 compuestos como sus `Program.cs`, en un proceso, con un esquema de Oracle por servicio y RabbitMQ y Redis reales (necesita Docker). MS-08 es un doble HTTP con su contrato; MS-12 es un evento publicado por la prueba; core, LLM y WhatsApp son los simulados de cada servicio. El token de servicio de las llamadas entre servicios lo pone la prueba (SCRUM-62).

| Prueba | Caso de CU-08 flujo 1 |
|---|---|
| `Web_del_primer_mensaje_al_numero_de_seguimiento` | Principal por la web (origen directo y campaña), A10 |
| `WhatsApp_con_campana_consulta_socio_no_duplica…` | Principal por WhatsApp, mensajes repetidos, aceptación del lead, teléfono nunca en claro |
| `El_rechazo_del_aviso_deja_el_menu_basico…` | Rechazo del aviso: sin lead y sin texto a MS-03 |
| `El_asesor_ve_el_historial_acepta…` | A6, derivación a un asesor |
| `El_retiro_del_consentimiento…` | A11 |

El guion con los números de paso es el prototipo PRO-01 (`Documentacion/Complementarios/prototipo/`).
