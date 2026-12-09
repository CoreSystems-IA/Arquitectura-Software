# Guía de carpetas y archivos del monorrepositorio de July

| Campo | Valor |
|---|---|
| **ID** | REA-01 |
| **Versión** | 1.1 |
| **Fecha** | 2026-12-09 |
| **Estado** | Borrador |
| **Deriva de** | SAD-07 (plan de organización del monorrepositorio), SAD-03 (microservicios), SAD-06 (vista de desarrollo), SAD-04 (stack vigente, decisión D-07 de REV-04), CLS-01 (diccionario de datos) |
| **Relacionado con** | REA-02 (registro de cambios), `README.md` de cada carpeta |

> **Para qué sirve.** Explica, carpeta por carpeta y archivo por archivo, qué hay fuera de `Documentacion/`: **qué hace** cada cosa, **por qué existe** y **qué función cumple en July**, el asistente conversacional que atiende a los prospectos de crédito de la Cooperativa Padre Julián Lorente por WhatsApp y por el widget web.
>
> **Estado del código.** El monorrepositorio va por la **etapa 0-A (organización)** de [SAD-07](../planes/plan-organizacion-monorepositorio.md#10-plan-de-migración-por-etapas). Las carpetas marcadas *(solo organización)* tienen únicamente su `README.md`. La primera versión de la configuración (etapa 0-B) y del código común (etapa 0-C) estaba en .NET; el 2026-12-09, al volver al stack de SAD-04 (decisión D-07 de REV-04), se borró todo lo que dependía de .NET, Oracle o Jenkins. Lo que queda de 0-B no depende del lenguaje y está **en pausa** hasta que se retome esa etapa. Ningún microservicio tiene código todavía.

## Contenido

1. [Cómo se conectan las piezas en July](#1-cómo-se-conectan-las-piezas-en-july)
2. [Raíz del repositorio](#2-raíz-del-repositorio)
3. [Herramientas y hooks: `.husky/`, `.vscode/`, `scripts/`](#3-herramientas-y-hooks-husky-vscode-scripts)
4. [`src/`: el código de July](#4-src-el-código-de-july)
5. [`tests/`: las pruebas](#5-tests-las-pruebas)
6. [`deployments/`: la infraestructura](#6-deployments-la-infraestructura)
7. [`_httpclients/`](#7-_httpclients)
8. [Los `README.md` de cada carpeta](#8-los-readmemd-de-cada-carpeta)

## 1. Cómo se conectan las piezas en July

Un mensaje del prospecto recorre el monorrepositorio así:

1. Llega por WhatsApp o por el widget (`src/UIs/widget-prospecto/`) y entra por el gateway WSO2 (`deployments/wso2/`).
2. Lo recibe **MS-01 Canales** (`src/Services/Ms01.Canales/`) y lo pasa a **MS-02 Conversación**, el orquestador.
3. MS-02 pide a **MS-03** que entienda el texto y llama a los demás servicios según el paso de CU-08: prospecto (MS-04), lead (MS-05), solicitud (MS-06), simulación (MS-07), catálogo (MS-08), precalificación (MS-09) y cita (MS-10).
4. Desde la precalificación, los servicios se avisan por **eventos en RabbitMQ**: MS-11 entrega la oportunidad al CRM, MS-12 asigna el asesor, MS-13 envía los avisos y MS-14 guarda la bitácora.
5. Los colaboradores de la cooperativa ven y gestionan todo en el panel (`src/UIs/panel-cooperativa/`), a través del BFF (`src/Bffs/Panel.Bff/`).

Lo común a todos los servicios (errores, eventos, base de datos, mensajería, seguridad, telemetría) vive una sola vez en `src/BuildingBlocks/`, `src/Services/Shared/` (cuando se escriban en la etapa 0-C). Lo que fija cómo se compila, se prueba y se despliega vive en la raíz, en `tests/` y en `deployments/`.

## 2. Raíz del repositorio

| Carpeta o archivo | Qué hace | Por qué existe | Función en July |
|---|---|---|---|
| `Documentacion/` | Guarda toda la documentación de arquitectura (vistas 4+1) y el material de apoyo. | Es la fuente de la que sale el código: casos de uso, clases, datos, microservicios. | Define qué hace July paso a paso (CU-08) y con qué datos; el código conserva sus nombres. |
| `Assets/` | Imágenes de la portada. | La portada las enlaza. | Ninguna en ejecución. |
| `README.md` | Portada del repositorio: equipo, reto, avance y organización del monorrepositorio. | Es lo primero que ve quien abre el repositorio. | Explica qué es July y dónde está cada parte. |
| `CLAUDE.md` | Reglas del proyecto para el asistente de código: dónde va cada documento y cada carpeta de código. | Mantiene el orden del repositorio entre sesiones de trabajo. | Ninguna en ejecución; protege la trazabilidad. |
| `.gitignore` | Lista lo que Git no versiona: `node_modules/`, cachés de Python, `.env` y secretos locales. | Evita subir binarios y claves. | Impide que credenciales de prueba de WhatsApp, PostgreSQL o Vault lleguen al repositorio. |
| `.gitattributes` | Fija finales de línea LF y marca como binarios los `.png`, `.docx` y `.pdf`. | Que Windows y Linux no generen diferencias falsas. | Ninguna en ejecución. |
| `.editorconfig` | Estilo común de los archivos (codificación, finales de línea, sangría por tipo). | Un solo estilo para todo el equipo y todos los editores. | Código de los 14 servicios con la misma forma. |
| `.prettierrc` | Formato de TypeScript, HTML y estilos. | Lección L-05: el mismo formato en local, en el hook y en GitHub Actions. | BFF, servicios NestJS, panel y widget con el mismo estilo. |
| `.dockerignore` | Lo que no entra al construir una imagen (documentación, pruebas, `node_modules/`, `.env`). | Imágenes pequeñas y sin secretos. | Las 15 imágenes de los servicios solo llevan su código. |
| `.gitleaks.toml` | Reglas de Gitleaks: secretos comunes más cédula ecuatoriana, celular ecuatoriano y llaves de cifrado. | Ningún dato personal de un prospecto ni ninguna llave debe llegar al repositorio. | Protege los datos que July pide al prospecto (cédula, teléfono). |
| `Makefile` | Punto de entrada único. Hoy solo tiene los objetivos que no dependen del lenguaje: `check` y `trazabilidad`, `infra-up`, `infra-wso2`, `infra-down` y `helm-lint`. | Que nadie tenga que recordar comandos largos. | Levanta el entorno local de July y corre sus comprobaciones. |

## 3. Herramientas y hooks: `.husky/`, `.vscode/`, `scripts/`

| Archivo | Qué hace | Por qué existe | Función en July |
|---|---|---|---|
| `.husky/README.md` | Explica que los hooks se crean con Husky (npm) al retomar 0-B; los de Husky.Net se borraron. | Lección L-04: hooks activos de verdad. | — |
| `.vscode/extensions.json` | Extensiones recomendadas de VS Code (ESLint, Python, Prettier, REST Client, YAML, Kubernetes). | Entorno igual para todo el equipo, sin rutas locales (lección L-08). | — |
| `.vscode/settings.json` | Formato al guardar con Prettier y finales LF. | Que el editor aplique el mismo formato que el hook. | — |
| `scripts/verificar-secretos.sh` | Corre Gitleaks sobre lo preparado para el commit. | Lo usará el hook pre-commit. | Evita que una cédula o un teléfono de prueba se versionen. |
| `scripts/verificar-mensaje-commit.sh` | Exige primera línea de 10 a 72 caracteres, sin punto final, y línea en blanco antes del cuerpo. | Lo usará el hook commit-msg. | — |

## 4. `src/`: el código de July

### 4.1 `src/Services/`: los 14 microservicios *(solo organización)*

Cada carpeta es un microservicio de [SAD-03](../../Arquitectura/3-vista-de-desarrollo/microservicios-july.md) y un desplegable propio: su paquete NestJS (FastAPI en MS-03), su imagen, su chart de Helm y su esquema de PostgreSQL (SAD-07, sección 6). Por ahora solo tiene su `README.md` con la ficha del servicio; el código se crea en su etapa.

| Carpeta | Qué hará | Por qué es un servicio aparte | Función en July | Etapa |
|---|---|---|---|---|
| `Ms01.Canales/` | Recibe los mensajes de WhatsApp y del widget, verifica la firma y descarta duplicados. | Cada sistema externo entra por un solo servicio (criterio C4). | La puerta de entrada de toda conversación con el prospecto. | 1 |
| `Ms02.Conversacion/` | Orquesta la conversación: decide el siguiente paso de CU-08 y usa los guiones y plantillas. | Alguien debe hacer de control «Atender mensaje» (ROB-01). | El «cerebro» del diálogo de July. | 1 |
| `Ms03.Comprension/` | Detecta la intención y extrae valores (monto, plazo, cédula) del texto, por el AI Gateway. | Otra escala y otro costo (tokens); aísla al proveedor de LLM. | Que July entienda lo que escribe el prospecto. | 1 |
| `Ms04.Prospectos/` | Registra al prospecto y su consentimiento, con datos cifrados; consulta el sistema core. | `Prospecto` necesita un solo escritor y protección LOPDP. | Identifica a quién atiende July y si ya es socio. | 1 |
| `Ms05.Leads/` | Crea el lead y es el único que cambia su estado. | `Lead` lo tocan 10 capacidades; un solo escritor evita estados distintos. | Lleva el embudo: de NUEVO a DESEMBOLSADO o PERDIDO. | 1 |
| `Ms06.Solicitud/` | Guarda lo que declara el prospecto (ingresos, monto, plazo, destino) y lo valida. | Dato propio del perfilamiento, con un solo escritor. | Arma la solicitud de crédito durante la conversación. | 2 |
| `Ms07.Simulacion/` | Calcula cuota, tabla de amortización y comparaciones. | Cálculo determinista, distinto del catálogo. | Responde «¿cuánto pagaría?». | 2 |
| `Ms08.Catalogo/` | Publica las líneas de crédito versionadas (tasas, plazos, montos, requisitos). | Otro dueño (Área de productos) y otro ritmo de cambio. | Da a July las condiciones vigentes de cada crédito. | 2 |
| `Ms09.Precalificacion/` | Evalúa las reglas y emite APTO, A_REVISAR o NO_APTO, con explicación. | Reglas versionadas con dueño propio; el resultado debe poder explicarse (LOPDP). | Dice al prospecto si puede seguir y qué le falta. | 2 |
| `Ms10.Agenda/` | Reserva, confirma y reprograma la cita en la agencia. | La cita tiene su propio ciclo de vida. | Lleva al prospecto a la agencia. | 2 |
| `Ms11.Entrega/` | Arma la ficha del lead, calcula su prioridad y la sincroniza con el CRM. | Única entrada al CRM. | Entrega la oportunidad al equipo comercial. | 3 |
| `Ms12.Asignacion/` | Elige el asesor y vigila los plazos de seguimiento. | Dueño de las reglas de enrutamiento y de los temporizadores. | Que cada lead tenga un asesor y no se enfríe. | 3 |
| `Ms13.Notificaciones/` | Envía los avisos internos a asesores, agencias y jefe comercial. | Transversal, con registro de envíos propio. | Avisa a las personas de la cooperativa. | 3 |
| `Ms14.Auditoria/` | Guarda una bitácora de solo inserción, encadenada, con todos los eventos. | Transversal; cierra las brechas B-03 y B-04 de LIN-01. | Demuestra qué hizo July y cuándo (auditoría y LOPDP). | 4 |

### 4.2 `src/Services/Shared/` y `src/BuildingBlocks/` *(solo organización, 0-C)*

Tenían una primera versión en .NET (enumeraciones de CLS-01, roles, resultado y errores, *outbox* sobre Oracle, mensajería con RabbitMQ, JWT interno y cifrado por columna) que se borró el 2026-12-09 (decisión D-07 de REV-04). Se vuelven a escribir en TypeScript en la etapa 0-C, como paquetes de npm: `@july/shared` (solo tipos, regla R-D4) y los paquetes técnicos `core`, `persistence` (Prisma por esquema y *outbox*), `messaging`, `security` y `observability` (SAD-07, sección 3). Hoy solo tienen su `README.md`.

### 4.3 `src/Contracts/`: contratos *(en pausa, 0-C)*

| Archivo | Qué hace | Por qué existe | Función en July |
|---|---|---|---|
| `openapi/comun/errores.yaml` | Esquema común de errores (problem+json) que referencian todas las APIs. | Regla L1: el gateway y los clientes se generan desde los contratos. | El panel y el widget muestran los errores de cualquier servicio igual. |
| `asyncapi/comun/evento.yaml` | Sobre común de los eventos (id, fecha, `traceparent`) y el exchange `july.eventos`. | Documenta lo que viaja por RabbitMQ. | Cada evento de July tiene la misma forma en el cable. |

### 4.4 `src/Bffs/` y `src/UIs/` *(solo organización)*

| Carpeta | Qué hará | Por qué existe | Función en July | Etapa |
|---|---|---|---|---|
| `Bffs/Panel.Bff/` | Une las bandejas de varios servicios, enmascara datos según el rol y mantiene el canal WebSocket (NestJS). | El panel no debe llamar a 14 servicios ni ver datos de más. | El panel de la cooperativa en tiempo real. | 3 |
| `UIs/widget-prospecto/` | Chat incrustable en React 19 con Shadow DOM. | El sitio web de la cooperativa necesita su canal de chat. | Es July en la web. | 1 |
| `UIs/panel-cooperativa/` | Panel en React 19 con Vite para los 8 roles. | Los colaboradores configuran y gestionan lo que July hace. | Catálogo, reglas, plantillas, bandejas de leads y seguimiento. | 3 |

## 5. `tests/`: las pruebas

*(Solo organización.)* Las pruebas en .NET de la primera versión de 0-C (15 pruebas de resultado, cifrado, enumeraciones y reglas de dependencia, y los *fixtures* de Oracle, RabbitMQ y Redis) se borraron el 2026-12-09 junto con el código que probaban.

| Carpeta | Qué tendrá | Por qué existe | Función en July |
|---|---|---|---|
| `BuildingBlocks/`, `Shared/` | Pruebas de los paquetes comunes con Jest y *fixtures* de PostgreSQL, RabbitMQ y Redis con Testcontainers (etapa 0-C). | Lección L-10: nada entra sin pruebas. | Garantizan que el cifrado de la cédula y el *outbox* no fallen en silencio. |
| `Services/`, `Contrato/`, `E2E/`, `Evals/` | Pruebas por servicio (Jest; Pytest en MS-03), de contrato (Pact), de punta a punta de los flujos de CU-08 (Playwright) y evaluaciones del modelo de lenguaje. | SAD-07, sección 7. | Demuestran que July cumple cada paso de CU-08 y resiste *prompt injection*. |

## 6. `deployments/`: la infraestructura

| Carpeta o archivo | Qué hace | Por qué existe | Función en July |
|---|---|---|---|
| `configs/rabbitmq/definitions.json` | Exchange `july.eventos`, exchange y cola `july.fallidos`, y la política que envía ahí los mensajes que fallan. | Que ningún evento fallido se pierda. | Un aviso de precalificación que falla queda guardado para revisarlo. |
| `configs/rabbitmq/rabbitmq.conf` | Hace que RabbitMQ cargue esas definiciones al arrancar. | — | — |
| `docker-compose/docker-compose.infrastructure.yaml` | PostgreSQL 16, RabbitMQ, Redis y Vault para desarrollo; WSO2 en un perfil aparte. *(en pausa, 0-B)* | Infraestructura local sin instalar nada a mano. | El entorno donde se prueba July antes de Kubernetes. |
| `docker-compose/.env.sample` | Plantilla de claves locales; se copia a `.env`, que no se versiona. | Nunca versionar claves reales. | — |
| `helm/july-servicio/Chart.yaml` | Declara el chart de biblioteca común. *(en pausa, 0-B)* | Un chart común en vez de 15 copias. | — |
| `helm/july-servicio/values.yaml` | Plantilla de valores que copia cada servicio. | — | — |
| `helm/july-servicio/templates/_helpers.tpl` | Nombre y etiquetas comunes. | — | — |
| `helm/july-servicio/templates/_deployment.tpl` | Deployment con sondas, límites, usuario sin privilegios y secretos de Vault. | Seguridad igual en todos los servicios. | Cada servicio de July corre con lo mínimo y se reinicia si falla. |
| `helm/july-servicio/templates/_service.tpl` | Service y ServiceAccount del servicio. | — | — |
| `helm/july-servicio/templates/_networkpolicy.tpl` | Solo deja entrar al gateway y a los servicios de July, y salir hacia los servicios que llama y a datos. | Reglas L1 y L4: nadie habla con quien no debe. | Un servicio comprometido no puede llegar a otros. |
| `helm/july-servicio/templates/_hpa.tpl` | Autoescalado por CPU, solo si se activa. | Escalar MS-01, MS-02 y MS-03 en producción. | July aguanta picos de mensajes de campañas. |
| `helm/july-servicio/templates/_todo.tpl` | Junta todo lo anterior; cada chart de servicio solo incluye esta plantilla. | — | — |
| `terraform/`, `wso2/` | *(solo organización)* Infraestructura de los entornos y configuración del gateway WSO2. | SAD-04: WSO2 es requisito fijo. | El gateway es la única puerta de July hacia afuera. |

## 7. `_httpclients/`

*(Solo organización.)* Tendrá un archivo `.http` por servicio con los pasos de CU-08 que expone, para probarlos a mano desde el editor. Sirve para depurar un paso de la conversación sin pasar por WhatsApp.

## 8. Los `README.md` de cada carpeta

Hay un `README.md` por carpeta fuera de `Documentacion/`, más la portada. Cada uno dice:

- **qué va** en la carpeta;
- **quién responde** por ella (rol del equipo, según SAD-06, sección 11);
- **en qué etapa** recibe su contenido y si ya tiene una versión en pausa;
- en las 14 carpetas de microservicios, la **ficha del servicio** de SAD-03: función, tipo, capacidad, tablas, esquema de PostgreSQL, sistemas externos, eventos e imagen.

Existen para que el árbol se entienda sin abrir SAD-07. No reemplazan a la documentación: enlazan a ella.
