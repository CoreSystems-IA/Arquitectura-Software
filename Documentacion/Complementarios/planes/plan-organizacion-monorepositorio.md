# Plan de organización del monorrepositorio de July

| Campo | Valor |
|---|---|
| **ID** | SAD-07 |
| **Versión** | 1.4 |
| **Fecha** | 2026-12-09 |
| **Estado** | Borrador (etapa 0-A de organización aplicada; la parte .NET de 0-B y 0-C se borró al volver a SAD-04; lo independiente del lenguaje de 0-B queda en pausa) |
| **Deriva de** | REF-04 (manual de arquitectura de food-delivery-microservices), SAD-06 (vista de desarrollo, secciones 4, 7, 8, 9 y 12), SAD-04 (stack vigente, decisión D-07 de REV-04), SAD-03 (los 14 microservicios) |
| **Alimenta a** | SAD-06 (secciones 4, 7 y 12, decisiones DV-01, DV-02 y DA-06), SAD-03 (decisión D5), SAD-01 (DA-06), `CLAUDE.md` y `README.md` de la raíz, etapa 0 de construcción |
| **Cambios en 1.4** | El stack vuelve a SAD-04 (decisión D-07 de REV-04): de la cooperativa solo quedan React y WSO2. Se mantienen el árbol y el Vertical Slice; cambian los archivos de la raíz (sección 4), las herramientas, las pruebas (sección 7) y la tubería, que pasa de Jenkins a GitHub Actions (sección 8). Sale `src/Aspire/` (cierra PO-02) y, con ella, PO-05 y PO-06. Se borra la primera versión .NET de 0-B y 0-C (sección 10.1). PO-09 pasa a repartir DAT-02 por esquema de PostgreSQL. |
| **Cambios en 1.3** | Cierra PO-01 (stack SAD-05, decisión D-01 de REV-04) y PO-03 (SAD-06 v1.2 ya usa este árbol, DV-01 y DV-02). PO-09 avanza: el reparto por esquema está en DAT-01 v1.2, sección 7.5; falta el DDL de Oracle. |
| **Cambios en 1.2** | El documento pasa de `Arquitectura/3-vista-de-desarrollo/` a `Complementarios/planes/` (todos los planes van ahí) y conserva su ID. La etapa 0 se divide en 0-A (organización), 0-B (configuración) y 0-C (base común de código), y la organización va primero (DO-06). Se aplica 0-A: el árbol de la sección 2 queda completo, con un `README.md` por carpeta y las 14 carpetas de microservicios. La primera versión de 0-B y 0-C, escrita antes, queda en pausa. Nueva sección 10.1 con el avance; nuevo pendiente PO-09 (traducción de DAT-02 por esquema). |
| **Cambios en 1.1** | July arranca directamente con microservicios: cada uno de los 14 tiene su host, su imagen y su chart desde la etapa 1. Se retiran los 6 desplegables agrupados y la carpeta `src/Hosts/` (secciones 1, 2, 3, 5, 6, 8, 10 y 11). |

> **Para qué sirve.** Propone cómo convertir este repositorio en el **monorrepositorio de July** tomando como modelo la organización de food-delivery-microservices ([REF-04](../referencias/Bibliografia/manual-arquitectura-food-delivery-microservices.md)): raíz con el contrato de compilación y de herramientas, `src/` con servicios en Vertical Slice, `tests/` aparte, `deployments/` con la infraestructura. Adapta ese modelo, que es .NET, a lo que July tiene decidido: 14 microservicios (SAD-03) con el stack de SAD-04 (NestJS, FastAPI en MS-03, React, PostgreSQL, gateway WSO2 y GitHub Actions).
>
> **Microservicios desde el inicio.** A diferencia de SAD-03 (D5) y SAD-06 (DA-06), July **no** empieza como monolito modular con 6 desplegables: cada microservicio se construye, se prueba y se despliega por separado desde la etapa 1, como en el manual (sección 6).
>
> **Stack.** El plan sigue [SAD-04](../../Arquitectura/3-vista-de-desarrollo/stack-tecnologico-july.md). Entre el 2026-12-01 y el 2026-12-09 siguió SAD-05 (.NET 10); al volver a SAD-04 (decisión D-07 de REV-04) la forma del árbol se mantuvo y cambiaron los archivos de la raíz (sección 4), como este plan ya preveía.
>
> **Lo que no es:** no repite los criterios de partición (SAD-03) ni las capas y reglas de dependencia (SAD-06); los ubica en carpetas. No mueve nada de `Documentacion/`. Todo lo que aquí se nombra es **propuesta** hasta que se apruebe.

## Contenido

