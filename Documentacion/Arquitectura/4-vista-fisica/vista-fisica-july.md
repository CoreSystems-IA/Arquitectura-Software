# Vista física de July: modelo de despliegue en ArchiMate

| Campo | Valor |
|---|---|
| **ID** | SAD-09 |
| **Versión** | 1.10 |
| **Fecha** | 2026-12-22 |
| **Estado** | Borrador |
| **Deriva de** | SAD-03 (14 microservicios, sistemas externos y plataforma), SAD-05 (stack vigente de la cooperativa: Angular, React, .NET 10, Oracle, WSO2, RabbitMQ, Redis, Vault, Jenkins con Groovy; decisión D-01 de REV-04), SAD-06 (componentes e imágenes, secciones 4 y 8), SAD-07 (un desplegable por microservicio, sección 6) |
| **Relacionado con** | SAD-04 (stack del equipo, obsoleto; SAD-05 conserva de él el gateway WSO2, la app móvil existente y los pendientes P2 a P7), DAT-01 (un esquema por servicio), CAP-03 (modelo ArchiMate de capacidades y servicios; este es un modelo aparte), SAD-01 (sección 8, vista de despliegue, y su figura 14, que esta reemplaza cuando se regenere el SAD) |
| **Alimenta a** | SAD-01 (sección 8), PO-08 de SAD-07 |

