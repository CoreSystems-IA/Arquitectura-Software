# Handoff · Aplicación del plan de REV-04

**ID:** REA-03 · **Versión:** 1.0 · **Fecha:** 2026-12-01 · **Estado:** Borrador  
**Deriva de:** [REV-04 · Inconsistencias del repositorio y plan de cambios](../revisiones/revision-inconsistencias-repositorio.md) (secciones 5 y 8)

Resumen para retomar el trabajo del 2026-12-01: qué se buscaba, qué quedó hecho, qué archivos cambiaron, qué falló en el camino y qué sigue.

> **Nota (2026-12-09).** La decisión D-01 de este resumen (SAD-05 vigente) se revirtió con D-07 de REV-04: el stack vuelve a ser SAD-04 y de la cooperativa solo quedan React y WSO2. El código .NET se borró y PO-09 pasa a repartir DAT-02 por esquema de PostgreSQL.

## 1. Objetivo

- Corregir, una por una, las 24 inconsistencias de REV-04 (la unión de la revisión «normal» y la hecha con graphify).
- Al terminar, subir a Google Drive (`SEPTIMO CICLO/ARQUIECTURA/CHAT-BOT/ENTREGABLES-1B`) el SAD-01 **sin la vista de despliegue** y los seis informes por rol. La vista de despliegue se deja en el repositorio para analizarla en la siguiente fase del curso.

