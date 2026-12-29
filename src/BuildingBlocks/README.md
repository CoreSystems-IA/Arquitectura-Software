# BuildingBlocks · bibliotecas compartidas

> **Estado:** en construcción para el backend según [PLA-04](../../Documentacion/Complementarios/planes/prompt-backend-por-epicas.md); base común en uso desde MS-04.

Bibliotecas técnicas, sin lógica de negocio y sin submódulo de Git (lección L-01):

| Proyecto | Qué resuelve |
|---|---|
| `July.BuildingBlocks.Core` | Comandos, consultas, resultados y errores; forma de un evento de integración |
| `July.BuildingBlocks.Persistence.Oracle` | DbContext base por esquema, *outbox* e *inbox* |
| `July.BuildingBlocks.Messaging.RabbitMQ` | Publicación del *outbox* (o directa, sin base de datos) y consumo idempotente (el consumidor puede armar el evento desde la entrega, con su clave) |
| `July.BuildingBlocks.Security` | JWT interno (regla L5) y cifrado por columna |
