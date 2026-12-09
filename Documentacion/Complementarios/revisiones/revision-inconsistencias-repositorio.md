# Inconsistencias del repositorio y plan de cambios

| Campo | Valor |
|---|---|
| **ID** | REV-04 |
| **Versión** | 1.2 |
| **Fecha** | 2026-12-09 |
| **Estado** | Borrador |
| **Método** | Unión de dos revisiones del mismo día: la «normal» (REV-04-N: lectura directa, scripts y `grep`) y la hecha con graphify (REV-04-G). La base es REV-04-N; de REV-04-G se suman I-22 a I-24, comprobados en el repositorio |
| **Deriva de** | [REV-04-N](grafyVSnormal/inconsistencias_normal.md), [REV-04-G](grafyVSnormal/inconsistencias_Grapyfy.md), [Índice `Documentacion/README.md`](../../README.md), [REV-03](revision-coherencia-trazabilidad-cadena-completa.md), CAP-03, CAP-05, CU-02 a CU-09, CLS-01, LIN-01, DAT-01 a DAT-03, SAD-01 a SAD-07, PRE-01, PRE-02, PRO-01, REA-01, REA-02, INF-01 a INF-06, [`CLAUDE.md`](../../../CLAUDE.md), la portada [`README.md`](../../README.md) y el código de `src/`, `tests/`, `deployments/`, `.config/` y la raíz |
| **Relacionado con** | [REV-03](revision-coherencia-trazabilidad-cadena-completa.md) (hallazgos que siguen abiertos), [REV-02](../planes/plan-trazabilidad-flujos-unificados.md) (reglas V1 a V8), [SAD-07](../planes/plan-organizacion-monorepositorio.md) (pendientes PO-01 a PO-09) |

> **Para qué sirve.** Reúne las inconsistencias que hoy tiene el repositorio y propone un plan de cambios. Para cada una dice **qué archivos afecta**, **con qué se conectan** (de qué derivan y qué deriva de ellos) y **en qué eslabón rompe la trazabilidad** de la cadena 01 a 10 y de su extensión hasta el código. **Ningún otro documento se modificó**: es un plan, no una corrección.

## Contenido

