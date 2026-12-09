# BuildingBlocks · bibliotecas compartidas

> **Estado:** solo organización. La primera versión en .NET se borró al volver al stack de SAD-04 (decisión D-07 de REV-04); se vuelve a escribir en NestJS en la **etapa 0-C (base común de código)** ([SAD-07, sección 10](../../Documentacion/Complementarios/planes/plan-organizacion-monorepositorio.md#10-plan-de-migración-por-etapas)).

Bibliotecas técnicas, sin lógica de negocio y sin submódulo de Git (lección L-01):

| Proyecto | Qué resuelve |
|---|---|
| `core` | Comandos, consultas, resultados y errores; forma de un evento de integración |
| `persistence` | Cliente Prisma por esquema de PostgreSQL, *outbox* e *inbox* |
| `messaging` | Publicación del *outbox* en RabbitMQ y consumo idempotente |
| `security` | JWT interno (regla L5) y cifrado por columna con `pgcrypto` y llaves en Vault |

Son paquetes de npm del espacio de trabajo (`@july/core`, …), usados por el BFF y los servicios NestJS. MS-03 (FastAPI) no los usa.
