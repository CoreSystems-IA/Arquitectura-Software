# Vista física de July: modelo de despliegue en ArchiMate

| Campo | Valor |
|---|---|
| **ID** | SAD-09 |
| **Versión** | 1.3 |
| **Fecha** | 2026-12-09 |
| **Estado** | Borrador |
| **Deriva de** | SAD-03 (14 microservicios, sistemas externos y plataforma), SAD-04 (stack vigente: React, NestJS, FastAPI, PostgreSQL, WSO2, RabbitMQ, Redis, Vault, GitHub Actions; decisión D-07 de REV-04), SAD-06 (componentes e imágenes, secciones 4 y 8), SAD-07 (un desplegable por microservicio, sección 6) |
| **Relacionado con** | SAD-05 (stack de la cooperativa, obsoleto), DAT-01 (un esquema por servicio), CAP-03 (modelo ArchiMate de capacidades y servicios; este es un modelo aparte), SAD-01 (sección 8, vista de despliegue, y su figura 14, que esta reemplaza cuando se regenere el SAD) |
| **Alimenta a** | SAD-01 (sección 8), PO-08 de SAD-07 |

> **Para qué sirve.** Es la **vista física** del modelo 4+1, modelada en **ArchiMate 3.1 (capa de tecnología)** con Archi y dibujada también como **diagrama de despliegue UML 2.5** en draw.io: dónde corre cada pieza de July y cómo se comunica. Muestra los nodos y dispositivos, el software de sistema, las interfaces de tecnología (los puertos, con su número y protocolo), los artefactos desplegados en cada uno y el componente de aplicación de SAD-06 que cada artefacto realiza.
>
> **Lo que no es:** se hizo a partir de las vistas anteriores, no desde la figura de despliegue de SAD-01 (`imagenes/despliegue-july.png`, todavía con 6 desplegables; pendiente PO-08). No cambia SAD-03 ni SAD-04: solo los ubica. Lo que esos documentos no fijan (réplicas de cada servicio, nube o servidores propios) queda en la [sección 7](#7-pendientes).

## Contenido

1. [Modelo y vista](#1-modelo-y-vista)
2. [De UML a ArchiMate](#2-de-uml-a-archimate)
3. [Nodos y software de sistema](#3-nodos-y-software-de-sistema)
4. [Artefactos y componentes que realizan](#4-artefactos-y-componentes-que-realizan)
5. [Interfaces, puertos y rutas](#5-interfaces-puertos-y-rutas)
6. [Entornos](#6-entornos)
7. [Pendientes](#7-pendientes)

## 1. Modelo y vista

![Vista de despliegue de July en ArchiMate](imagenes/despliegue-july-archimate.png)

| Archivo | Qué es |
|---|---|
| [`Archi/despliegue-july.archimate`](Archi/despliegue-july.archimate) | **Fuente.** Modelo nativo de Archi: 175 elementos, 185 relaciones y la vista «Vista de despliegue · produccion». Se abre con Archi (*Archivo › Abrir*). |
| [`Archi/despliegue-july.xml`](Archi/despliegue-july.xml) | Exportación ArchiMate 3.1 Open Exchange, generada por Archi y validada contra el esquema de The Open Group. |
| [`imagenes/despliegue-july-archimate.png`](imagenes/despliegue-july-archimate.png) | Imagen de la vista, generada por Archi (informe HTML). |

Si se edita el modelo, la exportación y la imagen se regeneran desde la línea de comandos de Archi (5.x):

```bash
Archi -application com.archimatetool.commandline.app -consoleLog -nosplash --loadModel Documentacion/Arquitectura/4-vista-fisica/Archi/despliegue-july.archimate --xmlexchange.export Documentacion/Arquitectura/4-vista-fisica/Archi/despliegue-july.xml --html.createReport /tmp/informe-july
```

La imagen queda en `/tmp/informe-july/id-model-july-despliegue/images/id-view-despliegue.png` y se copia como `imagenes/despliegue-july-archimate.png`.

### Diagrama de despliegue UML

![Diagrama de despliegue UML de July](imagenes/diagrama-de-despliegue-july.png)

*Fuente editable: [`diagrama-de-despliegue-july.drawio`](diagrama-de-despliegue-july.drawio) (draw.io). Notación UML 2.5: cubo = nodo o entorno de ejecución; hoja con esquina doblada = artefacto; flecha punteada «manifest» = el artefacto realiza el componente; cuadro pequeño en el borde = puerto; bola = interfaz provista; línea = ruta de comunicación con protocolo y puerto.*

Muestra los mismos nodos, artefactos, componentes, puertos e interfaces que el modelo ArchiMate, con la notación UML de la [sección 2](#2-de-uml-a-archimate). El modelo ArchiMate es la referencia: si cambian, se cambia primero el modelo y después el diagrama.

## 2. De UML a ArchiMate

| Concepto de un diagrama de despliegue | En ArchiMate | Ejemplo en July |
|---|---|---|
| Nodo, zona | Nodo (*Node*) o agrupación (*Grouping*) | Clúster Kubernetes, `namespace july-produccion`, cada pod; zonas DMZ y red interna |
| Dispositivo | Dispositivo (*Device*) | Teléfono del prospecto, WAF y balanceador |
| Entorno de ejecución | Software de sistema (*System Software*) | Contenedor Node.js · NestJS, WSO2 Universal Gateway, PostgreSQL 16 |
| Artefacto desplegado | Artefacto asignado (*Assignment*) | `ms05-leads:‹versión›`, `integracion-core.car`, esquemas de PostgreSQL |
| «manifest» | Realización artefacto → componente de aplicación (*Realization*) | `ms05-leads:‹versión›` realiza *MS-05 Leads* |
| Puerto e interfaz provista | Interfaz de tecnología compuesta en el nodo, con el puerto en el nombre | `:8080 REST`, `:5671 AMQPS · AsyncAPI 3` |
| Ruta de comunicación | Servicio de la interfaz al consumidor (*Serving*) | `:5432 PostgreSQL` sirve a `namespace july-produccion` |
| Publicación o despliegue | Flujo (*Flow*) | GitHub Actions → registro → clúster |

Las rutas no llevan etiqueta en la vista: el protocolo y el puerto están en el nombre de la interfaz que sirve, y el detalle en la documentación de cada elemento. Las líneas que llegan a un nodo grande (el gateway, `namespace july-produccion` y el Micro Integrator) entran por su eje, así que varias comparten el último tramo.

## 3. Nodos y software de sistema

| Zona | Nodo o software de sistema | Réplicas | Qué aloja | Origen |
|---|---|---|---|---|
| Internet · clientes | Teléfono del prospecto · App WhatsApp | — | Conversación por WhatsApp (canal WHATSAPP) | SAD-03 MS-01 |
| | Equipo del prospecto · Navegador web | — | Sitio de la cooperativa con el widget (canal WEB) | SAD-04 §3.1 |
| | Equipo del colaborador · Navegador web | — | Panel de la cooperativa (8 roles) | SAD-04 §3.1 |
| | Teléfono del socio · App móvil existente | — | Cliente de la API `app-movil` | SAD-04 §3.4 |
| DMZ | WAF y balanceador | — | TLS 1.3, HSTS, CORS | SAD-04 §4.4 |
| | Pool de borde de Kubernetes · Nginx | — | Estáticos del panel y del widget con CSP estricta | SAD-04 §8 |
| | Pool de borde · WSO2 Universal Gateway 4.7 (con AI Gateway) | 2 | Las seis APIs v1 y la salida `api-llm` | SAD-04 §4 y §7 |
| Red interna · clúster Kubernetes | `namespace wso2`: API Control Plane, Traffic Manager, Identity Server 7.3, Micro Integrator 4.x | Control Plane 1 e Identity Server 2 (SAD-04 §4.4); el resto sin fijar | Publicación de APIs, límites, OIDC y Key Manager, mediación con core y CRM | SAD-04 §4.1 y §4.4 |
| | `namespace july-produccion`: 15 pods (BFF y MS-01 a MS-14), imágenes *distroless* | HPA 2–6 en MS-01, MS-02 y MS-03; el resto según `values-produccion.yaml` | 14 contenedores de Node.js con NestJS y MS-03 en Python 3.12 con FastAPI | SAD-04 §5, SAD-07 §6 |
| | `namespace plataforma`: RabbitMQ 4, Redis 7, HashiCorp Vault, OpenTelemetry Collector, Prometheus · Grafana · Loki · Tempo | — | Mensajería, colas de BullMQ y caché, secretos, observabilidad | SAD-04 §2.3, §2.4 y §6 |
| Red interna · plataforma de datos | PostgreSQL 16 de July (`pgcrypto`, `pgvector`) | — | Un esquema y un usuario por servicio | SAD-04 §6, DAT-01 |
| | PostgreSQL 16 de WSO2 | — | Bases de WSO2, separadas de July | SAD-04 §4.4 |
| | pgBackRest; almacén de objetos compatible con S3 | — | Copias y recuperación; documentos de la solicitud | SAD-04 §6 |
| Centro de datos de la cooperativa | Sistema core, CRM | — | Sistemas existentes | SAD-03 C4 |
| Internet · servicios externos | Proveedor de LLM, servicio de notificaciones, Meta Graph API | — | Salidas de MS-03 (por el AI Gateway), MS-13 y MS-01 | SAD-03 C4 |
| Entrega continua | GitHub Actions, registro de imágenes OCI | — | Pruebas, análisis, imágenes firmadas, Helm y `apictl` | SAD-04 §8 |

La plataforma de datos queda en la red interna sin decir si es nube o servidores de la cooperativa (P5).

## 4. Artefactos y componentes que realizan

| Artefacto | Asignado a | Componente que realiza (SAD-06 §4) |
|---|---|---|
| `widget-prospecto.js` | Nginx y navegador del prospecto | Widget del prospecto (borde `Canal`, WEB) |
| `panel-cooperativa` (SPA) | Nginx y navegador del colaborador | Panel de la cooperativa (`PanelCooperativa`) |
| `bff-panel:‹versión›` y `ms01-canales:‹versión›` a `ms14-auditoria:‹versión›` (imágenes *distroless* firmadas con Cosign) | Contenedor de cada pod | BFF del panel y MS-01 a MS-14 |
| Definiciones de las APIs v1, `deployment.toml` y políticas, `api-llm` | WSO2 Universal Gateway (publicadas con `apictl`) | — (plataforma) |
| `integracion-core.car`, `integracion-crm.car` | Micro Integrator | — (capa anticorrupción de MS-04 y MS-11) |
| Esquemas `ms01`, `ms02` y `ms04` a `ms14`; migraciones (Prisma o Drizzle; Alembic en MS-03); tablas *outbox*; bitácora `evento`; `pgvector` | PostgreSQL de July | — (persistencia de cada servicio; MS-03 no tiene esquema) |
| `definitions.json` | RabbitMQ | — (contratos AsyncAPI 3 de eventos y comandos) |
| 15 imágenes, charts de Helm sobre `july-servicio`, estáticos | Registro OCI | — |

## 5. Interfaces, puertos y rutas

| Interfaz de tecnología | Nodo | Sirve a |
|---|---|---|
| `:443` webhook, widget, panel (con `/oauth2`) y app-movil | WAF | Meta, navegadores y app móvil |
| `:8080 HTTP` | Nginx | WAF |
| `:8243 APIs públicas v1 (REST · WSS)` | Universal Gateway | WAF |
| `:8243 api-llm` | AI Gateway | `namespace july-produccion` (MS-03) |
| `:9443 publicación de APIs` · `:9711 eventos de tráfico` · `:9443 OIDC / OAuth 2.0` | Control Plane · Traffic Manager · Identity Server | Universal Gateway |
| `:8253 integración core y CRM` | Micro Integrator | `namespace july-produccion` (MS-04 y MS-11) |
| `:8080 HTTP + JWT interno` (entrada) y `:8080 REST` (cada pod, OpenAPI 3.1) | `namespace july-produccion` | Universal Gateway; entre pods, solo lo que permite `llamaA` (árbol R-D1 con raíz en MS-02) |
| `:5671 AMQPS` · `:6379 RESP` · `:8200` · `:4317 OTLP` | RabbitMQ · Redis · Vault · OpenTelemetry Collector | `namespace july-produccion` |
| `:5432 PostgreSQL (TLS)` · `:5432 JDBC` | PostgreSQL de July · de WSO2 | `namespace july-produccion` · `namespace wso2` |
| `:443 API S3` | Almacén de objetos | `namespace july-produccion` (MS-06) |
| `:443` core y CRM | Sistemas de la cooperativa | Micro Integrator |
| `:443` LLM · `:587 SMTP` · `:443` Meta Graph | Servicios externos | AI Gateway · MS-13 · MS-01 |

Solo el tráfico norte-sur pasa por el gateway. El este-oeste va por HTTP :8080 con el JWT interno, restringido por `NetworkPolicy` según la lista `llamaA` del chart de cada servicio, o por RabbitMQ. Solo MS-01 (Meta Graph API) y MS-13 (correo) salen a internet directamente; MS-03 sale por el AI Gateway.

Los puertos de PostgreSQL, RabbitMQ, Redis, Vault y WSO2 salen de `deployments/docker-compose`, y el de los servicios (8080) de `deployments/helm/july-servicio/values.yaml`. En produccion, RabbitMQ usa el puerto con TLS (5671). Los demás (443, 587 del correo, 4317 de OTLP y 9711 del Traffic Manager) son los puertos estándar de cada producto o protocolo, porque SAD-04 no los fija.

## 6. Entornos

`desarrollo`, `pruebas` y `produccion` tienen la misma topología, cada uno con su gateway WSO2, su `namespace july-‹entorno›` y su base de PostgreSQL (SAD-04 §8). En desarrollo y pruebas corre una réplica por servicio; el escalado horizontal, solo en produccion, empezando por MS-01, MS-02 y MS-03 (SAD-07 §6). En local, `deployments/docker-compose` levanta PostgreSQL 16 (:5432), RabbitMQ (:5672 y :15672), Redis (:6379), Vault (:8200) y WSO2 (:9443, :8243, :8290) sin TLS; los puertos con TLS del modelo son los de produccion.

## 7. Pendientes

| # | Pendiente | Efecto en el modelo |
|---|---|---|
| P5 (SAD-04) | Nube o servidores de la cooperativa (LOPDP, transferencia internacional). | Cambia las agrupaciones de zona, no el software de sistema ni los artefactos. |
| P4 (SAD-04) | RabbitMQ o Kafka. | Cambia el software de mensajería y su interfaz `:5671`. |
| P2 (SAD-04) | API que consume la app móvil (BFF o MS-01). | Cambia el destino de `app-movil`. |
| P7 (SAD-04) | Tecnología y contrato del sistema core. | Cambia la interfaz del core e `integracion-core.car`. |
| — | Directorio corporativo LDAP o AD para Identity Server (lo pedía P8 de SAD-05; SAD-04 no lo menciona). | No está en el modelo; si se confirma, se añade como nodo de la cooperativa que sirve a Identity Server (LDAPS :636). |
| — | Réplicas en produccion que SAD-04 y SAD-07 no fijan (WAF, Nginx, Traffic Manager, Micro Integrator, RabbitMQ y los servicios fuera de MS-01 a MS-03), y si PostgreSQL lleva réplica en espera. | Se fijan en los `values-produccion.yaml` y con el DBA; el modelo no les pone número. |
| PO-08 (SAD-07) | La figura 14 de SAD-01 aún muestra 6 desplegables. | Se reemplaza por esta vista al regenerar SAD-01. |

## Historial

| Versión | Fecha | Cambio |
|---|---|---|
| 1.0 | 2026-12-09 | Diagrama de despliegue UML 2.5 en draw.io, sobre el stack de SAD-05. |
| 1.1 | 2026-12-09 | Mismo diagrama ajustado al stack de SAD-04 (decisión D-07 de REV-04). |
| 1.2 | 2026-12-09 | Se rehace como modelo ArchiMate en Archi (`Archi/despliegue-july.archimate`, su exportación Open Exchange y la imagen de la vista). Se retiran el `.drawio` y el PNG del diagrama UML. |
| 1.3 | 2026-12-09 | Vuelve el diagrama UML en draw.io, regenerado sobre el stack de SAD-04 y alineado con el modelo ArchiMate (sin directorio LDAP; plataforma de datos con PostgreSQL de July, PostgreSQL de WSO2 y pgBackRest). |
