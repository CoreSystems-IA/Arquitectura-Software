# Backlog de épicas e historias de usuario por rol

| Campo | Valor |
|---|---|
| **ID** | PLA-02 |
| **Versión** | 1.4 |
| **Fecha** | 2026-12-24 |
| **Estado** | Borrador |
| **Deriva de** | CU-06, CU-08, CAP-03, CAP-06, SAD-03, SAD-07, SAD-09, INF-01 a INF-06 |
| **Relacionado con** | El proyecto SCRUM de Jira (CoreSystems-IA), REV-04, SAD-02, SAD-05, DAT-01, PRO-01 |

## 1. Objetivo

Repartir el trabajo pendiente de July en épicas e historias de usuario por cada uno de los seis roles del equipo (UX-UI, Base de datos, Seguridad, Frontend, Backend y Arquitecto de Software), a partir de lo que ya está en el repositorio: casos de uso (CU-06, CU-08), microservicios (SAD-03), etapas del monorrepositorio (SAD-07) y los informes de cada rol (INF-01 a INF-06). Cada épica e historia existe en Jira con la misma clave que se cita aquí.

## 2. Cómo se usa

- **Jira es la fuente del estado.** Este documento fija el alcance y la trazabilidad; el avance (Por hacer, En curso, Hecho) se lleva en el [tablero de Jira](https://coresystems-ia.atlassian.net/jira/software/projects/SCRUM/boards).
- **Etiqueta por rol.** Cada épica e historia lleva la etiqueta de su rol (`arquitecto-software`, `backend`, `base-de-datos`, `seguridad`, `frontend`, `ux-ui`), así cada rol filtra su trabajo con `labels = <etiqueta>`.
- **Ramas enlazadas.** Una rama cuyo nombre empieza con la clave (por ejemplo, `SCRUM-32-recibir-mensajes-whatsapp`) queda enlazada a la historia por la integración GitHub for Atlassian.
- **Orden de construcción.** Las historias de código esperan a que se retomen las etapas 0-B y 0-C de SAD-07 (épica SCRUM-6); hasta entonces solo avanzan las de documentación, diseño y decisiones.
- **Identificador interno.** `ROL-En.Hm` (por ejemplo, `BE-E1.H2`) aparece al final de la descripción de cada historia en Jira y en las tablas de abajo.

## 3. Resumen

| Rol | Etiqueta | Responsable | Épicas | Historias | Informe |
|---|---|---|---|---|---|
| Arquitecto de Software | `arquitecto-software` | Carlos Sánchez | 3 | 10 | INF-01 |
| Backend | `backend` | Juan Sebastián Cueva | 3 | 19 | INF-02 |
| Base de datos | `base-de-datos` | Aaron Robles | 3 | 10 | INF-05 |
| Seguridad | `seguridad` | Alex Santiago (iSkrAaleh v en Jira) | 3 | 10 | INF-06 |
| Frontend | `frontend` | Jean Pool Zapata | 2 | 11 | INF-03 |
| UX-UI | `ux-ui` | Luis Alejandro Aguilar Solano | 3 | 11 | INF-04 |
| **Total** | | | **17** | **71** | |

Épicas: SCRUM-5 a SCRUM-21. Historias: SCRUM-22 a SCRUM-90, SCRUM-93 y SCRUM-94. Los nombres de los microservicios son los de CAP-03 (vista Microservicios por capacidad) y del diagrama de despliegue (SAD-09): cada historia que toca un microservicio lo cita como `MS-NN Nombre`, y el nivel 3 de cada caso de uso se asigna al microservicio que lo realiza según SAD-03 v1.5.

## 4. Arquitecto de Software

Responsable: Carlos Sánchez · Etiqueta de Jira: `arquitecto-software` · Informe del rol: INF-01

### ARQ-E1 · Gobierno de la arquitectura y trazabilidad ([SCRUM-5](https://coresystems-ia.atlassian.net/browse/SCRUM-5))

Mantener la cadena de trazabilidad (CAP-03 → CU-08 → CLS-01 → SEC/ROB → LIN-01 → DAT-01 → SAD-03) coherente y verificada mientras el sistema se construye.

**Trazabilidad:** INF-01, REV-04, REV-02, SAD-01

| Historia | Jira | Como… quiero… para… | Criterios de aceptación | Trazabilidad |
|---|---|---|---|---|
| ARQ-E1.H1 · Cerrar las inconsistencias altas abiertas de REV-04 | [SCRUM-22](https://coresystems-ia.atlassian.net/browse/SCRUM-22) | Como arquitecto de software, quiero resolver las inconsistencias de prioridad alta que siguen abiertas en REV-04, para que la documentación no se contradiga antes de construir. | • Cada inconsistencia alta de REV-04 queda corregida o con una decisión registrada<br>• REV-04 actualiza el estado de cada hallazgo<br>• Documentacion/README.md registra los cambios | REV-04, REV-03 |
| ARQ-E1.H2 · Mantener en verde la verificación de trazabilidad | [SCRUM-23](https://coresystems-ia.atlassian.net/browse/SCRUM-23) | Como arquitecto de software, quiero que verificar-trazabilidad.py pase las reglas V1 a V10, V14 y V15 en cada cambio, para detectar a tiempo cualquier ruptura de la cadena. | • El script corre sin errores en main<br>• Las reglas V9 a V15 propuestas en REV-04 quedan implementadas o descartadas con motivo<br>• Se documenta cómo correrlo en el README de Documentacion | REV-02, REV-04 |
| ARQ-E1.H3 · Actualizar el SAD con la vista física vigente | [SCRUM-24](https://coresystems-ia.atlassian.net/browse/SCRUM-24) | Como arquitecto de software, quiero que SAD-01 refleje SAD-09 v1.9 y el stack de SAD-05, para entregar un documento de arquitectura único y al día. | • SAD-01 cita SAD-09 v1.9 y sus figuras<br>• Las decisiones DA y DO vigentes aparecen en SAD-01<br>• Nueva versión registrada en Documentacion/README.md | SAD-01, SAD-09, SAD-05 |
| ARQ-E1.H4 · Resolver las decisiones pendientes del monorrepositorio | [SCRUM-25](https://coresystems-ia.atlassian.net/browse/SCRUM-25) | Como arquitecto de software, quiero cerrar los pendientes PO de SAD-07 (shared library, migraciones, traducción a Oracle), para desbloquear las etapas 0-B y 1. | • Cada pendiente PO tiene decisión, responsable y fecha<br>• PO-09 queda asignado al rol de Base de datos<br>• SAD-07 actualiza su tabla de decisiones | SAD-07 (PO-02, PO-04, PO-05, PO-09) |

### ARQ-E2 · Etapa 0 del monorrepositorio: configuración y base común ([SCRUM-6](https://coresystems-ia.atlassian.net/browse/SCRUM-6))

Retomar y aprobar las etapas 0-B (configuración) y 0-C (base común de código) de SAD-07 para poder empezar a construir microservicios.

**Trazabilidad:** SAD-07 sección 10, SAD-06

| Historia | Jira | Como… quiero… para… | Criterios de aceptación | Trazabilidad |
|---|---|---|---|---|
| ARQ-E2.H1 · Revisar y aprobar la configuración 0-B | [SCRUM-26](https://coresystems-ia.atlassian.net/browse/SCRUM-26) | Como arquitecto de software, quiero revisar la versión en pausa de 0-B (Makefile, hooks, Jenkinsfile, infraestructura local), para que el equipo arranque con una configuración aprobada. | • make prepare y make check terminan sin errores<br>• Los tres hooks de Husky están activos<br>• El Jenkinsfile pasa en una solicitud de cambio<br>• SAD-07 marca 0-B como aprobada | SAD-07 pasos 0-B.1 a 0-B.5 |
| ARQ-E2.H2 · Revisar y aprobar la base común 0-C | [SCRUM-27](https://coresystems-ia.atlassian.net/browse/SCRUM-27) | Como arquitecto de software, quiero revisar BuildingBlocks, Shared, Aspire y Contracts, para que todos los microservicios partan de la misma base. | • dotnet build July.slnx compila<br>• dotnet test corre<br>• Las reglas de dependencia L1 a L5 de SAD-06 tienen prueba | SAD-07 pasos 0-C.1 y 0-C.2, SAD-06 |
| ARQ-E2.H3 · Definir los contratos de eventos entre microservicios | [SCRUM-28](https://coresystems-ia.atlassian.net/browse/SCRUM-28) | Como arquitecto de software, quiero publicar en src/Contracts los eventos de SAD-03 (MensajeRecibido, LeadPrecalificado, LeadSincronizado, etc.), para que los equipos de backend trabajen en paralelo sin romperse. | • Cada evento de SAD-03 tiene esquema versionado<br>• Cada evento indica productor y consumidores<br>• Hay una prueba de contrato por evento | SAD-03 sección 2, SAD-06 |

### ARQ-E3 · Integración de punta a punta por flujo de valor ([SCRUM-7](https://coresystems-ia.atlassian.net/browse/SCRUM-7))

Comprobar que cada flujo de valor de CU-08 funciona de punta a punta con sus microservicios desplegados por separado (criterio de las etapas 1 a 4 de SAD-07).

**Trazabilidad:** SAD-07 sección 10, CU-08, PRO-01

| Historia | Jira | Como… quiero… para… | Criterios de aceptación | Trazabilidad |
|---|---|---|---|---|
| ARQ-E3.H1 · Prueba E2E del flujo 1: atracción y primer contacto | [SCRUM-29](https://coresystems-ia.atlassian.net/browse/SCRUM-29) | Como coordinador del equipo, quiero una prueba de punta a punta del flujo 1 con MS-01 a MS-05 desplegados, para dar por terminada la etapa 1. | • La prueba recorre los pasos 1 a 34 de CU-08 y sus alternativos<br>• Usa el guion de pruebas de PRO-01<br>• Corre en la tubería de Jenkins | CU-08 flujo 1, SAD-07 etapa 1 |
| ARQ-E3.H2 · Prueba E2E del flujo 2: captura, simulación y precalificación | [SCRUM-30](https://coresystems-ia.atlassian.net/browse/SCRUM-30) | Como coordinador del equipo, quiero una prueba de punta a punta del flujo 2 con MS-06 a MS-10, para dar por terminada la etapa 2. | • Cubre los resultados APTO, A_REVISAR y NO_APTO<br>• Comprueba la cuota contra el cálculo de referencia<br>• Corre en la tubería de Jenkins | CU-08 flujo 2, SAD-07 etapa 2 |
| ARQ-E3.H3 · Prueba E2E del flujo 3: entrega, seguimiento y conversión | [SCRUM-31](https://coresystems-ia.atlassian.net/browse/SCRUM-31) | Como coordinador del equipo, quiero una prueba de punta a punta del flujo 3 con MS-11 a MS-13, el BFF y el panel, para dar por terminada la etapa 3. | • El lead llega al CRM simulado y a un asesor<br>• Se prueba el reintento ante fallo del CRM<br>• La bitácora de MS-14 Auditoría y trazabilidad reconstruye el recorrido del lead | CU-08 flujo 3, SAD-07 etapas 3 y 4 |

## 5. Backend

Responsable: Juan Sebastián Cueva · Etiqueta de Jira: `backend` · Informe del rol: INF-02

### BE-E1 · Flujo 1: atracción y primer contacto (MS-01 a MS-05) ([SCRUM-8](https://coresystems-ia.atlassian.net/browse/SCRUM-8))

Construir los microservicios del flujo de valor 1: recibir el mensaje del prospecto, responderle en menos de 2 minutos, pedir el consentimiento y registrar el lead.

**Trazabilidad:** CU-06 flujo 1, CU-08, SAD-03 (MS-01 a MS-05), INF-02, CAP-03 (vista Microservicios por capacidad), SAD-09

| Historia | Jira | Como… quiero… para… | Criterios de aceptación | Trazabilidad |
|---|---|---|---|---|
| BE-E1.H1 · MS-01 Canales: recibir y unificar mensajes de WhatsApp y del widget | [SCRUM-32](https://coresystems-ia.atlassian.net/browse/SCRUM-32) | Como prospecto, quiero que July reciba mi mensaje por WhatsApp o por la web sin perderse ni duplicarse, para ser atendido por el canal que prefiero. | • El webhook responde de inmediato y deja el mensaje en la cola de entrada<br>• Los duplicados por idExterno se descartan en Redis<br>• Ambos canales producen el mismo formato de mensaje y publican MensajeRecibido<br>• En picos el mensaje se encola y el prospecto recibe el tiempo de espera<br>• Cada conversación queda con su campaña de origen, o como origen directo, y se avisa al Equipo de marketing | CU 1.1.1.1, 1.1.1.2, 1.1.1.3, 1.1.2.1, 1.1.2.2 · MS-01 Canales |
| BE-E1.H2 · MS-02 Conversación: orquestar el saludo, el menú y la derivación a un asesor | [SCRUM-33](https://coresystems-ia.atlassian.net/browse/SCRUM-33) | Como prospecto, quiero recibir un saludo y un menú en menos de 2 minutos y poder pedir un asesor humano, para resolver mi duda sin esperar. | • Con cada MensajeRecibido MS-02 Conversación decide el siguiente paso<br>• Usa el guion y el menú vigentes publicados por el Administrador del asistente<br>• La derivación pasa el contexto de la conversación al asesor<br>• Cuando el asesor acepta el lead, recibe la conversación con su historial y la ficha, y se avisa al prospecto<br>• Se publican ConversacionIniciada y ConversacionDerivada | CU 1.2.1.1, 1.2.1.3, 3.2.1.3 · MS-02 Conversación |
| BE-E1.H3 · MS-03 Comprensión del lenguaje: detectar la intención de crédito con el modelo de lenguaje | [SCRUM-34](https://coresystems-ia.atlassian.net/browse/SCRUM-34) | Como prospecto, quiero que July entienda qué crédito necesito aunque lo escriba con mis palabras, para no tener que navegar menús largos. | • El servicio es sin estado y es el único que llama al proveedor de LLM<br>• Devuelve intención y valores extraídos (monto, plazo, destino) validados contra las palabras clave de MS-08 Catálogo de productos<br>• No calcula ni decide nada<br>• Publica IntencionDetectada | CU 1.2.2.1 · MS-03 Comprensión del lenguaje |
| BE-E1.H4 · MS-04 Prospectos y consentimiento: registrar el consentimiento y reconocer si es socio | [SCRUM-35](https://coresystems-ia.atlassian.net/browse/SCRUM-35) | Como prospecto, quiero aceptar el aviso de privacidad y que July sepa si ya soy socio, para que mis datos se traten con mi permiso y me ofrezcan lo que me corresponde. | • El consentimiento guarda la versión del aviso, el canal y la fecha<br>• Sin consentimiento no se piden datos personales (regla R1)<br>• Captura la identidad y el contacto del prospecto y valida la cédula en el sistema core<br>• La consulta al sistema core devuelve condición de socio y fecha de ingreso<br>• Cédula y teléfono se guardan cifrados | CU 1.2.1.2, 1.2.2.2, 2.1.1.1 · MS-04 Prospectos y consentimiento |
| BE-E1.H5 · MS-05 Leads: registrar el lead y entregar el número de seguimiento | [SCRUM-36](https://coresystems-ia.atlassian.net/browse/SCRUM-36) | Como prospecto, quiero recibir un número de seguimiento de mi solicitud, para poder retomarla después. | • MS-05 Leads es el único que escribe Lead y su EstadoLead<br>• Se publica LeadRegistrado<br>• Con PrecalificacionEmitida pasa el lead a PRECALIFICADO y publica LeadPrecalificado, que activa MS-11 Entrega de oportunidades<br>• El prospecto recibe el número de seguimiento en el mismo canal | CU 1.2.2.3 · MS-05 Leads |

### BE-E2 · Flujo 2: captura, simulación y precalificación (MS-06 a MS-10) ([SCRUM-9](https://coresystems-ia.atlassian.net/browse/SCRUM-9))

Construir los microservicios del flujo de valor 2: capturar el perfil conversando, simular la cuota, consultar el catálogo, precalificar con reglas y agendar la cita.

**Trazabilidad:** CU-06 flujo 2, CU-08, SAD-03 (MS-06 a MS-10), INF-02, CAP-03 (vista Microservicios por capacidad), SAD-09

| Historia | Jira | Como… quiero… para… | Criterios de aceptación | Trazabilidad |
|---|---|---|---|---|
| BE-E2.H1 · MS-06 Solicitud de crédito: capturar y validar la solicitud de crédito | [SCRUM-37](https://coresystems-ia.atlassian.net/browse/SCRUM-37) | Como prospecto, quiero dar mis ingresos, actividad, monto, plazo y destino conversando, para no llenar formularios largos. | • Se validan formatos y rangos con las reglas de la línea en MS-08 Catálogo de productos<br>• La cédula se valida en el core a través de MS-04 Prospectos y consentimiento<br>• Se publica SolicitudConfirmada | CU 2.1.1.2, 2.1.1.3, 2.1.2.1 · MS-06 Solicitud de crédito (2.1.1.1 Captura conversacional la realiza MS-04 Prospectos y consentimiento) |
| BE-E2.H2 · MS-02 Conversación: guardar el avance y retomar la conversación abandonada | [SCRUM-38](https://coresystems-ia.atlassian.net/browse/SCRUM-38) | Como prospecto, quiero retomar mi solicitud donde la dejé, para no repetir datos si me interrumpen. | • El avance se guarda en cada paso<br>• Una conversación sin actividad pasa a abandonada y se publica ConversacionAbandonada<br>• Al volver, July retoma desde el último paso y publica ConversacionRetomada | CU 2.1.2.2, 2.1.2.3 · MS-02 Conversación |
| BE-E2.H3 · MS-07 Simulación financiera: simular la cuota, el total a pagar y comparar escenarios | [SCRUM-39](https://coresystems-ia.atlassian.net/browse/SCRUM-39) | Como prospecto, quiero ver mi cuota, la tabla de amortización y el total a pagar con distintos montos y plazos, para decidir con información clara. | • El cálculo usa aritmética decimal exacta<br>• La tasa y la versión vienen de MS-08 Catálogo de productos y se copian en la simulación<br>• Se pueden comparar al menos dos escenarios<br>• Se publica SimulacionCalculada | CU 2.2.1.1 a 2.2.1.3 · MS-07 Simulación financiera |
| BE-E2.H4 · MS-08 Catálogo de productos: publicar el catálogo de líneas de crédito versionado | [SCRUM-40](https://coresystems-ia.atlassian.net/browse/SCRUM-40) | Como área de productos y crédito, quiero publicar líneas, tasas, plazos, montos y requisitos con una sola versión vigente, para que July siempre ofrezca condiciones correctas. | • Solo hay una versión vigente por línea<br>• La tasa no se edita en el catálogo: llega de la base de conocimiento y genera una versión nueva de la línea<br>• Cada línea publica las palabras clave que usa MS-03 Comprensión del lenguaje para validar la intención<br>• Los requisitos por línea se pueden consultar desde la conversación<br>• Un cambio publica CatalogoPublicado | CU 2.2.2.1 a 2.2.2.3, 2.3.2.2 · MS-08 Catálogo de productos |
| BE-E2.H5 · MS-09 Precalificación: precalificar con reglas y explicar el resultado | [SCRUM-41](https://coresystems-ia.atlassian.net/browse/SCRUM-41) | Como prospecto, quiero saber si soy apto, a revisar o no apto y por qué, para entender mis opciones sin confundirlo con una aprobación. | • Evalúa capacidad de pago, edad, actividad y condición de socio con reglas versionadas<br>• El resultado guarda la versión de la regla y su explicación (LOPDP art. 20)<br>• A_REVISAR abre un caso para el Comité de crédito<br>• Se publica PrecalificacionEmitida | CU 2.3.1.1 a 2.3.1.3, 2.3.2.1 · MS-09 Precalificación |
| BE-E2.H6 · MS-10 Agenda y citas: agendar la cita en una agencia | [SCRUM-42](https://coresystems-ia.atlassian.net/browse/SCRUM-42) | Como prospecto, quiero reservar una cita en la agencia más cercana, para presentar mis documentos con un asesor. | • Usa los horarios que publica el Personal de agencia<br>• Se puede reservar, confirmar y reprogramar<br>• Se publican CitaReservada y CitaReprogramada | CU 2.3.2.3 · MS-10 Agenda y citas |
| BE-E2.H7 · MS-02 Conversación: proponer, aprobar y publicar valores de la base de conocimiento | [SCRUM-94](https://coresystems-ia.atlassian.net/browse/SCRUM-94) | Como administrador del asistente, quiero proponer un valor que cambió por una regulación y que el área de productos y crédito lo apruebe, para que July responda y simule con el valor vigente. | • La propuesta no cambia lo que July responde hasta que se aprueba<br>• Quien aprueba no puede ser quien propone<br>• Al aprobar queda una versión nueva y la anterior se conserva<br>• Al rechazar sigue vigente el valor anterior<br>• Se publica ValorPublicado y MS-13 avisa a quien debe aprobar | CU 2.2.2.2 (A10 y A11 del flujo 2) · MS-02 Conversación |

### BE-E3 · Flujo 3: entrega, seguimiento y trazabilidad (MS-11 a MS-14) ([SCRUM-10](https://coresystems-ia.atlassian.net/browse/SCRUM-10))

Construir la entrega de oportunidades al CRM (MS-11, capacidad 3.1), la asignación y el seguimiento hasta el cierre (MS-12 y MS-13, capacidad 3.2) y la bitácora de auditoría (MS-14, capacidad 4.2 Trazabilidad de la atención).

**Trazabilidad:** CU-06 flujo 3, CU-08, SAD-03 (MS-11 a MS-14), INF-02, CAP-03 (vista Microservicios por capacidad), SAD-09

| Historia | Jira | Como… quiero… para… | Criterios de aceptación | Trazabilidad |
|---|---|---|---|---|
| BE-E3.H1 · MS-11 Entrega de oportunidades: generar la ficha del lead y su prioridad | [SCRUM-43](https://coresystems-ia.atlassian.net/browse/SCRUM-43) | Como asesor comercial, quiero recibir una ficha con datos, simulación, resultado e historial y su prioridad, para atender primero a los leads más prometedores. | • Se activa con LeadPrecalificado<br>• La prioridad (caliente, tibio, frío) sale de la regla de tipo PRIORIDAD<br>• Se publican FichaGenerada y PrioridadCalculada | CU 3.1.1.1 a 3.1.1.3 · MS-11 Entrega de oportunidades |
| BE-E3.H2 · MS-11 Entrega de oportunidades: sincronizar el lead con el CRM con reintentos | [SCRUM-44](https://coresystems-ia.atlassian.net/browse/SCRUM-44) | Como jefe comercial, quiero que cada lead llegue al CRM sin duplicados aunque el CRM falle, para no perder oportunidades. | • Usa bandeja de salida (outbox) y reintentos<br>• Controla duplicados con el mapeo idCRM<br>• Al sincronizar publica LeadSincronizado, que activa MS-12 Asignación y seguimiento<br>• Si se agotan los reintentos publica SincronizacionFallida y se avisa al jefe comercial | CU 3.1.2.1 a 3.1.2.3 · MS-11 Entrega de oportunidades |
| BE-E3.H3 · MS-12 Asignación y seguimiento: asignar el lead a un asesor y vigilar los plazos | [SCRUM-45](https://coresystems-ia.atlassian.net/browse/SCRUM-45) | Como jefe comercial, quiero que cada lead se asigne por agencia, producto y carga y que no se quede sin atender, para cumplir los tiempos de respuesta. | • Se activa con LeadSincronizado y publica AsesorAsignado<br>• El aviso al asesor lo envía MS-13 Notificaciones (3.2.1.2), a pedido de MS-12<br>• Los recordatorios y reactivaciones se programan con temporizadores | CU 3.2.1.1, 3.2.2.1 · MS-12 Asignación y seguimiento (3.2.1.2 Notificación al asesor la realiza MS-13 Notificaciones) |
| BE-E3.H4 · Confirmar la cita y registrar el cierre del lead | [SCRUM-46](https://coresystems-ia.atlassian.net/browse/SCRUM-46) | Como asesor comercial, quiero confirmar la cita y registrar el resultado final del lead, para que el CRM y July tengan el mismo estado. | • MS-10 Agenda y citas confirma la cita y publica CitaConfirmada<br>• MS-05 Leads registra el cierre y publica LeadCerrado<br>• MS-11 Entrega de oportunidades envía el estado final al CRM | CU 3.2.2.2, 3.2.2.3 · MS-10 Agenda y citas, MS-05 Leads, MS-11 Entrega de oportunidades |
| BE-E3.H5 · MS-13 Notificaciones: enviar las notificaciones internas | [SCRUM-47](https://coresystems-ia.atlassian.net/browse/SCRUM-47) | Como asesor comercial, quiero recibir avisos de leads nuevos, citas y derivaciones, para actuar a tiempo. | • Envía avisos a asesores, agencias, jefe comercial y Delegado de protección de datos<br>• Registra cada envío y cada falla<br>• Publica NotificacionEnviada y NotificacionFallida | CU 3.2.1.2 Notificación al asesor (capacidad propia); apoya con el envío a 1.2.1.3, 3.2.2.1, 3.2.2.2 y la regla R2 · MS-13 Notificaciones |
| BE-E3.H6 · MS-14 Auditoría y trazabilidad: registrar la bitácora de auditoría encadenada | [SCRUM-48](https://coresystems-ia.atlassian.net/browse/SCRUM-48) | Como delegado de protección de datos, quiero una bitácora inalterable de todo lo que pasó con cada lead, para demostrar el cumplimiento y reconstruir el embudo. | • Escucha los eventos de todos los servicios<br>• Cada registro se encadena con SHA-256 y es de solo inserción<br>• Permite reconstruir el recorrido de un lead y el embudo | 4.2 Trazabilidad de la atención (sin nivel 3) · SA-24 · MS-14 Auditoría y trazabilidad · LIN-01 brechas B-03 y B-04 |
| BE-E3.H7 · BFF del panel: unir las bandejas de los servicios y enmascarar los datos por rol | [SCRUM-93](https://coresystems-ia.atlassian.net/browse/SCRUM-93) | Como colaborador de la cooperativa, quiero que el panel reúna los leads, las conversaciones, las citas y la configuración que corresponden a mi rol, para trabajar desde un solo lugar. | • Une las consultas a MS-02 Conversación, MS-05 Leads, MS-10 Agenda y citas y MS-12 Asignación y seguimiento<br>• Enmascara los datos personales según el rol<br>• Mantiene el panel actualizado en tiempo real con SignalR<br>• Consulta la configuración publicada en su servicio dueño (MS-02, MS-08, MS-09, MS-11 y MS-12)<br>• Es lo único que el panel consume detrás del gateway y se despliega con su propia imagen (bff-panel) | SAD-06 (secciones 4 y 11), SAD-07 etapa 3, SAD-09, CLS-02 PanelCooperativa · src/Bffs/Panel.Bff |

## 6. Base de datos

Responsable: Aaron Robles · Etiqueta de Jira: `base-de-datos` · Informe del rol: INF-05

### BD-E1 · Modelo de datos en Oracle por microservicio ([SCRUM-11](https://coresystems-ia.atlassian.net/browse/SCRUM-11))

Traducir el modelo de referencia DAT-02 (PostgreSQL, un solo esquema) a Oracle con un esquema por microservicio, como pide SAD-05 y el pendiente PO-09 de SAD-07.

**Trazabilidad:** DAT-01 sección 7.5, DAT-02, SAD-05 sección 6.2, SAD-07 (PO-09), INF-05

| Historia | Jira | Como… quiero… para… | Criterios de aceptación | Trazabilidad |
|---|---|---|---|---|
| BD-E1.H1 · Escribir el DDL de Oracle por esquema | [SCRUM-49](https://coresystems-ia.atlassian.net/browse/SCRUM-49) | Como responsable de base de datos, quiero un script DDL de Oracle por cada esquema de microservicio, para que cada servicio tenga solo sus tablas. | • Cada tabla de DAT-01 está en el esquema de su dueño según SAD-03<br>• Los tipos siguen el mapeo de SAD-05<br>• El DDL se prueba en un Oracle local | DAT-01 7.5, DAT-02, SAD-05 6.2 · PO-09 |
| BD-E1.H2 · Reemplazar las claves foráneas entre esquemas | [SCRUM-50](https://coresystems-ia.atlassian.net/browse/SCRUM-50) | Como responsable de base de datos, quiero sustituir las 24 claves foráneas entre servicios por identificadores y eventos, para que los microservicios no dependan de la base de otro. | • Ninguna FK cruza de un esquema a otro<br>• Cada referencia sustituida indica el evento que la mantiene<br>• DAT-01 documenta el cambio | DAT-01 7.5, SAD-03 criterio C3 |
| BD-E1.H3 · Crear usuarios por esquema y el arranque de la base local | [SCRUM-51](https://coresystems-ia.atlassian.net/browse/SCRUM-51) | Como desarrollador, quiero levantar Oracle con sus usuarios y esquemas con un comando, para probar los servicios en mi máquina. | • deployments/configs/oracle/init crea un usuario por esquema con privilegios mínimos<br>• make infra-up levanta Oracle listo para usar<br>• Se documenta en el README de la carpeta | SAD-07 paso 0-B.3 |
| BD-E1.H4 · Definir la estrategia de migraciones | [SCRUM-52](https://coresystems-ia.atlassian.net/browse/SCRUM-52) | Como responsable de base de datos, quiero decidir dónde y cómo se versionan las migraciones de cada esquema, para que los cambios de base sean repetibles. | • La decisión cierra PO-04 en SAD-07<br>• Cada servicio aplica sus migraciones al desplegarse<br>• Hay una migración inicial por esquema | SAD-07 PO-04 |

### BD-E2 · Integridad, versionado y auditoría de los datos ([SCRUM-12](https://coresystems-ia.atlassian.net/browse/SCRUM-12))

Garantizar que la configuración versionada, la bitácora de eventos y las proyecciones de lectura conserven la evidencia de cada decisión.

**Trazabilidad:** DAT-01, LIN-01, INF-05

| Historia | Jira | Como… quiero… para… | Criterios de aceptación | Trazabilidad |
|---|---|---|---|---|
| BD-E2.H1 · Versionar la configuración con una sola versión vigente | [SCRUM-53](https://coresystems-ia.atlassian.net/browse/SCRUM-53) | Como área de productos y crédito, quiero que cada línea, regla y plantilla tenga historial y una sola versión vigente, para saber qué condición se aplicó a cada prospecto. | • Índices únicos parciales (o su equivalente en Oracle) impiden dos versiones vigentes<br>• Una versión publicada no se puede modificar<br>• La simulación y la precalificación guardan la versión usada | DAT-01, CLS-01 Configuracion |
| BD-E2.H2 · Proteger la bitácora de eventos contra cambios | [SCRUM-54](https://coresystems-ia.atlassian.net/browse/SCRUM-54) | Como delegado de protección de datos, quiero que la tabla evento no se pueda modificar ni borrar, para que la auditoría sea confiable. | • Triggers en Oracle rechazan UPDATE y DELETE<br>• La huella SHA-256 encadena cada registro<br>• Existe una función que verifica la cadena | DAT-01 tabla evento, MS-14 Auditoría y trazabilidad |
| BD-E2.H3 · Construir las proyecciones de lectura | [SCRUM-55](https://coresystems-ia.atlassian.net/browse/SCRUM-55) | Como asesor comercial, quiero consultar la ficha del lead y la carga de asesores sin cruzar servicios, para que el panel responda rápido. | • v_ficha_lead y v_asesor_carga existen como modelos de lectura<br>• Se actualizan a partir de eventos<br>• Hay una proyección del embudo de captación | DAT-01 vistas, SAD-03: MS-11 Entrega de oportunidades (v_ficha_lead), MS-12 Asignación y seguimiento (v_asesor_carga), MS-14 Auditoría y trazabilidad (embudo) |

### BD-E3 · Protección de datos personales en la base ([SCRUM-13](https://coresystems-ia.atlassian.net/browse/SCRUM-13))

Aplicar en la persistencia los controles de la LOPDP: cifrado, retención, supresión y datos de prueba que no expongan personas reales.

**Trazabilidad:** SAD-02, DAT-01, INF-05, INF-06

| Historia | Jira | Como… quiero… para… | Criterios de aceptación | Trazabilidad |
|---|---|---|---|---|
| BD-E3.H1 · Cifrar cédula y teléfono por columna | [SCRUM-56](https://coresystems-ia.atlassian.net/browse/SCRUM-56) | Como prospecto, quiero que mi cédula y mi teléfono se guarden cifrados, para que no se filtren si alguien accede a la base. | • El cifrado se hace en la aplicación con llaves en HashiCorp Vault<br>• Oracle TDE cifra los datos en reposo<br>• Las búsquedas por cédula usan un hash, no el texto | SAD-02, INF-05, MS-04 Prospectos y consentimiento |
| BD-E3.H2 · Definir retención y supresión de datos | [SCRUM-57](https://coresystems-ia.atlassian.net/browse/SCRUM-57) | Como delegado de protección de datos, quiero plazos de retención y un procedimiento de supresión cuando se retira el consentimiento, para cumplir la LOPDP. | • Cada tabla con datos personales tiene plazo de retención<br>• ConsentimientoRetirado dispara la supresión o anonimización<br>• La bitácora conserva solo lo que la ley permite | LOPDP, MS-04 Prospectos y consentimiento (evento ConsentimientoRetirado) |
| BD-E3.H3 · Generar datos de prueba sintéticos | [SCRUM-58](https://coresystems-ia.atlassian.net/browse/SCRUM-58) | Como desarrollador, quiero un conjunto de datos de prueba sin personas reales, para probar los tres flujos sin riesgo. | • Los datos cubren APTO, A_REVISAR y NO_APTO<br>• No contienen cédulas reales<br>• Se cargan con un comando | PRO-01, CU-08 |

## 7. Seguridad

Responsable: Alex Santiago (iSkrAaleh v en Jira) · Etiqueta de Jira: `seguridad` · Informe del rol: INF-06

### SEG-E1 · Seguridad de los canales de entrada ([SCRUM-14](https://coresystems-ia.atlassian.net/browse/SCRUM-14))

Proteger las puertas de entrada de July (webhook de WhatsApp, widget web y modelo de lenguaje) contra suplantación, bots y abuso.

**Trazabilidad:** SAD-02, INF-06, CU 1.1.2.3

| Historia | Jira | Como… quiero… para… | Criterios de aceptación | Trazabilidad |
|---|---|---|---|---|
| SEG-E1.H1 · Verificar la firma del webhook y evitar repeticiones | [SCRUM-59](https://coresystems-ia.atlassian.net/browse/SCRUM-59) | Como responsable de seguridad, quiero que solo se acepten mensajes firmados por WhatsApp y dentro de su ventana de tiempo, para impedir leads falsos y costos de mensajería. | • Se verifica X-Hub-Signature-256 (HMAC-SHA256 del cuerpo crudo) en tiempo constante<br>• Se rechazan mensajes repetidos por idExterno o fuera de 5 minutos<br>• Cada rechazo queda como evento de seguridad | CU 1.1.2.3, flujo alternativo A3 · MS-01 Canales |
| SEG-E1.H2 · Proteger el widget contra bots | [SCRUM-60](https://coresystems-ia.atlassian.net/browse/SCRUM-60) | Como responsable de seguridad, quiero límites de uso y fricción proporcional en el widget web, para que los bots no llenen el embudo. | • El Traffic Manager de WSO2 limita peticiones por sesión e IP<br>• La fricción sube solo ante comportamiento sospechoso<br>• Se mide la tasa de leads falsos | SAD-02 niveles 0 a 4, CU 1.1.1.2 · Microservicios: MS-01 Canales |
| SEG-E1.H3 · Defender el modelo de lenguaje contra inyección de instrucciones | [SCRUM-61](https://coresystems-ia.atlassian.net/browse/SCRUM-61) | Como responsable de seguridad, quiero que el texto del prospecto no pueda cambiar el comportamiento de July, para evitar respuestas indebidas o fugas de datos. | • MS-03 Comprensión del lenguaje solo devuelve intención y valores, nunca acciones<br>• Las salidas se validan contra el catálogo antes de usarse<br>• Hay pruebas con ataques conocidos de inyección | MS-03 Comprensión del lenguaje, SAD-02 |

### SEG-E2 · Identidad y acceso de los colaboradores ([SCRUM-15](https://coresystems-ia.atlassian.net/browse/SCRUM-15))

Controlar quién entra al panel de la cooperativa y qué puede ver, y gestionar los secretos del sistema.

**Trazabilidad:** SAD-02, SAD-05, INF-06

| Historia | Jira | Como… quiero… para… | Criterios de aceptación | Trazabilidad |
|---|---|---|---|---|
| SEG-E2.H1 · Autenticar a los colaboradores con OIDC y MFA | [SCRUM-62](https://coresystems-ia.atlassian.net/browse/SCRUM-62) | Como colaborador de la cooperativa, quiero entrar al panel con mi cuenta y un segundo factor, para que nadie más use mi acceso. | • El panel usa OAuth 2.0 y OIDC con WSO2 Identity Server<br>• MFA es obligatorio para todos los roles<br>• Las sesiones expiran por inactividad | SAD-05, CLS-02 PanelCooperativa |
| SEG-E2.H2 · Autorizar por rol y por agencia | [SCRUM-63](https://coresystems-ia.atlassian.net/browse/SCRUM-63) | Como jefe comercial, quiero que cada colaborador vea solo los leads de su rol y su agencia, para proteger los datos personales. | • Los 8 roles de colaborador tienen permisos definidos<br>• Los servicios .NET validan el rol y la agencia en el servidor<br>• Hay pruebas de acceso denegado | SAD-02, MS-12 Asignación y seguimiento (perfil colaborador) |
| SEG-E2.H3 · Gestionar los secretos con Vault | [SCRUM-64](https://coresystems-ia.atlassian.net/browse/SCRUM-64) | Como responsable de seguridad, quiero que ninguna llave o contraseña esté en el código ni en la configuración, para evitar fugas de credenciales. | • Los secretos se leen de HashiCorp Vault mediante External Secrets<br>• Gitleaks bloquea commits con secretos<br>• Las llaves de cifrado se rotan | SAD-09, SAD-07 0-B.2 |

### SEG-E3 · Cumplimiento LOPDP y aseguramiento ([SCRUM-16](https://coresystems-ia.atlassian.net/browse/SCRUM-16))

Demostrar con evidencia que July cumple la LOPDP y los controles de OWASP ASVS 5.0 nivel 2.

**Trazabilidad:** SAD-02, INF-06

| Historia | Jira | Como… quiero… para… | Criterios de aceptación | Trazabilidad |
|---|---|---|---|---|
| SEG-E3.H1 · Guardar la evidencia del consentimiento | [SCRUM-65](https://coresystems-ia.atlassian.net/browse/SCRUM-65) | Como delegado de protección de datos, quiero una evidencia completa de cada consentimiento, para responder ante una auditoría. | • La evidencia incluye titular, finalidad, versión del aviso, canal, fecha e idExterno (ISO/IEC TS 27560)<br>• Se avisa al delegado según la regla R2<br>• El retiro del consentimiento queda registrado | CU 1.2.1.2, reglas R1 y R2 · Microservicios: MS-04 Prospectos y consentimiento |
| SEG-E3.H2 · Armar el caso de aseguramiento A1 a A10 | [SCRUM-66](https://coresystems-ia.atlassian.net/browse/SCRUM-66) | Como responsable de seguridad, quiero unir cada afirmación de seguridad con su control y su evidencia, para demostrar la seguridad y no solo declararla. | • Cada afirmación A1 a A10 tiene control ASVS y evidencia verificable<br>• El caso sigue ISO/IEC/IEEE 15026-2<br>• Se revisa en cada etapa | INF-06, SAD-02 |
| SEG-E3.H3 · Integrar el análisis de seguridad en Jenkins | [SCRUM-67](https://coresystems-ia.atlassian.net/browse/SCRUM-67) | Como responsable de seguridad, quiero que la tubería ejecute Gitleaks, Semgrep, Trivy, SonarQube y OWASP ZAP, para detectar vulnerabilidades antes de desplegar. | • Cada herramienta corre en las solicitudes de cambio<br>• Un hallazgo crítico detiene la tubería<br>• Los reportes quedan guardados | SAD-07 sección 8, INF-06 |
| SEG-E3.H4 · Aplicar la verificación de identidad proporcional por etapa | [SCRUM-68](https://coresystems-ia.atlassian.net/browse/SCRUM-68) | Como responsable de seguridad, quiero que el nivel de verificación crezca según la etapa (0 a 4), para no poner fricción donde no hay nada que proteger. | • Cada etapa del flujo tiene su nivel según NIST SP 800-63-4<br>• El nivel se aplica en el servidor<br>• Se documenta en SAD-02 | SAD-02 |

## 8. Frontend

Responsable: Jean Pool Zapata · Etiqueta de Jira: `frontend` · Informe del rol: INF-03

### FE-E1 · Widget del prospecto (React) ([SCRUM-17](https://coresystems-ia.atlassian.net/browse/SCRUM-17))

Construir el widget web del prospecto en React 19 con TypeScript, incrustable en el sitio de la cooperativa, que consume solo las APIs del gateway WSO2.

**Trazabilidad:** INF-03, SAD-05, CU-08 flujos 1 y 2

| Historia | Jira | Como… quiero… para… | Criterios de aceptación | Trazabilidad |
|---|---|---|---|---|
| FE-E1.H1 · Widget incrustable con sesión de chat | [SCRUM-69](https://coresystems-ia.atlassian.net/browse/SCRUM-69) | Como prospecto, quiero abrir el chat desde cualquier página del sitio de la cooperativa, para hacer mi consulta sin instalar nada. | • Se empaqueta con Vite como elemento incrustable con Shadow DOM<br>• Obtiene el token de sesión y lo envía con cada mensaje<br>• Muestra estados de envío, espera y error | CU 1.1.1.2 · flujo alternativo A1 · Microservicios: MS-01 Canales |
| FE-E1.H2 · Saludo, aviso de privacidad y menú | [SCRUM-70](https://coresystems-ia.atlassian.net/browse/SCRUM-70) | Como prospecto, quiero ver el saludo, aceptar o rechazar el aviso y elegir una opción del menú, para empezar rápido y con confianza. | • El aviso tiene aceptación explícita y enlace al texto completo<br>• Sin aceptación no se piden datos<br>• El menú usa botones de respuesta rápida<br>• Hay un botón visible para hablar con un asesor | CU 1.2.1.1 a 1.2.1.3 · Microservicios: MS-02 Conversación, MS-04 Prospectos y consentimiento |
| FE-E1.H3 · Captura de datos con validación y resumen | [SCRUM-71](https://coresystems-ia.atlassian.net/browse/SCRUM-71) | Como prospecto, quiero dar mis datos con ayuda y ver un resumen para confirmar o corregir, para no equivocarme. | • Las validaciones de formato se muestran en línea<br>• La validación definitiva es del servidor<br>• El resumen permite corregir cualquier dato | CU 2.1.1.1 a 2.1.2.1 · Microservicios: MS-04 Prospectos y consentimiento, MS-06 Solicitud de crédito |
| FE-E1.H4 · Tarjeta de simulación y tabla de amortización | [SCRUM-72](https://coresystems-ia.atlassian.net/browse/SCRUM-72) | Como prospecto, quiero ver la cuota, el total a pagar y la tabla de amortización y comparar escenarios, para elegir el crédito que me conviene. | • Los valores vienen de MS-07 Simulación financiera y nunca se calculan en el navegador<br>• La tabla es accesible y se puede ampliar<br>• Se pueden comparar al menos dos escenarios | CU 2.2.1.1 a 2.2.2.3 · Microservicios: MS-07 Simulación financiera, MS-08 Catálogo de productos |
| FE-E1.H5 · Resultado de la precalificación y cita | [SCRUM-73](https://coresystems-ia.atlassian.net/browse/SCRUM-73) | Como prospecto, quiero ver mi resultado con su explicación, los documentos a preparar y agendar una cita, para saber qué sigue. | • APTO, A_REVISAR y NO_APTO se distinguen sin parecer una aprobación<br>• Se listan los documentos por línea<br>• Se puede reservar y reprogramar la cita | CU 2.3.2.1 a 2.3.2.3 · Microservicios: MS-08 Catálogo de productos, MS-09 Precalificación, MS-10 Agenda y citas |

### FE-E2 · Panel de la cooperativa (Angular) ([SCRUM-18](https://coresystems-ia.atlassian.net/browse/SCRUM-18))

Construir el panel de los colaboradores en Angular 21 con Angular Material, a través del BFF, para atender, configurar y supervisar.

**Trazabilidad:** INF-03, CLS-02 PanelCooperativa, SAD-05, CU-08 flujo 3

| Historia | Jira | Como… quiero… para… | Criterios de aceptación | Trazabilidad |
|---|---|---|---|---|
| FE-E2.H1 · Ingreso y navegación por rol | [SCRUM-74](https://coresystems-ia.atlassian.net/browse/SCRUM-74) | Como colaborador de la cooperativa, quiero entrar al panel y ver solo las secciones de mi rol, para trabajar sin distracciones. | • El ingreso usa el flujo OIDC de WSO2 Identity Server<br>• El menú cambia según los 8 roles<br>• Las rutas están protegidas también en el BFF | CLS-02, SAD-05 |
| FE-E2.H2 · Bandeja del asesor con la ficha del lead | [SCRUM-75](https://coresystems-ia.atlassian.net/browse/SCRUM-75) | Como asesor comercial, quiero ver mis leads asignados con su prioridad, ficha e historial, para preparar la llamada. | • La ficha distingue datos declarados de verificados<br>• Se ordena por prioridad y por plazo de atención<br>• Muestra el estado de sincronización con el CRM | CU 3.1.1.1 a 3.2.1.2 · Microservicios: MS-11 Entrega de oportunidades, MS-12 Asignación y seguimiento, MS-13 Notificaciones |
| FE-E2.H3 · Tomar la conversación con su historial | [SCRUM-76](https://coresystems-ia.atlassian.net/browse/SCRUM-76) | Como asesor comercial, quiero tomar la conversación del prospecto viendo todo lo que habló con July, para no hacerle repetir nada. | • El asesor ve el historial de WhatsApp y del widget<br>• Al tomarla July deja de responder<br>• El prospecto ve que lo atiende una persona | CU 3.2.1.3 · Microservicios: MS-02 Conversación |
| FE-E2.H4 · Seguimiento, citas y cierre | [SCRUM-77](https://coresystems-ia.atlassian.net/browse/SCRUM-77) | Como asesor comercial, quiero registrar recordatorios, confirmar citas y cerrar el lead, para llevar el control de mis oportunidades. | • Se confirman y reprograman citas<br>• Se registra el cierre con su motivo<br>• El cambio de estado se refleja en el CRM | CU 3.2.2.1 a 3.2.2.3 · Microservicios: MS-05 Leads, MS-10 Agenda y citas, MS-12 Asignación y seguimiento |
| FE-E2.H5 · Pantallas de configuración | [SCRUM-78](https://coresystems-ia.atlassian.net/browse/SCRUM-78) | Como administrador del asistente, quiero publicar guiones, plantillas, catálogo y reglas desde el panel, para ajustar July sin programar. | • Cada configuración se publica como nueva versión<br>• Se ve qué versión está vigente<br>• Solo los roles dueños pueden publicar<br>• El Administrador del asistente consulta y propone valores de la base de conocimiento; el Área de productos y crédito aprueba o rechaza, y nadie aprueba lo que propuso | SA-20 a SA-23, CAP-03 capacidad 4.1, CU 2.2.2.2 |
| FE-E2.H6 · Tablero del jefe comercial | [SCRUM-79](https://coresystems-ia.atlassian.net/browse/SCRUM-79) | Como jefe comercial, quiero ver el embudo, los leads sin atender y las fallas de sincronización con el CRM, para tomar decisiones a tiempo. | • Muestra el embudo por etapa<br>• Resalta los plazos de atención vencidos<br>• Lista las sincronizaciones fallidas con opción de reintento | CU 3.1.2.3 · MS-11 Entrega de oportunidades (sincronizaciones fallidas), MS-14 Auditoría y trazabilidad (embudo) |

## 9. UX-UI

Responsable: Luis Alejandro Aguilar Solano · Etiqueta de Jira: `ux-ui` · Informe del rol: INF-04

### UX-E1 · Experiencia conversacional del prospecto ([SCRUM-19](https://coresystems-ia.atlassian.net/browse/SCRUM-19))

Diseñar una conversación clara, empática y sin falsas expectativas en el widget y en WhatsApp.

**Trazabilidad:** INF-04, CU-08 flujos 1 y 2

| Historia | Jira | Como… quiero… para… | Criterios de aceptación | Trazabilidad |
|---|---|---|---|---|
| UX-E1.H1 · Guion de bienvenida, tono y menú | [SCRUM-80](https://coresystems-ia.atlassian.net/browse/SCRUM-80) | Como prospecto, quiero un saludo cálido y opciones claras desde el primer mensaje, para saber de inmediato qué puede hacer July por mí. | • El guion se prueba con al menos 5 personas<br>• El menú tiene como máximo 5 opciones<br>• El tono es el mismo en widget y WhatsApp | CU 1.2.1.1 · Microservicios: MS-02 Conversación |
| UX-E1.H2 · Aviso de privacidad comprensible | [SCRUM-81](https://coresystems-ia.atlassian.net/browse/SCRUM-81) | Como prospecto, quiero un aviso breve que entienda antes de aceptar, para decidir con conocimiento. | • Versión corta con enlace a la completa<br>• Lenguaje claro para distintos niveles de alfabetización digital<br>• Validado con el Delegado de protección de datos | CU 1.2.1.2, reglas R1 y R2 · Microservicios: MS-04 Prospectos y consentimiento |
| UX-E1.H3 · Mensajes de espera, error y derivación | [SCRUM-82](https://coresystems-ia.atlassian.net/browse/SCRUM-82) | Como prospecto, quiero saber qué pasa cuando July tarda, falla o me pasa con un asesor, para no sentirme abandonado. | • Hay indicador de escritura y mensaje de cola con tiempo estimado<br>• Los errores dicen qué hacer<br>• El traspaso al asesor es visible | CU 1.1.2.2, 1.2.1.3, 3.2.1.3 · Microservicios: MS-01 Canales, MS-02 Conversación |
| UX-E1.H4 · Equivalencia entre el widget y WhatsApp | [SCRUM-83](https://coresystems-ia.atlassian.net/browse/SCRUM-83) | Como prospecto, quiero la misma experiencia por la web y por WhatsApp, para no confundirme si cambio de canal. | • Cada componente del widget tiene su equivalente en botones o listas de WhatsApp<br>• Se documentan los límites de WhatsApp<br>• Se prueba el flujo completo en ambos canales | CU 1.1.1.1, 1.1.1.2 · Microservicios: MS-01 Canales |
| UX-E1.H5 · Explicación del resultado sin falsas expectativas | [SCRUM-84](https://coresystems-ia.atlassian.net/browse/SCRUM-84) | Como prospecto, quiero entender mi resultado y saber que no es una aprobación, para no llevarme una sorpresa en la agencia. | • Cada resultado tiene un texto aprobado por el Comité de crédito<br>• NO_APTO ofrece hablar con un asesor<br>• Se prueba la comprensión con usuarios | CU 2.3.2.1, Human-in-the-Loop · Microservicios: MS-09 Precalificación |

### UX-E2 · Diseño del panel de la cooperativa ([SCRUM-20](https://coresystems-ia.atlassian.net/browse/SCRUM-20))

Diseñar la arquitectura de información y las pantallas del panel para los 8 roles de colaborador.

**Trazabilidad:** INF-04, CLS-02 PanelCooperativa

| Historia | Jira | Como… quiero… para… | Criterios de aceptación | Trazabilidad |
|---|---|---|---|---|
| UX-E2.H1 · Arquitectura de información por rol | [SCRUM-85](https://coresystems-ia.atlassian.net/browse/SCRUM-85) | Como colaborador de la cooperativa, quiero un panel organizado según mis tareas, para encontrar lo que necesito rápido. | • Mapa de navegación de los 8 roles<br>• Flujos de tarea del asesor, el jefe comercial y el Comité<br>• Validado con el equipo de Frontend | CLS-02 |
| UX-E2.H2 · Diseño de la ficha del lead | [SCRUM-86](https://coresystems-ia.atlassian.net/browse/SCRUM-86) | Como asesor comercial, quiero una ficha que me muestre de un vistazo lo importante del lead, para atenderlo bien desde la primera llamada. | • Distingue visualmente datos declarados y verificados<br>• Muestra prioridad, simulación, resultado e historial<br>• Prototipo navegable aprobado | CU 3.1.1.1 a 3.1.1.3 · Microservicios: MS-11 Entrega de oportunidades |
| UX-E2.H3 · Prototipo navegable del panel | [SCRUM-87](https://coresystems-ia.atlassian.net/browse/SCRUM-87) | Como jefe comercial, quiero un prototipo del panel para revisarlo antes de construirlo, para pedir cambios cuando todavía es barato. | • Cubre bandeja, ficha, seguimiento y tablero<br>• Se prueba con al menos 3 colaboradores<br>• Los cambios quedan registrados | PRO-01 |

### UX-E3 · Sistema de diseño y accesibilidad ([SCRUM-21](https://coresystems-ia.atlassian.net/browse/SCRUM-21))

Crear los tokens y componentes compartidos por el widget y el panel y asegurar la accesibilidad WCAG 2.2 AA.

**Trazabilidad:** INF-04, INF-03

| Historia | Jira | Como… quiero… para… | Criterios de aceptación | Trazabilidad |
|---|---|---|---|---|
| UX-E3.H1 · Tokens de diseño con la identidad de la cooperativa | [SCRUM-88](https://coresystems-ia.atlassian.net/browse/SCRUM-88) | Como equipo de frontend, quiero colores, tipografía y espaciados definidos como tokens, para que el widget y el panel se vean coherentes. | • Paleta de la cooperativa con contraste AA<br>• Tokens exportables a React y Angular<br>• Documentados en el repositorio | INF-04, INF-03 |
| UX-E3.H2 · Biblioteca de componentes conversacionales | [SCRUM-89](https://coresystems-ia.atlassian.net/browse/SCRUM-89) | Como equipo de frontend, quiero componentes listos: respuestas rápidas, tarjeta de simulación, indicador de avance, resumen editable, para construir más rápido y sin inconsistencias. | • Cada componente tiene estados y variantes<br>• Cada uno tiene su versión para WhatsApp<br>• Se entregan especificaciones a Frontend | INF-04 |
| UX-E3.H3 · Auditoría de accesibilidad WCAG 2.2 AA | [SCRUM-90](https://coresystems-ia.atlassian.net/browse/SCRUM-90) | Como prospecto con discapacidad o poca experiencia digital, quiero usar July con lector de pantalla, teclado o letra grande, para no quedar excluido. | • Se revisan los criterios WCAG 2.2 AA en widget y panel<br>• Los hallazgos quedan como tareas<br>• Se repite en cada entrega | INF-04, ISO/IEC 40500 |

## 10. Verificación

- En Jira, `project = SCRUM AND issuetype = Epic` devuelve 17 épicas y `project = SCRUM AND issuetype = 10004 AND labels is not EMPTY` devuelve 71 historias, cada una con su épica padre y su etiqueta.
- Cada historia de este documento enlaza a su clave de Jira y cada historia en Jira termina con su identificador `ROL-En.Hm · PLA-02`.
- Cuando se agregue, quite o cambie una historia, se actualiza Jira y este documento en el mismo cambio, con nueva versión registrada en `Documentacion/README.md`.
