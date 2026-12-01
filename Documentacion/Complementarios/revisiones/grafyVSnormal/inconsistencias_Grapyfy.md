# Inconsistencias del repositorio y plan de cambios (revisión con grafo de conocimiento)

| Campo | Valor |
|---|---|
| **ID** | REV-04-G (insumo de [REV-04](../revision-inconsistencias-repositorio.md)) |
| **Versión** | 1.0 |
| **Fecha** | 2026-11-30 |
| **Estado** | Borrador |
| **Deriva de** | REV-03, el grafo de conocimiento del repositorio (`graphify-out/`: 3 018 nodos, 5 334 aristas, 199 comunidades), SAD-01 a SAD-07, DAT-01, DAT-02, INF-01 a INF-06, REA-01, el código del monorrepositorio y `CLAUDE.md` |
| **Relacionado con** | [REV-03](../revision-coherencia-trazabilidad-cadena-completa.md) (revisión «normal» de la cadena 01 a 10), [REV-02](../../planes/plan-trazabilidad-flujos-unificados.md) (reglas V1 a V8), [`Documentacion/README.md`](../../../README.md) |

Revisión de inconsistencias de todo el repositorio, hecha a partir del grafo de conocimiento que genera graphify y comprobada después a mano contra cada archivo. Para cada hallazgo se dice qué archivos están afectados, con qué otros documentos o código se conectan y en qué eslabón de la cadena de trazabilidad se rompe la coherencia. Termina con un plan de cambios ordenado y con una comparación entre lo que encontró el grafo y lo que encontró la revisión «normal» (REV-03). **Ningún documento se modificó**; solo se registra esta revisión en el índice.

## Contenido