> **Para qué sirve.** Es la **vista física** del modelo 4+1, modelada en **ArchiMate 3.1 (capa de tecnología)** con Archi y dibujada también como **diagrama de despliegue UML 2.5** en draw.io: dónde corre cada pieza de July y cómo se comunica. Muestra los nodos y dispositivos, el software de sistema, las interfaces de tecnología (los puertos, con su número y protocolo), los artefactos desplegados en cada uno y el componente de aplicación de SAD-06 que cada artefacto realiza.
>
> **Lo que no es:** se hizo a partir de las vistas anteriores, no desde la figura de despliegue de SAD-01 (`imagenes/despliegue-july.png`, todavía con 6 desplegables; pendiente PO-08). No cambia SAD-03 ni SAD-05: solo los ubica. Lo que esos documentos no fijan (réplicas de cada servicio, nube o servidores propios) queda en la [sección 7](#7-pendientes).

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
| [`Archi/despliegue-july.archimate`](Archi/despliegue-july.archimate) | **Fuente.** Modelo nativo de Archi: 219 elementos, 251 relaciones y la vista «Vista de despliegue · produccion». Se abre con Archi (*Archivo › Abrir*). |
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

Se armó sobre dos referencias de la cátedra ([`imagenes/despliegue-refe.png`](imagenes/despliegue-refe.png) y [`imagenes/despliegue1-refe.png`](imagenes/despliegue1-refe.png)):

- **Consumo por interfaces.** Cada línea sale del puerto (cuadro pequeño) del componente que **consume** y llega a la interfaz provista (bola) del componente que **ofrece**, con el socket hacia el consumidor; la interfaz lleva el protocolo y el **puerto que abre** (por ejemplo `:8080 REST`, `:2484 Oracle Net`, `:5671 AMQPS`). El color de la línea es el del consumidor.
- **Identidad y API Manager separados.** El servidor de identidad (WSO2 Identity Server 7.3, con su base) y el servidor de API Manager (Control Plane, Traffic Manager, Universal Gateway y AI Gateway, con su base) son nodos distintos; el Micro Integrator es un tercer nodo (ESB).
- **Una base de datos por microservicio.** Cada servicio con estado consume su propia base en el servidor Oracle de July (`BD ms01`, `BD ms02` y `BD ms04` a `BD ms14`); el BFF y MS-03 no tienen base.
- **Kubernetes para administrar los micros (v1.7).** Cada micro es un **Deployment** que crea sus pods, con su **Service** ClusterIP `:8080` (la interfaz que consumen los demás), su **HPA** (2 a 6 réplicas en MS-01, MS-02 y MS-03; el resto según `values-produccion.yaml`), su **ConfigMap** y su **Secret** (llenado desde Vault), todo desde el chart `july-servicio`. El **plano de control** (×3) tiene `kube-apiserver` (`:6443`, que usa Jenkins con `helm upgrade`), `etcd` (`:2379`), `kube-scheduler` y `kube-controller-manager`, que mantiene las réplicas y las ajusta con el HPA según `metrics-server` (`:443 metrics.k8s.io`). En `kube-system` corren `metrics-server`, que lee el `kubelet` de cada nodo de trabajo (`:10250`), y `CoreDNS` (`:53`), que resuelve los nombres de los Service. Cada nodo de trabajo lleva `kubelet`, `kube-proxy` y `containerd`.
- **Ninguna línea sale de un nodo (v1.8).** Todas van de un componente a la interfaz de otro componente. Cada micro consume el OpenTelemetry Collector (`:4317`) desde su propio componente (Vault, desde la v1.9, solo lo consume el External Secrets Operator); las imágenes las descarga `containerd`, y los nombres de los Service los resuelve NodeLocal DNSCache contra CoreDNS (`:53`), los dos en los agentes de cada nodo de trabajo.
- **Cada conexión por su propio camino (v1.9).** Ninguna conexión comparte un tramo con otra: cada una tiene su propio puerto de salida, su propio carril y su propio punto de llegada a la interfaz. Cuando varios servicios consumen RabbitMQ (`:5671`), Redis (`:6379`) u OpenTelemetry (`:4317`), el proveedor ofrece la misma interfaz por un puerto por servicio. Los secretos los copia de Vault a los Secret de Kubernetes el **External Secrets Operator** (en `kube-system`), así que los micros ya no llaman a Vault; el operador consume Vault (`:8200`) y `kube-apiserver` (`:6443`). Un script revisa el `.drawio` y confirma que no queda ningún tramo solapado.

Las llamadas síncronas siguen el árbol R-D1 de SAD-06 (MS-02 → MS-03, MS-04, MS-05, MS-06, MS-07, MS-09 y MS-10; MS-03, MS-05, MS-07 y MS-09 leen el catálogo de MS-08) y las APIs del gateway de SAD-04 §4.2 (`canal-whatsapp` y `canal-widget` → MS-01; `panel` y `panel-tiempo-real` → BFF; `configuracion` → MS-02, MS-08, MS-09, MS-11 y MS-12). Las llamadas del BFF (MS-02, MS-05, MS-10 y MS-12) salen de lo que muestra el panel: conversación, leads, citas y asignación. OpenTelemetry se dibuja desde el componente de cada micro, no desde el `namespace`; Vault lo consume el External Secrets Operator.

El modelo ArchiMate (v1.6) tiene la misma separación: el **Servidor API Manager** (Control Plane y Traffic Manager), el **Servidor de identidad** (Identity Server) y el **Servidor de integración (ESB)** (Micro Integrator) son nodos propios dentro del clúster, y Oracle de WSO2 sirve a los dos primeros con una base cada uno (`BD de API Manager` y `BD de identidad`). El Universal Gateway y el AI Gateway son parte del API Manager, pero el modelo los deja en el pool de borde, donde corren. En Oracle de July hay un artefacto por base (`BD ms01 · Canales` … `BD ms14 · Auditoría`), cada uno asociado al pod que la usa (relación «solo la usa msNN»); esa asociación está en el modelo y no se dibuja en la vista para no cruzarla con 13 líneas. En la v1.7 suma la misma capa de Kubernetes: un nodo «Plano de control de Kubernetes (×3)», el `namespace kube-system`, los agentes de los nodos de trabajo y, en cada pod, el artefacto «Deployment · HPA · ConfigMap · Secret»; la interfaz `:8080 REST (Service)` de cada pod es su Service. La relación «Jenkins usa `:6443`» está en el modelo y en la vista la resume el flujo de despliegue.

**Preguntas frecuentes y MS-03.** MS-03 sigue sin base: no guarda estado. Las preguntas frecuentes son plantillas de tipo `PREGUNTA_FRECUENTE` de MS-02 (DAT-01), así que su índice de AI Vector Search vive en `BD ms02`: MS-02 busca las candidatas y se las pasa a MS-03 junto con el texto. Así ningún servicio lee la base de otro (regla L2). SAD-05 (§2.3 y §8) todavía dice que MS-03 las lee directamente.

### Propuesta: despliegue agrupado en Kubernetes

![Propuesta de despliegue agrupado en Kubernetes](imagenes/diagrama-de-despliegue-july-kubernetes.png)

*Fuente editable: [`diagrama-de-despliegue-july-kubernetes.drawio`](diagrama-de-despliegue-july-kubernetes.drawio) (draw.io).*

**Estado: propuesta.** Agrupa los 14 microservicios y el BFF para usar menos recursos: 7 Deployments y 7 pods de base, en lugar de 15 Deployments y 18 pods (MS-01, MS-02 y MS-03 con 2 réplicas mínimas y una de cada uno de los demás). El resto de este documento y el modelo ArchiMate siguen describiendo la versión vigente, con un Deployment por microservicio.

| Nodo de trabajo (reparto previsto) | Deployment (un contenedor) | Contiene | Puerto en el contenedor | Base Oracle (PDB) |
|---|---|---|---|---|
| Nodo 1 · 4 APIs | `bff-panel` | BFF del panel | `:8080` | — (sin datos) |
| | `atencion-digital` (HPA 1–6) | MS-01, MS-02 y MS-03 | `:8101` a `:8103` | `BD atencion-digital` (`ms01`, `ms02`) |
| Nodo 2 · 6 APIs | `gestion-prospecto` | MS-04, MS-05 y MS-06 | `:8104` a `:8106` | `BD gestion-prospecto` (`ms04` a `ms06`) |
| | `evaluacion-crediticia` | MS-07, MS-08 y MS-09 | `:8107` a `:8109` | `BD evaluacion-crediticia` (`ms07` a `ms09`) |
| Nodo 3 · 5 APIs | `gestion-comercial` | MS-10, MS-11 y MS-12 | `:8110` a `:8112` | `BD gestion-comercial` (`ms10` a `ms12`) |
| | `ms13-notificaciones` | MS-13 | `:8080` | `BD ms13-notificaciones` (`ms13`) |
| | `ms14-auditoria` | MS-14 | `:8080` | `BD ms14-auditoria` (`ms14`) |

- **Interfaces.** Cada microservicio agrupado conserva su Service ClusterIP `:8080`, que apunta a su puerto propio (`:8080` → `:81NN`): quien lo consume no cambia. MS-03 no lleva Service, porque solo lo llama MS-02.
- **Llamadas por `localhost`.** MS-02 → MS-03 (`:8103`), MS-07 → MS-08 y MS-09 → MS-08 (`:8108`) no salen del contenedor. Las demás conexiones son las de la versión 1.9.
- **Datos.** Son 6 bases con 13 esquemas; cada microservicio entra con su usuario y solo a su esquema (regla L2). Si falla una base, las otras 5 siguen; si cae el servidor Oracle, caen todas, salvo que haya Data Guard.

Por decidir antes de adoptarla:

- Contradice DO-04 de SAD-07 y D5 de SAD-03 (un desplegable por microservicio, sin monolito modular). Si se aprueba, hay que actualizar SAD-03, SAD-05, SAD-06, SAD-07 y el modelo ArchiMate.
- Los microservicios de un grupo se despliegan, escalan y fallan juntos. Con una réplica, el grupo se detiene mientras Kubernetes lo levanta en otro nodo.
- Los 3 nodos y los puertos `:8101` a `:8112` son una propuesta sin prueba de carga. El *scheduler* decide el reparto real de los pods.
- Más de 3 PDB por contenedor de Oracle requieren la opción Multitenant ([Oracle 19c](https://blogs.oracle.com/database/post/oracle-database-19c-up-to-3-pdbs-per-cdb-without-licensing-multitenant)); se revisa con el DBA.

## 2. De UML a ArchiMate

| Concepto de un diagrama de despliegue | En ArchiMate | Ejemplo en July |
|---|---|---|
| Nodo, zona | Nodo (*Node*) o agrupación (*Grouping*) | Clúster Kubernetes, `namespace july-produccion`, cada pod; zonas DMZ y red interna |
| Dispositivo | Dispositivo (*Device*) | Teléfono del prospecto, WAF y balanceador |
| Entorno de ejecución | Software de sistema (*System Software*) | Contenedor .NET 10 · ASP.NET Core, WSO2 Universal Gateway, Oracle Database |
| Artefacto desplegado | Artefacto asignado (*Assignment*) | `ms05-leads:‹versión›`, `integracion-core.car`, esquemas de Oracle |
| «manifest» | Realización artefacto → componente de aplicación (*Realization*) | `ms05-leads:‹versión›` realiza *MS-05 Leads* |
| Puerto e interfaz provista | Interfaz de tecnología compuesta en el nodo, con el puerto en el nombre | `:8080 REST`, `:5671 AMQPS · AsyncAPI 3` |
| Ruta de comunicación | Servicio de la interfaz al consumidor (*Serving*) | `:2484 Oracle Net (TCPS)` sirve a `namespace july-produccion` |
| Publicación o despliegue | Flujo (*Flow*) | Jenkins → registro → clúster |

Las rutas no llevan etiqueta en la vista: el protocolo y el puerto están en el nombre de la interfaz que sirve, y el detalle en la documentación de cada elemento. Las líneas que llegan a un nodo grande (el gateway, `namespace july-produccion` y el Micro Integrator) entran por su eje, así que varias comparten el último tramo.

## 3. Nodos y software de sistema

| Zona | Nodo o software de sistema | Réplicas | Qué aloja | Origen |
|---|---|---|---|---|
| Internet · clientes | Teléfono del prospecto · App WhatsApp | — | Conversación por WhatsApp (canal WHATSAPP) | SAD-03 MS-01 |
| | Equipo del prospecto · Navegador web | — | Sitio de la cooperativa con el widget en React (canal WEB) | SAD-05 §3.1 |
| | Equipo del colaborador · Navegador web | — | Panel de la cooperativa en Angular (8 roles) | SAD-05 §3.1 |
| | Teléfono del socio · App móvil existente | — | Cliente de la API `app-movil` | SAD-05 §3.5 |
| DMZ | WAF y balanceador | — | TLS 1.3, HSTS, CORS | SAD-04 §4.4 (SAD-05 §4 lo mantiene) |
| | Pool de borde de Kubernetes · Nginx | — | Estáticos del panel y del widget con CSP estricta | SAD-05 §9 |
| | Pool de borde · WSO2 Universal Gateway 4.7 (con AI Gateway) | 2 | Las seis APIs v1 y la salida `api-llm` | SAD-05 §4 y §8 |
| Red interna · clúster Kubernetes | Servidor API Manager (API Control Plane y Traffic Manager), Servidor de identidad (Identity Server 7.3) y Servidor de integración · ESB (Micro Integrator 4.x con Script Mediator en Groovy), cada uno en su nodo | Control Plane 1 e Identity Server 2 (SAD-04 §4.4, que SAD-05 §4 mantiene); el resto sin fijar | Publicación de APIs y límites; OIDC y Key Manager; mediación con core y CRM | SAD-05 §4 y §7 |
| | `namespace july-produccion`: 15 pods (BFF y MS-01 a MS-14), imágenes *chiseled* de .NET | HPA 2–6 en MS-01, MS-02 y MS-03; el resto según `values-produccion.yaml` | 15 contenedores de .NET 10 con ASP.NET Core (el BFF con SignalR; MS-03 con `Microsoft.Extensions.AI`) | SAD-05 §5, SAD-07 §6 |
| | `namespace plataforma`: RabbitMQ 4, Redis 7, HashiCorp Vault, OpenTelemetry Collector, Prometheus · Grafana · Loki · Tempo | — | Mensajería, deduplicación y caché, secretos, observabilidad | SAD-05 §2.3, §2.4 y §9 |
| Red interna · plano de control | Plano de control de Kubernetes: `kube-apiserver`, `etcd`, `kube-scheduler`, `kube-controller-manager` | 3 nodos | Estado del clúster, ubicación de los pods y réplicas de cada Deployment con su HPA | SAD-05 §9, SAD-07 §6 |
| | `namespace kube-system`: `metrics-server`, `CoreDNS`, External Secrets Operator; en cada nodo de trabajo, `kubelet`, `kube-proxy` y `containerd` | — | Métricas para el HPA, nombres de los Service, arranque de los pods | SAD-05 §9 |
| Red interna · plataforma de datos | Oracle Database de July (19c o 23ai/26ai, TDE, AI Vector Search) | — | Una base por microservicio con estado (`BD ms01`, `BD ms02` y `BD ms04` a `BD ms14`), cada una con su usuario, su *outbox* y sus tablas de Quartz.NET si las usa | SAD-05 §6, DAT-01 |
| | Oracle Database de WSO2 | — | Bases de WSO2 en una PDB separada de la de July | SAD-05 §2.3 y §4 |
| | Oracle RMAN (Data Guard si la cooperativa lo tiene); almacén de objetos compatible con S3 | — | Copias y recuperación; documentos de la solicitud | SAD-05 §2.3 |
| Centro de datos de la cooperativa | Sistema core, CRM | — | Sistemas existentes | SAD-03 C4 |
| Internet · servicios externos | Proveedor de LLM, servicio de notificaciones, Meta Graph API | — | Salidas de MS-03 (por el AI Gateway), MS-13 y MS-01 | SAD-03 C4 |
| Entrega continua | Jenkins con tuberías en Groovy, registro de imágenes OCI | — | Pruebas, análisis, imágenes firmadas, Helm y `apictl` | SAD-05 §7 y §9 |

La plataforma de datos queda en la red interna sin decir si es nube o servidores de la cooperativa (P5). SAD-05 §9 prevé que Oracle corra en la infraestructura de la cooperativa, administrado por su DBA.

## 4. Artefactos y componentes que realizan

| Artefacto | Asignado a | Componente que realiza (SAD-06 §4) |
|---|---|---|
| `widget-prospecto.js` (React 19 · Vite) | Nginx y navegador del prospecto | Widget del prospecto (borde `Canal`, WEB) |
| `panel-cooperativa` (SPA · Angular 21) | Nginx y navegador del colaborador | Panel de la cooperativa (`PanelCooperativa`) |
| `bff-panel:‹versión›` y `ms01-canales:‹versión›` a `ms14-auditoria:‹versión›` (imágenes *chiseled* de .NET firmadas con Cosign) | Contenedor de cada pod | BFF del panel y MS-01 a MS-14 |
| Deployment, Service ClusterIP `:8080`, HPA, ConfigMap y Secret de cada micro (chart `july-servicio` con `values-‹entorno›.yaml`) | Pod de cada micro (vía `kube-apiserver`) | — (administración de BFF y MS-01 a MS-14) |
| Definiciones de las APIs v1, `deployment.toml` y políticas, `api-llm` | WSO2 Universal Gateway (publicadas con `apictl`) | — (plataforma) |
| `integracion-core.car`, `integracion-crm.car` (con scripts Groovy donde el *Data Mapper* no alcance) | Micro Integrator | — (capa anticorrupción de MS-04 y MS-11) |
| Bases `BD ms01`, `BD ms02` y `BD ms04` a `BD ms14` (una por servicio); migraciones de EF Core por base revisadas por el DBA; tablas *outbox* y de Quartz.NET; bitácora `evento`; AI Vector Search de preguntas frecuentes en `BD ms02` | Oracle de July | — (persistencia de cada servicio; el BFF y MS-03 no tienen base) |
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
| `:5671 AMQPS` · `:6379 RESP` · `:8200` · `:4317 OTLP` | RabbitMQ · Redis · Vault · OpenTelemetry Collector | Cada micro que los usa, por un puerto propio del proveedor · Vault: solo el External Secrets Operator |
| `:2484 Oracle Net (TCPS)` · `:2484 JDBC (TCPS)` | Oracle de July · de WSO2 | `namespace july-produccion` (cada servicio solo a su base) · Servidor API Manager y Servidor de identidad |
| `:6443 API de Kubernetes` · `:2379 etcd` | `kube-apiserver` · `etcd` | Jenkins (`helm upgrade`), `kube-scheduler`, `kube-controller-manager` y `kubelet` · `kube-apiserver` |
| `:443 metrics.k8s.io` · `:10250 kubelet` · `:53 DNS` | `metrics-server` · `kubelet` · `CoreDNS` | `kube-controller-manager` (HPA) · `metrics-server` · todos los pods |
| `:443 API S3` | Almacén de objetos | `namespace july-produccion` (MS-06) |
| `:443` core y CRM | Sistemas de la cooperativa | Micro Integrator |
| `:443` LLM · `:587 SMTP` · `:443` Meta Graph | Servicios externos | AI Gateway · MS-13 · MS-01 |

Solo el tráfico norte-sur pasa por el gateway. El este-oeste va por HTTP :8080 con el JWT interno, restringido por `NetworkPolicy` según la lista `llamaA` del chart de cada servicio, o por RabbitMQ. Solo MS-01 (Meta Graph API) y MS-13 (correo) salen a internet directamente; MS-03 sale por el AI Gateway.

Los puertos de RabbitMQ, Redis, Vault y WSO2 salen de `deployments/docker-compose`, y el de los servicios (8080) de `deployments/helm/july-servicio/values.yaml`. En produccion, RabbitMQ usa el puerto con TLS (5671) y Oracle el listener TCPS (2484) en lugar del 1521 sin cifrar de `docker-compose`. Los demás (443, 587 del correo, 4317 de OTLP y 9711 del Traffic Manager) son los puertos estándar de cada producto o protocolo, porque SAD-05 no los fija.

## 6. Entornos

`desarrollo`, `pruebas` y `produccion` tienen la misma topología, cada uno con su gateway WSO2, su `namespace july-‹entorno›` y su PDB de Oracle (SAD-05 §9). En desarrollo y pruebas corre una réplica por servicio; el escalado horizontal, solo en produccion, empezando por MS-01, MS-02 y MS-03 (SAD-07 §6). En local, `deployments/docker-compose` levanta Oracle Database Free (:1521), RabbitMQ (:5672 y :15672), Redis (:6379), Vault (:8200) y WSO2 (:9443, :8243, :8290) sin TLS; los puertos con TLS del modelo son los de produccion.

## 7. Pendientes

| # | Pendiente | Efecto en el modelo |
|---|---|---|
| P5 (SAD-04, se mantiene en SAD-05) | Nube o servidores de la cooperativa (LOPDP, transferencia internacional). | Cambia las agrupaciones de zona, no el software de sistema ni los artefactos. |
| P4 (SAD-04, se mantiene en SAD-05) | RabbitMQ o Kafka. | Cambia el software de mensajería y su interfaz `:5671`. |
| P2 (SAD-05) | API que consume la app móvil (BFF o MS-01). | Cambia el destino de `app-movil`. |
| P7 (SAD-04, se mantiene en SAD-05) | Tecnología y contrato del sistema core. | Cambia la interfaz del core e `integracion-core.car`. |
| P8 (SAD-05) | Directorio corporativo LDAP o AD para Identity Server. | No está en el modelo; si se confirma, se añade como nodo de la cooperativa que sirve a Identity Server (LDAPS :636). |
| P10 (SAD-05) | Versión de Oracle (19c o 23ai/26ai). | En 19c no hay AI Vector Search: el artefacto de preguntas frecuentes pasa a MS-03, en memoria. |
| — | Réplicas en produccion que SAD-05 y SAD-07 no fijan (WAF, Nginx, Traffic Manager, Micro Integrator, RabbitMQ y los servicios fuera de MS-01 a MS-03), y si Oracle lleva Data Guard. | Se fijan en los `values-produccion.yaml` y con el DBA; el modelo no les pone número. |
| PO-08 (SAD-07) | La figura 14 de SAD-01 aún muestra 6 desplegables. | Se reemplaza por esta vista al regenerar SAD-01. |

## Historial

| Versión | Fecha | Cambio |
|---|---|---|
| 1.0 | 2026-12-09 | Diagrama de despliegue UML 2.5 en draw.io, sobre el stack de SAD-05. |
| 1.1 | 2026-12-09 | Mismo diagrama ajustado al stack de SAD-04 (decisión D-07 de REV-04). |
| 1.2 | 2026-12-09 | Se rehace como modelo ArchiMate en Archi (`Archi/despliegue-july.archimate`, su exportación Open Exchange y la imagen de la vista). Se retiran el `.drawio` y el PNG del diagrama UML. |
| 1.3 | 2026-12-09 | Vuelve el diagrama UML en draw.io, regenerado sobre el stack de SAD-04 y alineado con el modelo ArchiMate (sin directorio LDAP; plataforma de datos con PostgreSQL de July, PostgreSQL de WSO2 y pgBackRest). |
| 1.4 | 2026-12-10 | Vuelve al stack de SAD-05 al revertirse D-07: contenedores .NET 10 con ASP.NET Core (MS-03 con `Microsoft.Extensions.AI`), panel en Angular, Oracle de July y de WSO2 (TDE, AI Vector Search, RMAN, puerto TCPS 2484), Quartz.NET en lugar de BullMQ, Micro Integrator con Groovy y Jenkins en lugar de GitHub Actions. Mismos elementos y relaciones; cambian nombres y documentación en el modelo, la exportación y el `.drawio`. Los PNG quedan sin regenerar. |
| 1.5 | 2026-12-10 | Diagrama UML rehecho sobre las referencias `refe/`: cada línea va del puerto del componente que consume a la interfaz (bola y socket) del que provee, con su protocolo y su puerto; Identity Server y API Manager en servidores separados (cada uno con su base), Micro Integrator como ESB y una base de datos Oracle por microservicio. PNG UML regenerado. El modelo ArchiMate queda pendiente de alinear. |
| 1.6 | 2026-12-10 | Modelo ArchiMate alineado con el diagrama UML v1.5: nodos propios para API Manager, identidad y ESB (antes `namespace wso2`); `BD de API Manager` y `BD de identidad` en Oracle de WSO2; una base por microservicio en Oracle de July (13 artefactos asociados a su pod). 190 elementos y 214 relaciones. Exportación Open Exchange e imagen regeneradas con Archi 5.10 (exportación validada). |
| 1.7 | 2026-12-10 | Kubernetes para administrar los micros, en el diagrama UML y en el modelo: plano de control (×3) con `kube-apiserver`, `etcd`, `kube-scheduler` y `kube-controller-manager`; `kube-system` con `metrics-server` y `CoreDNS`; agentes de los nodos de trabajo; y por micro, Deployment, Service ClusterIP `:8080`, HPA, ConfigMap y Secret. Jenkins despliega por `kube-apiserver`. Preguntas frecuentes en `BD ms02` (MS-02 se las pasa a MS-03, que sigue sin base). 219 elementos y 251 relaciones; exportación e imágenes regeneradas. |
| 1.8 | 2026-12-10 | Diagrama UML sin conexiones que salgan de un nodo: cada micro consume Vault y OpenTelemetry desde su componente; `containerd` (agentes de cada nodo de trabajo) descarga las imágenes del registro y NodeLocal DNSCache consume CoreDNS. PNG UML regenerado. |
| 1.9 | 2026-12-10 | Diagrama UML sin tramos compartidos: un puerto, un carril y una llegada por conexión; RabbitMQ, Redis y OpenTelemetry ofrecen su interfaz por un puerto por servicio; External Secrets Operator en `kube-system` copia los secretos de Vault a los Secret (los micros ya no llaman a Vault). PNG UML regenerado. El modelo ArchiMate aún no tiene el External Secrets Operator ni NodeLocal DNSCache. |
| 1.10 | 2026-12-22 | Nueva propuesta de despliegue agrupado en Kubernetes (`diagrama-de-despliegue-july-kubernetes.drawio` y su PNG): 7 Deployments en 3 nodos de trabajo y una base Oracle por contenedor con datos (6). El diagrama vigente y el modelo ArchiMate no cambian. |
