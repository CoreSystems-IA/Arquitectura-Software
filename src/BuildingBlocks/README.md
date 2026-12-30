# BuildingBlocks · bibliotecas compartidas

> **Estado:** en construcción para el backend según [PLA-04](../../Documentacion/Complementarios/planes/prompt-backend-por-epicas.md); base común en uso desde MS-04.

Bibliotecas técnicas, sin lógica de negocio y sin submódulo de Git (lección L-01):

| Proyecto | Qué resuelve |
|---|---|
| `July.BuildingBlocks.Core` | Comandos, consultas, resultados y errores; forma de un evento de integración |
| `July.BuildingBlocks.Persistence.Oracle` | DbContext base por esquema, *outbox* e *inbox*; health check «oracle» (en `/health`, no en `/alive`) |
| `July.BuildingBlocks.Messaging.RabbitMQ` | Publicación del *outbox* (o directa, sin base de datos) y consumo idempotente (3 intentos y a fallidos; el consumidor puede armar el evento desde la entrega, con su clave, y actuar al agotar los intentos con `AlAgotarAsync`: alcance nuevo, antes del nack, sin marcar el inbox; también hasta 3 intentos, cada uno con su alcance; si fallan todos se registra y el mensaje va igual a fallidos; un mensaje ilegible no lo llama). `ConsumidorEfimero`: cola exclusiva por réplica, sin base de datos ni reintentos, para avisos en tiempo real (BFF del panel) |
| `July.BuildingBlocks.Security` | JWT interno (regla L5) y cifrado por columna |
