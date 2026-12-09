# Shared · tipos compartidos entre servicios

> **Estado:** solo organización. La primera versión en .NET se borró al volver al stack de SAD-04 (decisión D-07 de REV-04); se vuelve a escribir en NestJS en la **etapa 0-C (base común de código)** ([SAD-07, sección 10](../../../Documentacion/Complementarios/planes/plan-organizacion-monorepositorio.md#10-plan-de-migración-por-etapas)).

Paquete `@july/shared`: solo tipos (regla R-D4 de SAD-06). Las enumeraciones de CLS-01, la clase abstracta `Configuracion`, los 8 roles del panel, los nombres de recursos y, desde la etapa 1, los contratos de eventos en TypeScript, con un módulo por servicio publicador. MS-03 genera sus tipos de Python desde `src/Contracts/`.
