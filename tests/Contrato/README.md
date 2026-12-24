# tests/Contrato · pruebas de contrato

> **Estado:** etapa 1, con las relaciones entre los servicios del flujo 1 ([SAD-07, sección 10](../../Documentacion/Complementarios/planes/plan-organizacion-monorepositorio.md#10-plan-de-migración-por-etapas)). Responsable: Arquitectura de software, con Backend.

`July.Contrato.Tests`: PactNet entre consumidor y proveedor. El consumidor fija el pacto con su cliente o manejador real; el proveedor lo verifica con su API en Kestrel o con el mensaje que su código publica, con la forma del cable (`OutboxMessage.De`). Cada prueba genera su propio pacto en la salida de compilación: no se versionan, no hay Pact Broker y no dependen del orden. La telemetría de Pact queda desactivada desde el propio ejecutable.

| Consumidor → proveedor | Qué cubre |
|---|---|
| MS-02 → MS-03 | `POST /v1/intenciones`, con y sin línea |
| MS-02 → MS-04 | `POST /v1/prospectos` (WhatsApp y web), `GET /v1/prospectos/{id}`, `POST …/consentimiento`, `POST …/consulta-socio` |
| MS-02 → MS-05 | `POST /v1/leads` |
| MS-02 → MS-08 | `GET /v1/lineas-credito` |
| MS-03 → MS-08 | `GET /v1/lineas-credito`, con palabras clave |
| MS-08 ← MS-02 | `ValorPublicado` de una tasa |
| MS-02 ← MS-01 | `MensajeRecibido` (WhatsApp y web) |
| MS-01 ← MS-02 | `EnviarMensaje` (WhatsApp y web) |
| MS-09 → MS-06 | `GET /v1/solicitudes/{id}` |
| MS-09 → MS-07 | `GET /v1/simulaciones/{id}` |
| MS-09 → MS-04 | `GET /v1/prospectos/{id}`, edad y condición |
| MS-05 ← MS-09 | `PrecalificacionEmitida` |
| MS-06 ← MS-09 | `PrecalificacionEmitida`, con sus campos ampliados |

No están las relaciones con servicios que aún no existen: MS-12 (`AsignacionAceptada`), MS-13 (`EnviarAviso`) y los consumidores de los demás eventos. Se añaden cuando se construya cada uno.
