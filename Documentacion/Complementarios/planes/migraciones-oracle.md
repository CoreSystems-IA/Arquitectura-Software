# PLA-06 · Migraciones Oracle por servicio y orden de integración

| Campo | Valor |
|---|---|
| Versión y fecha | 1.0 · 2026-12-27 |
| Estado | Borrador para decisión del DBA de PJL · SCRUM-52 · PO-04 abierto |
| Deriva de | SAD-05 §6.2, SAD-06 L2, SAD-07 PO-04 y PO-09, DAT-01 §7.5, DAT-02 y PLA-02 |
| Relaciones | SCRUM-25, SCRUM-26, SCRUM-27, SCRUM-49 a SCRUM-58, REA-06 |

## Propuesta para el DBA

Recomiendo **EF Core 10 con Oracle.EntityFrameworkCore y revisión del SQL por el DBA**. El repositorio ya fija el proveedor en Directory.Packages.props, incluye dotnet-ef y configura el historial por esquema en AddJulyOracle. La rama de Backend ya contiene trabajo aprovechable. Si PJL exige Liquibase para operar sus bases, trasladar las migraciones revisadas al changelog antes de integrar y retirar la vía de despliegue EF. Mantener EF para acceso a datos. Nunca aplicar dos historiales al mismo esquema.

