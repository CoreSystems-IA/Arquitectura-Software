# Aspire · entorno local

> **Estado:** en construcción para el backend según [PLA-04](../../Documentacion/Complementarios/planes/prompt-backend-por-epicas.md); el AppHost registra MS-01 (omite la firma del webhook solo ahí, por ser desarrollo), MS-02, MS-03, MS-04 y MS-05; los demás servicios se añaden al construirse.

`July.AppHost` levanta en una sola orden los 14 microservicios, el BFF, Oracle Free, RabbitMQ, Redis y Vault. `July.ServiceDefaults` es el arranque común de los 15 hosts: telemetría, sondas de salud y resiliencia. Producción no usa Aspire: usa Kubernetes y Helm (pendiente PO-02).