Decisiones que dio el usuario: stack SAD-05 vigente (D-01), `PanelCooperativa` como borde del sistema (D-02), brechas de LIN-01 como propuesta (D-05) y, para la entrega, quitar solo el capítulo 8 del SAD. Las demás (D-03, D-04, D-06 y las menores) las propuso esta sesión; están en [REV-04, sección 8](../revisiones/revision-inconsistencias-repositorio.md#8-decisiones-y-estado-después-de-aplicar-el-plan).

## 2. Dónde me quedé

- **Plan aplicado.** 19 inconsistencias corregidas y 5 corregidas en parte (I-02, I-16, I-19, I-20 y I-01 en lo que toca al despliegue). El estado de cada una está en REV-04, sección 8.
- **Comprobaciones en OK:** `verificar-trazabilidad.py` con V1 a V10, V14 y V15; `node pruebas/pruebas.js` recorre 286 de 286 pasos; DAT-02 se crea sin errores en PostgreSQL 16.14; el XML de SAD-01 y de los informes es válido.
- **Drive:** subidos 7 archivos `.docx` (sin convertir a Google Docs) a [ENTREGABLES-1B](https://drive.google.com/drive/folders/1lpcW2MGlho-SHwijaW_GUNSCd5c5R9ZL): `SAD-01 … v0.5 (sin vista de despliegue).docx` e `INF-01` a `INF-06`.
- **Git:** nada tiene commit todavía. Todo está como cambios sin confirmar en `main` (el último commit es `dcf4346`).

## 3. Archivos modificados

| Área | Archivos |
|---|---|
| Mapa de capacidades | `Arquitectura/0-escenarios/01-mapa-capacidades/Archi/mapa-capacidades-y-casos-de-uso-etapa3.archimate` (CAP-03), `.xml` (CAP-05), `mapa-capacidades-y-casos-de-uso-etapa3.png` (CAP-04) |
| Casos de uso | `02-casos-de-uso/casos-de-uso-july.drawio` (CU-02), `casos-de-uso-flujo-01-….drawio` y `.png` (CU-03), `casos-de-uso-por-flujo.md` (CU-06) |
| Especificación | `03-especificacion-casos-de-uso/especificaciones-casos-de-uso.md` (CU-08 v2.2), `especificacion-casos-de-uso-solo-pasos.md` (CU-09 v2.2) |
| Vista lógica | `05-diccionario-de-datos/diccionario-de-datos-etapa3.md` (CLS-01 v3.3), `06-diagrama-de-clases/diagrama-de-clases-etapa3.png`, `08-diagrama-de-robustez/diagramas-de-robustez-etapa3.drawio` y sus 3 `.png` (ROB-01 v2.1), `09-linaje-de-datos/linaje-de-datos-july.md` (LIN-01 v1.1), `10-modelo-de-datos/modelo-de-datos-july.md` (DAT-01 v1.2), `.sql` (DAT-02 v1.1), `.drawio` y `.png` nuevo (DAT-03 v1.1) |
| Vista de procesos | `2-vista-de-procesos/07-diagrama-de-secuencia/diagramas-de-secuencia-etapa3.drawio` y sus 3 `.png` (SEC-01 v2.1) |
| Vista de desarrollo | `3-vista-de-desarrollo/microservicios-july.md` (SAD-03 v1.3), `stack-tecnologico-july.md` (SAD-04, Obsoleto), `stack_tecnologico_PJL.md` (SAD-05 v1.2), `vista-de-desarrollo-july.md` (SAD-06 v1.2) |
| Complementarios | `arquitectura/documento-arquitectura-software-july.docx` (SAD-01 v0.5), `arquitectura/seguridad-bots-suplantacion-y-veracidad.md` (SAD-02), `planes/plan-organizacion-monorepositorio.md` (SAD-07 v1.3), `planes/plan-trazabilidad-flujos-unificados.md` (REV-02), `revisiones/revision-inconsistencias-repositorio.md` (REV-04 v1.1), `revisiones/verificar-trazabilidad.py`, `presentacion/guion-presentacion-readme.md` (PRE-01 v1.1), `presentacion/apuntes-presentacion-cooperativa.md` (PRE-02 v1.1), `prototipo/README.md`, `prototipo/js/dominio.js`, `guiones.js`, `july.js`, `pasos.js` (PRO-01 v0.2), `realizado/registro-cambios-monorepositorio.md` (REA-02), `referencias/Bibliografia/el-mapa-de-capacidades-de-negocio.md` (REF-02), `manual-arquitectura-food-delivery-microservices.md` (REF-04), `informesROL/Informe_Arquitecto_Software.docx`, `Informe_por_rol_Frontend.docx`, `Informe_por_rol_Base_de_Datos.docx` |
| Índice y raíz | `Documentacion/README.md`, `README.md` (portada), `CLAUDE.md` |
| Código (solo `README.md`) | `src/Services/Ms03.Comprension/README.md`, `deployments/configs/README.md` |
| Borrado | `Complementarios/arquitectura/SAD - Documento de Arquitectura de Software - July v0.3.docx` (queda en el historial de git) |

Herramientas de apoyo, fuera del repositorio (scratchpad de la sesión, se pueden perder): `docxed.py` (edición de `.docx` desde su XML), `sad01.py` y draw.io Desktop v32.7.4 (AppImage oficial de jgraph). La imagen de CAP-04 se exportó con el Archi de `~/Downloads/Archi` (informe HTML por línea de comandos).

## 4. Qué cambió

- **Stack (D-01).** SAD-05 (.NET 10, Oracle, Angular, React, Jenkins) es el vigente; SAD-04 pasa a `Obsoleto`. SAD-01 (implementación, procesos, datos, calidad, DA-08 y la nueva DA-10), SAD-06, DAT-01, `CLAUDE.md` y la portada lo reflejan.
- **Especificación.** CU-08 v2.2 tiene 286 pasos: R2 es el alternativo A11 del flujo 1 (35k a 38k), la cita queda siempre reservada en el flujo 2 (D-03), F3·6a es la ficha con la condición de socio «por verificar», A6 del flujo 2 está aclarado, el panel es participante y SA-24 queda alineado con SAD-03.
- **Vista lógica.** CLS-01 v3.3: `PanelCooperativa` como borde del sistema, relaciones 40 y 41 completas, pasos de `Canal` corregidos, regla 4 con 42 pasos y regla 10 de efectos de composición (D-04). SEC-01 y ROB-01 tienen los pasos nuevos y la línea de vida del Delegado de protección de datos.
- **Mapa.** CAP-03 suma las capacidades de soporte 4 a 4.3 (realizadas por SA-20 y SA-22 a SA-25), el Proveedor de LLM, SA-02 → Delegado, y renombra 1.1.1.1, 1.1.1.2, 1.1.2.3 y 2.3.2.3. CU-02 se rehízo desde CU-06.
- **Datos.** DAT-01, sección 7.5: reparto tabla → esquema de Oracle → microservicio y las 24 claves foráneas que cruzan servicios. DAT-02 es la referencia lógica y marca cada brecha con `-- PROPUESTA B-NN` (D-05). LIN-01 corrige su matriz según M7 (38 y 4).
- **Desarrollo.** SAD-06 v1.2 usa el árbol de SAD-07, Vertical Slice con reglas hexagonales, Jenkins y una sola columna de stack. SAD-03: MS-03 justificado sin Python, `regla_negocio` con una copia por esquema y `colaborador` en MS-12 (D-06).
- **Índice.** «Deriva de» separado de «Relacionado con»; sin ciclos (regla V14). Versiones, fechas, prefijo `PLA`, excepciones de nombres y fila de historial del 2026-12-01.
- **Verificación.** El script suma V9 (CU-02 ↔ CU-06), V10 (CU-09 ↔ CU-08), V14 (ciclos) y V15 (enumeraciones y esquemas contra el código). Contra los archivos anteriores, V9 daba 16 errores y V14, 12 ciclos.
- **Entrega.** Copia del SAD-01 sin el capítulo 8 ni sus entradas del índice de contenidos y sin la figura de despliegue; la numeración salta de 7 a 9 para no romper las referencias internas.

## 5. Qué falló y por qué

| Qué falló | Por qué | Cómo se resolvió |
|---|---|---|
| No había draw.io, LibreOffice ni `python-docx` en el equipo | Entorno sin esas herramientas | Se descargó draw.io Desktop (con permiso del usuario) y el `.docx` se editó por XML con un script propio. **El SAD no se pudo ver renderizado**: solo se validó su XML |
| El script de SAD-01 se detuvo varias veces | Algunos párrafos del Word tienen el texto partido en varios fragmentos (negritas, código) y el script esperaba uno solo | Se cambió solo el fragmento que contenía el texto, o se clonó el párrafo fragmento por fragmento. Una celda (datos de MS-12) quedó en un solo fragmento y perdió el formato de código |
| El script de CU-02 no encontraba los casos | Algunos valores del `.drawio` usan comillas simples, y «Ninguno, lo resuelve July» se partía en dos actores | Se ajustó la lectura y se ignoró «Ninguno» antes de separar |
| Las capacidades 4.1 a 4.3 no salían en la vista del paquete 4 | Se insertaron por error en la vista del paquete 2, que también tiene al Comité de crédito | Se movieron a la vista correcta y se volvió a exportar desde Archi |
| La leyenda de SEC-01 (flujo 1) tapaba el alternativo A11 | El marco nuevo ocupaba el lugar de la leyenda | Se bajó la leyenda y se volvió a exportar |
| V3 falló al añadir el panel como participante | El script solo admitía como clases del sistema `July`, `Canal`, `SistemaCore` y `CRMCooperativa` | Se añadió `PanelCooperativa` a `CLASES_SISTEMA` |
| V14 encontró 9 ciclos después de corregir el índice | CU-08 derivaba de REV-02 y REV-02 de CU-08 | REV-02 pasó a «Relacionado con» en CU-08 (y en su encabezado) |
| Un `rm` de archivos temporales fue bloqueado | Control de seguridad ante una variable de shell que podría quedar vacía | Se reescribió con `"${S:?}"`; no afecta al repositorio |

## 6. Siguiente paso

1. **Revisar el SAD en Word** (local o la copia de Drive), sobre todo la tabla nueva del A11 en 4.1, la sección 7.3 y la celda de MS-12 en 7.2.
2. **Hacer el commit** de todos los cambios (o revisarlos antes con `git diff`).
3. **Fase de despliegue:** actualizar la sección 8 de SAD-01 (aún con PostgreSQL, GitHub Actions y la figura de 6 desplegables) y redibujar con fuente editable las figuras de despliegue y de componentes (PO-08).
4. **Pendientes técnicos:** DDL de Oracle por esquema (PO-09), reglas V11 a V13, `dotnet-ef` al retomar 0-B, una capacidad que publique colaboradores y agencias (B-10) y la ratificación del stack por la cooperativa (P-08).
5. **Decisiones abiertas para el equipo:** aprobar o no las brechas de LIN-01 (hoy propuestas) y confirmar D-03, D-04 y D-06, que propuso esta sesión.