1. [Cómo se revisó y qué salió bien](#1-cómo-se-revisó-y-qué-salió-bien)
2. [Resumen de inconsistencias](#2-resumen-de-inconsistencias)
3. [Dónde se rompe la trazabilidad](#3-dónde-se-rompe-la-trazabilidad)
4. [Detalle de cada inconsistencia](#4-detalle-de-cada-inconsistencia)
5. [Plan de cambios](#5-plan-de-cambios)
6. [Archivos afectados y sus conexiones](#6-archivos-afectados-y-sus-conexiones)
7. [Cómo se comprueba](#7-cómo-se-comprueba)
8. [Decisiones y estado después de aplicar el plan](#8-decisiones-y-estado-después-de-aplicar-el-plan)

## 1. Cómo se revisó y qué salió bien

| Comprobación | Cómo | Resultado |
|---|---|---|
| Reglas V1 a V8 (CU-06 → CU-08 → DOM-01 → CLS-01 → CLS-02 → SEC-01 → ROB-01 y enlaces) | `python3 Documentacion/Complementarios/revisiones/verificar-trazabilidad.py` | OK en las 8 reglas |
| Enlaces relativos de todos los `.md` del repositorio (documentación, portada y `README.md` del código) | Script que resuelve cada enlace Markdown relativo fuera de bloques de código | 0 enlaces rotos |
| CAP-05 sincronizado con CAP-03 | `archi-a-open-exchange.py` y `cmp` contra el XML versionado | Idéntico |
| `pasos.js` del prototipo y sus pruebas | `generar-pasos.py` (sin diferencias en `git diff`) y `node pruebas/pruebas.js` | Sincronizado; «Todas las pruebas pasaron» |
| Enumeraciones de CLS-01 contra el código | Las 16 de CLS-01 §3 contra `EnumeracionesCls01.cs` | Mismos nombres y valores |
| Enumeraciones de CLS-01 contra DAT-02 | Tipos `ENUM` del DDL | 13 de 16, como declara la regla T10 de DAT-01; 4 tipos nuevos de LIN-01 (ver [I-10](#i-10)) |
| Nombres de los microservicios | SAD-03, SAD-06, SAD-07, `src/Services/Ms01.Canales` a `Ms14.Auditoria`, `NombresRecursos.cs` y `deployments/configs/oracle/init/01-usuarios.sh` | Coinciden los 14 nombres y los esquemas `ms01` a `ms14` (MS-03 sin esquema) |
| Roles del panel | `RolColaborador` de CLS-01 contra `RolesPanel.cs` | Coinciden los 8 roles |
| Cabeceras de los `.md` contra la matriz del índice | Script que compara ID, fecha, estado y versión | Coinciden salvo lo indicado en [I-18](#i-18) |
| `make check` y Jenkins ejecutan la trazabilidad | `Makefile` (objetivos `check` y `trazabilidad`) y etapa «Trazabilidad de la documentación» del `Jenkinsfile` | Sí |

De los 19 hallazgos de REV-03, **solo M-05 está corregido en parte** (SAD-01 ya dice 18 clases y 41 relaciones; PRE-01, PRE-02, REV-02 y la portada siguen igual). Los otros 18 siguen abiertos. Aquí se citan con su ID original (A-01, M-04…). Los nuevos salen de lo que cambió después de REV-03: la reorganización en vistas 4+1, SAD-04 a SAD-07, los informes por rol, las carpetas `planes/` y `realizado/`, y el código de las etapas 0-A, 0-B y 0-C.

## 2. Resumen de inconsistencias

| ID | Prioridad | Inconsistencia | Archivos principales | Eslabón de trazabilidad afectado | Origen |
|---|---|---|---|---|---|
| [I-01](#i-01) | Alta | El stack se aplica como decidido (SAD-05: .NET 10 y Oracle) pero sigue sin aprobar, y SAD-01, SAD-04 y DAT-01 a DAT-03 describen otro (NestJS y PostgreSQL) | `CLAUDE.md`, SAD-01, SAD-04, SAD-05, SAD-06, SAD-07, DAT-01 a DAT-03, INF-01 a INF-06, código | Vista de desarrollo → código; DAT → código | Nuevo |
| [I-02](#i-02) | Alta | DAT-02 es un único esquema `july` de PostgreSQL con llaves foráneas entre servicios; el código y SAD-03 usan un esquema de Oracle por servicio | DAT-01, DAT-02, DAT-03, SAD-03, `NombresRecursos.cs`, `01-usuarios.sh`, `README.md` de cada `MsNN` | 10 · Modelo de datos → código (DV-03: nombres de DAT-01 en el código) | Nuevo (PO-09 de SAD-07) |
| [I-03](#i-03) | Alta | SAD-06 describe otro árbol (`apps/`, `services/`, `packages/`, `.github/workflows/`) y otras capas (hexagonal) que SAD-07 y `src/` (Vertical Slice, `src/Services/MsNN`, Jenkins) | SAD-06, SAD-07, SAD-01 §7.3, `CLAUDE.md`, `src/` | Vista de desarrollo → organización del código | Nuevo (PO-03 de SAD-07) |
| [I-04](#i-04) | Alta | SAD-01 v0.4 (Word) cita rutas anteriores a la reorganización 4+1, no menciona SAD-05 ni SAD-06 y su «Deriva de» no incluye SAD-05 a SAD-07; hay una copia v0.3 sin registrar | SAD-01, copia `SAD - … v0.3.docx`, índice | Todas las vistas → SAD-01 (documento que las reúne) | Nuevo |
| [I-05](#i-05) | Alta | Ciclos en «Deriva de»: los de REV-03 y dos nuevos (SAD-01 ↔ REV-03 y SAD-01 → SAD-06 → SAD-07 → SAD-01); `PanelCooperativa` sigue sin origen | Índice, CLS-01, CLS-02, SEC-01, ROB-01, SAD-01, SAD-06, SAD-07, REV-03, REV-02 | 05 ↔ 06 ↔ 07 ↔ 08; SAD-01 ↔ desarrollo | REV-03 A-01 + nuevo |
| [I-06](#i-06) | Alta | CU-02 no coincide con CU-06 y CU-02 a CU-05 derivan de CAP-02 (obsoleto) | CU-02 a CU-06, índice, CU-08 | 01 · Mapa → 02 · Casos de uso | REV-03 A-02 |
| [I-07](#i-07) | Alta | Elementos sin rastro en la cadena: SA-20 a SA-25 sin capacidad, Delegado de protección de datos y R2 sin paso, Servicio de notificaciones (MS-13) y Proveedor de LLM (MS-03) fuera de CAP-03, CU-06 y CU-08; SA-24 fuera del reto en CU-08 pero implementado en MS-14 | CAP-03, CAP-05, CU-06, CU-08, SEC-01, ROB-01, SAD-03, `Ms03`, `Ms13`, `Ms14` | 01 → 03 y 01 → desarrollo (microservicios sin capacidad) | REV-03 A-04 y M-04 |
| [I-08](#i-08) | Alta | El flujo 3 supone una cita que el flujo 2 declara opcional; F3·A1 (6a) es inalcanzable | CU-08, CU-09, CLS-01, SEC-01, PRO-01, DAT-01 | 03 · Especificación (postcondición → precondición entre flujos) | REV-03 A-03 |
| [I-09](#i-09) | Alta | Cambios de estado ocultos: métodos que cambian otra clase sin paso propio | CU-08, CLS-01, SEC-01, ROB-01, LIN-01 | 03 → 05 → 07 (transiciones sin mensaje) | REV-03 A-05 |
| [I-10](#i-10) | Alta | DAT-01 y DAT-02 van por delante de CLS-01 (tablas, columnas y tipos sin clase ni atributo), y LIN-01 dice que «ningún cambio está aplicado» | DAT-01, DAT-02, DAT-03, LIN-01, CLS-01 | 05 · Diccionario → 09 · Linaje → 10 · Modelo de datos | REV-03 A-06 |
| [I-11](#i-11) | Media | CLS-01 por dentro: pasos de `Canal` al revés, relaciones 40 y 41 a medias, cifra de la regla 4 | CLS-01, CLS-02, SAD-01 | 03 → 05 (paso → método) | REV-03 M-01, M-02, B-04 |
| [I-12](#i-12) | Media | LIN-01: la matriz CRUD contradice la regla M7 y su encabezado no coincide con el índice | LIN-01, índice | 03 → 09 (capacidad → paso → atributo) | REV-03 M-03 |
| [I-13](#i-13) | Media | SAD-03: `regla_negocio` con tres dueños y `colaborador` sin dueño, contra su propio criterio «un solo dueño por tabla» | SAD-03, SAD-06 §4, DAT-01, `Ms09`, `Ms11`, `Ms12` | 10 · Modelo de datos → microservicios | REV-03 M-04 |
| [I-14](#i-14) | Media | Documentos con cifras, rutas o estado desactualizados (PRE-01, PRE-02, REV-02, SAD-02, REA-02 y la fila de PRE-02 en el índice) | PRE-01, PRE-02, REV-02, SAD-02, REA-02, índice | Documentos que resumen la cadena | REV-03 M-05 + nuevo |
| [I-15](#i-15) | Media | La portada del repositorio corta la cadena en 08 y está desactualizada | `README.md` de la raíz | Presentación de la cadena 01 a 10 | REV-03 M-05 + nuevo |
| [I-16](#i-16) | Media | Exportaciones e imágenes desactualizadas o ausentes (PNG de CLS-02, DAT-03 sin PNG, figuras de despliegue y de componentes) | CLS-02, DAT-03, figuras de SAD-01, portada, PRE-02 | Fuente → exportación | REV-03 M-06 + PO-08, PV-06 |
| [I-17](#i-17) | Media | El prototipo tiene atributos y una clase que no están en CLS-01 | PRO-01 (`js/dominio.js`), CLS-01, PRE-02 | 05 · Diccionario → prototipo | REV-03 M-07 |
| [I-18](#i-18) | Baja | Convenciones del índice sin cumplir (cabeceras, fechas, nombres, prefijo `PLA` sin uso, copia sin registrar) | REF-02, REF-04, CU-07, plantillas, SAD-05, REV-02, SAD-07, índice | Registro de documentos | REV-03 B-05 + nuevo |
| [I-19](#i-19) | Baja | La configuración del código incumple reglas de `CLAUDE.md` (herramienta sin uso, paquete `Microsoft.*` fuera de 10.x, carpetas sin `README.md`) | `.config/dotnet-tools.json`, `Directory.Packages.props`, `src/`, `tests/`, `deployments/` | `CLAUDE.md` → código | Nuevo |
| [I-20](#i-20) | Baja | La verificación automática sigue sin cubrir la mitad de la cadena ni el código | `verificar-trazabilidad.py`, REV-02, `Makefile`, `Jenkinsfile` | Toda la cadena | REV-03 B-06 |
| [I-21](#i-21) | Baja | Pendientes menores del mapa y de la especificación (capacidades con nombre de tecnología, afiliación sin caso, A6 del flujo 2 casi inalcanzable) | CAP-03, CU-06, CU-08 | 01 → 02 → 03 | REV-03 B-01 a B-03 |
| [I-22](#i-22) | Media | SAD-03 justifica MS-03 por usar Python, que SAD-05 y el repositorio ya no usan | SAD-03, SAD-06, SAD-01, SAD-05 | 01 → desarrollo (capacidad → microservicio) | REV-04-G (G-04) |
| [I-23](#i-23) | Media | SAD-01 cita «hallazgos H1 a H5» de SAD-02, que declara H1 a H4 y una práctica correcta (H5) | SAD-01, fila de SAD-01 en el índice | SAD-02 → SAD-01 (seguridad) | REV-04-G (G-06) |
| [I-24](#i-24) | Baja | MS-03, sin estado, tiene en su ficha `DbContext` y clases; `deployments/configs/README.md` incluye `ms03` en los esquemas | `Ms03.Comprension/README.md`, `deployments/configs/README.md` | SAD-03 → código | REV-04-G (G-10) |

## 3. Dónde se rompe la trazabilidad

La cadena declarada va del mapa de capacidades al modelo de datos (01 a 10) y, desde SAD-06 y SAD-07, sigue hasta el código. En rojo, los eslabones con inconsistencias de prioridad alta; en naranja, los de prioridad media.

```mermaid
flowchart LR
    CAP["01 · Mapa<br/>CAP-03 / CAP-05"] -->|I-06 I-07| CU["02 · Casos de uso<br/>CU-02 a CU-06"]
    CU --> ESP["03 · Especificación<br/>CU-08 / CU-09"]
    ESP --> DOM["04 · Dominio<br/>DOM-01 / DOM-02"]
    DOM --> DIC["05 · Diccionario<br/>CLS-01"]
    ESP -->|I-09 I-11| DIC
    DIC <-->|I-05 ciclo| CLS["06 · Clases<br/>CLS-02"]
    CLS <-->|I-05 ciclo| SEC["07 · Secuencia<br/>SEC-01"]
    SEC --> ROB["08 · Robustez<br/>ROB-01"]
    ROB -->|I-05 ciclo| DIC
    DIC -->|I-12| LIN["09 · Linaje<br/>LIN-01"]
    LIN -->|I-10| DAT["10 · Modelo de datos<br/>DAT-01 a DAT-03"]
    DIC -->|I-10| DAT
    CAP -->|I-07| MS["Microservicios<br/>SAD-03"]
    DAT -->|I-13| MS
    MS --> STK["Stack<br/>SAD-04 / SAD-05"]
    STK -->|I-01| DEV["Vista de desarrollo<br/>SAD-06"]
    DEV -->|I-03| ORG["Organización<br/>SAD-07"]
    ORG --> COD["Código<br/>src/ tests/ deployments/"]
    DAT -->|I-02| COD
    DIC --> COD
    DIC -->|I-17| PRO["Prototipo<br/>PRO-01"]
    SAD01["SAD-01<br/>(reúne las vistas)"]
    DEV -.->|I-04 I-05| SAD01
    DAT -.->|I-01 I-04| SAD01

    linkStyle 0,4,5,6,8,10,11,12,15,16,18,21,22 stroke:#c0392b,stroke-width:2px
    linkStyle 9,13,20 stroke:#e67e22,stroke-width:2px
```

Lectura rápida:

- **Arriba de la cadena (01 → 03)**: el mapa y los casos de uso no están alineados entre sí (I-06) y hay servicios, actores y componentes del mapa que no bajan a la especificación (I-07). Todo lo que deriva de CU-08 hereda esos huecos.
- **En el centro (03 → 08)**: las reglas V1 a V8 pasan, pero la derivación declarada tiene ciclos (I-05) y hay cambios de estado que la especificación no muestra (I-09).
- **Abajo (05 → 10)**: el modelo de datos tiene contenido que no sale del diccionario (I-10) y está escrito para un motor distinto del que usa el código (I-01, I-02).
- **Hacia el código**: la vista de desarrollo y el plan del monorrepositorio describen árboles y capas distintos (I-03), y el stack que sigue el código no está aprobado (I-01).

## 4. Detalle de cada inconsistencia

Cada ficha trae la **evidencia** (archivo y línea), los **archivos afectados**, **con qué se conectan** (de qué derivan ↑ y qué deriva de ellos ↓) y **dónde afecta la trazabilidad**, más el **cambio propuesto**.

<a id="i-01"></a>
### I-01 · Stack aplicado sin aprobar, y documentos con dos stacks

**Evidencia.**

- [`CLAUDE.md`](../../../CLAUDE.md) fija «el stack, de SAD-05 (.NET 10)». El código ya lo sigue: `July.BuildingBlocks.Persistence.Oracle`, `Oracle.EntityFrameworkCore` en `Directory.Packages.props`, `deployments/configs/oracle/init/01-usuarios.sh`, Testcontainers de Oracle.
- Pero SAD-05 dice de sí mismo «SAD-04 queda como la propuesta anterior hasta que la cooperativa apruebe esta», SAD-06 tiene abierto **PV-01** («Aprobar el stack: SAD-04 o SAD-05») y SAD-07 abierto **PO-01** («Este plan asume SAD-05»).
- SAD-01 v0.4 (Word) describe el stack de SAD-04: NestJS (4 menciones), FastAPI (4), PostgreSQL (18), «BFF del panel (NestJS)»; no menciona Oracle, .NET ni Angular.
- DAT-01 (líneas 10, 55, 57) y DAT-02 (línea 2) son para PostgreSQL 16; DAT-01 dice que PostgreSQL lo «decidió REV-01».
- SAD-04 deriva de «DAT-01 y DAT-02 (PostgreSQL 16)»; SAD-05 deriva de SAD-04.
- Los seis informes por rol (INF-01 a INF-06) ya usan .NET, Oracle y Angular: contradicen a SAD-01, del que dependen.
- La portada muestra como stack del equipo PostgreSQL, FastAPI, NestJS, Next.js y React Native (líneas 235 a 237), y SAD-04 deriva de esa tabla.

**Archivos afectados.** `CLAUDE.md`; `Documentacion/Arquitectura/3-vista-de-desarrollo/stack-tecnologico-july.md` (SAD-04), `stack_tecnologico_PJL.md` (SAD-05), `vista-de-desarrollo-july.md` (SAD-06); `Complementarios/planes/plan-organizacion-monorepositorio.md` (SAD-07); `Complementarios/arquitectura/documento-arquitectura-software-july.docx` (SAD-01); `1-vista-logica/10-modelo-de-datos/*` (DAT-01 a DAT-03); `Complementarios/informesROL/*.docx` (INF-01 a INF-06); `README.md` de la raíz; código de `src/BuildingBlocks/`, `deployments/` y `Directory.Packages.props`.

**Conexiones.** ↑ SAD-03, SAD-02, DAT-01, DAT-02, CLS-01, REV-01, portada. ↓ SAD-06, SAD-07, REA-01, REA-02, INF-01 a INF-06, SAD-01 y todo el código.

**Dónde afecta la trazabilidad.** La cadena «paso → método → código → prueba» de SAD-06 (§10, DV-03) pasa por DAT-01, que está escrito para un motor que el código no usa. Un revisor que siga SAD-01 llega a NestJS y PostgreSQL; uno que siga `CLAUDE.md` llega a .NET y Oracle.

**Cambio propuesto.** (1) Cerrar PV-01/PO-01 con una decisión registrada (DA-10 en SAD-01, o DV-06 en SAD-06). (2) Si se aprueba SAD-05: SAD-05 pasa a «vigente» y SAD-04 a «Obsoleto» en el índice; SAD-01 reescribe sus secciones de implementación, despliegue y datos sobre SAD-05; SAD-06 conserva la tabla comparativa como historia, pero sus ejemplos pasan a .NET; DAT-01 y DAT-02 se tratan en I-02. (3) Si no se aprueba: `CLAUDE.md` debe decir que el código sigue una propuesta, y el código queda marcado como provisional. (4) En la portada, aclarar que la tabla de stack es la del equipo CoreSystems-AI y no la de July, con un enlace al stack de July.

<a id="i-02"></a>
### I-02 · Modelo de datos de un solo esquema frente a un esquema por servicio

**Evidencia.** DAT-02 crea `CREATE SCHEMA july;` (línea 21), con 39 llaves foráneas entre tablas que SAD-03 reparte entre servicios distintos. El código y la infraestructura usan esquemas `ms01`, `ms02`, `ms04` a `ms14` y `quartz` (`NombresRecursos.cs`, `01-usuarios.sh` línea 13, y la ficha «Esquema de Oracle» de cada `src/Services/MsNN/README.md`). SAD-07 lo registra como **PO-09** y SAD-06 como **PV-02**, pero DAT-01 no lo menciona.

**Archivos afectados.** `modelo-de-datos-july.md` (DAT-01), `modelo-de-datos-july.sql` (DAT-02), `modelo-de-datos-july.drawio` (DAT-03), `microservicios-july.md` (SAD-03), `src/Services/Shared/July.Services.Shared/Recursos/NombresRecursos.cs`, `deployments/configs/oracle/init/01-usuarios.sh`, `src/Services/Ms01.Canales/README.md` a `Ms14.Auditoria/README.md`.

**Conexiones.** ↑ CLS-01, LIN-01, SAD-03 (dueño de cada tabla). ↓ INF-05, SAD-05 §6.2 (mapeo de tipos), migraciones futuras de cada servicio (PO-04).

**Dónde afecta la trazabilidad.** DV-03 exige que tablas y columnas conserven los nombres de DAT-01 en el código. Con una sola base y llaves foráneas cruzadas no hay correspondencia uno a uno «tabla de DAT-01 → esquema de servicio».

**Cambio propuesto.** Producir DAT-01 v2 y DAT-02 v2 (Oracle, un esquema por servicio, según la tabla de dueños de SAD-03) o, si se mantiene la versión de PostgreSQL como referencia lógica, declararlo en DAT-01 y añadir una sección «Reparto por esquema» con las llaves foráneas que pasan a ser identificadores y eventos. Regenerar DAT-03 y su PNG. Cerrar PO-09 y PV-02.

<a id="i-03"></a>
### I-03 · Dos árboles y dos organizaciones del código

**Evidencia.**

- SAD-06 §7 (desde la línea 237) propone `july/apps/`, `services/ms01-canales/`, `packages/`, `db/`, `gateway/`, `infra/` y `.github/workflows/`, con capas hexagonales `api/`, `aplicacion/`, `dominio/`, `infraestructura/` y `eventos/` dentro de cada servicio (DV-01 y DV-02). La tabla de §4 (líneas 136 a 151) usa esas rutas.
- SAD-07 y el repositorio usan `src/Services/Ms01.Canales/`, `src/UIs/`, `src/Bffs/Panel.Bff/`, `src/BuildingBlocks/`, `deployments/`, Vertical Slice (`Features`) y Jenkins (`Jenkinsfile`), no GitHub Actions.
- SAD-01 §7.3 (Word) repite el árbol antiguo con `bff-panel/ # NestJS`.
- `CLAUDE.md` toma «las capas y reglas de dependencia de SAD-06» y «el árbol de SAD-07»: hoy son dos fuentes que se contradicen. SAD-07 lo deja como **PO-03**.

**Archivos afectados.** `vista-de-desarrollo-july.md` (SAD-06 §4, §7, §13), `plan-organizacion-monorepositorio.md` (SAD-07), `documento-arquitectura-software-july.docx` (SAD-01 §7.3), `CLAUDE.md`, `guia-carpetas-y-archivos-monorepositorio.md` (REA-01), la figura `3-vista-de-desarrollo/imagenes/componentes-july.png`.

**Conexiones.** ↑ SAD-01 §7.3 (origen de DV-01), SAD-03, SAD-04, SAD-05, REF-04. ↓ SAD-07, REA-01, REA-02, todo `src/` y `tests/`.

**Dónde afecta la trazabilidad.** El eslabón «método de CLS-01 → componente que lo implementa» (SAD-06 §5) apunta a rutas que no existen (`services/ms06-solicitud/src/aplicacion/`). Las pruebas de dependencias (`tests/BuildingBlocks/July.BuildingBlocks.UnitTests/Dependencias`) comprueban reglas que SAD-06 define sobre otra estructura.

**Cambio propuesto.** Cerrar PO-03: SAD-06 v1.2 con el árbol de SAD-07, DV-01 reescrita («monorrepositorio con `src/`, `tests/` y `deployments/`») y DV-02 explicando cómo se aplican las reglas hexagonales dentro de un *slice*; tabla de §4 con las rutas reales; quitar `.github/workflows/` en favor del `Jenkinsfile`. SAD-01 §7.3 se actualiza junto con I-04. Redibujar la figura de componentes (PV-06, PO-08).

<a id="i-04"></a>
### I-04 · SAD-01 desalineado con la estructura y con la vista de desarrollo

**Evidencia** (texto de `documento-arquitectura-software-july.docx`, versión 0.4):

- Las referencias usan rutas anteriores a la reorganización 4+1 del 2026-11-25: `Arquitectura/01-mapa-capacidades/…`, `Arquitectura/03-especificacion-casos-de-uso/`, `Arquitectura/05-diccionario-de-datos/`, `Arquitectura/09-linaje-de-datos/`, `Arquitectura/10-modelo-de-datos/` (8 rutas). Hoy son `Arquitectura/0-escenarios/01-…`, `Arquitectura/1-vista-logica/05-…`, etc.
- Cita SAD-07 (3 veces) y REV-03 (3 veces), pero no SAD-05 ni SAD-06 (0 menciones), y su «Deriva de» en el índice termina en SAD-04.
- Mantiene el stack de SAD-04 (ver I-01) y la figura 14 con 6 desplegables.
- Hay una segunda copia sin registrar, `Complementarios/arquitectura/SAD - Documento de Arquitectura de Software - July v0.3.docx`, que no recibió los cambios de DO-04 (5 menciones de «6 desplegables»).

**Archivos afectados.** `Complementarios/arquitectura/documento-arquitectura-software-july.docx`, `Complementarios/arquitectura/SAD - Documento de Arquitectura de Software - July v0.3.docx`, `Documentacion/README.md` (fila de SAD-01).

**Conexiones.** ↑ Prácticamente toda la cadena (CAP-03 a DAT-03), SAD-02 a SAD-04, REV-01 a REV-03, PRO-01. ↓ SAD-06 (deriva de SAD-01 §7), INF-01 a INF-06, PRE-01.

**Dónde afecta la trazabilidad.** SAD-01 es el documento que reúne las vistas: si sus referencias apuntan a carpetas que no existen, quien lo lea no llega a la fuente de cada vista.

**Cambio propuesto.** SAD-01 v0.5: rutas de la sección de referencias según el árbol 4+1; stack y vista de implementación según la decisión de I-01; referencias a SAD-05 y SAD-06; «Deriva de» del índice ampliado con SAD-05 a SAD-07. Retirar la copia v0.3 (o registrarla como `Obsoleto` con su propio ID si se quiere conservar).

<a id="i-05"></a>
### I-05 · Ciclos de derivación y `PanelCooperativa` sin origen

**Evidencia.**

- En la matriz del índice siguen los ciclos de REV-03 A-01: CLS-01 → ROB-01 → SEC-01 → CLS-02 → CLS-01 y CLS-02 ↔ SEC-01.
- Ciclos nuevos: **SAD-01 ↔ REV-03** (SAD-01 deriva de «REV-01 a REV-03» y REV-03 deriva de «SAD-01 a SAD-03») y **SAD-01 → SAD-06 → SAD-07 → SAD-01** (SAD-06 deriva de SAD-01; SAD-07 de SAD-06; SAD-01 v0.4 aplica DO-04 de SAD-07).
- `PanelCooperativa` sigue entrando en CLS-01 desde ROB-01, no desde CU-08 ni DOM-01; CLS-01 la clasifica como «Sistema externo»; REV-02 §8 (línea 248) dice que el panel no es clase de CLS-02.

**Archivos afectados.** `Documentacion/README.md` (columnas «Deriva de» y «Relacionado con»), `diccionario-de-datos-etapa3.md` (CLS-01), `diagrama-de-clases-etapa3.drawio` (CLS-02), `diagramas-de-secuencia-etapa3.drawio` (SEC-01), `diagramas-de-robustez-etapa3.drawio` (ROB-01), `especificaciones-casos-de-uso.md` (CU-08), `plan-trazabilidad-flujos-unificados.md` (REV-02), SAD-01, SAD-06, SAD-07, REV-03.

**Conexiones.** ↑ CU-08, DOM-01. ↓ SAD-01, SAD-03, SAD-04, SAD-05, SAD-06 (que usan `PanelCooperativa`), `src/UIs/panel-cooperativa`, `src/Bffs/Panel.Bff`.

**Dónde afecta la trazabilidad.** La regla «cada artefacto deriva del anterior» (portada, `CLAUDE.md`) no se puede comprobar si la derivación declarada tiene ciclos. El panel, que en el código es un proyecto y un BFF completos, no tiene paso de CU-08 que lo justifique.

**Cambio propuesto.** Separar en el índice la **derivación** (de dónde sale el contenido) de la **alineación** (con qué debe ser coherente): por ejemplo, CLS-01 «Deriva de» DOM-01 y CU-08, y «Relacionado con» ROB-01; SAD-01 deriva de REV-01 y REV-02, y REV-03 pasa a «Relacionado con». Para el panel, elegir el camino (a) o (b) de REV-03 A-01 y cambiar su categoría a «Borde del sistema». Actualizar la nota de REV-02 §8. Añadir la detección de ciclos a la verificación (I-20).

<a id="i-06"></a>
### I-06 · CU-02 desalineado con CU-06, y casos de uso derivados de un modelo obsoleto

**Evidencia.** Sin cambios desde REV-03 A-02: la tabla de diferencias actor–caso entre `casos-de-uso-july.drawio` y `casos-de-uso-por-flujo.md` sigue vigente (Comité de crédito ausente, Sistema core, Widget web, WhatsApp, CRM y Asesor comercial unidos a otros casos, Prospecto sin unir a CU 2.2.2). En el índice, CU-02 a CU-05 derivan de **CAP-02** (Obsoleto) y CU-07 de CAP-02; CU-08 deriva de CU-03 a CU-06, así que hereda ese origen.

**Archivos afectados.** `0-escenarios/02-casos-de-uso/casos-de-uso-july.drawio` (CU-02), `casos-de-uso-flujo-0N-*.drawio` y sus PNG (CU-03 a CU-05), `casos-de-uso-por-flujo.md` (CU-06), `Documentacion/README.md`.

**Conexiones.** ↑ CAP-03 (debería ser el origen), CAP-04. ↓ CU-08, CU-09 y, por ellos, toda la cadena 04 a 10.

**Dónde afecta la trazabilidad.** Es el primer eslabón (01 → 02). REV-02 congeló CU-02 a CU-06 como «entrada fija», así que ninguna regla lo vuelve a mirar.

**Cambio propuesto.** Rehacer las uniones actor–caso de CU-02 desde CU-06 y corregir su nota; cambiar «Deriva de» de CU-02 a CU-05 a CAP-03; volver a exportar los PNG; añadir la regla de verificación CU-02/CU-05 ↔ CU-06 (I-20).

<a id="i-07"></a>
### I-07 · Elementos sin rastro entre el mapa, la especificación y los microservicios

**Evidencia.**

- REV-03 A-04 sigue abierto: SA-20, SA-22 a SA-25 sin capacidad en CAP-03; el Delegado de protección de datos y la regla R2 sin paso numerado en CU-08 (por eso sin mensaje en SEC-01 ni conexión en ROB-01); el Servicio de notificaciones fuera de CU-06, CU-08 y CLS-01; colaboradores, agencias y líneas de cada asesor sin servicio que los mantenga (B-10 de LIN-01).
- Desde entonces esos huecos llegaron al código: `src/Services/Ms13.Notificaciones/README.md` (MS-13, sin capacidad ni clase) y `Ms03.Comprension/README.md`, que es «el único que habla con el proveedor de LLM», un sistema externo que no aparece en CAP-03, CU-06, CU-08 ni CLS-01 (CU-08 no menciona LLM ni una vez).
- SA-24: CU-08 (línea 106) lo deja «fuera del alcance del reto: el embudo lo calcula el CRM»; SAD-03 lo asigna a MS-14 y DAT-01 crea la tabla `evento`.

**Archivos afectados.** `Archi/mapa-capacidades-y-casos-de-uso-etapa3.archimate` (CAP-03) y su XML (CAP-05) y PNG (CAP-04), `casos-de-uso-por-flujo.md` (CU-06), `especificaciones-casos-de-uso.md` (CU-08), SEC-01, ROB-01, `microservicios-july.md` (SAD-03), `src/Services/Ms03.Comprension/README.md`, `Ms13.Notificaciones/README.md`, `Ms14.Auditoria/README.md`.

**Conexiones.** ↑ REF-02 (un servicio debe realizar una capacidad). ↓ CU-08 → SEC-01 → ROB-01; SAD-03 → SAD-06 → SAD-07 → `src/Services/`.

**Dónde afecta la trazabilidad.** Tres de los 14 microservicios (MS-03, MS-13 y la parte de embudo de MS-14) no se pueden rastrear hasta una capacidad ni un paso de CU-08: rompen la promesa de que «cada clase, método o mensaje se puede rastrear hasta la capacidad que lo justifica».

**Cambio propuesto.** En CAP-03: capacidades de gobierno y administración unidas a SA-20 a SA-25 (o declarar el paquete 4 fuera del mapa), el Proveedor de LLM y el Servicio de notificaciones como componentes externos o de aplicación; regenerar CAP-05 y CAP-04. En CU-08: R2 como alternativo numerado; decidir SA-24 de una sola forma en CU-08 y en SAD-03. Propagar a SEC-01, ROB-01 y a las fichas de MS-03, MS-13 y MS-14.

<a id="i-08"></a>
### I-08 · Cita opcional en el flujo 2 y obligatoria en el flujo 3

**Evidencia.** Sin cambios desde REV-03 A-03: la postcondición del flujo 2 dice «si el prospecto la pidió, la cita está reservada», pero ningún alternativo permite no agendarla y el flujo 3 la usa en los pasos 26, 33, 37 y A7; `Lead.asignar()` toma de la cita la agencia. F3·A1 (6a) es inalcanzable: PRO-01 sigue en 281 de 282 pasos.

**Archivos afectados.** `especificaciones-casos-de-uso.md` (CU-08), `especificacion-casos-de-uso-solo-pasos.md` (CU-09), CLS-01 (`Lead.citas`, `Lead.asignar()`), SEC-01, ROB-01, `prototipo/js/*` y `pruebas/pruebas.js`, DAT-01/DAT-02 (`ck_solicitud_completa`), MS-10 y MS-12 en SAD-03.

**Conexiones.** ↑ CU-06 (casos 2.3.2 y 3.2.x). ↓ CU-09, CLS-01, SEC-01, ROB-01, PRO-01, DAT-01.

**Dónde afecta la trazabilidad.** El enlace entre flujos de valor (postcondición del 2 → precondición del 3) es incoherente, y un alternativo de CU-08 no llega a SEC-01 de forma ejecutable.

**Cambio propuesto.** El de REV-03 A-03: alternativo «no quiere agendar ahora» en el flujo 2, alternativo «lead sin cita» en el flujo 3, regla de dónde toma `asignar()` la agencia, y decidir 6a. Regenerar CU-09, `pasos.js` y las pruebas.

<a id="i-09"></a>
### I-09 · Cambios de estado ocultos entre clases

**Evidencia.** Sin cambios desde REV-03 A-05. Lo confirma la propia tabla de transiciones de CLS-01 §3: EN_CAPTURA y PRECALIFICADO de `EstadoLead` los fijan métodos de `SolicitudCredito`, y CERRADA de `EstadoConversacion` la fija `Lead.actualizarEstado()`. `Conversacion.registrarMensaje()` crea el `Prospecto`.

**Archivos afectados.** CU-08, CLS-01 (§3 y fichas de `SolicitudCredito`, `Lead`, `Conversacion`), CLS-02, SEC-01, ROB-01, LIN-01 (matriz CRUD), y en el código el futuro MS-05, «único escritor» de `EstadoLead` según SAD-03.

**Conexiones.** ↑ CU-08 (reglas 2 y 7: el método es de la clase del receptor y no hay pasos internos). ↓ SEC-01, ROB-01, LIN-01, SAD-03 (eventos `PrecalificacionEmitida` → MS-05).

**Dónde afecta la trazabilidad.** Las transiciones no tienen mensaje en SEC-01 ni conexión en ROB-01. SAD-03 ya las modela como eventos entre microservicios (MS-09 → MS-05), así que el código tendrá un comportamiento que la especificación no muestra.

**Cambio propuesto.** Pasos explícitos en CU-08 (`Lead.actualizarEstado(estado)`) o una regla de «efectos de composición» en CLS-01 con su nota en SEC-01; alinear con los eventos de SAD-03.

<a id="i-10"></a>
### I-10 · El modelo de datos va por delante del diccionario

**Evidencia.** Sin cambios desde REV-03 A-06. DAT-02 añade tablas sin clase (`agencia`, `campana`, `evento`), 4 tipos `ENUM` sin enumeración en CLS-01 (`origen_dato`, `origen_simulacion`, `tipo_requisito`, `tipo_agente`) y unas 20 columnas sin atributo. LIN-01 §11 (línea 623) dice «Ningún cambio está aplicado», pero DAT-02 ya los implementa. La decisión D5 de DAT-01 sigue abierta.

**Archivos afectados.** `modelo-de-datos-july.md`, `.sql` y `.drawio` (DAT-01 a DAT-03), `linaje-de-datos-july.md` (LIN-01), `diccionario-de-datos-etapa3.md` (CLS-01).

**Conexiones.** ↑ CLS-01, LIN-01. ↓ SAD-03 (tablas por dueño), SAD-05 §6.2, INF-05, PO-09 y el código futuro de cada servicio.

**Dónde afecta la trazabilidad.** Hay objetos de la base que no se pueden rastrear hacia atrás hasta un atributo, un paso o una capacidad. Con I-02, la traducción a Oracle copiaría esos objetos sin origen.

**Cambio propuesto.** Decidir D5 antes de I-02: si se aprueban las brechas, llevarlas primero a CU-08 y CLS-01 y bajarlas por la cadena; si no, marcar en DAT-02 cada objeto con `-- PROPUESTA B-NN`. Actualizar el estado de cada brecha en LIN-01 §11.

<a id="i-11"></a>
### I-11 · CLS-01 por dentro

**Evidencia.**

- **M-01:** línea 757, «`recibir(mensaje)` … (F1: 1, 1a) y `abrirSesion(paginaOrigen)` … (F1: 3a)»; en CU-08 es al revés (1a es `abrirSesion`, 3a es `recibir`).
- **M-02:** las relaciones 40 y 41 solo están en la ficha de `PanelCooperativa` (líneas 251 y 252) y en la tabla de §5 (694 y 695); faltan en las listas de relaciones de `July` y `Colaborador` y en la tabla de resumen (§7).
- **B-04:** la regla 4 (línea 32) dice «33 pasos «… a July» de personas»; con el asesor y los colaboradores son 41 (tabla 6.1).

**Archivos afectados.** `diccionario-de-datos-etapa3.md` (CLS-01); por arrastre, CLS-02 (si muestra la lista de relaciones por clase) y SAD-01 (diccionario de las 18 clases).

**Conexiones.** ↑ CU-08. ↓ CLS-02, SAD-01, PRE-02, código compartido (`July.Services.Shared`).

**Dónde afecta la trazabilidad.** Paso → método (03 → 05) en la sección de controles, y relación → clase dentro del diccionario.

**Cambio propuesto.** Corregir las tres cosas en CLS-01 v3.3 y registrar la versión en el índice.

<a id="i-12"></a>
### I-12 · LIN-01: matriz CRUD contra la regla M7

**Evidencia.** La regla M7 (línea 110) pone como ejemplo que F2: 16 registra datos del `Prospecto` y pertenece a 2.1.2.1, pero la matriz §8 deja 2.1.2.1 como solo lectura y el resumen la cuenta entre las 5 capacidades que solo leen. El encabezado de LIN-01 (línea 10) no nombra a CLS-01 ni a DAT-01, que el índice sí le pone en «Relacionado con».

**Archivos afectados.** `linaje-de-datos-july.md` (LIN-01), `Documentacion/README.md`.

**Conexiones.** ↑ CAP-03, CU-08, CLS-01. ↓ DAT-01, SAD-03 (dueños por capacidad), SAD-01 (vista de datos).

**Dónde afecta la trazabilidad.** Capacidad → paso → atributo (01 → 03 → 09): el dueño de 2.1.2.1 cambia si la capacidad escribe, y con él la asignación de MS-04/MS-06 en SAD-03.

**Cambio propuesto.** Matriz y resumen según M7 (38 que crean o actualizan, 4 que solo leen); encabezado alineado con el índice.

<a id="i-13"></a>
### I-13 · SAD-03 contra su propio criterio de dueño único

**Evidencia.** SAD-03 promete «cada tabla de DAT-01 tiene un solo dueño» (encabezado), pero `regla_negocio` y `regla_parametro` se reparten entre MS-09, MS-11 y MS-12 (filas 51, 53 y 54, y SAD-06 §4 lo repite por tipo de regla). `colaborador` no tiene microservicio: «se resuelve en el IAM» (P2, línea 139), y PV-03 de SAD-06 sigue abierto.

**Archivos afectados.** `microservicios-july.md` (SAD-03), `vista-de-desarrollo-july.md` (SAD-06 §4 y PV-03), `Ms09.Precalificacion/README.md`, `Ms11.Entrega/README.md`, `Ms12.Asignacion/README.md`, DAT-01.

**Conexiones.** ↑ DAT-01, LIN-01 (dominios de datos), CAP-03. ↓ SAD-06, SAD-07, `src/Services/`, I-02 (reparto por esquema).

**Dónde afecta la trazabilidad.** Tabla de DAT-01 → microservicio dueño: sin dueño único no se puede repartir DAT-02 por esquema (I-02).

**Cambio propuesto.** Partir `regla_negocio` por tipo (una tabla por servicio) o declarar en SAD-03 el patrón «tabla compartida con dueño por partición»; decidir el dueño de `colaborador` (B-10 de LIN-01).

<a id="i-14"></a>
### I-14 · Documentos con cifras, rutas o estado desactualizados

| Documento | Dice | Vigente |
|---|---|---|
| PRE-01 (`guion-presentacion-readme.md`, líneas 165 y 221) | «cadena de ocho artefactos» | 10 artefactos (01 a 10) |
| PRE-02 (`apuntes-presentacion-cooperativa.md`, línea 335) | «17 clases (una abstracta)… 39 relaciones» | 18 clases y 41 relaciones (CLS-01 v3.2) |
| Índice, fila de PRE-02 | «las 17 clases de CLS-02» | 18 |
| REV-02 (`plan-trazabilidad-flujos-unificados.md`, líneas 19 a 26 y 58) | Rutas `Arquitectura/01-mapa-capacidades/` a `Arquitectura/08-diagrama-de-robustez/`; «los 8 artefactos de la cadena» | Rutas bajo `0-escenarios/`, `1-vista-logica/` y `2-vista-de-procesos/`; 10 artefactos. REV-02 está «Aprobado» y es la referencia de V1 a V8 |
| SAD-02 (`seguridad-bots-suplantacion-y-veracidad.md`, línea 10) | «Alimenta a SAD-01, sección de seguridad (hoy en blanco)» | SAD-01 v0.3 completó esa sección |
| REA-02 (`registro-cambios-monorepositorio.md`, línea 14) | «Nada de esto tiene commit todavía. El último commit es `950f9c3`» | Hay commit `dcf4346` («Monorepositorio») |

**Conexiones.** ↑ CLS-01, índice, SAD-01, historial de Git. ↓ Presentaciones a la cooperativa y al curso.

**Dónde afecta la trazabilidad.** Son documentos que resumen la cadena; quien los use como entrada llega a cifras y rutas que ya no existen.

**Cambio propuesto.** Actualizar cada línea indicada. En REV-02, como es un plan ejecutado, basta una nota al inicio con la tabla de rutas nuevas (no reescribir la historia).

<a id="i-15"></a>
### I-15 · Portada del repositorio desactualizada

**Evidencia** (`README.md` de la raíz):

- La cadena (Mermaid, línea 447, y tabla, líneas 459 a 467) termina en **08 · Robustez**; faltan 09 · Linaje y 10 · Modelo de datos, que `CLAUDE.md` y el índice sí incluyen, y no hay secciones 09 y 10.
- Línea 554: ejemplo de conexión de robustez «2.2.1: 4»; ROB-01 v2 cita pasos por flujo («26h», «32, 30j»).
- Línea 581: SAD-01 «Versión 0.1» (es la 0.4).
- Material complementario: REV-02 es un «plan en curso» (está Aprobado y ejecutado); no lista SAD-02 a SAD-07, LIN-01, DAT-01, REV-03, PRE-01, PRE-02, INF-01 a INF-06 ni REA-01/REA-02.
- Sección 3: describe `Complementarios/` como «referencias, revisiones, guía del negocio, el SAD y plantillas»; faltan `planes/`, `realizado/`, `informesROL/`, `prototipo/` y `presentacion/`, y no menciona `3-vista-de-desarrollo/` ni `4-vista-fisica/`.
- Las clases «interfaz» no incluyen `PanelCooperativa`.
- La tabla de stack (líneas 235 a 237) no dice que es la del equipo, no la de July (ver I-01).

**Archivos afectados.** `README.md` de la raíz y sus imágenes en `Assets/`.

**Conexiones.** ↑ Índice, CLS-01, ROB-01, SAD-01. ↓ PRE-01 (guion del README), SAD-04 (deriva de la tabla de stack).

**Dónde afecta la trazabilidad.** Es la puerta de entrada: muestra una cadena de 8 eslabones donde hay 10 más la vista de desarrollo.

**Cambio propuesto.** Mermaid y tabla de la cadena hasta 10, secciones 09 y 10, tabla de material complementario completa y sincronizada con el índice, ejemplo de robustez y versión de SAD-01 corregidos. Después, actualizar PRE-01, que sigue el orden de la portada.

<a id="i-16"></a>
### I-16 · Exportaciones e imágenes desactualizadas o ausentes

**Evidencia.** El PNG de CLS-02 es de la versión 1 (lo reconoce el índice) y lo muestran la portada (línea 523) y PRE-02 (línea 333). DAT-03 no tiene PNG. La figura de despliegue (`4-vista-fisica/imagenes/despliegue-july.png`) muestra 6 desplegables y no tiene fuente editable (PO-08); la de componentes no muestra `packages/` ni R-D1 a R-D5 (PV-06) y, tras I-03, tampoco el árbol real. La imagen del diagrama de clases dentro de SAD-01 no muestra `PanelCooperativa`. Los PNG no se pueden fechar con Git: todos llevan el commit del 2026-11-25 por la reorganización.

**Archivos afectados.** `06-diagrama-de-clases/diagrama-de-clases-etapa3.png`, `10-modelo-de-datos/` (falta el PNG), `4-vista-fisica/imagenes/despliegue-july.png`, `3-vista-de-desarrollo/imagenes/componentes-july.png`, `2-vista-de-procesos/imagenes/procesos-july.png` (revisar), SAD-01, portada, PRE-02.

**Conexiones.** ↑ CLS-02, DAT-03, SAD-03, SAD-06, SAD-07. ↓ SAD-01, portada, PRE-02.

**Dónde afecta la trazabilidad.** Fuente → exportación: la regla del índice «el PNG se regenera cuando la fuente cambia» no se cumple.

**Cambio propuesto.** Exportar desde draw.io los PNG de CLS-02 y DAT-03; guardar fuentes editables (`.drawio`) de las tres figuras de SAD-01 junto a sus PNG y redibujar despliegue y componentes; reemplazar las imágenes en SAD-01.

<a id="i-17"></a>
### I-17 · El prototipo se aparta de CLS-01

**Evidencia.** Sin cambios desde REV-03 M-07: `js/dominio.js` añade `Lead.ficha` (líneas 258 y 307), `SolicitudCredito.fueraDeEdad` (461), `Colaborador.publicaciones` y `agenda` (76 y 78), `Simulacion.tasaEfectiva` y `lineaCredito`, y una clase `Sesion`.

**Archivos afectados.** `Complementarios/prototipo/js/dominio.js`, `README.md` del prototipo (PRO-01), CLS-01, PRE-02.

**Conexiones.** ↑ CLS-01, CLS-02, CU-08. ↓ PRE-01, PRE-02 (demostración).

**Dónde afecta la trazabilidad.** Diccionario → prototipo: el prototipo se presenta como construido «con las clases y métodos de CLS-02».

**Cambio propuesto.** Decidir junto con I-10: lo que se apruebe entra en CLS-01; lo demás se marca en el prototipo como auxiliar de la simulación (comentario y nota en su README).

<a id="i-18"></a>
### I-18 · Convenciones del índice sin cumplir

- REF-02 y REF-04 no tienen cabecera con ID y versión; REF-04 tiene fecha «25 de noviembre de 2026» y el índice 2026-11-26.
- CU-07 tiene fecha 2026-10-21 en su cabecera y 2026-10-24 en el índice.
- Nombres fuera de la convención (minúsculas, guiones, sin espacios): `plantillas/SAD_Template.docx`, `Plantilla_Informe_por_rol_Viewpoint-1.docx`, `Software Architecture Document (SAD) (2).pdf`, `stack_tecnologico_PJL.md` (SAD-05; el índice lo admite), los seis `.docx` de `informesROL/` y la carpeta `informesROL/` misma.
- El prefijo `PLA` está definido para `planes/`, pero ningún documento lo usa: los dos planes conservan `SAD-07` y `REV-02`, y la fila de REV-02 tiene tipo «Revisión». Este mismo documento es un plan con ID `REV`.
- La copia `SAD - Documento de Arquitectura de Software - July v0.3.docx` no está registrada (ver I-04).
- La carpeta `revisiones/grafyVSnormal/` no está en `CLAUDE.md`, y su archivo `inconsistencias_Grapyfy.md` no sigue la convención de nombres.

**Archivos afectados.** `Documentacion/README.md`, los documentos citados, `CLAUDE.md`.

**Cambio propuesto.** Cabeceras de REF-02 y REF-04; fechas alineadas; decidir si se renombran archivos (actualizando los enlaces) o se deja constancia en el índice como con SAD-05; regla explícita sobre `PLA` («los planes trasladados conservan su ID; los nuevos usan `PLA`») o retirar el prefijo; añadir `grafyVSnormal/` al árbol.

<a id="i-19"></a>
### I-19 · Configuración del código frente a `CLAUDE.md`

**Evidencia.**

- `.config/dotnet-tools.json` (línea 15) incluye `dotnet-ef`, que no se usa en el `Makefile`, los hooks de `.husky/` ni el `Jenkinsfile`. `CLAUDE.md`: «herramientas solo en `.config/dotnet-tools.json`, y cada una con un uso en el `Makefile`, un hook o el `Jenkinsfile`». (PO-04 aún no decide entre EF Core y Liquibase.)
- `Directory.Packages.props` (línea 53) fija `Microsoft.Testing.Extensions.CodeCoverage` en **18.12.0**. `CLAUDE.md`: «los paquetes `Microsoft.*` se quedan en 10.x». Este paquete sigue otra numeración, pero la regla, tal como está escrita, no lo exceptúa.
- La etapa 0-A dice «un `README.md` por carpeta» (41), pero las carpetas de la primera versión de 0-B y 0-C no tienen `README.md`: `src/BuildingBlocks/July.BuildingBlocks.*` y sus subcarpetas, `src/Aspire/July.AppHost` y `July.ServiceDefaults`, `src/Services/Shared/July.Services.Shared`, `src/Contracts/openapi` y `asyncapi`, `tests/Shared/Tests.Shared`, `tests/BuildingBlocks/July.BuildingBlocks.UnitTests`, `deployments/helm/july-servicio`, `deployments/configs/oracle` y `rabbitmq` (36 carpetas).

**Archivos afectados.** `.config/dotnet-tools.json`, `Directory.Packages.props`, `CLAUDE.md`, SAD-07 (§10.1), REA-01 (conteo de 41).

**Conexiones.** ↑ SAD-05 (stack), SAD-07 (herramientas, árbol). ↓ `Makefile`, `Jenkinsfile`, hooks.

**Dónde afecta la trazabilidad.** Las reglas de `CLAUDE.md` son la forma de comprobar que el código sigue SAD-05 y SAD-07; hoy el propio código no las cumple. Como la etapa 0-B está en pausa, **no se propone tocar el código ahora** (regla de `CLAUDE.md`).

**Cambio propuesto.** Cuando se retome 0-B: quitar `dotnet-ef` o darle su uso al cerrar PO-04; precisar en `CLAUDE.md` que la regla de 10.x es para los paquetes de la plataforma (`Microsoft.Extensions.*`, `Microsoft.AspNetCore.*`, `Microsoft.EntityFrameworkCore.*`) o fijar el paquete de cobertura según la regla; precisar si los proyectos de 0-B/0-C llevan `README.md` o si la regla «uno por carpeta» solo aplica al árbol de 0-A.

<a id="i-20"></a>
### I-20 · Verificación automática incompleta

**Evidencia.** `verificar-trazabilidad.py` sigue con V1 a V8; nada de la lista de REV-03 B-06 se añadió. Esta revisión tuvo que comprobar a mano (con scripts en un directorio temporal): rutas en texto plano, cabeceras contra el índice, enumeraciones de CLS-01 contra código y DDL, nombres de servicios y esquemas, y ciclos de derivación.

**Archivos afectados.** `Complementarios/revisiones/verificar-trazabilidad.py`, REV-02 (lista de reglas), `Documentacion/README.md` (convención de verificación), `Makefile`, `Jenkinsfile`.

**Cambio propuesto.** Añadir reglas nuevas (sin tocar V1 a V8):

| Regla | Comprueba | Habría detectado |
|---|---|---|
| V9 | CAP-03 ↔ CU-06 (servicios, capacidades y actores) y CU-02/CU-05 ↔ CU-06 | I-06, I-07 |
| V10 | CU-09 ↔ CU-08 | — (hoy pasa) |
| V11 | LIN-01 y DAT-01/DAT-02 ↔ CLS-01 (atributos, enumeraciones, tablas con origen o marca `PROPUESTA`) | I-10, I-12 |
| V12 | Cabeceras de los `.md` ↔ matriz del índice (ID, fecha, estado, versión) y archivos sin registrar | I-18 |
| V13 | Rutas en texto plano (entre comillas invertidas) que no existen | I-04 (en `.md`), I-14 |
| V14 | Ciclos en «Deriva de» | I-05 |
| V15 | Enumeraciones y roles de CLS-01 ↔ `July.Services.Shared`; servicios y esquemas de SAD-03 ↔ `NombresRecursos.cs` y `01-usuarios.sh` | Regresiones de I-02 |

<a id="i-21"></a>
### I-21 · Pendientes menores del mapa y de la especificación

REV-03 B-01 (capacidades 1.1.1.1, 1.1.1.2 y 1.1.2.3 con nombre de tecnología), B-02 (afiliación de 2.3.2.3 sin caso ni paso) y B-03 (A6 del flujo 2 casi inalcanzable) siguen abiertos sin cambios. Afectan a CAP-03, CU-06 y CU-08 y se corrigen en la misma pasada que I-06 e I-07.

<a id="i-22"></a>
### I-22 · MS-03 justificado por Python

**Evidencia.** SAD-03, línea 45: MS-03 sale por «C2 y C4. Tiene otra tecnología (Python), otra escala y otro costo». SAD-05 lo pasa a .NET.

**Archivos afectados.** `microservicios-july.md` (SAD-03), SAD-06, SAD-01.

**Conexiones.** ↑ CAP-03 (capacidad 1.2.2.1), SAD-05. ↓ `src/Services/Ms03.Comprension/`.

**Dónde afecta la trazabilidad.** La justificación capacidad → microservicio cita una tecnología retirada si se aprueba SAD-05 (I-01).

**Cambio propuesto.** Después de I-01, justificar MS-03 por escala, costo y aislamiento del proveedor de LLM, sin nombrar la tecnología.

<a id="i-23"></a>
### I-23 · «H1 a H5» en SAD-01

**Evidencia.** SAD-01 y su fila en el índice dicen «hallazgos H1 a H5». SAD-02, línea 417: «cuatro hallazgos (H1 a H4) y una práctica correcta que hay que conservar (H5)».

**Archivos afectados.** `documento-arquitectura-software-july.docx` (SAD-01), `Documentacion/README.md`.

**Conexiones.** ↑ SAD-02. ↓ INF-06.

**Dónde afecta la trazabilidad.** SAD-01 cuenta un hallazgo más que su fuente.

**Cambio propuesto.** Escribir «hallazgos H1 a H4 y la práctica H5».

<a id="i-24"></a>
### I-24 · Restos de plantilla en MS-03

**Evidencia.** `src/Services/Ms03.Comprension/README.md` dice «Esquema de Oracle: — (sin estado)», pero su árbol incluye `<Clase de CLS-01>/` y `Data (DbContext del esquema, outbox)`. `deployments/configs/README.md` dice «`ms01` a `ms14`» y `01-usuarios.sh` omite `ms03`.

**Archivos afectados.** Los dos `README.md`.

**Conexiones.** ↑ SAD-03, SAD-07. ↓ Proyecto futuro de MS-03.

**Dónde afecta la trazabilidad.** La ficha del código contradice la de SAD-03.

**Cambio propuesto.** Quitar del árbol de MS-03 las clases y `Data`; escribir «`ms01` a `ms14` salvo `ms03`». Es organización, permitido en 0-A.

## 5. Plan de cambios

El orden sigue la cadena: primero las decisiones, luego la entrada (01 a 03), después la propagación hacia abajo y al final los documentos que resumen. Cada fase termina con su comprobación.

| Fase | Qué se hace | Inconsistencias | Archivos que cambian | Quién decide | Comprobación |
|---|---|---|---|---|---|
| **0 · Decisiones** | Aprobar el stack (PV-01/PO-01); el panel y la lectura de «Deriva de» (A-01); cita opcional y 6a; cambios de estado explícitos; brechas de LIN-01 (D5 de DAT-01) y atributos del prototipo; dueño de `regla_negocio` y `colaborador`; SA-24; prefijo `PLA` | I-01, I-05, I-08, I-09, I-10, I-13, I-17, I-18 | Ninguno todavía; se registran como decisiones en SAD-01 (DA-10 en adelante) y en el índice | Equipo y cooperativa | Acta de decisiones registrada en el índice |
| **1 · Verificación primero** | Añadir V9 a V15 a `verificar-trazabilidad.py` y documentarlas en REV-02; deben **fallar** hoy donde este documento dice | I-20 | `verificar-trazabilidad.py`, REV-02, `Documentacion/README.md` | — | `make trazabilidad` muestra los fallos esperados |
| **2 · Entrada de la cadena** | CAP-03 (capacidades de gobierno, Proveedor de LLM, Servicio de notificaciones, B-01, B-02); regenerar CAP-05 y CAP-04; CU-02 desde CU-06; «Deriva de» de CU-02 a CU-05 → CAP-03 | I-06, I-07, I-21 | `Archi/*.archimate`, `.xml`, `.png` del mapa; `02-casos-de-uso/*.drawio` y `.png`; CU-06; índice | — | V9; `cmp` de CAP-05 regenerado |
| **3 · Especificación** | CU-08 v2.2: R2 numerado, alternativos de cita, 6a, pasos de cambio de estado, SA-24, B-03; CU-09 | I-07, I-08, I-09, I-21 | CU-08, CU-09 | — | V1, V2, V10 |
| **4 · Lógica** | DOM-01/DOM-02 si cambian conceptos; CLS-01 v3.3 (M-01, M-02, B-04, panel, brechas aprobadas); CLS-02 y su PNG; SEC-01 y ROB-01 con sus PNG | I-05, I-09, I-10, I-11, I-16 | `04-` a `08-` | — | V3 a V7, V14 |
| **5 · Datos** | LIN-01 v1.1 (M7, encabezado, estado de brechas); DAT-01 v2 y DAT-02 v2 para Oracle con un esquema por servicio; DAT-03 y su PNG | I-02, I-10, I-12, I-13 | `09-` y `10-` | DBA | V11; ejecutar DAT-02 en Oracle Free (Testcontainers de `tests/`) |
| **6 · Desarrollo** | SAD-03 v1.3 (dueños, SA-24, LLM); SAD-04 a Obsoleto o SAD-05 vigente; SAD-06 v1.2 con el árbol de SAD-07 (PO-03); SAD-07 v1.3 cierra PO-01, PO-03, PO-09; figuras de componentes y despliegue con fuente editable; Justificación de MS-03 en SAD-03. | I-01, I-03, I-13, I-16, I-22 | `3-vista-de-desarrollo/*`, `planes/plan-organizacion-monorepositorio.md`, `imagenes/` de las vistas 3 y 4 | — | V15; revisión cruzada de rutas de SAD-06 §4 contra `src/` |
| **7 · Documento que reúne** | SAD-01 v0.5: rutas 4+1, stack, vistas de implementación, despliegue y datos, figuras, «Deriva de»; retirar la copia v0.3; H1 a H4 y práctica H5. | I-01, I-04, I-05, I-16, I-23 | `Complementarios/arquitectura/*.docx`, índice | — | V13 sobre el texto extraído del `.docx`; V14 |
| **8 · Resúmenes y portada** | Portada (cadena 01 a 10, complementarios, stack del equipo); PRE-01, PRE-02, SAD-02, REA-02; nota de rutas en REV-02; prototipo; REF-02/REF-04, CU-07 y nombres; Fichas de MS-03 y de `deployments/configs`. | I-14, I-15, I-17, I-18, I-24 | `README.md` raíz, `presentacion/*`, `arquitectura/seguridad-…md`, `realizado/registro-…md`, `planes/plan-trazabilidad-…md`, `prototipo/*`, `referencias/*` | — | V8, V12, V13; `node pruebas/pruebas.js` |
| **9 · Código (al retomar 0-B)** | `dotnet-ef`, paquete de cobertura, `README.md` de los proyectos, nombres de DAT-01 v2 en las migraciones | I-19, I-02 | `.config/dotnet-tools.json`, `Directory.Packages.props`, `CLAUDE.md`, `src/`, `tests/` | Equipo de backend | `make check` |
| **10 · Registro** | Cada documento modificado con su nueva versión y fila en el historial del índice; REV-03 y este documento pasan a «Aprobado» con el estado de cada hallazgo | Todas | `Documentacion/README.md`, REV-03, REV-04 | — | V12 |

## 6. Archivos afectados y sus conexiones

Matriz inversa: para cada archivo, qué inconsistencias lo tocan, de qué deriva y qué se debe revisar después de cambiarlo.

| Archivo | ID | Inconsistencias | Deriva de (↑) | Revisar después (↓) |
|---|---|---|---|---|
| `Arquitectura/0-escenarios/01-mapa-capacidades/Archi/mapa-capacidades-y-casos-de-uso-etapa3.archimate` (+ `.xml`, `.png`) | CAP-03, CAP-05, CAP-04 | I-07, I-21 | CAP-02 | CU-02 a CU-08, LIN-01, SAD-03 |
| `Arquitectura/0-escenarios/02-casos-de-uso/casos-de-uso-july.drawio` | CU-02 | I-06 | CAP-02 → **CAP-03** | CU-03 a CU-06 |
| `Arquitectura/0-escenarios/02-casos-de-uso/casos-de-uso-flujo-0N-*.drawio` (+ `.png`) | CU-03 a CU-05 | I-06 | CAP-02 → **CAP-03**, CU-02 | CU-06, CU-08 |
| `Arquitectura/0-escenarios/02-casos-de-uso/casos-de-uso-por-flujo.md` | CU-06 | I-06, I-07, I-21 | CU-03 a CU-05 | CU-08 |
| `Arquitectura/0-escenarios/03-especificacion-casos-de-uso/especificaciones-casos-de-uso.md` | CU-08 | I-05, I-07, I-08, I-09, I-21 | CU-03 a CU-06, CAP-03, REV-02 | CU-09, DOM-01, CLS-01, SEC-01, ROB-01, LIN-01, PRO-01 |
| `Arquitectura/0-escenarios/03-especificacion-casos-de-uso/especificacion-casos-de-uso-solo-pasos.md` | CU-09 | I-08 | CU-08 | PRO-01 (`pasos.js`) |
| `Arquitectura/0-escenarios/02-casos-de-uso/presentacion-casos-de-uso.md` | CU-07 | I-18 | CU-06, CAP-02 | — (Obsoleto) |
| `Arquitectura/1-vista-logica/05-diccionario-de-datos/diccionario-de-datos-etapa3.md` | CLS-01 | I-05, I-09, I-10, I-11, I-17 | DOM-01, CU-08, (ROB-01) | CLS-02, SEC-01, ROB-01, LIN-01, DAT-01, SAD-03, SAD-06, `July.Services.Shared`, PRO-01 |
| `Arquitectura/1-vista-logica/06-diagrama-de-clases/diagrama-de-clases-etapa3.drawio` (+ `.png`) | CLS-02 | I-05, I-16 | CLS-01, (ROB-01, SEC-01) | SEC-01, SAD-01, portada, PRE-02 |
| `Arquitectura/2-vista-de-procesos/07-diagrama-de-secuencia/diagramas-de-secuencia-etapa3.drawio` | SEC-01 | I-05, I-07, I-09 | CU-08, CLS-02 | ROB-01, SAD-01 |
| `Arquitectura/1-vista-logica/08-diagrama-de-robustez/diagramas-de-robustez-etapa3.drawio` | ROB-01 | I-05, I-07, I-09 | SEC-01, CLS-02 | CLS-01 (controles), SAD-01 |
| `Arquitectura/1-vista-logica/09-linaje-de-datos/linaje-de-datos-july.md` | LIN-01 | I-09, I-10, I-12 | CAP-03, CAP-04, CU-08, DOM-01, CLS-01 | DAT-01, SAD-03, SAD-01 |
| `Arquitectura/1-vista-logica/10-modelo-de-datos/modelo-de-datos-july.md` | DAT-01 | I-01, I-02, I-10, I-13 | LIN-01, CLS-01, DOM-01, REV-01 | DAT-02, DAT-03, SAD-03, SAD-04, SAD-05, INF-05 |
| `Arquitectura/1-vista-logica/10-modelo-de-datos/modelo-de-datos-july.sql` | DAT-02 | I-01, I-02, I-10 | DAT-01 | DAT-03, SAD-05 §6.2, migraciones |
| `Arquitectura/1-vista-logica/10-modelo-de-datos/modelo-de-datos-july.drawio` | DAT-03 | I-02, I-16 | DAT-02 | SAD-01 |
| `Arquitectura/3-vista-de-desarrollo/microservicios-july.md` | SAD-03 | I-02, I-07, I-13, I-22 | CAP-03, CAP-04, LIN-01, DAT-01, REV-01 | SAD-04 a SAD-07, `src/Services/MsNN/README.md` |
| `Arquitectura/3-vista-de-desarrollo/stack-tecnologico-july.md` | SAD-04 | I-01 | SAD-03, SAD-02, DAT-01, DAT-02, portada | SAD-05, SAD-06, SAD-01 |
| `Arquitectura/3-vista-de-desarrollo/stack_tecnologico_PJL.md` | SAD-05 | I-01, I-18 | SAD-04, SAD-03, DAT-01, DAT-02 | SAD-06, SAD-07, `CLAUDE.md`, código, INF-01 a INF-06 |
| `Arquitectura/3-vista-de-desarrollo/vista-de-desarrollo-july.md` | SAD-06 | I-01, I-03, I-05, I-13, I-22 | SAD-01, SAD-03 a SAD-05, CLS-01, CLS-02, ROB-01, DAT-01 | SAD-07, `CLAUDE.md`, `src/` |
| `Arquitectura/3-vista-de-desarrollo/imagenes/componentes-july.png`, `4-vista-fisica/imagenes/despliegue-july.png` | (SAD-01) | I-03, I-16 | SAD-03, SAD-06 | SAD-01 |
| `Complementarios/arquitectura/documento-arquitectura-software-july.docx` | SAD-01 | I-01, I-03, I-04, I-05, I-11, I-16, I-22, I-23 | Toda la cadena, SAD-02 a SAD-04, REV-01 a REV-03, PRO-01 | SAD-06, INF-01 a INF-06, PRE-01 |
| `Complementarios/arquitectura/SAD - Documento de Arquitectura de Software - July v0.3.docx` | — | I-04, I-18 | — | — (retirar) |
| `Complementarios/arquitectura/seguridad-bots-suplantacion-y-veracidad.md` | SAD-02 | I-14 | CU-08, CLS-01, CLS-02, NEG-01, PRE-02, PRO-01 | SAD-01, SAD-04, SAD-05 |
| `Complementarios/planes/plan-organizacion-monorepositorio.md` | SAD-07 | I-01, I-02, I-03, I-05, I-18, I-19 | REF-04, SAD-06, SAD-05, SAD-03 | `CLAUDE.md`, REA-01, REA-02, todo el código |
| `Complementarios/planes/plan-trazabilidad-flujos-unificados.md` | REV-02 | I-05, I-14, I-18, I-20 | REV-01, CAP-03, CU-02 a CU-09, CLS-01, CLS-02, DOM-01, DOM-02, SEC-01, ROB-01 | `verificar-trazabilidad.py` |
| `Complementarios/revisiones/verificar-trazabilidad.py` | (REV-02) | I-20 | REV-02 | `Makefile`, `Jenkinsfile` |
| `Complementarios/revisiones/revision-coherencia-trazabilidad-cadena-completa.md` | REV-03 | I-05 | Cadena completa, SAD-01 | Este documento |
| `Complementarios/realizado/registro-cambios-monorepositorio.md` | REA-02 | I-14 | REF-04, SAD-07 | — |
| `Complementarios/realizado/guia-carpetas-y-archivos-monorepositorio.md` | REA-01 | I-03, I-19 | SAD-07, SAD-03, SAD-06, SAD-05, CLS-01 | — |
| `Complementarios/presentacion/guion-presentacion-readme.md` | PRE-01 | I-14, I-15 | Portada, PRO-01, CU-08, CLS-01 | — |
| `Complementarios/presentacion/apuntes-presentacion-cooperativa.md` | PRE-02 | I-14, I-16, I-17 | NEG-01, PRO-01, CLS-01, CLS-02, CU-08, REV-01, portada, PRE-01 | SAD-02 |
| `Complementarios/prototipo/js/dominio.js` (y `README.md`) | PRO-01 | I-08, I-17 | CU-08, CU-09, CLS-01, CLS-02, NEG-01, REV-01 | PRE-01, PRE-02 |
| `Complementarios/informesROL/*.docx` | INF-01 a INF-06 | I-01 | SAD-02, SAD-03, SAD-05, cadena | — |
| `Complementarios/referencias/Bibliografia/el-mapa-de-capacidades-de-negocio.md`, `manual-arquitectura-food-delivery-microservices.md` | REF-02, REF-04 | I-18 | REF-01, REF-03 | — |
| `Documentacion/README.md` | Índice | I-04, I-05, I-06, I-14, I-18, I-20, I-23 | Todos | Todos |
| `README.md` (raíz) | Portada | I-01, I-15, I-16 | Índice, cadena | PRE-01, SAD-04 |
| `CLAUDE.md` | — | I-01, I-03, I-18, I-19 | SAD-05, SAD-06, SAD-07 | Todo el trabajo futuro |
| `src/Services/Shared/July.Services.Shared/Recursos/NombresRecursos.cs`, `deployments/configs/oracle/init/01-usuarios.sh` | — | I-02 | SAD-03, SAD-05, SAD-07 | Hosts y migraciones de cada servicio |
| `src/Services/Ms03.Comprension/README.md`, `Ms09`, `Ms11`, `Ms12`, `Ms13.Notificaciones`, `Ms14.Auditoria` | — | I-07, I-13, I-22, I-24 | SAD-03 | Proyectos de cada servicio |
| `deployments/configs/README.md` | — | I-24 | SAD-07 | — |
| `.config/dotnet-tools.json`, `Directory.Packages.props` | — | I-19 | SAD-05, SAD-07 | `Makefile`, `Jenkinsfile`, hooks |

## 7. Cómo se comprueba

Lo que se ejecutó para esta revisión, para poder repetirlo (comandos de REV-04-N):

```bash
python3 Documentacion/Complementarios/revisiones/verificar-trazabilidad.py
```

```bash
python3 -I Documentacion/Arquitectura/0-escenarios/01-mapa-capacidades/Archi/archi-a-open-exchange.py Documentacion/Arquitectura/0-escenarios/01-mapa-capacidades/Archi/mapa-capacidades-y-casos-de-uso-etapa3.archimate /tmp/cap05.xml && cmp /tmp/cap05.xml Documentacion/Arquitectura/0-escenarios/01-mapa-capacidades/Archi/mapa-capacidades-y-casos-de-uso-etapa3.xml
```

```bash
node Documentacion/Complementarios/prototipo/pruebas/pruebas.js
```

Además, con scripts propios (no se guardaron en el repositorio): enlaces relativos de todos los `.md`; rutas en texto plano que no existen; cabeceras contra la matriz del índice; enumeraciones de CLS-01 contra `EnumeracionesCls01.cs` y contra los `CREATE TYPE` de DAT-02; nombres de servicios y esquemas en SAD-03, `src/Services/`, `NombresRecursos.cs` y `01-usuarios.sh`; uso de cada herramienta de `.config/dotnet-tools.json`; y el texto de los `.docx` (SAD-01, su copia v0.3 e INF-01 a INF-06), extraído de `word/document.xml`. Esas comprobaciones son las que la fase 1 propone convertir en las reglas V9 a V15.

Al terminar el plan, las reglas V1 a V15 deben salir en OK y cada hallazgo de REV-03 y de este documento debe tener su estado (corregido, descartado o pendiente con fecha) en el índice.

## 8. Decisiones y estado después de aplicar el plan

El plan se aplicó el 2026-12-01. La vista de despliegue (sección 8 de SAD-01 y su figura) queda fuera a propósito: el curso aún no llega a esa fase.

### Decisiones

| ID | Decisión | Quién la tomó | Inconsistencias |
|---|---|---|---|
| D-01 | **SAD-05 es el stack vigente** (Angular, React, .NET 10, Oracle, Jenkins con Groovy); SAD-04 pasa a `Obsoleto`. Falta la ratificación de la cooperativa (P-08 de SAD-01) | Equipo, a pedido del usuario | I-01, I-22 |
| D-02 | **`PanelCooperativa` se conserva como borde del sistema** y entra en CU-08 como participante; «Deriva de» (origen del contenido, sin ciclos) se separa de «Relacionado con» (alineación) | Equipo, a pedido del usuario | I-05 |
| D-03 | **El flujo 2 siempre reserva la cita** con APTO o A_REVISAR (la postcondición lo dice y el flujo 3 lo exige); **F3·6a** pasa a ser la ficha con la condición de socio «por verificar», que ocurre cuando el Sistema core no respondió en el flujo 1 | Propuesta de esta revisión | I-08 |
| D-04 | **Los efectos de composición se declaran** (regla 10 de CLS-01 y regla 12 de CU-08, con una nota en SEC-01) en lugar de añadir pasos | Propuesta de esta revisión | I-09 |
| D-05 | **Las brechas de LIN-01 quedan como propuesta**: DAT-02 marca cada objeto con `-- PROPUESTA B-NN`; CU-08 y CLS-01 no cambian; los atributos extra del prototipo son auxiliares | Equipo, a pedido del usuario | I-10, I-17 |
| D-07 | **SAD-04 vuelve a ser el stack vigente (2026-12-09) y revierte D-01.** De las tecnologías de la cooperativa solo se conservan React y WSO2; salen Angular, .NET, Oracle, Groovy y Jenkins. SAD-05 pasa a `Obsoleto`; se borra el código .NET adelantado de 0-B y 0-C; DAT-02 (PostgreSQL 16) vuelve a ser el físico, con un esquema por servicio (D-06 no cambia) | Equipo, a pedido del usuario | I-01, I-02, I-22 |
| D-06 | **`regla_negocio` y `regla_parametro` tienen una copia por esquema** (MS-09, MS-11 y MS-12), cada una con un solo tipo; **`colaborador` lo guarda MS-12** y la identidad, el IAM | Propuesta de esta revisión | I-02, I-13 |

Otras decisiones menores: R2 se especifica como alternativo A11 del flujo 1 (pasos 35k a 38k) y el actor de 1.2.1.2 es el Delegado de protección de datos (I-07); SA-24 queda dentro de July como registro de eventos y el tablero del embudo, fuera del reto (I-07); las capacidades 1.1.1.1, 1.1.1.2, 1.1.2.3 y 2.3.2.3 se renombran por lo que hace el negocio (I-21); los planes nuevos usan `PLA` y los trasladados conservan su ID; los nombres de archivo heredados se dejan como excepción registrada en el índice (I-18); la copia v0.3 del SAD se borra (I-04).

### Estado de cada inconsistencia

| ID | Estado | Qué se hizo | Qué falta |
|---|---|---|---|
| I-01 | Corregida | D-01; SAD-01 v0.5 (implementación, procesos, datos, calidad, DA-08 y DA-10), SAD-04 obsoleto, SAD-05 v1.2, SAD-06 v1.2, DAT-01 v1.2, `CLAUDE.md`, portada | Ratificación de la cooperativa; la vista de despliegue de SAD-01 (siguiente fase) |
| I-02 | Corregida en parte | DAT-01, sección 7.5: tabla → esquema → microservicio y las 24 claves foráneas que pasan a ser referencias; DAT-02 como referencia lógica | El DDL de Oracle por esquema (PO-09 de SAD-07, etapa 0-B o 1) |
| I-03 | Corregida | SAD-06 v1.2 con el árbol, las rutas y el Vertical Slice de SAD-07 (DV-01, DV-02) y Jenkins; SAD-01, sección 7.3 | Redibujar la figura de componentes (PO-08) |
| I-04 | Corregida | SAD-01 v0.5: rutas 4+1, REF36 a REF39 (SAD-05 a SAD-07, REV-04), «Deriva de» con SAD-02 a SAD-07; copia v0.3 borrada | — |
| I-05 | Corregida | D-02; «Deriva de» de CU-02 a CU-05, CU-08, CLS-01, CLS-02, SAD-01 y SAD-06; nota en REV-02; regla V14 en OK | — |
| I-06 | Corregida | CU-02 rehecho desde CU-06 (Comité de crédito y Delegado nuevos, 16 uniones corregidas); CU-02 a CU-05 derivan de CAP-03; regla V9 | — |
| I-07 | Corregida | CAP-03: capacidades 4 a 4.3 realizadas por SA-20 y SA-22 a SA-25, Proveedor de LLM, Servicio de notificaciones documentado; R2 como A11; SA-24 alineado en CU-08, SAD-01 y SAD-03; CAP-04 y CAP-05 regenerados | Una capacidad que publique colaboradores y agencias (B-10) |
| I-08 | Corregida | D-03 en CU-08, CU-09 y SAD-01; prototipo con 286 de 286 pasos | — |
| I-09 | Corregida | D-04 en CLS-01, CU-08, SEC-01 y SAD-01 | — |
| I-10 | Corregida | D-05 en DAT-01, DAT-02 y LIN-01, sección 11; DAT-02 vuelto a crear en PostgreSQL 16.14 | — |
| I-11 | Corregida | CLS-01 v3.3: pasos de `Canal`, relaciones 40 y 41 en `July` y `Colaborador`, regla 4 (42 pasos) | — |
| I-12 | Corregida | LIN-01 v1.1: 2.1.2.1 actualiza; 38 y 4; DAT-01 en el encabezado | — |
| I-13 | Corregida | D-06 en SAD-03, SAD-06, DAT-01 y SAD-01 | — |
| I-14 | Corregida | PRE-01 y PRE-02 v1.1, nota en REV-02, SAD-02, REA-02 y fila de PRE-02 | — |
| I-15 | Corregida | Portada: cadena hasta 10 con secciones 09 y 10, ejemplo de robustez, SAD v0.5, material complementario completo, stack del equipo aclarado, carpetas de `Complementarios/` y vistas 3 y 4 | — |
| I-16 | Corregida en parte | PNG regenerados: CLS-02, SEC-01, ROB-01, CU-03, CAP-04 y DAT-03 (nuevo); figuras de SAD-01 reemplazadas | Figuras de despliegue (siguiente fase) y de componentes (PO-08), sin fuente editable |
| I-17 | Corregida | D-05: README y comentario en `dominio.js` | — |
| I-18 | Corregida | Cabeceras de REF-02 y REF-04, fechas de REF-04 y CU-07, regla de `PLA`, excepciones de nombres en el índice, tipo de REV-02 «Plan» | — |
| I-19 | Corregida en parte | `CLAUDE.md`: regla de versiones `Microsoft.*` precisada y regla de `README.md` por carpeta aclarada | `dotnet-ef` sin uso: se resuelve al retomar 0-B (el código está en pausa) |
| I-20 | Corregida en parte | `verificar-trazabilidad.py`: V9 (CU-02 ↔ CU-06), V10 (CU-09 ↔ CU-08), V14 (ciclos) y V15 (enumeraciones y esquemas), todas en OK; antes de los cambios V9 daba 16 errores y V14, 12 | V11 (DAT ↔ CLS-01), V12 (cabeceras ↔ índice) y V13 (rutas en texto plano) |
| I-21 | Corregida | B-01 y B-02 (renombres en CAP-03, LIN-01 y SAD-03) y B-03 (A6 aclarado) | — |
| I-22 | Corregida | SAD-03 v1.3 | — |
| I-23 | Corregida | SAD-01 v0.5 y su fila del índice | — |
| I-24 | Corregida | `README.md` de MS-03 y de `deployments/configs` | — |

**Después de D-07 (2026-12-09).** I-01 queda corregida con el stack de SAD-04: SAD-04 v2.2, SAD-05 v1.3 (obsoleto), SAD-03 v1.4, SAD-06 v1.3, SAD-07 v1.4, SAD-09 v1.1, DAT-01 v1.3, REA-01 v1.1, `CLAUDE.md`, la portada y los `README.md` de las carpetas de código. I-02 cambia lo que falta: repartir DAT-02 por esquema de PostgreSQL (PO-09), sin traducción a Oracle. I-19 ya no aplica (no hay `dotnet-ef`). V15 compara ahora los esquemas de DAT-01 con las fichas de `src/Services/MsNN` (las enumeraciones vuelven cuando exista el código compartido). El mismo día se pasaron al stack de SAD-04 SAD-01 (v0.6) y los informes por rol INF-01 a INF-06, y se reexportó el PNG de DAT-03.

**Comprobación final (2026-12-01):** reglas V1 a V10, V14 y V15 en OK; `node pruebas/pruebas.js` con 286 de 286 pasos; DAT-02 creado sin errores en PostgreSQL 16.14; SAD-01 e informes por rol con su XML válido.
