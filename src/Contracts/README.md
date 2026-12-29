# Contracts · contratos entre componentes

> **Estado:** en construcción para el backend según [PLA-04](../../Documentacion/Complementarios/planes/prompt-backend-por-epicas.md); contratos propuestos de MS-01 (con el WebSocket del widget), MS-02, MS-03, MS-04, MS-05, MS-12 (API y eventos), MS-11 (API y eventos), MS-08 (API y eventos), MS-09 (API y eventos), MS-06 (API y eventos), MS-07 (API y eventos), MS-10 (API y eventos) MS-13 (API, comando y eventos), MS-14 (API) y el BFF del panel (API), pendientes de Arquitectura.

- `openapi/`: un `openapi.yaml` por servicio (OpenAPI 3.1). El gateway WSO2 los importa y el panel y el widget generan sus clientes desde ellos (regla L1).
- `asyncapi/`: eventos y comandos de RabbitMQ (AsyncAPI 3).
- `comun/` en cada una: el esquema común de errores y el sobre común de eventos.

Se revisan como artefactos y se versionan con semver (SAD-06, sección 8). Responsable: Arquitectura de software.
