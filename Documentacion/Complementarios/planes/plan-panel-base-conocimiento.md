# Plan: panel de la base de conocimiento

**ID:** PLA-03 · **Versión:** 0.5 · **Fecha:** 2026-12-24 · **Estado:** Borrador (con decisiones abiertas)  
**Deriva de:** requisito de la reunión del 2026-12-23, NEG-02, CLS-01, SAD-03, PLA-02

## Requisito

July responde con la información de la cooperativa (NEG-02). Un rol específico la mantiene desde la web y actualiza los valores que cambian con nuevas regulaciones o leyes, sin programar.

## Qué ya está previsto

| Pieza | Dónde |
|---|---|
| Publicar por versiones, con una sola versión vigente | `Configuracion` (CLS-01), SCRUM-53 |
| Preguntas frecuentes, guiones y plantillas | `PlantillaMensaje`, MS-02, Administrador del asistente |
| Líneas de crédito (tasas, plazos, montos, requisitos) | `LineaCredito`, MS-08, Área de productos y crédito, SCRUM-40 |
| Reglas de precalificación | `ReglaNegocio`, MS-09, Comité de crédito |
| Pantallas para publicar | SCRUM-78 |

## Qué falta

1. Dar al Administrador del asistente toda la base de conocimiento: hoy publicar está repartido entre cuatro actores.
2. Dónde guardar los valores que no son de crédito: ahorros, seguros, DPF, agencias y horarios.
3. Que cada valor se escriba una sola vez: las respuestas usan variables (`{tasaConsumo}`) que `PlantillaMensaje.componer()` reemplaza. Así, cambiar la tasa actualiza todas las respuestas.
4. Casos de uso de editar y publicar, con historial de quién cambió qué y desde cuándo rige.

## Decisiones

| ID | Decisión | Respuesta o propuesta |
|---|---|---|
| D-1 | ¿Rol nuevo o uno existente? | **Decidido (2026-12-23):** se usa el **Administrador del asistente**, que ya publica las preguntas frecuentes; no se crea un noveno rol. |
| D-2 | ¿Qué puede cambiar ese rol? | **Aplicada:** los valores que July comunica, tasas incluidas. Las reglas de precalificación siguen con el Comité de crédito. |
| D-3 | ¿Publica solo o con aprobación? | **Aplicada:** aprueba el Área de productos y crédito. |
| D-4 | ¿Dónde viven los valores? | **Aplicada:** una clase `Parametro` (clave, valor, versión), sin clases por producto. No se usó `ReglaNegocio`: habría cambiado una enumeración del código, que está en pausa. |

## Estado

Hecho el 2026-12-23: sin casos de uso nuevos (salen del mapa de capacidades), la gestión queda en CU 2.2.2.2 «Consultar tasas y plazos por línea», como alternativos A10 y A11 del flujo 2, en CU-02, CU-04, CU-06, CU-08 y CU-09; DOM-01, CLS-01, CLS-02, ROB-01, SEC-01, LIN-01, DAT-01 (tabla y SQL), SAD-03 y SCRUM-78 en PLA-02.

Tasa única (2026-12-24): La tasa se cambia solo en la base de conocimiento: al publicar el parámetro `tasa<Línea>` (por ejemplo, `tasaConsumo`) se publica una nueva versión de la línea con ese valor.

Pendiente:

- **Diagrama entidad-relación de DAT-01:** falta la tabla `parametro`.
- **SQL:** no se ha ejecutado contra una base de datos.
- **Prototipo (PRO-02) y rol en el código.** Jira se actualizó el 2026-12-24 (SCRUM-40, SCRUM-78 y la nueva SCRUM-94).

**Se comprueba** cuando el rol propone un valor, otra persona lo aprueba, la siguiente respuesta de July lo usa y queda el historial.
