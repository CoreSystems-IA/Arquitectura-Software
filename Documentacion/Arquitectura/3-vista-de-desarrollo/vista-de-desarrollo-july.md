# Vista de desarrollo de July

| Campo | Valor |
|---|---|
| **ID** | SAD-06 |
| **Versión** | 1.2 |
| **Fecha** | 2026-12-01 |
| **Estado** | Borrador |
| **Deriva de** | SAD-03 (microservicios), SAD-05 (stack vigente), CLS-01 y CLS-02 (clases y métodos), ROB-01 (controles), DAT-01 (tablas), REV-01 (sección 5, vista de desarrollo) |
| **Relacionado con** | SAD-07 (árbol del monorrepositorio y Vertical Slice, que esta vista adopta), SAD-01, sección 7 (se alinea con ella: SAD-01 resume esta vista), SAD-04 (stack anterior, obsoleto), REV-04 (decisiones D-01 a D-06) |
| **Alimenta a** | SAD-01 (sección 7), vista física (despliegue), PRO-01 cuando el prototipo pase a construcción |

> **Para qué sirve.** Reúne en un solo lugar la **vista de desarrollo** del modelo 4+1 de Kruchten: cómo se organiza el software de July para construirlo, probarlo y entregarlo. Responde qué componentes hay, en qué capa vive cada uno, de qué puede depender, dónde queda en el código cada clase y cada método de CLS-01, cómo se estructura el repositorio, qué entrega cada componente y quién lo construye.
>
> **Stack vigente: [SAD-05](stack_tecnologico_PJL.md)** (Angular, React, .NET 10, Oracle y Jenkins con Groovy), adoptado por el equipo en la decisión D-01 de REV-04. [SAD-04](stack-tecnologico-july.md) (React, NestJS, PostgreSQL y GitHub Actions) queda obsoleto; la sección 3 conserva la comparación como historia. El árbol y el interior de cada servicio son los de [SAD-07](../../Complementarios/planes/plan-organizacion-monorepositorio.md), que es lo que hay en el repositorio.
>
> **Lo que no es:** no repite el detalle de [SAD-03](microservicios-july.md) (criterios de partición y correspondencia capacidad → microservicio) ni el de SAD-04 o SAD-05 (por qué se eligió cada tecnología); los enlaza. No cambia la cadena de trazabilidad: CLS-01 sigue teniendo un único control `July`. Lo que aquí es nuevo (sección 5, correspondencia método → componente; sección 6, reglas de dependencia; secciones 10 y 11, trazabilidad hasta las pruebas y reparto del trabajo) es **propuesta**.

## Contenido