| Criterio | EF Core con [ODP.NET](https://docs.oracle.com/en/database/oracle/oracle-database/26/odpnt/ODPEFCore.html) | Liquibase |
|---|---|---|
| Fuente versionada | Clases y snapshot en Shared/Data/Migrations del proyecto propietario. El SQL generado es un artefacto, no otra fuente editable. | Changelog por esquema en deployments/configs/oracle/changelog y cambios SQL/PLSQL revisables por el DBA. |
| Revisión y compatibilidad | Generar SQL entre dos versiones exactas con dotnet ef migrations script. Revisar tipos, identificadores y SQL específico de Oracle. | Revisar SQL por changeset, delimitadores de PL/SQL, versión del cliente y controlador Oracle que PJL admita. |
| Detección | Leer __EFMigrationsHistory en el esquema elegido y contrastar la última versión con la esperada antes y después. Rechazar un estado desconocido. | DATABASECHANGELOG registra los cambios. Validar identificadores, autor, ruta y sumas antes de actualizar. |
| Concurrencia | [Los scripts generados no adquieren el bloqueo de EF](https://learn.microsoft.com/en-us/ef/core/managing-schemas/migrations/applying). Serializar por ambiente y esquema incluso si Jenkins ejecuta varias ramas. | [DATABASECHANGELOGLOCK](https://docs.liquibase.com/secure/user-guide-5-1/what-is-the-database-changelog-lock-table) coordina actualizaciones del mismo historial. Investigar un bloqueo abandonado antes de liberarlo. |
| Operación | Reutiliza la solución .NET y el proveedor fijado. El DBA puede revisar y aplicar el artefacto sin compilar. | Conveniente si PJL ya mantiene los agentes, controladores y procedimientos de recuperación. No se ha confirmado ese estándar. |

**Decisiones solicitadas al DBA**. Confirmar herramienta, versión y edición Oracle objetivo, ejecución con credenciales separadas y procedimiento de recuperación. Acordar si QUARTZ usa los scripts de la versión aprobada por el equipo y cómo se registran en la herramienta elegida. Arquitectura debe registrar la decisión, el responsable y la fecha en SAD-07. Esta propuesta no cierra PO-04.

## Evidencia antes de construir la migración inicial

En `origin/main@3019dda` no hay migraciones de negocio. En `origin/SCRUM-9-backend-flujo-2@b7b11ce` se inspeccionaron 12 migraciones provisionales en nueve servicios, sin fusionarlas ni ejecutarlas. Contrastarlas con el modelo antes de generar SCRUM-49.

| Esquemas | Diferencia que revisar |
|---|---|
| MS01, MS02, MS04, MS05 | Hay iniciales e INBOX/OUTBOX. MS02 agrega PARAMETRO y el handoff de Backend identifica LINEA_PROPUESTA, NECESIDAD, NUMERO_SEGUIMIENTO, VERSION_AVISO y VERSION fuera de la referencia. Acordar propiedad y significado. |
| MS06, MS07 | Hay migraciones de simulación elegida y precalificación. Falta SOLICITUD_DOCUMENTO en los CreateTable revisados. Confirmar que la simulación pertenece a la solicitud antes de aceptar la selección. |
| MS08, MS09, MS10 | Revisar LINEA_TASA y HORARIO_AGENCIA frente a la versión integrada de DAT-01. Mantener las copias de reglas por dueño y tipo. |
| MS11, MS12, MS13, MS14 y QUARTZ | Sin inicial en la rama inspeccionada. MS13 requiere contrato de envíos. Las tablas de Quartz deben corresponder a su versión. MS03 no recibe esquema. |

## Despliegue propuesto y prueba de aceptación

1. Congelar la versión de cada contrato e inventariar columnas, tipos, claves internas y referencias lógicas. Revisar junto con Seguridad qué campos llevan cifrado e índice ciego antes de fijar longitudes. Mantener DAT-02 como referencia.
2. Generar un solo artefacto por esquema y versión, con revisión de DBA y huella del artefacto. Probar en Oracle aislado tanto desde cero como desde la versión anterior. Verificar que una segunda ejecución sin pendientes no aplique DDL. Ejecutar dos despliegues simultáneos al mismo esquema y comprobar una sola aplicación.
3. En Jenkins, tras pruebas y controles de seguridad, bloquear el par ambiente/esquema, comprobar PDB e historial, obtener de Vault la identidad de migración y aplicar antes de desplegar réplicas. Comparar diccionario, restricciones habilitadas, objetos inválidos e historial. Liberar el bloqueo y promover únicamente si todo coincide. No ejecutar migraciones desde cada réplica. Coordinar PO-05 y el Quality Gate con Arquitectura.
4. Simular un fallo intermedio. Oracle hace [COMMIT implícito alrededor del DDL](https://docs.oracle.com/en/database/oracle/oracle-database/26/sqlrf/COMMIT.html). Detener la promoción, preservar bitácora y comparar el estado físico con el historial. El DBA decide entre corrección hacia adelante probada y restauración ensayada. No reintentar a ciegas, editar el historial manualmente ni asumir que ROLLBACK revierte el DDL.

## Orden para la integración del 6 de enero de 2027

| Historia | Entrega verificable | Dependencia o responsable |
|---|---|---|
| SCRUM-51 | Arranque, conexiones y aislamiento, ver [REA-06](../realizado/oracle-local.md) | Infraestructura para RabbitMQ, Arquitectura para 0-B y 0-C |
| SCRUM-52 | Elegir una herramienta y validar el ciclo de despliegue | DBA y SCRUM-25 |
| SCRUM-50 y SCRUM-49 | Inventariar primero las referencias, después materializar el DDL una sola vez y probar FK internas y ausencia de FK externas | Contratos de Backend, PO-04, PO-09 y diseño de SCRUM-56 |
| SCRUM-53 | Dos publicaciones concurrentes, una vigente e historial inmutable | DDL de líneas, reglas y plantillas |
| SCRUM-54 | Probar cadena de eventos, concurrencia y rechazo de cambios | Identidad de ejecución MS14 y política de minimización |
| SCRUM-55 | Reproducir eventos duplicados y desordenados en las tres proyecciones | Contratos de Backend y broker operativo |
| SCRUM-56 | Probar índice ciego, rotación y máscara con datos ficticios | Seguridad, Vault y DBA para TDE. No se ha acreditado TDE en local. |
| SCRUM-57 | Probar retirada, supresión y excepciones por tabla, incluidos respaldos | Plazos y excepciones aprobados por el delegado de protección de datos |
| SCRUM-58 | Carga repetible protegida y tres resultados de precalificación | Catálogos, reglas y migraciones aprobados |

La validación integral requiere aplicación, broker y servicios desplegados. No hay resultados E2E ni comandos de migración o carga aprobados en esta revisión. Para IA, MS03 sigue sin estado transaccional. Una eventual búsqueda de FAQ con Oracle AI Vector Search requiere confirmar versión, dueño del índice, origen, permisos, versión de documentos y trazabilidad de recuperación. No se concede acceso SQL al LLM o MCP. Simulación y precalificación siguen en MS07 y MS09.

**PR propuesto · SCRUM-52**. Revisar con el DBA la vía de migración por esquema y conciliar las migraciones provisionales de Backend. Incluye condiciones de prueba y recuperación. No cambia Jenkins, los contratos ni la decisión PO-04.