1. [Método](#1-método)
2. [Qué se comprobó y salió bien](#2-qué-se-comprobó-y-salió-bien)
3. [Resumen de hallazgos nuevos](#3-resumen-de-hallazgos-nuevos)
4. [Detalle de los hallazgos](#4-detalle-de-los-hallazgos)
5. [Estado de los hallazgos de REV-03](#5-estado-de-los-hallazgos-de-rev-03)
6. [Mapa de impacto en la trazabilidad](#6-mapa-de-impacto-en-la-trazabilidad)
7. [Plan de cambios](#7-plan-de-cambios)
8. [Grafo frente a revisión normal](#8-grafo-frente-a-revisión-normal)

## 1. Método

| Paso | Herramienta | Qué aporta |
|---|---|---|
| 1 | `graphify` sobre la raíz del repositorio (`graphify-out/graph.json`, `GRAPH_REPORT.md`) | Nodos con más conexiones, comunidades, puentes entre comunidades, conexiones sorprendentes, aristas ambiguas y entidades repetidas entre documentos |
| 2 | `python3 Complementarios/revisiones/verificar-trazabilidad.py` (REV-02) | Reglas V1 a V8 de la cadena CU-06 → CU-08 → DOM-01 → CLS-01 → CLS-02 → SEC-01 → ROB-01 |
| 3 | Verificador de enlaces relativos de todos los `.md` del repositorio | Enlaces rotos después de las reorganizaciones del 2026-11-25 y 2026-11-26 |
| 4 | Búsqueda de cifras y términos (clases, métodos, relaciones, enumeraciones, hallazgos, desplegables, stack) en Markdown, Word convertido y código | Contradicciones entre documentos que el grafo marcó como el mismo concepto |
| 5 | `git diff -M f7095ff HEAD` (de la fecha de REV-03 a hoy) | Qué documentos cambiaron de contenido desde REV-03 y cuáles solo se movieron |

Los hallazgos de este documento llevan el prefijo **G-** para no confundirlos con los de REV-03 (A-, M-, B-).

## 2. Qué se comprobó y salió bien

| Comprobación | Resultado |
|---|---|
| Reglas V1 a V8 de REV-02 | OK en las 8 |
| Enlaces relativos en todos los `.md` versionados | 0 enlaces rotos |
| Enumeraciones del código (`src/Services/Shared/July.Services.Shared/Enumeraciones/`) contra CLS-01, sección de enumeraciones | `TipoCanal`, `Emisor`, `TipoMensaje`, `EstadoConversacion`, `CondicionSocio`, `RolColaborador` y `TipoPublicacion` coinciden valor por valor |
| Carpetas `src/Services/Ms01.Canales` a `Ms14.Auditoria` y `NombresRecursos.Servicios` contra los 14 microservicios de SAD-03 | Coinciden nombre y número |
| Versiones de frontend y gateway (Angular 21, React 19, WSO2 API Manager 4.7, Identity Server 7.3) en SAD-05, SAD-01, INF-03 y los `README.md` de `src/UIs/` | Coinciden |
| Herramientas `csharpier`, `husky`, `nbgv` y `aspire` | Cada una tiene uso en el `Makefile`, un hook o el `Jenkinsfile`, como pide `CLAUDE.md` |
| Esquemas de Oracle (`NombresRecursos.Esquemas`, `deployments/configs/oracle/init/01-usuarios.sh`) | Uno por servicio con estado; MS-03 sin esquema, como dice SAD-03 |

## 3. Resumen de hallazgos nuevos

| ID | Prioridad | Hallazgo | Archivos afectados | Eslabón de trazabilidad afectado |
|---|---|---|---|---|
| [G-01](#g-01) | Alta | Dos stacks vigentes a la vez: el SAD y la vista de desarrollo describen NestJS y PostgreSQL (SAD-04); `CLAUDE.md`, SAD-07, los informes por rol y el código usan .NET 10 y Oracle (SAD-05), que sigue siendo una propuesta sin aprobar | SAD-01, SAD-04, SAD-05, SAD-06, `CLAUDE.md`, índice | SAD-03 → SAD-04/SAD-05 → SAD-06 → SAD-07 → código |
| [G-02](#g-02) | Alta | SAD-06 nombra carpetas que no existen (`services/ms01-canales`); el árbol real es el de SAD-07 (`src/Services/Ms01.Canales`) | SAD-06, SAD-07, `README.md` del monorrepositorio, REA-01 | Paso → método → componente → código → prueba (SAD-06, sección 10) |
| [G-03](#g-03) | Alta | El modelo de datos y su script siguen en PostgreSQL 16; la persistencia vigente en el código es Oracle con un esquema por servicio | DAT-01, DAT-02, DAT-03, SAD-01, SAD-05, SAD-07 (PO-09), `deployments/configs/oracle/` | CLS-01 → LIN-01 → DAT-01 → DAT-02 → esquemas de cada microservicio |
| [G-04](#g-04) | Media | SAD-03 justifica MS-03 por usar «otra tecnología (Python)», pero SAD-05 y SAD-07 lo pasan a .NET | SAD-03, SAD-06, SAD-01, `src/Services/Ms03.Comprension/README.md` | CAP-03 → SAD-03 (criterio C2/C4) → SAD-05 |
| [G-05](#g-05) | Media | Copia sin registrar del SAD v0.3 junto al SAD vigente: el grafo la trata como un documento central (43 conexiones), con las mismas entidades que SAD-01 | `Complementarios/arquitectura/SAD - Documento de Arquitectura de Software - July v0.3.docx`, índice | Duplica SAD-01: dos fuentes para las mismas decisiones DA-01 a DA-09 |
| [G-06](#g-06) | Media | SAD-01 cita «hallazgos H1 a H5» de SAD-02, que tiene cuatro hallazgos (H1 a H4) y una práctica correcta (H5) | SAD-01 (REF26), índice (fila SAD-01) | SAD-02 → SAD-01, vista de seguridad |
| [G-07](#g-07) | Media | La matriz no refleja de dónde salió SAD-01 v0.4 y crea otro ciclo de derivación: SAD-06 deriva de SAD-01, y SAD-01 v0.4 aplicó decisiones de SAD-06 y SAD-07 sin derivar de ellos | Índice (filas SAD-01 y SAD-06), encabezado de SAD-06 | Columna «Deriva de» de la matriz (amplía A-01 de REV-03) |
| [G-08](#g-08) | Baja | `dotnet-ef` está en `.config/dotnet-tools.json` sin uso en el `Makefile`, un hook ni el `Jenkinsfile` | `.config/dotnet-tools.json`, `CLAUDE.md`, SAD-07 (PO-04), REA-01 | Regla de herramientas de `CLAUDE.md` ↔ SAD-07, sección 4 |
| [G-09](#g-09) | Baja | La regla «los paquetes `Microsoft.*` se quedan en 10.x» no se cumple al pie de la letra: `Microsoft.Testing.Extensions.CodeCoverage` va en 18.12.0 | `Directory.Packages.props`, `CLAUDE.md` | Regla de versiones de `CLAUDE.md` ↔ SAD-05 |
| [G-10](#g-10) | Baja | Restos de plantilla en MS-03: su `README.md` le da un `DbContext` de esquema y clases de CLS-01 que no tiene, y `deployments/configs/README.md` dice «`ms01` a `ms14`» aunque `ms03` no existe | `src/Services/Ms03.Comprension/README.md`, `deployments/configs/README.md` | SAD-03 (MS-03 sin estado) → carpetas del monorrepositorio |
| [G-11](#g-11) | Baja | Convenciones del índice: el prefijo `PLA` no tiene ningún documento, REV-02 figura como tipo «Revisión» dentro de `planes/`, y esta carpeta (`grafyVSnormal/`) y este archivo no siguen la regla de minúsculas con guiones | Índice, REV-02, esta revisión | Convenciones de `Documentacion/README.md` |

## 4. Detalle de los hallazgos

<a id="g-01"></a>
### G-01 · Dos stacks vigentes a la vez

**Evidencia.**

| Documento o archivo | Qué dice |
|---|---|
| SAD-05 `stack_tecnologico_PJL.md`, línea 14 | «SAD-04 queda como la propuesta anterior **hasta que la cooperativa apruebe esta**» |
| SAD-01 v0.4 (`documento-arquitectura-software-july.docx`) | Vista de implementación: «NestJS (TypeScript); FastAPI (Python 3.12) solo en MS-03»; persistencia «PostgreSQL 16 (pgcrypto, pgvector)»; BFF «NestJS»; DA-08 «PostgreSQL 16 con un esquema por servicio»; REF28 describe SAD-04. No cita SAD-05 |
| SAD-06 `vista-de-desarrollo-july.md`, líneas 72 a 120 y 138 a 151 | Tabla de capas con NestJS y FastAPI; lenguajes «TypeScript (NestJS); Python (FastAPI) solo en MS-03»; migraciones «Prisma o Drizzle (Alembic en MS-03)»; componentes con la doble columna «NestJS · .NET» |
| `CLAUDE.md` | «el stack, de SAD-05 (.NET 10…)» |
| SAD-07, INF-01 a INF-06, REA-01, REA-02 | Construyen sobre SAD-05: .NET 10, Oracle, Angular, React, Groovy y WSO2 |
| Código | `Directory.Build.props` con `net10.0`; `NombresRecursos.Oracle`; `deployments/configs/oracle/init/01-usuarios.sh` |

**Archivos afectados.** SAD-01 (Word), [SAD-04](../../../Arquitectura/3-vista-de-desarrollo/stack-tecnologico-july.md), [SAD-05](../../../Arquitectura/3-vista-de-desarrollo/stack_tecnologico_PJL.md), [SAD-06](../../../Arquitectura/3-vista-de-desarrollo/vista-de-desarrollo-july.md), `CLAUDE.md`, filas SAD-01, SAD-04 y SAD-05 del índice.

**Con qué se conecta.** SAD-03 (los 14 microservicios no cambian), SAD-07 (árbol y etapas), DAT-01 y DAT-02 (ver G-03), INF-01 a INF-06, la portada (sección «Organización del monorrepositorio») y todo `src/`.

**Efecto en la trazabilidad.** El eslabón SAD-03 → stack → SAD-06 → SAD-07 → código tiene dos ramas. El código y el plan siguen una propuesta que, según su propio texto, aún no está aprobada, mientras el documento que reúne las vistas (SAD-01) describe la otra. Quien lea SAD-01 no encuentra el stack con el que está organizado el repositorio.

**Cambio propuesto.**
1. Registrar la decisión de stack: una decisión nueva en SAD-01 (por ejemplo DA-10 «Stack de la cooperativa, SAD-05») o una nota de aprobación en SAD-05, con fecha y quién aprueba. Si la cooperativa aún no aprueba, decirlo en `CLAUDE.md` («SAD-05, propuesta en uso mientras se aprueba»).
2. Pasar SAD-04 a «Obsoleto» o a «Alternativa descartada» en el índice, con el motivo.
3. SAD-01: actualizar la vista de implementación, la de despliegue, la de datos y DA-08 a .NET y Oracle; sumar SAD-05 a SAD-07 en las referencias (REF36 en adelante).
4. SAD-06: dejar una sola columna de tecnología o marcar la de SAD-04 como histórica.

<a id="g-02"></a>
### G-02 · SAD-06 nombra carpetas que no existen

**Evidencia.** SAD-06 (línea 115) organiza el servidor como `services/ms06-solicitud/` y (líneas 138 a 151) sitúa cada componente en `services/bff-panel`, `services/ms01-canales`, etc. El repositorio usa `src/Services/Ms01.Canales` a `Ms14.Auditoria` y `src/Bffs/`, según SAD-07. El registro del índice (2026-11-26) ya avisaba: SAD-07 «propone cambios que aún no se aplican: árbol de SAD-06 (sección 7, DV-01 y DV-02)».

**Archivos afectados.** SAD-06 (secciones 4, 7 y 10), SAD-07 (DV-01, DV-02 y pendiente asociado).

**Con qué se conecta.** Los `README.md` del monorrepositorio, que enlazan a SAD-06 (por ejemplo, «Responsable: Backend, SAD-06, sección 11»); REA-01, que describe el árbol real; la portada, que muestra el árbol de SAD-07.

**Efecto en la trazabilidad.** La cadena paso de CU-08 → método de CLS-01 → componente → código → prueba (SAD-06, sección 10) termina en rutas que no existen, así que no se puede seguir de un método a su carpeta.

**Cambio propuesto.** Aplicar DV-01 y DV-02 en SAD-06: reemplazar las rutas por las de SAD-07, sección 3, y subir SAD-06 a v1.2 con su fila en el índice.

<a id="g-03"></a>
### G-03 · El modelo de datos sigue en PostgreSQL

**Evidencia.** DAT-01 v1.1 y DAT-02 se escribieron y probaron para PostgreSQL 16 (tipos `ENUM`, `pgcrypto`, triggers en PL/pgSQL). SAD-05 traduce los tipos a Oracle y SAD-07 deja la traducción como pendiente PO-09. El código ya crea un usuario de Oracle por esquema (`01-usuarios.sh`).

**Archivos afectados.** [DAT-01](../../../Arquitectura/1-vista-logica/10-modelo-de-datos/modelo-de-datos-july.md), [DAT-02](../../../Arquitectura/1-vista-logica/10-modelo-de-datos/modelo-de-datos-july.sql), [DAT-03](../../../Arquitectura/1-vista-logica/10-modelo-de-datos/modelo-de-datos-july.drawio), SAD-01 (vista de datos), SAD-05 (mapeo de tipos), SAD-07 (PO-09), `deployments/configs/oracle/init/`.

**Con qué se conecta.** LIN-01 (el linaje de cada columna), SAD-03 (tablas por microservicio), INF-05 (base de datos) y los futuros `DbContext` de cada servicio.

**Efecto en la trazabilidad.** El último eslabón de la vista lógica (DAT-02) no puede bajar al código: entre la tabla de DAT-02 y el esquema `msNN` del servicio dueño no hay ningún artefacto. Además DAT-02 es un solo esquema `july`, mientras SAD-03 y SAD-07 reparten las tablas en 13 esquemas.

**Cambio propuesto.** Cerrar PO-09 en la etapa 0-B o en la etapa 1: un DDL por esquema de Oracle derivado de DAT-02, con la tabla de correspondencia tabla → esquema → microservicio de SAD-03. Hasta entonces, anotar en DAT-01 y DAT-02 que son la referencia lógica y que el físico vigente es Oracle.

<a id="g-04"></a>
### G-04 · MS-03 justificado por Python

**Evidencia.** SAD-03, línea 45: MS-03 sale por «C2 y C4. Tiene otra tecnología (Python), otra escala y otro costo». SAD-05 (línea 306) pasa MS-03 a .NET con `Microsoft.Extensions.AI`, y SAD-06 (línea 141) muestra «FastAPI · .NET».

**Archivos afectados.** [SAD-03](../../../Arquitectura/3-vista-de-desarrollo/microservicios-july.md), SAD-06, SAD-01 (vista de implementación).

**Con qué se conecta.** `src/Services/Ms03.Comprension/README.md`, SAD-05 y CAP-03 (la capacidad 1.2.2.1 asignada a MS-03).

**Efecto en la trazabilidad.** La justificación capacidad → microservicio pierde uno de sus dos motivos. El servicio sigue teniendo razón de ser (otra escala, otro costo y el aislamiento del proveedor de LLM), pero el texto apunta a una tecnología que ya no se usa.

**Cambio propuesto.** Reescribir la justificación de MS-03 en SAD-03 sin la tecnología («otra escala y otro costo, y aísla al proveedor de LLM») y subir SAD-03 a v1.3.

<a id="g-05"></a>
### G-05 · Copia sin registrar del SAD v0.3

**Evidencia.** `Complementarios/arquitectura/SAD - Documento de Arquitectura de Software - July v0.3.docx` está versionado desde el 2026-11-25, no tiene ID ni fila en la matriz y su nombre no sigue la convención. El índice (2026-11-26) lo llama «copia sin registrar» y dice que no se modificó al aplicar DO-04, así que todavía describe los 6 desplegables. En el grafo es el 7.º nodo con más conexiones (43): duplica las mismas entidades que SAD-01 (DA-01 a DA-09, MS-01 a MS-14, CLS-01…) como si fuera otra fuente.

**Archivos afectados.** La copia v0.3 y el índice.

**Con qué se conecta.** SAD-01 v0.4, SAD-03 (D5), SAD-07 (DO-04).

**Efecto en la trazabilidad.** Hay dos SAD con decisiones distintas sobre el despliegue (6 desplegables contra 15) y nada indica cuál es el vigente si no se mira la matriz.

**Cambio propuesto.** Decidir entre (a) borrarla, porque el historial de git ya guarda la v0.3, o (b) registrarla como `SAD-08 · SAD v0.3 (instantánea)` en estado «Obsoleto», con un nombre que siga la convención.

<a id="g-06"></a>
### G-06 · «H1 a H5» en SAD-01

**Evidencia.** SAD-01, REF26: «hallazgos H1 a H5». La fila de SAD-01 en el índice dice lo mismo. SAD-02, línea 417: «cuatro hallazgos (H1 a H4) y una práctica correcta que hay que conservar (H5)»; la fila de SAD-02 en el índice dice «H1 a H4».

**Archivos afectados.** SAD-01 (REF26; su tabla de hallazgos sí marca H5 como práctica correcta), fila SAD-01 del índice.

**Con qué se conecta.** SAD-02, INF-06 (seguridad).

**Efecto en la trazabilidad.** La vista de seguridad de SAD-01 cuenta un hallazgo más que su fuente.

**Cambio propuesto.** Escribir en SAD-01 y en su fila del índice «hallazgos H1 a H4 y la práctica H5».

<a id="g-07"></a>
### G-07 · Derivación de SAD-01 y SAD-06

**Evidencia.** En la matriz, SAD-01 deriva de «SAD-02 a SAD-04, REV-01 a REV-03, PRO-01…», pero la v0.4 aplicó DO-04 de SAD-07 y la decisión D5 de SAD-03 v1.2, y SAD-06 deriva de SAD-01. SAD-05, SAD-06 y SAD-07 no figuran en la fila de SAD-01.

**Archivos afectados.** Filas SAD-01 y SAD-06 del índice; encabezado de SAD-06.

**Con qué se conecta.** El hallazgo A-01 de REV-03 (ciclos de derivación), del que este es un caso más.

**Efecto en la trazabilidad.** La columna «Deriva de» deja de servir para saber qué documento hay que revisar cuando cambia otro: un cambio en SAD-07 no lleva a revisar SAD-01.

**Cambio propuesto.** Aplicar en estas dos filas la separación que propone A-01: SAD-01 deriva de SAD-02 a SAD-07 y SAD-06 se **alinea** con SAD-01 (en «Relacionado con») en lugar de derivar de él.

<a id="g-08"></a>
### G-08 · `dotnet-ef` sin uso

**Evidencia.** `.config/dotnet-tools.json` incluye `dotnet-ef`; ningún objetivo del `Makefile`, hook de `.husky/` ni etapa del `Jenkinsfile` lo usa. SAD-07, sección 4, lo justifica por las «migraciones de cada servicio (si se elige EF Core, pendiente PO-04)».

**Archivos afectados.** `.config/dotnet-tools.json`, `CLAUDE.md`.

**Con qué se conecta.** SAD-07 (PO-04), REA-01 y REA-02, que cuentan 5 herramientas.

**Efecto en la trazabilidad.** No rompe la cadena de arquitectura; rompe la regla de `CLAUDE.md` que liga cada herramienta a un uso comprobable.

**Cambio propuesto.** Cuando se retome la etapa 0-B, quitar `dotnet-ef` hasta que PO-04 se cierre, o añadir el objetivo `make migrations` que lo use. Mientras el código esté en pausa no se toca, porque `CLAUDE.md` no permite cambiar la configuración.

<a id="g-09"></a>
### G-09 · Regla de versiones `Microsoft.*`

**Evidencia.** `Directory.Packages.props` fija `Microsoft.Testing.Extensions.CodeCoverage` en 18.12.0. Ese paquete no sigue la numeración de .NET, así que la versión es correcta; lo que es demasiado amplio es la regla.

**Archivos afectados.** `CLAUDE.md`.

**Con qué se conecta.** SAD-05 (.NET 10 LTS) y `Directory.Packages.props`.

**Cambio propuesto.** Precisar la regla: «los paquetes del runtime y de ASP.NET Core y EF Core (`Microsoft.AspNetCore.*`, `Microsoft.Extensions.*`, `Microsoft.EntityFrameworkCore.*`) se quedan en 10.x».

<a id="g-10"></a>
### G-10 · Restos de plantilla en MS-03

**Evidencia.** `src/Services/Ms03.Comprension/README.md` dice «Esquema de Oracle: — (sin estado)», pero su árbol incluye `<Clase de CLS-01>/` y «`Data (DbContext del esquema, outbox)`», igual que los servicios con estado. `deployments/configs/README.md` habla de «un usuario por esquema `ms01` a `ms14`», mientras `01-usuarios.sh` y `NombresRecursos.Esquemas` omiten `ms03`.

**Archivos afectados.** Los dos `README.md` citados.

**Cambio propuesto.** Quitar esas dos líneas del árbol de MS-03 (sin `Data` ni clases propias; solo `Clients` hacia el LLM y MS-08) y escribir «`ms01` a `ms14` salvo `ms03`». Son cambios de organización, permitidos en la etapa 0-A.

<a id="g-11"></a>
### G-11 · Convenciones del índice

**Evidencia.** La tabla de carpetas define el prefijo `PLA`, pero sus dos documentos conservan su ID original (SAD-07 y REV-02); REV-02 figura como tipo «Revisión (Markdown + script Python)» aunque está en `planes/`. Esta revisión vive en `revisiones/grafyVSnormal/inconsistencias_Grapyfy.md`, que el equipo nombró así y que no sigue la regla de minúsculas con guiones.

**Cambio propuesto.** Cambiar el tipo de REV-02 a «Plan (Markdown + script Python)» y decir en la tabla de carpetas que `PLA` es para planes nuevos. Si se quiere cumplir la convención, renombrar a `revisiones/grafo-vs-normal/inconsistencias-graphify.md` (además corrige la grafía de *graphify*) y actualizar su fila.

## 5. Estado de los hallazgos de REV-03

Desde el 2026-11-18 los documentos de la cadena 01 a 10 solo se movieron de carpeta (reorganización 4+1 del 2026-11-25); el único cambio de contenido es el encabezado de DAT-01 v1.1 (enlace a DAT-03). Por eso **los 19 hallazgos de REV-03 siguen abiertos**, salvo una parte de M-05.

| ID de REV-03 | Estado | Nota |
|---|---|---|
| A-01 a A-06 | Abierto | Sin cambios en CU-02 a CU-08, CLS-01, DAT-01 ni la matriz. G-07 suma otro ciclo a A-01 |
| M-01 a M-04 | Abierto | M-04 (SAD-03) recibe además G-04 |
| M-05 | Parcial | SAD-01 v0.3/v0.4 ya dice 18 clases y 41 relaciones. Siguen desactualizados PRE-01, PRE-02 (17 clases y 39 relaciones), REV-02 (cadena de 8) y la portada, cuya cadena (Mermaid y tabla de la sección «Cadena de trazabilidad») termina en 08 · Robustez, sin 09 · Linaje ni 10 · Modelo de datos |
| M-06 | Abierto | El PNG de CLS-02 sigue en la versión 1 y la portada lo muestra |
| M-07 | Abierto | Sin cambios en PRO-01 |
| B-01 a B-06 | Abierto | B-06 (cobertura de V1 a V8) sigue igual: la verificación no llega a LIN-01, DAT-01 ni la vista de desarrollo |

## 6. Mapa de impacto en la trazabilidad

```mermaid
flowchart LR
    CAP["01 CAP-03"] --> CU["02-03 CU-02…CU-09"]
    CU --> DOM["04 DOM-01"] --> CLS["05-06 CLS-01/02"]
    CLS --> SEC["07 SEC-01"] --> ROB["08 ROB-01"]
    CLS --> LIN["09 LIN-01"] --> DAT["10 DAT-01/02/03"]
    CAP --> MS["SAD-03 microservicios"]
    MS --> ST4["SAD-04 NestJS + PostgreSQL"]
    MS --> ST5["SAD-05 .NET + Oracle"]
    ST4 --> DEV["SAD-06 vista de desarrollo"]
    ST5 --> DEV
    DEV --> MONO["SAD-07 plan"] --> CODE["src/ · deployments/"]
    DAT -. "G-03: sin DDL Oracle" .-> CODE
    ST4 --> SAD["SAD-01 (Word)"]
    ST5 -. "G-01: no llega" .-> SAD
    DEV -. "G-02: rutas viejas" .-> CODE
    CU -. "A-02, A-03, A-05" .- CLS
    CLS -. "A-06" .- DAT

    classDef roto stroke:#c0392b,stroke-width:2px;
    class ST4,SAD,DAT,DEV roto;
```

| Eslabón | Hallazgos | Qué se pierde |
|---|---|---|
| CAP-03 → CU-02 a CU-06 | A-02, A-04, B-02 | Casos y actores del diagrama general que no salen del mapa vigente |
| CU-08 → CLS-01 → SEC-01 | A-03, A-05, M-01, M-02 | Pasos sin método visible y alternativos inalcanzables |
| CLS-01 → LIN-01 → DAT-01/02 | A-06, M-03, G-03 | Tablas sin clase de origen; modelo físico en un motor que no es el vigente |
| CAP-03 → SAD-03 → stack | M-04, G-04, G-01 | Criterios de microservicio que citan una tecnología retirada; dos stacks |
| Stack → SAD-06 → SAD-07 → código | G-01, G-02, G-08, G-09, G-10 | Del método al código no hay ruta real; reglas de configuración que no se cumplen |
| Todo → SAD-01 | G-01, G-05, G-06, G-07, M-05 | El documento que reúne las vistas no describe lo que hay en el repositorio |
| Índice y portada | G-07, G-11, M-05, M-06, B-05 | La matriz y la portada no dicen qué revisar cuando algo cambia |

## 7. Plan de cambios

El orden sigue la cadena: primero las decisiones que bloquean a las demás, después de arriba abajo. Cada fase termina con su comprobación y con el registro en `Documentacion/README.md`.

| Fase | Qué se hace | Archivos | Hallazgos | Cómo se comprueba |
|---|---|---|---|---|
| 0 · Decisiones | Aprobar (o no) SAD-05 como stack; decidir la copia v0.3; tomar la decisión D5 de DAT-01 (brechas de LIN-01) y separar derivación de alineación en la matriz | SAD-05, SAD-01, índice, `CLAUDE.md` | G-01, G-05, A-06, A-01, G-07 | Acta o nota con fecha en el documento que decide |
| 1 · Escenarios | Corregir CU-02 desde CU-06 y su «Deriva de»; alternativos de cita en CU-08 (F2 y F3); pasos de cambios de estado ocultos | CU-02 a CU-05, CU-08, CU-09, CAP-03 | A-02, A-03, A-04, A-05, B-02, B-03 | `verificar-trazabilidad.py` (V1 a V8) y comparación CU-08 = CU-09 |
| 2 · Vista lógica | CLS-01 (relaciones 40 y 41, pasos de `Canal`, regla 4); exportar el PNG de CLS-02; LIN-01 (matriz CRUD y encabezado) | CLS-01, CLS-02, LIN-01, SEC-01, ROB-01 si cambian pasos | M-01, M-02, M-03, M-06, B-04 | V1 a V8; PNG regenerado desde el `.drawio` |
| 3 · Modelo de datos | Llevar a CLS-01 las brechas aprobadas o marcar `-- PROPUESTA B-NN` en DAT-02; preparar el DDL de Oracle por esquema (PO-09) con la tabla tabla → esquema → microservicio | DAT-01, DAT-02, DAT-03, SAD-05, SAD-07 | A-06, G-03 | Script en Oracle 23ai (contenedor de `deployments/docker-compose`) con el mismo recorrido y los 19 casos inválidos de DAT-02 |
| 4 · Vista de desarrollo | SAD-03 (MS-03, `regla_negocio`, SA-24); SAD-06 con las rutas de SAD-07 y una sola columna de stack; SAD-04 a Obsoleto si se aprobó SAD-05 | SAD-03, SAD-04, SAD-06, SAD-07 | G-04, M-04, G-02, G-01 | Verificador de enlaces y búsqueda de `services/ms` y `NestJS` sin resultados en SAD-06 |
| 5 · SAD-01 | Vistas de implementación, despliegue, datos y seguridad al día; REF26 con H1 a H4; referencias a SAD-05 a SAD-07; figuras de despliegue y componentes (PO-08) | SAD-01 (Word), `4-vista-fisica/imagenes/despliegue-july.png`, `3-vista-de-desarrollo/imagenes/componentes-july.png` | G-01, G-06, G-07, M-05 | Releer SAD-01 contra la matriz; ninguna mención de NestJS, PostgreSQL ni 6 desplegables fuera del historial |
| 6 · Complementarios y portada | PRE-01, PRE-02 y REV-02 con 18 clases y 41 relaciones; portada con la cadena hasta 10; prototipo contra CLS-01; tipo de REV-02 | PRE-01, PRE-02, REV-02, `README.md` de la raíz, PRO-01, índice | M-05, M-07, B-05, G-11 | Búsqueda de «17 clases» y «39 relaciones» solo en historiales |
| 7 · Monorrepositorio (organización, permitido en 0-A) | Árbol de MS-03 sin `Data` ni clases; «salvo `ms03`» en `deployments/configs/README.md` | `src/Services/Ms03.Comprension/README.md`, `deployments/configs/README.md` | G-10 | Lectura |
| 8 · Al retomar 0-B | Quitar o usar `dotnet-ef`; precisar la regla de versiones `Microsoft.*` | `.config/dotnet-tools.json`, `Makefile`, `CLAUDE.md` | G-08, G-09 | `make check` |
| 9 · Verificación | Ampliar `verificar-trazabilidad.py` con reglas para CU-02 ↔ CU-06, CLS-01 ↔ DAT-01 y SAD-03 ↔ `src/Services/` | `Complementarios/revisiones/verificar-trazabilidad.py`, REV-02 | B-06 | Las nuevas reglas salen en OK al terminar las fases 1 a 7 |

## 8. Grafo frente a revisión normal

| | Grafo (esta revisión) | Revisión normal (REV-03) |
|---|---|---|
| Alcance | Todo el repositorio: documentos Markdown y Word, PDF, imágenes y código | La cadena 01 a 10, los complementarios y la portada; sin código ni vista de desarrollo |
| Cómo encuentra | Conceptos que aparecen en varios documentos con datos distintos, nodos centrales, puentes entre comunidades y nodos sueltos | Lectura paso a paso y comparaciones exactas (actores por caso, métodos por paso, columnas por atributo) |
| Lo que vio y la otra no | G-01 a G-11: stack duplicado, rutas de SAD-06, modelo de datos en otro motor, copia del SAD, reglas de `CLAUDE.md` contra la configuración | A-02 a A-05 y M-01, M-02: errores dentro de un mismo artefacto o entre pasos concretos, que el grafo resume en un solo nodo por documento |
| Falsos positivos | Las entidades repetidas por documento (MS-02, CLS-01, SAD-01…) son un efecto de cómo se extrajo el grafo, no del repositorio. Las aristas ambiguas (EventStore ↔ servicio Orders, Catalogs ↔ BuildingBlocks) y la conexión `nbgv` ↔ `gitversion.tool` son del manual REF-04, que SAD-07 adopta a propósito solo en parte | Ninguno detectado |
| Costo | Unos 2,6 millones de tokens para construir el grafo; las consultas posteriores son baratas | Lectura completa de cada documento |

**Conclusión.** Las dos revisiones se complementan. El grafo sirve para ver si los documentos dicen lo mismo entre sí y con el código; la revisión normal sirve para ver si cada paso de la cadena está bien. Para la próxima revisión conviene reconstruir el grafo con `graphify . --update` después de cada fase del plan y revisar a mano solo las comunidades que cambien.