1. [La vista de desarrollo en el modelo 4+1](#1-la-vista-de-desarrollo-en-el-modelo-41)
2. [Capas y reglas entre capas](#2-capas-y-reglas-entre-capas)
3. [Stack vigente y propuesta anterior](#3-stack-vigente-y-propuesta-anterior)
4. [Subsistemas y componentes](#4-subsistemas-y-componentes)
5. [De la vista lógica a la de desarrollo](#5-de-la-vista-lógica-a-la-de-desarrollo)
6. [Dependencias entre componentes](#6-dependencias-entre-componentes)
7. [Estructura del repositorio](#7-estructura-del-repositorio)
8. [Artefactos, contratos y versionado](#8-artefactos-contratos-y-versionado)
9. [Construcción, integración y entrega](#9-construcción-integración-y-entrega)
10. [Pruebas y trazabilidad hasta el código](#10-pruebas-y-trazabilidad-hasta-el-código)
11. [Reparto del trabajo](#11-reparto-del-trabajo)
12. [Orden de construcción](#12-orden-de-construcción)
13. [Decisiones y pendientes](#13-decisiones-y-pendientes)

## 1. La vista de desarrollo en el modelo 4+1

Kruchten (1995) define la vista de desarrollo como la **organización estática del software en su entorno de desarrollo**: módulos y subsistemas agrupados en capas, con sus interfaces y sus dependencias, de forma que cada uno pueda asignarse a un equipo, construirse y probarse por separado. Sus interesados son los programadores y quienes gestionan el proyecto; sus preocupaciones, la facilidad de desarrollo, la reutilización, la gestión de la configuración y las restricciones que imponen el lenguaje y las herramientas.

| Pregunta | Dónde se responde |
|---|---|
| ¿En qué capas se organiza el software y qué puede llamar a qué? | Sección 2 |
| ¿Con qué lenguajes y herramientas se construye? | Sección 3 |
| ¿Qué componentes hay y de qué tipo es cada uno? | Sección 4 |
| ¿Dónde queda en el código cada clase y cada método del modelo? | Sección 5 |
| ¿Qué dependencias están permitidas entre componentes? | Sección 6 |
| ¿Cómo se ordena el repositorio y el interior de cada servicio? | Sección 7 |
| ¿Qué entrega cada componente y cómo se versiona? | Sección 8 |
| ¿Cómo se construye y se entrega? | Sección 9 |
| ¿Cómo se prueba y cómo llega la trazabilidad al código? | Sección 10 |
| ¿Quién construye cada parte y en qué orden? | Secciones 11 y 12 |

### Relación con las otras vistas

| Vista | Qué toma la vista de desarrollo de ella | Qué le devuelve |
|---|---|---|
| **+1 · Escenarios** ([CU-08](../0-escenarios/03-especificacion-casos-de-uso/especificaciones-casos-de-uso.md)) | Los 286 pasos de los tres flujos. | Cada paso tiene un caso de uso de aplicación y una prueba de extremo a extremo (sección 10). |
| **Lógica** ([CLS-01](../1-vista-logica/05-diccionario-de-datos/diccionario-de-datos-etapa3.md), [ROB-01](../1-vista-logica/08-diagrama-de-robustez/diagramas-de-robustez-etapa3.drawio), [DAT-01](../1-vista-logica/10-modelo-de-datos/modelo-de-datos-july.md)) | 18 clases, 53 métodos, 51 controles y 26 tablas. | Cada clase y cada método tiene un componente dueño (sección 5); cada tabla, un esquema de servicio. |
| **De procesos** ([SEC-01](../2-vista-de-procesos/07-diagrama-de-secuencia/diagramas-de-secuencia-etapa3.drawio)) | Las llamadas síncronas, los eventos y los temporizadores. | Contratos OpenAPI y AsyncAPI que fijan esas llamadas y eventos (sección 8). |
| **Física** ([despliegue](../4-vista-fisica/imagenes/despliegue-july.png)) | Los nodos y los entornos. | Los 15 desplegables (14 microservicios y el BFF), sus imágenes y sus charts de Helm (secciones 4 y 8). |

## 2. Capas y reglas entre capas

El software se organiza en tres capas, más lo transversal y los sistemas externos. La capa de Negocio se divide en tres subcapas. El detalle de cada capa está en [SAD-05, sección 2](stack_tecnologico_PJL.md#2-vista-general-por-capas).

![Diagrama de componentes de July por capas](imagenes/componentes-july.png)

*Figura 1. Diagrama de componentes de July por capas (figura 13 de SAD-01). Se dibujó con el stack de SAD-04 y sin el árbol de SAD-07: hay que volver a dibujarla (PV-06, PO-08).*

| Capa | Componentes | Tecnología (SAD-05) |
|---|---|---|
| Presentación | Widget del prospecto, panel de la cooperativa (8 roles). La app móvil existente es un cliente externo. | Widget en React 19; panel en Angular 21 |
| Negocio · N1 Entrada | Universal Gateway, Traffic Manager, API Control Plane | WSO2 API Manager 4.7 |
| Negocio · N2 Aplicación | BFF del panel y los 14 microservicios | ASP.NET Core (.NET 10) en todos, incluido MS-03 |
| Negocio · N3 Comunicación e integración | Eventos, temporizadores, mediación con el core y el CRM, salida al LLM | RabbitMQ 4 con outbox, Quartz.NET, Micro Integrator (con Groovy en el *Script Mediator*), AI Gateway de WSO2 |
| Persistencia | Datos transaccionales, caché y colas cortas, documentos, respaldos | Oracle (un usuario y un esquema por servicio, TDE), Redis 7, almacén S3, RMAN |
| Transversal | Identidad, secretos, observabilidad, entrega | WSO2 Identity Server 7.3, Vault, OpenTelemetry, Jenkins con tuberías en Groovy, Kubernetes, Helm |

Las cinco reglas entre capas L1 a L5 (definidas en SAD-04 y conservadas en SAD-05) son también **reglas de desarrollo**: se comprueban en el código y en la tubería, no solo en el diagrama.

| Regla | Enunciado | Cómo se comprueba en desarrollo |
|---|---|---|
| L1 | La presentación solo habla con el gateway. | El cliente del panel y del widget se genera desde los contratos publicados en el gateway; no hay URL de servicios internos en `src/UIs/`. |
| L2 | Un servicio solo lee y escribe su propio esquema. | Cada servicio tiene un usuario de base sin permisos sobre otros esquemas; las migraciones de un servicio solo tocan su esquema (`ms01` a `ms14`, salvo `ms03`) y viven en su proyecto (PO-04 de SAD-07). |
| L3 | La persistencia no decide. | Revisión de las migraciones: solo hay triggers de integridad y bitácora (DAT-02), nunca reglas de negocio. |
| L4 | Cada sistema externo tiene un único punto de entrada o salida. | Solo `Ms01.Canales`, `Ms04.Prospectos` (por el Micro Integrator), `Ms11.Entrega` (por el Micro Integrator), `Ms13.Notificaciones` y `Ms03.Comprension` (por el AI Gateway) tienen clientes de sistemas externos. |
| L5 | La seguridad se repite en cada capa. | Cada servicio valida de nuevo el JWT interno y el esquema de entrada, aunque el gateway ya lo haya hecho. |

### Capas dentro de cada servicio

Cada microservicio se organiza en **Vertical Slice con las reglas hexagonales** (DV-02, tomado de SAD-07, sección 5): el código se agrupa por clase de CLS-01 y, dentro de ella, por caso de uso (`Features/<Caso>/v1/`); las reglas de la arquitectura hexagonal (puertos y adaptadores) se mantienen como reglas de dependencia entre las carpetas. Las dependencias apuntan siempre hacia el dominio:

```mermaid
flowchart LR
    API["Features/&lt;Caso&gt;/v1<br/>endpoint o suscriptor<br/>(api/ y eventos/)"] --> APP["Features/&lt;Caso&gt;/v1<br/>manejador: un caso de uso<br/>por paso de CU-08"]
    APP --> DOM["Models/ y ValueObjects/<br/>clases de CLS-01<br/>y sus invariantes"]
    APP --> PORT["Contracts/<br/>puertos"]
    INF["Data/, Shared/Data/, Shared/Clients/<br/>Oracle, outbox,<br/>clientes externos"] -. implementa .-> PORT
    INF -. usa .-> DOM
```

| Carpeta del Vertical Slice | Capa hexagonal | Puede depender de | No puede depender de |
|---|---|---|---|
| `<Clase>/Models/`, `ValueObjects/` | dominio | `July.Services.Shared` | Ninguna otra carpeta del servicio, EF Core, ASP.NET Core |
| `<Clase>/Features/<Caso>/v1/` (manejador) | aplicación | `Models/`, `Contracts/` | `Data/`, `Shared/Data/` |
| `<Clase>/Features/<Caso>/v1/` (endpoint o suscriptor) | entrada (api y eventos) | El manejador de su carpeta | `Data/` |
| `<Clase>/Contracts/` | puertos de la aplicación | `Models/` | Implementaciones |
| `<Clase>/Data/`, `Shared/Data/`, `Shared/Clients/` | infraestructura | `Contracts/` (los implementa), `Models/` | Endpoints |

## 3. Stack vigente y propuesta anterior

El equipo adoptó [SAD-05](stack_tecnologico_PJL.md) el 2026-12-01 (decisión D-01 de REV-04; falta la ratificación de la cooperativa) y SAD-04 pasó a `Obsoleto`. La tabla conserva las dos columnas como historia de la decisión; **la columna que vale es la de SAD-05**.

| Elemento de la vista de desarrollo | SAD-04 (obsoleto, solo como historia) | **SAD-05 (vigente)** |
|---|---|---|
| Lenguajes de servidor | TypeScript (NestJS); Python (FastAPI) solo en MS-03 | C# (.NET 10) en todos los servicios, incluido MS-03 con `Microsoft.Extensions.AI` |
| Lenguajes de presentación | TypeScript con React en el panel y en el widget | TypeScript con Angular en el panel y React en el widget |
| Organización del código de servidor | Monorrepositorio con un paquete por servicio | Monorrepositorio con una solución .NET (`July.slnx`) y, por microservicio, un proyecto de servicio y su host `.Api` (`src/Services/Ms06.Solicitud/`) |
| Interior de cada servicio (sección 2) | Carpetas hexagonales | Vertical Slice con las reglas hexagonales (SAD-07, sección 5), comprobadas con NetArchTest |
| Compartido | Paquetes de TypeScript | `src/BuildingBlocks/` (bibliotecas técnicas) y `src/Services/Shared/July.Services.Shared` (enumeraciones de CLS-01, roles, contratos de eventos) |
| Contratos | OpenAPI 3.1 escrito primero; controladores generados | OpenAPI 3.1 generado por ASP.NET Core y revisado como artefacto; AsyncAPI 3 para los eventos |
| Clientes del frontend | Generados desde OpenAPI | `openapi-generator` con plantilla `typescript-angular` en el panel; cliente TypeScript en el widget |
| Base de datos y migraciones | PostgreSQL 16; Prisma o Drizzle (Alembic en MS-03) | Oracle; migraciones de EF Core en cada proyecto, revisadas por el DBA de la cooperativa, o Liquibase si ya lo usa (PO-04 de SAD-07) |
| DDL de partida | DAT-02 tal como está | DAT-02 traducido a Oracle con el mapeo de [SAD-05, sección 6.2](stack_tecnologico_PJL.md#62-impacto-en-dat-02), repartido por esquema según [DAT-01, sección 7.5](../1-vista-logica/10-modelo-de-datos/modelo-de-datos-july.md#75-reparto-por-esquema-de-oracle) (PO-09 de SAD-07) |
| Temporizadores (`vencerPlazo()`) | BullMQ sobre Redis | Quartz.NET en clúster con almacén en Oracle |
| Pruebas | Jest o Pytest, Testcontainers, Pact | xUnit, Testcontainers para .NET (Oracle Database Free), PactNet; Vitest en el panel y el widget |
| Pruebas e2e y evals | Playwright; evals del LLM | Igual |
| Comprobación de las reglas de dependencia (sección 6) | Reglas de fronteras de Nx o dependency-cruiser | NetArchTest o ArchUnitNET en las pruebas, más las referencias entre proyectos |
| Integración y entrega | GitHub Actions | Jenkins con `Jenkinsfile` declarativo y una *shared library* en Groovy |
| Imágenes | Imagen mínima de Node.js o Python firmada con Cosign | Imagen `chiseled` de .NET firmada con Cosign |
| Gateway, identidad, broker, secretos, observabilidad | WSO2, RabbitMQ, Vault, OpenTelemetry | Igual |

## 4. Subsistemas y componentes

El detalle de cada microservicio (capacidades, servicios SA, tablas, eventos y sistemas externos) está en [SAD-03, sección 2](microservicios-july.md#2-tabla-resumen-de-microservicios). Aquí se resume lo que importa para construirlos.

| Componente | Carpeta | Tipo (DDD) | Lenguaje | Desplegable (imagen) | Clases de CLS-01 que posee |
|---|---|---|---|---|---|
| Widget del prospecto | `src/UIs/widget-prospecto` | Presentación | React | Estáticos en el CDN | Borde de `Canal` (lado web) |
| Panel de la cooperativa | `src/UIs/panel-cooperativa` | Presentación | Angular | Estáticos en el CDN | `PanelCooperativa` |
| BFF del panel | `src/Bffs/Panel.Bff` | Plataforma | ASP.NET Core | `bff-panel` | — (une bandejas y enmascara por rol) |
| MS-01 Canales | `src/Services/Ms01.Canales` | Genérico | .NET | `ms01-canales` | `Canal`, `Mensaje` (formato común) |
| MS-02 Conversación | `src/Services/Ms02.Conversacion` | Núcleo | .NET | `ms02-conversacion` | `July` (orquestador), `Conversacion`, `Mensaje`, `PlantillaMensaje` |
| MS-03 Comprensión del lenguaje | `src/Services/Ms03.Comprension` | Soporte | .NET | `ms03-comprension` | — (sin estado) |
| MS-04 Prospectos y consentimiento | `src/Services/Ms04.Prospectos` | Núcleo | .NET | `ms04-prospectos` | `Prospecto`; cliente de `SistemaCore` |
| MS-05 Leads | `src/Services/Ms05.Leads` | Núcleo | .NET | `ms05-leads` | `Lead` (único escritor) |
| MS-06 Solicitud de crédito | `src/Services/Ms06.Solicitud` | Núcleo | .NET | `ms06-solicitud` | `SolicitudCredito` |
| MS-07 Simulación financiera | `src/Services/Ms07.Simulacion` | Núcleo | .NET | `ms07-simulacion` | `Simulacion` |
| MS-08 Catálogo de productos | `src/Services/Ms08.Catalogo` | Soporte | .NET | `ms08-catalogo` | `LineaCredito` |
| MS-09 Precalificación | `src/Services/Ms09.Precalificacion` | Núcleo | .NET | `ms09-precalificacion` | `ReglaNegocio` (PRECALIFICACION) |
| MS-10 Agenda y citas | `src/Services/Ms10.Agenda` | Soporte | .NET | `ms10-agenda` | `Cita` |
| MS-11 Entrega de oportunidades | `src/Services/Ms11.Entrega` | Núcleo | .NET | `ms11-entrega` | `ReglaNegocio` (PRIORIDAD); cliente de `CRMCooperativa` |
| MS-12 Asignación y seguimiento | `src/Services/Ms12.Asignacion` | Núcleo | .NET | `ms12-asignacion` | `Colaborador` (perfil), `AsesorComercial`, `ReglaNegocio` (ENRUTAMIENTO) |
| MS-13 Notificaciones | `src/Services/Ms13.Notificaciones` | Genérico | .NET | `ms13-notificaciones` | — (registro de envíos) |
| MS-14 Auditoría y trazabilidad | `src/Services/Ms14.Auditoria` | Genérico | .NET | `ms14-auditoria` | — (tabla `evento`) |
| Contratos | `src/Contracts` | Compartido | YAML (OpenAPI 3.1, AsyncAPI 3) | — | — |
| Tipos del dominio | `src/Services/Shared/July.Services.Shared` | Compartido | C# (y TypeScript generado para el frontend) | — | Enumeraciones de CLS-01 y la clase abstracta `Configuracion` |
| Bibliotecas técnicas y observabilidad | `src/BuildingBlocks`, `src/Aspire/July.ServiceDefaults` | Compartido | C# | — | — |
| Configuración del gateway | `deployments/wso2` | Plataforma | TOML, YAML | Charts de WSO2 | — |

`Colaborador`: la identidad y el rol los emite WSO2 Identity Server, y su perfil (`colaborador`, con la agencia) lo guarda MS-12 junto con los asesores (decisión D-06 de REV-04, P2 de SAD-03). `Configuracion` es abstracta: cada subclase vive con el servicio que la usa (criterio C5 de SAD-03).

Cada microservicio es un desplegable propio desde la etapa 1 (D5 de SAD-03): tiene su host, su imagen, su chart y su propio esquema y usuario de Oracle. No hay fase de monolito modular. Los servicios solo se hablan por red, con las tres formas de la sección 6; ninguno lee las tablas de otro ni referencia su código. Cómo se organiza esto en el repositorio y cómo se contiene el costo operativo de empezar con 15 desplegables está en [SAD-07, sección 6](../../Complementarios/planes/plan-organizacion-monorepositorio.md#6-un-desplegable-por-microservicio).

## 5. De la vista lógica a la de desarrollo

CLS-01 tiene un único control, `July`. En desarrollo ese control se reparte: **MS-02 hace de `July.atender()`** (el control «Atender mensaje» de ROB-01, que decide el siguiente paso y llama a los demás) y cada uno de los otros 50 controles de ROB-01 se vuelve una llamada al servicio dueño del método. Desde la precalificación, los servicios se coordinan por eventos (decisión D1 de SAD-03).

La tabla asigna cada uno de los **53 métodos** de CLS-01 al componente que lo implementa, en la carpeta `Features/` de ese componente. Cuando el método cambia una entidad que pertenece a otro servicio, el que lo implementa decide y el dueño del dato guarda, por comando o evento (decisiones D2 y D3 de SAD-03).

| Clase (estereotipo) | Método | Componente que lo implementa | Quién guarda el dato | Nota |
|---|---|---|---|---|
| `July` «control» | `atender()` | MS-02 | — | Orquestador de la conversación. |
| | `vencerPlazo()` | MS-02 (RESPUESTA_PROSPECTO), MS-12 (ATENCION_ASESOR), MS-10 (RECORDATORIO) | — | Cada plazo es un trabajo de Quartz.NET del servicio dueño del temporizador. |
| `Canal` «interfaz» | `recibir()`, `verificarAutenticidad()`, `enviar()`, `abrirSesion()` | MS-01 | MS-01 | La firma de WhatsApp se verifica también en el gateway (L5). |
| `SistemaCore` «interfaz» | `validarCedula()`, `consultarSocio()` | MS-04 por el Micro Integrator | MS-04 | Único cliente del core (L4). |
| `CRMCooperativa` «interfaz» | `buscarLead()`, `sincronizarLead()` | MS-11 por el Micro Integrator | MS-11 (bandeja de salida) | Reintentos con la bandeja de salida. |
| `PanelCooperativa` «interfaz» | — | `src/UIs/panel-cooperativa` y BFF del panel | — | Sin métodos en CLS-01; las bandejas las arma el BFF. |
| `Prospecto` «entidad» | `recibir()` | MS-01 | MS-02 (historial) | Es la entrega al prospecto por su canal. |
| | `registrarConsentimiento()` | MS-04 | MS-04 | Evento `ConsentimientoAceptado` o `ConsentimientoRetirado`. |
| `Colaborador` «entidad» | `recibir()` | MS-13 | MS-13 | Aviso en el panel o por correo. |
| | `consultarPublicacion()` | BFF del panel | Servicio dueño de cada `Configuracion` | Lee de MS-02, MS-08, MS-09, MS-11 y MS-12. |
| | `consultarAgenda()` | MS-10 | MS-10 | |
| `Conversacion` «entidad» | `registrarMensaje()`, `etiquetarOrigen()`, `guardarAvance()`, `marcarAbandonada()`, `retomar()`, `traspasar()` | MS-02 | MS-02 | `etiquetarOrigen()` lee la campaña que registra MS-01. |
| | `encolar()` | MS-02 | MS-02 | La cola física de entrada está en Redis, en MS-01. |
| `Lead` «entidad» | `registrar()`, `elegirLinea()`, `actualizarEstado()` | MS-05 | MS-05 | `elegirLinea()` valida contra MS-08. |
| | `priorizar()`, `generarFicha()`, `vincularCRM()` | MS-11 | MS-05 (por comando) | La ficha es una proyección de lectura (D4 de SAD-03). |
| | `asignar()`, `aceptarAsignacion()`, `reactivar()` | MS-12 | MS-05 (por comando) | |
| `SolicitudCredito` «entidad» | `iniciar()`, `campoPendiente()`, `registrarDato()`, `resumir()`, `actualizarEstado()`, `registrarDocumento()` | MS-06 | MS-06 | MS-03 extrae los valores del texto libre. |
| | `precalificar()`, `explicarResultado()`, `derivarARevision()` | MS-09 | MS-06 (por el evento `PrecalificacionEmitida`) | Código determinista, sin LLM (DA-05). |
| `Simulacion` «entidad» | `calcular()`, `generarTablaAmortizacion()`, `sugerirAlternativa()` | MS-07 | MS-07 | Copia la tasa y la versión de la línea vigente. |
| | `elegir()` | MS-06 | MS-06 (`simulacionElegida`) | SAD-03 asigna el evento `EscenarioElegido` a MS-06. |
| `Cita` «entidad» | `reservar()`, `reprogramar()`, `actualizarEstado()`, `programarRecordatorio()` | MS-10 | MS-10 | |
| `LineaCredito` «entidad» | `buscar()`, `validarCondiciones()`, `requisitosPara()` | MS-08 | MS-08 | MS-03 usa sus palabras clave. |
| `PlantillaMensaje` «entidad» | `componer()`, `buscarRespuesta()` | MS-02 | MS-02 | |
| `Mensaje`, `AsesorComercial`, `Configuracion`, `ReglaNegocio` | — | — | MS-02, MS-12, `July.Services.Shared`, MS-09/MS-11/MS-12 | Clases sin métodos en CLS-01. |

Resumen por componente: MS-02 implementa 11 métodos, MS-01 5, MS-04 3, MS-05 3, MS-06 7, MS-07 3, MS-08 3, MS-09 3, MS-10 6, MS-11 5, MS-12 4, MS-13 1 y el BFF 1. Suman 55 porque `vencerPlazo()` se cuenta en MS-02, MS-10 y MS-12; sin repetirlo son los 53 de CLS-01. MS-03 y MS-14 no implementan métodos de CLS-01: MS-03 es un servicio técnico que llama MS-02 para clasificar la intención y extraer valores, y MS-14 solo consume eventos.

## 6. Dependencias entre componentes

Hay tres formas de dependencia. Todas pasan por un contrato publicado en `src/Contracts`; ningún servicio importa código de otro.

| Forma | Cuándo se usa | Contrato |
|---|---|---|
| **Llamada síncrona** (HTTP interno) | El que llama necesita la respuesta para seguir la conversación. | OpenAPI 3.1 |
| **Comando** (mensaje dirigido) | El que decide no es el dueño del dato (por ejemplo, MS-12 asigna y MS-05 guarda). | AsyncAPI 3 |
| **Evento** (publicación) | Algo ya pasó y a otros les interesa (por ejemplo, `PrecalificacionEmitida`). | AsyncAPI 3 |

```mermaid
flowchart LR
    subgraph SYNC["Llamadas síncronas desde el orquestador"]
        MS02["MS-02<br/>Conversación"] --> MS03["MS-03"] & MS04["MS-04"] & MS05["MS-05"] & MS06["MS-06"] & MS07["MS-07"] & MS09["MS-09"] & MS10["MS-10"]
        MS07 & MS03 & MS05 -. lee .-> MS08["MS-08<br/>Catálogo"]
    end
    MS01["MS-01<br/>Canales"] -- MensajeRecibido --> MS02
    MS02 -- respuesta --> MS01
    MS09 -- PrecalificacionEmitida --> MS06 & MS05
    MS05 -- LeadPrecalificado --> MS11["MS-11<br/>Entrega"]
    MS11 -- LeadSincronizado --> MS12["MS-12<br/>Asignación"]
    MS11 & MS12 -- comandos --> MS05
    MS10 & MS12 -- avisos --> MS13["MS-13<br/>Notificaciones"]
    MS02 & MS05 & MS06 & MS09 & MS11 & MS12 -. eventos .-> MS14["MS-14<br/>Auditoría"]
```

*Continuas: llamadas o comandos. Etiquetadas: eventos del broker. Punteadas: lecturas o suscripciones. Basado en [SAD-03, sección 4](microservicios-july.md#4-vista-por-flujo-de-valor).*

Reglas de dependencia (propuesta, verificables en la tubería):

| # | Regla | Motivo |
|---|---|---|
| R-D1 | Las llamadas síncronas forman un árbol con raíz en MS-02: ningún otro servicio llama de forma síncrona a MS-02, y no hay ciclos síncronos. | Evita bloqueos y cascadas de fallas en la conversación. |
| R-D2 | Solo MS-02 coordina llamadas síncronas a varios servicios en un mismo paso; los demás solo hacen consultas de lectura a otro servicio (por ejemplo, al catálogo de MS-08) o emiten comandos y eventos. | El orquestador es único (D1 de SAD-03). |
| R-D3 | Ningún servicio importa otro servicio; lo compartido vive en `src/BuildingBlocks` y `src/Services/Shared`. | Cada servicio se construye y se despliega solo; un cambio no obliga a recompilar otro. |
| R-D4 | `July.Services.Shared` solo contiene tipos, enumeraciones, roles y contratos de eventos de CLS-01, sin lógica de un servicio. | Evita un «monolito compartido» disfrazado de paquete. |
| R-D5 | Un evento lo publica un solo servicio, el dueño de la entidad que cambió, mediante el outbox de su esquema. | Un solo escritor por entidad (criterio C3 de SAD-03). |

Las reglas R-D1, R-D3 y R-D4 se comprueban con un análisis de dependencias del monorrepositorio (NetArchTest en `tests/`, más las referencias entre proyectos) en cada solicitud de cambio, como en la etapa «Pruebas de dependencias» del `Jenkinsfile`.

## 7. Estructura del repositorio

Monorrepositorio (DV-01): los contratos y los tipos del dominio se comparten, y cada componente se construye, prueba y despliega por separado. El árbol completo, la finalidad de cada carpeta y las etapas en que recibe su contenido están en [SAD-07, secciones 2 y 3](../../Complementarios/planes/plan-organizacion-monorepositorio.md#2-árbol-propuesto); aquí va solo lo que importa para la vista de desarrollo:

```text
Arquitectura-Software/                ← monorrepositorio de July
├── src/
│   ├── UIs/                          panel-cooperativa (Angular) y widget-prospecto (React)
│   ├── Bffs/Panel.Bff/               BFF del panel
│   ├── Services/                     Ms01.Canales … Ms14.Auditoria y Shared/July.Services.Shared
│   ├── BuildingBlocks/               bibliotecas técnicas compartidas
│   ├── Contracts/                    openapi/ y asyncapi/
│   └── Aspire/                       July.AppHost y July.ServiceDefaults (entorno local)
├── tests/                            Services/<MsNN>, Contrato (PactNet), E2E (Playwright), Evals
├── deployments/                      configs (oracle/init, rabbitmq), docker-compose, helm, terraform, wso2
├── scripts/  _httpclients/
├── Documentacion/
└── Jenkinsfile  Makefile  July.slnx  Directory.Packages.props
```

Dentro de cada servicio el código sigue el Vertical Slice de la sección 2, para que cada paso de CU-08 tenga un lugar fijo:

```text
src/Services/Ms06.Solicitud/
├── July.Services.Solicitud/
│   ├── SolicitudCredito/             una carpeta por clase de CLS-01 que posee el servicio
│   │   ├── Models/  ValueObjects/    dominio
│   │   ├── Features/<Caso>/v1/       un caso de uso por paso de CU-08 (manejador y endpoint o suscriptor)
│   │   ├── Contracts/                puertos
│   │   └── Data/                     repositorio Oracle
│   └── Shared/                       Data (DbContext del esquema ms06, outbox), Clients, Extensions
├── July.Services.Solicitud.Api/      host ASP.NET Core: solo compone
└── Dockerfile
```

### Convenciones de código

| Elemento | Convención | Ejemplo |
|---|---|---|
| Carpeta de servicio | `MsNN.Nombre` (SAD-07); la imagen y el chart, `msNN-nombre` | `Ms06.Solicitud` · `ms06-solicitud` |
| Clase de dominio | El nombre de CLS-01, sin cambios | `SolicitudCredito` |
| Método de dominio | El nombre de CLS-01 con sus mismos parámetros; en C# solo cambia la inicial a mayúscula, por la convención del lenguaje | `registrarDato(campo, valor)` · `RegistrarDato(campo, valor)` |
| Caso de uso de aplicación | Verbo del paso + sustantivo, con el número de paso de CU-08 en su comentario | `RegistrarDatoSolicitud` (F2: 12) |
| Evento | Sustantivo + participio, en PascalCase y en español | `PrecalificacionEmitida` |
| Esquema de base | El número del servicio | `ms06` |
| Tabla | El nombre de DAT-01, sin cambios | `solicitud_credito` |

Mantener los nombres de CLS-01 y DAT-01 en el código es lo que permite seguir un paso desde la especificación hasta la prueba (sección 10).

## 8. Artefactos, contratos y versionado

Cada componente entrega los mismos artefactos:

| Artefacto | Herramienta | Regla |
|---|---|---|
| Contrato de API | OpenAPI 3.1 en `src/Contracts/openapi` | Lo genera ASP.NET Core y se revisa como artefacto (SAD-05). El gateway lo importa y el panel y la app móvil generan su cliente desde él. |
| Contrato de eventos | AsyncAPI 3 en `src/Contracts/asyncapi` | Cada evento lleva su versión y el identificador de correlación (`traceparent`). |
| Migraciones | EF Core o Liquibase (PO-04 de SAD-07) | La primera migración de cada esquema sale de DAT-02 traducido a Oracle y repartido según DAT-01, sección 7.5; solo se avanza, nunca se edita una migración publicada. |
| Imagen de contenedor | Docker, imagen `chiseled` de .NET firmada con Cosign | Una por microservicio y una para el BFF. |
| Chart de Helm | `deployments/helm` | Uno por microservicio sobre un chart de biblioteca común, con los valores por entorno. |
| Pruebas | xUnit, Testcontainers (Oracle Database Free), PactNet; Vitest en las UIs | Unitarias, de integración y de contrato en el mismo cambio que el código. |

### Versionado

- **Contratos:** versionado semántico. Un cambio que rompe la compatibilidad (quitar un campo, cambiar un tipo) sube la versión mayor y obliga a publicar la API nueva en el gateway junto a la anterior hasta que la app móvil y el panel migren.
- **Servicios:** cada imagen se etiqueta con la versión del servicio y el commit.
- **Configuración del negocio** (`LineaCredito`, `PlantillaMensaje`, `ReglaNegocio`): no es código. Se publica por versiones en la base, con una sola versión vigente, y cada resultado guarda la versión que lo produjo (DAT-01).
- **Configuración de WSO2:** `deployments/wso2/` se versiona en Git y se publica con apictl desde la tubería, nunca a mano.

## 9. Construcción, integración y entrega

El detalle de la infraestructura y de la observabilidad está en [SAD-05, sección 9](stack_tecnologico_PJL.md#9-infraestructura-observabilidad-y-entrega). Las etapas son las del `Jenkinsfile` (SAD-07, sección 8), con la *shared library* en Groovy; la tubería solo construye y prueba lo que cambió en el monorrepositorio:

```mermaid
flowchart LR
    PR["Solicitud de cambio"] --> LINT["Formato, tipos<br/>y reglas R-D1 a R-D5"]
    LINT --> UNIT["Pruebas unitarias<br/>y de integración"]
    UNIT --> CONT["Pruebas de contrato<br/>(PactNet)"]
    CONT --> SAST["Semgrep · SonarQube<br/>Trivy (dependencias)"]
    SAST --> IMG["Imagen firmada<br/>(Cosign) y chart"]
    IMG --> DEV["Despliegue en<br/>desarrollo"]
    DEV --> E2E["Pruebas e2e de CU-08<br/>evals del LLM · ZAP"]
    E2E --> PRU["Pruebas"]
    PRU -- aprobación humana --> PROD["Producción"]
```

| Entorno | Para qué | Quién lo usa |
|---|---|---|
| desarrollo | Integración continua y pruebas de extremo a extremo | Equipo |
| pruebas | Validación con la cooperativa; la app móvil existente apunta aquí durante la integración | Equipo y cooperativa |
| produccion | Operación | Cooperativa |

Cada entorno tiene su propio gateway WSO2, su base y sus secretos en Vault. El paso a producción exige aprobación humana.

## 10. Pruebas y trazabilidad hasta el código

La cadena de trazabilidad de la documentación llega hasta el código y las pruebas:

```mermaid
flowchart LR
    CAP["Capacidad de nivel 3<br/>(CAP-03)"] --> CU["Paso de CU-08"]
    CU --> MET["Método de CLS-01"]
    MET --> SVC["Componente dueño<br/>(sección 5)"]
    SVC --> UC["Caso de uso en<br/>Features/&lt;Caso&gt;/v1"]
    UC --> TU["Prueba unitaria"]
    CU --> E2E["Prueba e2e<br/>del flujo"]
```

| Nivel de prueba | Qué cubre | Dónde | Relación con la documentación |
|---|---|---|---|
| Unitaria | Un caso de uso de aplicación y las invariantes de su entidad | `tests/Services/<MsNN>/…UnitTests` | Un caso por paso de CU-08 que recibe el servicio. |
| Integración | Repositorio, outbox y clientes externos simulados | `tests/Services/<MsNN>/…IntegrationTests` con Testcontainers | Las tablas y restricciones de DAT-02. |
| Contrato | Que el que llama y el llamado cumplan el mismo contrato | `tests/Contrato` (PactNet) | Las flechas de la sección 6. |
| Extremo a extremo | Un flujo de CU-08 completo como conversación esperada, con su principal y sus alternativos, contra un core y un CRM simulados | `tests/E2E` (Playwright) | Los 286 pasos; el prototipo PRO-01 ya los recorre todos en sus pruebas. |
| Evals del LLM | Clasificación de la intención, extracción de valores y resistencia a prompt injection | `tests/Evals` | CU 1.2.2 y los hallazgos de SAD-02. |

Las pruebas de extremo a extremo reutilizan el formato de [PRO-01](../../Complementarios/prototipo/README.md): cada paso de CU-08 lleva su número, de modo que una prueba fallida señala el paso y, con la sección 5, el componente responsable.

## 11. Reparto del trabajo

Kruchten usa la vista de desarrollo para asignar el trabajo. La propuesta reparte los componentes por rol del equipo (portada del repositorio); cada componente tiene un responsable y los compartidos tienen dos.

| Rol | Responsable de | Apoya en |
|---|---|---|
| Arquitectura de software | `src/Contracts`, reglas R-D1 a R-D5, MS-02 (orquestador), decisiones y su registro | Revisión de toda solicitud de cambio que toque contratos |
| Backend | MS-01, MS-03 a MS-13, BFF del panel, `July.Services.Shared`, `src/BuildingBlocks` | Pruebas de contrato y e2e |
| Base de datos | Migraciones por esquema y `deployments/configs/oracle`, MS-14 (bitácora encadenada), respaldos | Carpetas `Data/` de cada servicio |
| Frontend | `src/UIs/panel-cooperativa`, `src/UIs/widget-prospecto`, cliente generado desde los contratos | BFF del panel |
| UI/UX | Sistema de diseño, textos de `PlantillaMensaje`, pruebas con usuarios | `src/UIs/` |
| Seguridad | `deployments/wso2/`, políticas de WSO2, Vault, etapas de seguridad del `Jenkinsfile`, `tests/Evals` | MS-01 (autenticidad), MS-04 (identidad y consentimiento) |

Con SAD-05 entra un actor más: el **equipo de TI de la cooperativa**, que mantendrá July después de la entrega. Su DBA revisa las migraciones de Oracle y administra TDE, RMAN y los usuarios por servicio; su equipo de Jenkins mantiene la *shared library* en Groovy. Conviene que participe desde la etapa 0 de la sección 12 y que cada componente tenga una contraparte de la cooperativa antes del paso a producción.

## 12. Orden de construcción

El orden sigue los flujos de valor (REV-01, sección 5). Cada microservicio se despliega por separado desde la etapa en que se construye (D5 de SAD-03):

| Etapa | Qué se construye | Desplegables | Condición para empezar |
|---|---|---|---|
| 0 · Base | Etapas 0-A (organización), 0-B (configuración) y 0-C (base común de código) de SAD-07; gateway e Identity Server en desarrollo; DDL de DAT-02 por esquema (PO-09) | — | Aprobación de este documento |
| 1 · Flujo 1 | MS-01, MS-02, MS-03, MS-04, MS-05 y el widget | 5 | Etapa 0. Mide la meta de responder en menos de 2 minutos. |
| 2 · Flujo 2 | MS-06, MS-07, MS-08, MS-09 y MS-10 (citas) | 5 | Reglas de precalificación acordadas con el Comité de crédito |
| 3 · Flujo 3 | MS-11, MS-12, MS-13, BFF y panel | 4 | Contrato del CRM y reglas de prioridad y enrutamiento (P-02 de SAD-01) |
| 4 · Transversal | MS-14 y el embudo | 1 | Puede ir en paralelo desde la etapa 1 |

## 13. Decisiones y pendientes

Esta vista aplica las decisiones ya tomadas en SAD-01, SAD-03, SAD-05, SAD-07 y REV-04 y agrega las suyas:

| # | Decisión o pendiente | Detalle | Origen |
|---|---|---|---|
| DA-01, DA-03 | Un servicio dueño por capacidad y un solo escritor por entidad. | Sección 5: cada método tiene un componente que lo implementa y un dueño del dato. | SAD-01, SAD-03 |
| DA-02 | MS-02 orquesta; desde la precalificación, coreografía por eventos. | Sección 6: árbol de llamadas síncronas con raíz en MS-02. | SAD-01, SAD-03 (D1) |
| DA-06 | Microservicios desde el inicio: 14 servicios y el BFF como desplegables propios, con un esquema por servicio. | Secciones 4 y 12. | SAD-01, SAD-03 (D5, v1.2), SAD-07 (DO-04) |
| DV-01 | **Monorrepositorio** con `src/`, `tests/` y `deployments/` (árbol de SAD-07). Sustituye la versión 1.1 (`apps/`, `services/`, `packages/`). | Contratos y tipos compartidos sin acoplar servicios. | SAD-01 (sección 7.3), SAD-07 (DO-02) |
| DV-02 | **Vertical Slice con las reglas hexagonales en cada servicio.** Las capas hexagonales de la versión 1.1 se conservan como reglas de dependencia entre las carpetas del slice (sección 2). | Cada paso de CU-08 tiene un lugar fijo en `Features/<Caso>/v1`. | Esta vista, SAD-07 (DO-03) |
| DV-03 | **Los nombres de CLS-01 y DAT-01 no se traducen ni se cambian en el código.** | Trazabilidad paso → método → código → prueba. | Esta vista |
| DV-04 | **Reglas de dependencia R-D1 a R-D5 verificadas en la tubería.** | Que cada servicio pueda cambiar y desplegarse sin arrastrar a otro. | Esta vista |
| DV-05 | **Stack vigente: SAD-05.** SAD-04 queda como historia en la sección 3. | Decisión D-01 de REV-04 (2026-12-01); falta la ratificación de la cooperativa. | REV-04 |
| PV-01 | ~~Aprobar el stack~~ **Cerrado (REV-04, D-01):** SAD-05. Siguen abiertas la herramienta de migraciones (PO-04 de SAD-07) y la ratificación de la cooperativa. | | SAD-05 |
| PV-02 | ~~DAT-01 es una base única~~ **Cerrado:** el reparto por esquema y las 24 claves foráneas que pasan a ser referencias están en DAT-01 v1.2, sección 7.5. Queda el DDL de Oracle (PO-09 de SAD-07). | | SAD-03 (P1) |
| PV-03 | ~~`Colaborador` no tiene servicio dueño~~ **Cerrado (REV-04, D-06):** MS-12 guarda el perfil; la identidad, Identity Server. | | SAD-03 (P2) |
| PV-04 | CAP-03 no modela los microservicios (sí, desde REV-04, el Proveedor de LLM). | Añadir los 14 microservicios al modelo Archi y regenerar CAP-05. | SAD-03 (P3) |
| PV-05 | `Simulacion.elegir()` y `vencerPlazo()` quedan repartidos entre servicios. | Confirmar con el equipo de backend la asignación de la sección 5 o ajustar CLS-01. | Esta vista |
| PV-06 | La figura de componentes usa el stack de SAD-04 y no muestra el árbol de SAD-07 ni las reglas R-D1 a R-D5. | Volver a dibujarla con fuente editable (PO-08 de SAD-07). | Esta vista |