1. [Qué se toma del manual y qué no](#1-qué-se-toma-del-manual-y-qué-no)
2. [Árbol propuesto](#2-árbol-propuesto)
3. [Finalidad de cada carpeta](#3-finalidad-de-cada-carpeta)
4. [Archivos de la raíz y contrato de herramientas](#4-archivos-de-la-raíz-y-contrato-de-herramientas)
5. [Interior de un servicio: Vertical Slice con las reglas hexagonales](#5-interior-de-un-servicio-vertical-slice-con-las-reglas-hexagonales)
6. [Un desplegable por microservicio](#6-un-desplegable-por-microservicio)
7. [Pruebas](#7-pruebas)
8. [Integración continua con GitHub Actions](#8-integración-continua-con-github-actions)
9. [Lecciones del manual convertidas en reglas](#9-lecciones-del-manual-convertidas-en-reglas)
10. [Plan de migración por etapas](#10-plan-de-migración-por-etapas)
11. [Decisiones y pendientes](#11-decisiones-y-pendientes)

## 1. Qué se toma del manual y qué no

El manual es un monorrepositorio .NET; July se construye con el stack de [SAD-04](../../Arquitectura/3-vista-de-desarrollo/stack-tecnologico-july.md) (NestJS, FastAPI en MS-03, React, PostgreSQL y GitHub Actions). Se toma la **forma** del manual, no sus herramientas de .NET.

| Elemento de food-delivery-microservices | En July | Motivo |
|---|---|---|
| Monorrepositorio .NET 10 con `.slnx`, `global.json`, `Directory.Build.props` y `Directory.Packages.props` | **Se sustituye** por un `package.json` raíz con espacios de trabajo de npm, `package-lock.json`, `tsconfig.base.json` y `.nvmrc` | Mismo papel (versiones y reglas en un solo lugar) con el lenguaje de SAD-04. MS-03 lleva su `pyproject.toml`. |
| `src/Services/<Name>/` con `FoodDelivery.Services.X` + `FoodDelivery.Services.X.Api` | **Se adopta la carpeta**: cada microservicio es un paquete NestJS con su `main.ts` desde el inicio (MS-03, una aplicación FastAPI) | July arranca con microservicios, sin monolito modular (sección 6). |
| Vertical Slice: `<Modulo>/Features/<CasoDeUso>/v1/` | **Se adopta** con las reglas de dependencia hexagonales de SAD-06 | Cada paso de CU-08 tiene una carpeta fija (sección 5). |
| `src/Services/Shared/` con contratos de eventos, permisos, roles y constantes | **Se adopta** como paquete `@july/shared` | Equivale a `packages/dominio` y a los contratos de eventos de SAD-06. |
| `src/Aspire/` (AppHost y ServiceDefaults) | **No se adopta** | Es exclusivo de .NET. En local, Docker Compose levanta la infraestructura y cada servicio arranca con `npm run dev`; la telemetría común va en `src/BuildingBlocks/`. |
| `src/Bffs/` | **Se adopta con un solo BFF** (`Panel.Bff`, en NestJS) | El widget habla con el gateway y la app móvil existente es un cliente externo (SAD-04). |
| `src/UIs/` | **Se adopta**: panel y widget en React 19 con Vite | SAD-04, sección 3. |
| `src/ApiGateway/` con YARP | **No se adopta** | El gateway es WSO2 API Manager (requisito fijo). Su configuración va en `deployments/wso2/`. |
| `src/BuildingBlocks/` como **submódulo** Git (Squirrel) | **Se adopta como carpeta normal**, sin submódulo | El manual muestra que un clon sin `--recurse-submodules` deja la solución sin compilar. |
| Mensajería Wolverine | **No se adopta** | SAD-04 fija RabbitMQ con *outbox* en PostgreSQL; la abstracción vive en `src/BuildingBlocks/`. |
| PostgreSQL (escritura) + MongoDB (lectura) | **Se adopta solo PostgreSQL** | Un esquema por servicio (SAD-04, DAT-01 §7.5); las proyecciones de lectura (D4 de SAD-03) son vistas o tablas del mismo esquema. |
| `tests/` separado de `src/`, con Unit, Integration, EndToEnd, Dependency y Load por servicio | **Se adopta** y se añaden Contrato, E2E de CU-08 y Evals | SAD-06, sección 10. |
| `deployments/` con `configs/`, `docker-compose/` y `k8s/` (manifiestos planos **y** Kustomize) | **Se adopta** con una sola vía para Kubernetes: Helm | Dos formas de desplegar lo mismo es duplicación; SAD-04 elige Helm. |
| `.config/dotnet-tools.json` | **Se sustituye** por las `devDependencies` del `package.json` raíz, solo con herramientas que se usan | El manual encontró 6 de 12 herramientas sin uso (sección 9). |
| `.husky/` | **Se adopta con los hooks activos** (Husky de npm) | En el manual las invocaciones estaban comentadas. |
| `.github/workflows/` | **Se adopta** | SAD-04: GitHub Actions. |
| `docs/eventcatalog/` | **No se adopta por ahora** | La documentación vive en `Documentacion/`; los eventos se describen en AsyncAPI (`src/Contracts/`). |
| `Makefile` y `mise.toml` | **Se adopta solo el `Makefile`** | Un único punto de entrada para los comandos; menos herramientas que instalar. |

## 2. Árbol propuesto

`Documentacion/`, `Assets/`, `README.md`, `CLAUDE.md` y `.gitignore` ya existen y no cambian de lugar. Lo demás es nuevo.

```text
Arquitectura-Software/                         ← monorrepositorio de July
├── .github/
│   └── workflows/                             tuberías de GitHub Actions (sección 8)
├── .husky/                                    hooks de Git activos: pre-commit, pre-push, commit-msg
├── .vscode/                                   extensiones recomendadas y settings (sin rutas locales)
├── Assets/                                    imágenes de la portada (ya existe)
├── Documentacion/                             documentación de arquitectura (ya existe, sin cambios)
├── _httpclients/                              archivos .http por servicio para probar a mano
├── deployments/
│   ├── configs/                               grafana, loki, tempo, prometheus, otel-collector, rabbitmq
│   ├── docker-compose/                        infraestructura sola y servicios; .env.sample
│   ├── helm/                                  chart de biblioteca común, un chart por microservicio, valores por entorno
│   ├── terraform/                             red, clúster, bases y almacenamiento
│   └── wso2/                                  apis/ para apictl y deployment.toml del gateway
├── scripts/                                   revisión de secretos y de commits, pruebas, lint de Dockerfiles
├── src/
│   ├── Bffs/
│   │   └── Panel.Bff/                         BFF del panel (NestJS + WebSocket)
│   ├── BuildingBlocks/                        paquetes técnicos compartidos (sin submódulo)
│   ├── Contracts/
│   │   ├── openapi/                           un openapi.yaml por servicio, revisado como artefacto
│   │   └── asyncapi/                          eventos y comandos (AsyncAPI 3)
│   ├── Services/                              un desplegable por microservicio (sección 6)
│   │   ├── Ms01.Canales/                      paquete NestJS (src/, package.json, Dockerfile)
│   │   ├── Ms02.Conversacion/
│   │   ├── Ms03.Comprension/                  aplicación FastAPI (app/, pyproject.toml, Dockerfile)
│   │   ├── …                                  un directorio por microservicio, con su README.md desde la etapa 0-A
│   │   ├── Ms14.Auditoria/
│   │   └── Shared/                            @july/shared: contratos de eventos, enumeraciones de CLS-01, roles
│   └── UIs/
│       ├── panel-cooperativa/                 React 19 + Vite
│       └── widget-prospecto/                  React 19 + Vite (modo biblioteca)
├── tests/
│   ├── BuildingBlocks/
│   ├── Services/<MsNN.Nombre>/                unit, integration, e2e, dependencias, shared
│   ├── Contrato/                              Pact
│   ├── E2E/                                   Playwright: los flujos de CU-08
│   ├── Evals/                                 intención, extracción y prompt injection (MS-03)
│   └── Shared/                                fixtures de PostgreSQL, RabbitMQ y Redis; fábricas
├── .dependency-cruiser.cjs
├── .dockerignore
├── .editorconfig
├── .gitattributes
├── .gitignore                                 (ya existe; se amplía)
├── .gitleaks.toml
├── .nvmrc
├── .prettierrc
├── CLAUDE.md                                  (ya existe; se actualiza, sección 10)
├── eslint.config.mjs
├── Makefile
├── package.json                               espacios de trabajo de npm de todo el monorrepositorio
├── package-lock.json
├── README.md                                  (ya existe; se añade «Cómo arrancar»)
└── tsconfig.base.json
```

## 3. Finalidad de cada carpeta

| Ruta | Finalidad | Equivalente en el manual | Responsable (SAD-06, sección 11) |
|---|---|---|---|
| `Documentacion/` | Artefactos de arquitectura y material de apoyo. No cambia. | `docs/` | Todos |
| `src/Bffs/Panel.Bff/` | BFF en NestJS: une las bandejas de varios servicios, enmascara según el rol y mantiene el canal WebSocket. Es lo único que el panel ve detrás del gateway. | `src/Bffs/Spa.Bff/` | Backend |
| `src/BuildingBlocks/` | Paquetes `core` (comandos, consultas, resultados y errores), `persistence` (cliente Prisma por esquema y *outbox*), `messaging` (publicador del *outbox* en RabbitMQ y consumidor idempotente), `security` (validación del JWT interno, regla L5, y cifrado por columna con llave en Vault) y `observability` (OpenTelemetry con `traceparent`, salud y registros sin datos personales). Sin lógica de negocio. | `src/BuildingBlocks/` (Squirrel) y `ServiceDefaults` | Arquitectura y Backend |
| `src/Contracts/` | Contratos OpenAPI 3.1 y AsyncAPI 3. El gateway los importa y el panel y el widget generan sus clientes desde ellos (regla L1). | — (en el manual, los contratos de eventos están en `Services/Shared`) | Arquitectura |
| `src/Services/MsNN.Nombre/` | Un microservicio de SAD-03: paquete NestJS en Vertical Slice (sección 5) con su `main.ts`, `Dockerfile` y `Dockerfile.dev`; MS-03 es una aplicación FastAPI. Es un desplegable por sí solo (sección 6). | `src/Services/<Name>/` | Backend; MS-02 Arquitectura; MS-14 Base de datos |
| `src/Services/Shared/` | Paquete `@july/shared`: contratos de eventos en TypeScript (un módulo por servicio publicador), enumeraciones de CLS-01, la clase abstracta `Configuracion`, los 8 roles del panel y los nombres de recursos. Solo tipos (regla R-D4). | `src/Services/Shared/` | Backend |
| `src/UIs/panel-cooperativa/` | Panel de la cooperativa (`PanelCooperativa` de CLS-01) en React 19 con Vite. Cliente generado con `openapi-generator` (`typescript-fetch`). | `src/UIs/BlazorWebApp/` | Frontend y UI/UX |
| `src/UIs/widget-prospecto/` | Chat incrustable en React 19 con Shadow DOM. | `src/UIs/Spa/react-food-delivery/` | Frontend y UI/UX |
| `tests/` | Pruebas separadas del código de runtime (sección 7). | `tests/` | Cada responsable de su componente |
| `deployments/configs/` | Archivos que montan Compose y Helm: observabilidad y `rabbitmq/`. Los esquemas y usuarios de PostgreSQL los crean las migraciones de cada servicio (PO-04). | `deployments/configs/` | Seguridad y Base de datos |
| `deployments/docker-compose/` | `docker-compose.infrastructure.yaml` (PostgreSQL 16, RabbitMQ, Redis, Vault, WSO2 API Manager, Identity Server y Micro Integrator) y `docker-compose.services.yaml`. Plantillas `.env.sample`, nunca `.env` reales. | `deployments/docker-compose/` | Seguridad |
| `deployments/helm/` | Un chart de biblioteca (`july-servicio`) con la plantilla común (Deployment, Service, HPA, sondas, NetworkPolicy, secretos de Vault) y un chart por microservicio que solo declara sus valores, con `values-desarrollo.yaml`, `values-pruebas.yaml` y `values-produccion.yaml` (SAD-06, sección 9). | `deployments/k8s/kustomize/` | Seguridad y Backend |
| `deployments/terraform/` | Red, clúster, bases y almacenamiento. | — | Seguridad |
| `deployments/wso2/` | `apis/` para `apictl` y `deployment.toml` versionado; se publica desde la tubería, nunca a mano (SAD-06, sección 8). Sustituye a `gateway/` de SAD-06. | `src/ApiGateway/` | Seguridad |
| `scripts/` | `verificar-secretos.sh`, `verificar-mensaje-commit.sh` y, más adelante, `run-tests.sh` y `lint-dockerfiles.sh`. | `scripts/` | Arquitectura |
| `_httpclients/` | Un `.http` por servicio con los pasos de CU-08 que expone; variables en `http-client.env.json`, el `.private` en `.gitignore`. | `_httpclients/` | Backend |

## 4. Archivos de la raíz y contrato de herramientas

| Archivo | Contenido propuesto | Lección del manual que aplica |
|---|---|---|
| `.nvmrc` | Versión LTS de Node.js fijada. | L-08: el `README.md` toma la versión de aquí. |
| `package.json` | Espacios de trabajo de npm (`src/UIs/*`, `src/Bffs/*`, `src/Services/*` salvo MS-03, `src/BuildingBlocks/*`) y, como `devDependencies`, solo las herramientas de la tabla siguiente. | L-03: ninguna herramienta sin uso. |
| `package-lock.json` | Versiones exactas de todo el árbol de npm. | Un solo lugar de versiones. |
| `tsconfig.base.json` | `strict`, rutas de los paquetes `@july/*` y destino común. | — |
| `eslint.config.mjs`, `.prettierrc`, `.editorconfig` | Estilo y análisis de TypeScript; Ruff en el `pyproject.toml` de MS-03. | L-05: el mismo formateador en local y en CI. |
| `.dependency-cruiser.cjs` | Reglas de la sección 5 y R-D1 a R-D5 de SAD-06. | Equivale a las `DependencyTests` del manual. |
| `.gitleaks.toml` | Reglas de secretos, más patrones de cédula ecuatoriana y teléfono para que no lleguen datos personales de prueba. | — |
| `Makefile` | `prepare` (`npm ci`, hooks de Husky), `check` (formato, ESLint, dependency-cruiser y trazabilidad), `test`, `infra-up`. | Un solo punto de entrada. |
| `.github/workflows/` | Flujos de la sección 8. | — |

### Herramientas del `package.json` raíz

Solo entran herramientas con un uso en el repositorio, con la versión fijada en la etapa 0-B:

| Herramienta | Comando | Dónde se usa |
|---|---|---|
| `prettier` y `eslint` | `npx prettier --check`, `npx eslint` | `make check`, hook pre-commit y la tubería (la misma comprobación en los tres) |
| `husky` | `husky` | `make prepare`; hooks pre-commit, pre-push y commit-msg |
| `dependency-cruiser` | `npx depcruise` | `make check` y la tubería |
| `prisma` | `npx prisma migrate` | Migraciones de cada servicio (pendiente PO-04) |
| `@openapitools/openapi-generator-cli` | `npx openapi-generator-cli` | Clientes del panel y del widget |

## 5. Interior de un servicio: Vertical Slice con las reglas hexagonales

El manual organiza cada servicio por caso de uso (`Features/<CasoDeUso>/v1/`); SAD-06 (DV-02) lo organiza en capas hexagonales (`dominio/`, `aplicacion/`, `infraestructura/`, `api/`, `eventos/`). Las dos formas son compatibles: el Vertical Slice decide **dónde** está el código (junto al caso de uso) y las reglas hexagonales deciden **de qué** puede depender. Se propone el corte vertical del manual, conservando las reglas de dependencia de SAD-06.

```text
src/Services/Ms06.Solicitud/
├── src/
│   ├── SolicitudCredito/                      una carpeta por clase de CLS-01 que posee el servicio
│   │   ├── Models/                            SolicitudCredito y sus invariantes          (dominio/)
│   │   ├── ValueObjects/                      montos, plazos, factores                    (dominio/)
│   │   ├── Features/                          un caso de uso por paso de CU-08           (aplicacion/ + api/)
│   │   │   ├── RegistrarDatoSolicitud/v1/     comando, validador, manejador y endpoint
│   │   │   ├── ResumirSolicitud/v1/
│   │   │   └── GuardarResultadoPrecalificacion/v1/   suscriptor de PrecalificacionEmitida (eventos/)
│   │   ├── Contracts/                         puertos: repositorio, cliente de MS-08       (aplicacion/)
│   │   ├── Data/                              repositorio sobre PostgreSQL con Prisma   (infraestructura/)
│   │   ├── Dtos/v1/                           contratos de la API del servicio
│   │   └── Exceptions/                        Application/ y Domain/
│   ├── Shared/
│   │   ├── Data/                              esquema Prisma de ms06, outbox, migraciones
│   │   ├── Clients/                           clientes HTTP hacia otros servicios (solo puertos de lectura)
│   │   └── Extensions/                        SolicitudModule (módulo de NestJS)
│   └── main.ts                                arranque de NestJS: solo compone
├── README.md                                  qué capacidades y pasos de CU-08 cubre
├── package.json
├── Dockerfile                                 imagen mínima de Node.js firmada con Cosign
└── Dockerfile.dev
```

`main.ts` solo compone: registra la observabilidad de `src/BuildingBlocks/` y `SolicitudModule`. Toda la lógica vive en los módulos, para que las pruebas los usen sin levantar el servidor. MS-03 sigue la misma forma en FastAPI (`app/`, `main.py`).

| Carpeta del Vertical Slice | Capa hexagonal de SAD-06 | Puede depender de | No puede depender de |
|---|---|---|---|
| `<Clase>/Models/`, `ValueObjects/` | `dominio/` | `@july/shared` | Ninguna otra carpeta del servicio, Prisma, NestJS |
| `<Clase>/Features/<Caso>/v1/` (manejador) | `aplicacion/` | `Models/`, `Contracts/` | `Data/`, `Shared/Data/` |
| `<Clase>/Features/<Caso>/v1/` (endpoint o suscriptor) | `api/` y `eventos/` | El manejador de su carpeta | `Data/` |
| `<Clase>/Contracts/` | Puertos de `aplicacion/` | `Models/` | Implementaciones |
| `<Clase>/Data/`, `Shared/Data/`, `Shared/Clients/` | `infraestructura/` | `Contracts/` (los implementa), `Models/` | Endpoints |

Estas reglas, más R-D1 a R-D5 de SAD-06, se comprueban con dependency-cruiser (`.dependency-cruiser.cjs`), como las `DependencyTests` del manual.

**Nombres.** Se mantienen las convenciones de SAD-06 (sección 7): las clases, los métodos y las tablas conservan los nombres de CLS-01 y DAT-01 (TypeScript usa la misma convención: `registrarDato(campo, valor)`); el caso de uso lleva el nombre de SAD-06 (`RegistrarDatoSolicitud`) y el número del paso de CU-08 en su comentario; el esquema de PostgreSQL es el número del servicio (`ms06`). Las carpetas técnicas de primer nivel (`src`, `tests`, `deployments`, `Features`, `Models`) quedan en inglés, como en el manual; lo que viene del dominio queda en español.

## 6. Un desplegable por microservicio

July no pasa por un monolito modular: desde la etapa 1 cada microservicio de SAD-03 es un desplegable propio, con su `main.ts`, su imagen, su chart, su usuario de PostgreSQL y su escalado, como en el manual (`FoodDelivery.Services.X.Api`). Esto deja sin efecto la decisión D5 de SAD-03 y DA-06 de SAD-01 (6 desplegables en la fase 1) y la etapa 5 «Separación» de SAD-06 (pendiente PO-07).

| Desplegable | Runtime | Imagen | Esquema de PostgreSQL | Sistemas externos (regla L4) |
|---|---|---|---|---|
| MS-01 Canales | NestJS | `ms01-canales` | `ms01` | WhatsApp Business API, widget |
| MS-02 Conversación | NestJS | `ms02-conversacion` | `ms02` | — |
| MS-03 Comprensión del lenguaje | FastAPI | `ms03-comprension` | — (sin estado) | Proveedor de LLM por el AI Gateway |
| MS-04 Prospectos y consentimiento | NestJS | `ms04-prospectos` | `ms04` | Sistema core por el Micro Integrator |
| MS-05 Leads | NestJS | `ms05-leads` | `ms05` | — |
| MS-06 Solicitud de crédito | NestJS | `ms06-solicitud` | `ms06` | — |
| MS-07 Simulación financiera | NestJS | `ms07-simulacion` | `ms07` | — |
| MS-08 Catálogo de productos | NestJS | `ms08-catalogo` | `ms08` | — |
| MS-09 Precalificación | NestJS | `ms09-precalificacion` | `ms09` | — |
| MS-10 Agenda y citas | NestJS | `ms10-agenda` | `ms10` | — |
| MS-11 Entrega de oportunidades | NestJS | `ms11-entrega` | `ms11` | CRM por el Micro Integrator |
| MS-12 Asignación y seguimiento | NestJS | `ms12-asignacion` | `ms12` | — |
| MS-13 Notificaciones | NestJS | `ms13-notificaciones` | `ms13` | Servicio de notificaciones |
| MS-14 Auditoría y trazabilidad | NestJS | `ms14-auditoria` | `ms14` | — |
| BFF del panel | NestJS | `bff-panel` | — | — |

Son 15 imágenes (14 de Node.js y la de MS-03 en Python), más el panel y el widget como estáticos. Los servicios se comunican solo por red, con las tres formas de SAD-06 (sección 6): llamada HTTP descrita en `src/Contracts/openapi/`, y comando o evento por RabbitMQ descrito en `src/Contracts/asyncapi/`. No hay adaptadores en proceso ni importaciones entre paquetes de servicios distintos.

### Qué cuesta y cómo se contiene

Empezar con microservicios multiplica desde el primer día lo que hay que construir, desplegar y observar. El plan lo contiene así:

| Costo | Cómo se contiene |
|---|---|
| 15 hosts con el mismo arranque (telemetría, salud, JWT interno, resiliencia) | `src/BuildingBlocks/`: cada `main.ts` queda en unas pocas líneas. |
| 15 charts de Helm | Un chart de biblioteca común; cada servicio solo declara sus valores. |
| Tiempo de la tubería | GitHub Actions construye y prueba solo los servicios cuyo directorio cambió (sección 8). |
| Fallas en cadena entre servicios | Resiliencia HTTP con tiempo límite y reintentos en `src/BuildingBlocks/`; árbol de llamadas con raíz en MS-02 (R-D1); coreografía por eventos desde la precalificación (D1 de SAD-03). |
| Consistencia entre servicios | *Outbox* en la misma transacción de PostgreSQL y consumidores idempotentes (paquete `messaging` de `src/BuildingBlocks/`). |
| Contratos que se rompen sin aviso | Pruebas de contrato con Pact en cada cambio (sección 7) y versionado semántico de los contratos (SAD-06, sección 8). |
| Entorno local pesado | Docker Compose levanta la infraestructura con un comando; cada persona arranca con `npm run dev` solo los servicios de su flujo. |
| Más recursos en el clúster | Réplicas mínimas por servicio en `desarrollo` y `pruebas`; escalado horizontal solo en `produccion`, empezando por MS-01, MS-02 y MS-03. |

## 7. Pruebas

| Carpeta | Qué contiene | Equivalente en el manual |
|---|---|---|
| `tests/BuildingBlocks/` | Unitarias de los paquetes comunes; integración del outbox con PostgreSQL y RabbitMQ | `tests/BuildingBlocks/` |
| `tests/Services/<MsNN>/unit` | Un caso por paso de CU-08 que recibe el servicio, e invariantes de sus entidades (Jest; Pytest en MS-03) | `*UnitTests` |
| `tests/Services/<MsNN>/integration` | Repositorio, migraciones y outbox con Testcontainers (PostgreSQL 16) | `*IntegrationTests` |
| `tests/Services/<MsNN>/e2e` | La API del servicio levantada con Supertest (HTTPX en MS-03) | `*EndToEndTests` |
| `tests/Services/<MsNN>/dependencias` | Reglas de la sección 5 y R-D1 a R-D5 con dependency-cruiser | `*DependencyTests` |
| `tests/Services/<MsNN>/shared` | Fakes y constructores de datos del servicio | `*TestShared` |
| `tests/Contrato/` | Pact entre consumidor y proveedor, una prueba por flecha de SAD-06, sección 6 | — |
| `tests/E2E/` | Playwright: los tres flujos de CU-08 con su principal y sus alternativos, con el número de paso en cada aserción (formato de PRO-01) | — |
| `tests/Evals/` | Intención, extracción de valores y prompt injection (SAD-02) | — |
| `tests/Shared/` | Fixtures de PostgreSQL, RabbitMQ y Redis; autenticación simulada de los 8 roles | `tests/Shared/Tests.Shared/` |

Las pruebas de carga (`load/`) solo se crean para MS-01 y MS-02, que reciben el tráfico de entrada. Todo servicio implementado tiene su carpeta de pruebas desde el primer cambio (en el manual, Orders no la tiene).

## 8. Integración continua con GitHub Actions

Los flujos de `.github/workflows/` siguen las etapas de SAD-06, sección 9 (SAD-04, sección 8):

1. `npm ci` en la raíz; en MS-03, instalación desde su `pyproject.toml`.
2. **Las mismas comprobaciones que en local** (`make check`): Prettier, ESLint, Ruff, dependency-cruiser y `verificar-trazabilidad.py`. (El manual corre en CI una herramienta de formato distinta de la que se usa en local.)
3. Pruebas unitarias, de integración y de contrato (Jest, Pytest, Pact) y Vitest en las UIs.
4. SonarQube, Semgrep, Trivy y Gitleaks.
5. Versión desde la etiqueta de Git; imágenes solo de los microservicios cuyo directorio cambió, firmadas con Cosign; charts de Helm.
6. Despliegue en `desarrollo`, publicación de APIs con `apictl`, E2E de CU-08, evals y OWASP ZAP.
7. Paso a `pruebas` y, con aprobación humana (entorno protegido de GitHub), a `produccion`.

La lista de imágenes que construye la tubería sale de las carpetas `src/Services/Ms*` y `src/Bffs/` que tienen `Dockerfile`: no se puede añadir un microservicio sin que entre en la tubería, ni dejar en la tubería uno que no existe (en el manual, CI solo publica 5 de los 16 servicios).

## 9. Lecciones del manual convertidas en reglas

| # | Hallazgo en food-delivery-microservices (REF-04) | Regla para July |
|---|---|---|
| L-01 | `src/BuildingBlocks` es un submódulo: un clon normal no compila. | Sin submódulos. Lo compartido vive en el repositorio. |
| L-02 | Once servicios son esqueletos (`Class1.cs` y un `Program.cs` vacío). | La carpeta de un servicio existe desde la etapa 0-A solo con su `README.md`; sus proyectos se crean cuando empieza su etapa (sección 10), con su prueba y su contrato. No hay proyectos esqueleto. |
| L-03 | El manifiesto `.config` tiene 6 herramientas sin uso. | Cada herramienta del `package.json` raíz tiene un comando en `Makefile`, en un hook o en la tubería; si no, sale. |
| L-04 | Los hooks de Husky existen, pero su invocación está comentada; el README cita un `commit-msg` que no existe. | Los hooks quedan activos y los tres (pre-commit, pre-push, commit-msg) existen desde la etapa 0-B. |
| L-05 | Formato con csharpier en local y `dotnet format style` en CI. | Una sola comprobación de formato (Prettier y Ruff), la misma en local, en el hook y en GitHub Actions. |
| L-06 | Dos sistemas de versionado (`GitVersion.MsBuild` y nbgv). | Un solo sistema: la etiqueta de Git, que lee la tubería. |
| L-07 | Manifiestos de Kubernetes planos y Kustomize a la vez. | Solo Helm. |
| L-08 | El workspace de VS Code apunta a una ruta local (`d:/OpenSource/…`) y el README dice .NET 9 con .NET 10 en el código. | Sin rutas absolutas en archivos versionados; el `README.md` toma las versiones de `.nvmrc` y `package.json`. |
| L-09 | Un typo en un nombre de archivo (`.env.cutomers.sample`) y en una carpeta (`GettingUerByEmail`). | Los nombres de carpetas de `Features/` se toman de SAD-06 y CLS-01, no se escriben de memoria. |
| L-10 | Orders no tiene carpeta de pruebas y el README promete event sourcing que el código no tiene. | Un servicio no entra a `main` sin pruebas; el `README.md` de cada servicio describe lo que hay y, mientras no tenga código, lo dice. |

## 10. Plan de migración por etapas

Las etapas siguen el orden de construcción de SAD-06 (sección 12), sin su etapa 5 «Separación»: no hace falta, porque cada servicio ya nace desplegable por separado. La etapa 0 se divide en tres y **la organización va primero** (DO-06): se fija el árbol del repositorio, con lo que va en cada carpeta, antes de escribir configuración o código.

| Paso | Qué se hace | Resultado verificable |
|---|---|---|
| **0-A** | **Organización** | |
| **0-A.1** | Actualizar `CLAUDE.md`: fuera de `Documentacion/` pasan a estar permitidas las carpetas de código de la sección 2. Registrar SAD-07 en `Documentacion/README.md`. | La regla del proyecto ya no contradice el árbol. |
| **0-A.2** | Crear el árbol de la sección 2 con un `README.md` en cada carpeta: qué va ahí, quién responde y en qué etapa recibe su contenido. Las 14 carpetas de microservicios existen desde ya, solo con su `README.md` (ficha de SAD-03, esquema, imagen y etapa). | Cada carpeta de la sección 2 tiene su `README.md` y sus enlaces a SAD-03, SAD-06 y SAD-07 funcionan. |
| **0-A.3** | Añadir a `README.md` de la raíz cómo está organizado el código, con enlaces a las carpetas. | La portada lleva a cada carpeta de `src/`, `tests/` y `deployments/`. |
| **0-B** | **Configuración** | |
| **0-B.1** | Crear los archivos de la raíz (sección 4); ampliar `.gitignore` (node_modules, dist, `__pycache__`, `.env`, `*.private.env.json`). | `make prepare` termina sin errores. |
| **0-B.2** | Crear `.husky/` con los tres hooks activos y `.gitleaks.toml`. | Un commit con un secreto de prueba es rechazado. |
| **0-B.3** | Crear `deployments/docker-compose/docker-compose.infrastructure.yaml`. Repartir DAT-02 en un esquema de PostgreSQL por servicio (PO-09). Crear el chart de biblioteca `deployments/helm/july-servicio`. | `make infra-up` levanta PostgreSQL, RabbitMQ, Redis y Vault; `helm lint` pasa. |
| **0-B.4** | Crear los flujos de `.github/workflows/` con las etapas 1 a 4 de la sección 8. | La tubería pasa en una solicitud de cambio. |
| **0-B.5** | Añadir a `README.md` de la raíz la sección «Cómo arrancar» con los comandos del `Makefile`. | Una persona nueva arranca el entorno solo con el README. |
| **0-C** | **Base común de código** | |
| **0-C.1** | Crear `src/BuildingBlocks/`, `src/Services/Shared/` y `src/Contracts/` (vacío salvo el esquema común de errores). | `npm run build` compila todos los espacios de trabajo. |
| **0-C.2** | Crear `tests/Shared/` y la configuración común de Jest. | `npm test` corre (sin pruebas de servicio aún). |
| **1** | Flujo 1: `Ms01` a `Ms05`, cada uno con su `main.ts`, imagen y chart; `widget-prospecto`; sus pruebas y sus contratos. | E2E del flujo 1 de CU-08 con 5 servicios desplegados por separado. |
| **2** | Flujo 2: `Ms06` a `Ms10`, cada uno desplegable. | E2E del flujo 2. |
| **3** | Flujo 3: `Ms11` a `Ms13`, `Panel.Bff` y `panel-cooperativa`. | E2E del flujo 3. |
| **4** | Transversal: `Ms14` (puede ir en paralelo desde la etapa 1). | Bitácora encadenada verificada en integración. |

`Documentacion/Complementarios/prototipo/` (PRO-01) no se mueve: es un prototipo documental, y sus pruebas sirven de guion para `tests/E2E/`.

### 10.1 Avance de la etapa 0

La organización (0-A) se completó el 2026-11-26. Antes de decidir que la organización iba primero se había escrito una primera versión de 0-B y 0-C en .NET 10, que quedó en pausa. **El 2026-12-09, al volver al stack de SAD-04 (decisión D-07 de REV-04), se borró todo lo que dependía de .NET, Oracle o Jenkins**: la solución `July.slnx`, `global.json`, `Directory.*.props`, `nuget.config`, `version.json`, `.config/dotnet-tools.json`, `.csharpierrc.yaml`, el `Jenkinsfile`, los hooks de Husky.Net, `src/Aspire/`, el código de `src/BuildingBlocks/`, `src/Services/Shared/` y `tests/`, y el script de usuarios de Oracle. Lo que no depende del lenguaje se conservó, adaptado a PostgreSQL, y sigue **en pausa** hasta que empiece su etapa.

| Paso | Estado | Qué quedó | Comprobación |
|---|---|---|---|
| **0-A.1** | Hecho | `CLAUDE.md` permite las carpetas de código de la sección 2 y añade las reglas de código. | — |
| **0-A.2** | Hecho | El árbol de la sección 2 con un `README.md` por carpeta: `src/` (Bffs y `Panel.Bff`, BuildingBlocks, Contracts, Services con las 14 carpetas `MsNN.Nombre` y `Shared`, UIs con `panel-cooperativa` y `widget-prospecto`), `tests/` (BuildingBlocks, Services, Contrato, E2E, Evals, Shared), `deployments/` (configs, docker-compose, helm, terraform, wso2), `scripts/`, `_httpclients/` y `.husky/`. `src/Aspire/` salió el 2026-12-09. | Enlaces relativos de los `README.md` revisados. |
| **0-A.3** | Hecho | Sección «Cómo está organizado el código» en el `README.md` de la raíz. | — |
| **0-B.1** | En pausa; parcial | `Makefile` reducido a los objetivos que no dependen del lenguaje (`check` con la trazabilidad, `infra-up`, `infra-wso2`, `infra-down`, `helm-lint`), `.editorconfig`, `.prettierrc`, `.gitattributes`, `.dockerignore`, `.vscode/` y `.gitignore`. Faltan `package.json`, `tsconfig.base.json`, `.nvmrc`, ESLint y dependency-cruiser. | `make check` corre `verificar-trazabilidad.py`. |
| **0-B.2** | En pausa; parcial | `.gitleaks.toml` (reglas por omisión más cédula, celular ecuatoriano y llaves de cifrado) y los scripts `verificar-secretos.sh` y `verificar-mensaje-commit.sh`. Faltan los hooks de Husky (npm). | — |
| **0-B.3** | En pausa; parcial | `deployments/configs/rabbitmq/` (exchange `july.eventos` y cola de fallidos), `docker-compose.infrastructure.yaml` (PostgreSQL 16, RabbitMQ, Redis y Vault; WSO2 en el perfil `wso2`) y el chart de biblioteca `deployments/helm/july-servicio`. **Falta repartir DAT-02 por esquema** (PO-09). | `make infra-up` no se ha ejecutado con PostgreSQL. |
| **0-B.4** | Pendiente | Flujos de GitHub Actions. | — |
| **0-B.5** | Pendiente | Sección «Cómo arrancar» de la portada. | — |
| **0-C.1** | Pendiente | `src/BuildingBlocks/`, `src/Services/Shared/` y `src/Contracts/` (este último ya tiene el esquema común de errores y el sobre común de eventos, que no dependen del lenguaje). | — |
| **0-C.2** | Pendiente | `tests/Shared/` y la configuración común de Jest. | — |

**Decisiones tomadas en la versión adelantada de 0-B** que se conservan (se revisan al retomar esa etapa):

- **Carpetas con `README.md` desde 0-A.** Las carpetas que aún no tienen código existen solo con su `README.md`; el `Makefile` no depende de su contenido.
- **WSO2 en un perfil aparte** de Docker Compose (`make infra-wso2`): sus tres productos pesan más que el resto de la infraestructura junta y solo hacen falta para probar el gateway.
- **Un solo exchange `july.eventos` de tipo topic**, con la clave `msNN.nombre-del-evento`; cada consumidor tiene su cola `servicio.clave` y los mensajes que fallan van a `july.fallidos`.

## 11. Decisiones y pendientes

| # | Decisión o pendiente | Detalle | Origen |
|---|---|---|---|
| DO-01 | **Este repositorio pasa a ser el monorrepositorio de July.** | El código convive con `Documentacion/`, como en el manual `docs/` convive con `src/`. Así la trazabilidad paso → método → código → prueba (SAD-06, sección 10) queda en un solo repositorio. | Esta propuesta |
| DO-02 | **Árbol de la raíz según el manual** (`src/`, `tests/`, `deployments/`, `scripts/`) en lugar de `apps/`, `services/`, `packages/`, `db/`, `gateway/` e `infra/` de SAD-06. | Es la forma del manual de referencia; la correspondencia está en la sección 3. | REF-04 |
| DO-03 | **Vertical Slice con las reglas hexagonales** dentro de cada servicio. | Sección 5. Modifica DV-02 de SAD-06 sin perder sus reglas de dependencia. | REF-04, SAD-06 |
| DO-04 | **Microservicios desde el inicio, sin monolito modular.** | Sección 6. Cada uno de los 14 microservicios y el BFF es un desplegable propio desde la etapa 1; se comunican solo por red. Reemplaza los 6 desplegables de la fase 1. | Decisión del equipo (2026-11-26) |
| DO-05 | **Sin submódulos, sin esqueletos y sin herramientas sin uso.** | Sección 9. | REF-04 |
| DO-06 | **La organización va antes que la configuración y el código.** | La etapa 0 empieza por el árbol de carpetas con su `README.md` (0-A); la configuración (0-B) y la base común de código (0-C) vienen después (sección 10). | Decisión del equipo (2026-11-26) |
| PO-01 | ~~Aprobar el stack (PV-01 de SAD-06).~~ **Cerrado (REV-04, D-07, 2026-12-09):** SAD-04, que reemplaza a SAD-05 (D-01). | De la cooperativa solo quedan React y WSO2. | SAD-06 |
| PO-02 | ~~Aceptar .NET Aspire para el entorno local.~~ **Cerrado (2026-12-09):** no se adopta; con SAD-04 el entorno local es Docker Compose y `npm run dev` por servicio. | | Esta propuesta |
| PO-03 | ~~Actualizar SAD-06: sección 7 (árbol), DV-01 y DV-02.~~ **Hecho (2026-12-01):** SAD-06 v1.2. | SAD-06 y SAD-07 describen el mismo árbol. | Esta propuesta |
| PO-04 | Migraciones con Prisma Migrate o con Drizzle Kit. | Van en `src/Shared/Data/migrations/` de cada servicio y crean su esquema y su usuario. SAD-04 deja las dos opciones abiertas. | SAD-04, SAD-06 (PV-01) |
| PO-05 | ~~Dónde vive la *shared library* de Jenkins.~~ **Cerrado (2026-12-09):** sin Jenkins; los flujos viven en `.github/workflows/`. | | SAD-05 |
| PO-06 | Registro interno de npm de la cooperativa. | Si existe, se añade a `.npmrc`; NuGet ya no aplica. | Equipo de TI de la cooperativa |
| PO-07 | ~~Llevar DO-04 a los documentos que fijaban el monolito modular.~~ **Hecho (2026-11-26).** | SAD-03 v1.2 (D5), SAD-04 v2.1 y SAD-05 v1.1 (K4), SAD-06 v1.1 (secciones 4, 8 y 12, DA-06), SAD-01 v0.4 (DA-06 y secciones 7, 8 y 10), INF-01, INF-02 y la portada `README.md`. | Esta propuesta |
| PO-09 | Repartir DAT-02 en un esquema de PostgreSQL por servicio. **Avance (2026-12-01):** el reparto tabla → esquema → microservicio y las 24 claves foráneas que pasan a ser referencias están en DAT-01, sección 7.5; falta escribir y probar el DDL por esquema (etapa 0-B o 1). DAT-02 ya está en PostgreSQL 16, así que no hay traducción de tipos. | DAT-02 es un solo esquema `july` de PostgreSQL con llaves foráneas entre tablas que en SAD-03 pertenecen a servicios distintos. Hay que repartir sus tablas por servicio (tabla de SAD-03), reemplazar las llaves foráneas entre esquemas por identificadores y eventos, y decidir dónde van las migraciones (PO-04). Bloquea la etapa 1. | Etapa 0 (paso 0-B.3) |
| PO-08 | Redibujar las figuras de despliegue y de componentes. | `4-vista-fisica/imagenes/despliegue-july.png` (figura 14 de SAD-01) aún agrupa los servicios en 6 desplegables y no hay fuente editable en el repositorio; `3-vista-de-desarrollo/imagenes/componentes-july.png` también debe revisarse (PV-06 de SAD-06). | Esta propuesta |
