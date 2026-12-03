# July | Base de Datos — Arquitectura 4+1

**Equipo:** CoreSystems-AI · **Responsable:** Aaron Robles  
**Proyecto:** Asistente de captación y precalificación crediticia para la Cooperativa Padre Julián Lorente.  
**Enfoque:** contribución de Base de Datos desde los Escenarios (+1) hasta la Vista de Desarrollo o Implementación, en el marco del modelo 4+1.

## 1. Contexto y trazabilidad general

July facilita el contacto con prospectos, la captura de datos, la simulación y precalificación de créditos, y la entrega de oportunidades al asesor. No reemplaza la aprobación definitiva del crédito por la cooperativa. La responsabilidad de Base de Datos consiste en transformar las necesidades de información en estructuras consistentes y trazables, desde el análisis hasta la organización de la persistencia.

| Vista | Pregunta central | Resultado relacionado con Base de Datos |
|---|---|---|
| Escenarios (+1) | ¿Qué necesita hacer el negocio? | Requisitos de información y casos de uso. |
| Lógica | ¿Qué conceptos, clases y datos se necesitan? | Diccionario, linaje, modelo, DDL y diagrama ER. |
| Procesos | ¿Cómo interactúan los componentes en ejecución? | Orden de operaciones, intercambio de datos y eventos. |
| Desarrollo | ¿Cómo se construye y organiza el software? | Microservicios, stack, esquemas, migraciones, MS-14 y monorrepositorio. |

```mermaid
flowchart TD
    A[01 CAP-03: capacidades] --> B[02 CU-06: casos de uso]
    B --> C[03 CU-08: especificaciones]
    C --> D[04 DOM-01: dominio]
    D --> E[05 CLS-01: diccionario]
    E --> F[06 CLS-02: clases]
    C --> G[07 SEC-01: secuencias]
    F --> G
    G --> H[08 ROB-01: robustez]
    E --> I[09 LIN-01: linaje]
    C --> I
    I --> J[10 DAT-01: modelo de datos]
    E --> J
    J --> K[DAT-02: SQL y DAT-03: diagrama]
    J --> L[SAD-03: microservicios]
    L -. Reparto de datos .-> J
    L --> M[SAD-05: stack]
    M --> N[SAD-06: desarrollo]
    N --> O[SAD-07: monorrepositorio]
```

La numeración reproduce los grupos de la cadena documental del repositorio; expresa dependencias de trabajo, no el orden exacto de los commits. Las vistas se mantienen alineadas y se retroalimentan. Los nueve archivos de esta rama son evidencia principal del rol. Los documentos de contexto que no se copiaron se enlazan a `main`, sin atribuir su elaboración exclusiva a Base de Datos.

## 2. Escenarios (+1) — necesidades del negocio

**Carpeta:** `Documentacion/Arquitectura/0-escenarios/`

Esta vista establece los requisitos funcionales que justifican la información que debe conservarse. Es el punto de partida del análisis de datos.

| Documento de contexto (rama main) | Qué aporta al diseño |
|---|---|
| [CAP-03 — Mapa de capacidades](https://github.com/CoreSystems-IA/Arquitectura-Software/blob/main/Documentacion/Arquitectura/0-escenarios/01-mapa-capacidades/Archi/mapa-capacidades-y-casos-de-uso-etapa3.archimate) | Define las capacidades de negocio y sus servicios de aplicación (SA-01 a SA-25). |
| [CU-06 — Casos de uso por flujo](https://github.com/CoreSystems-IA/Arquitectura-Software/blob/main/Documentacion/Arquitectura/0-escenarios/02-casos-de-uso/casos-de-uso-por-flujo.md) | Identifica actores y operaciones en tres niveles de detalle. |
| [CU-08 — Especificaciones](https://github.com/CoreSystems-IA/Arquitectura-Software/blob/main/Documentacion/Arquitectura/0-escenarios/03-especificacion-casos-de-uso/especificaciones-casos-de-uso.md) | Describe las interacciones paso a paso; permite vincular operaciones, métodos y datos. |

El alcance comprende tres flujos de valor:

| Flujo | Necesidades de información |
|---|---|
| F1 — Atracción y primer contacto | Canal, campaña, conversación y mensajes; consentimiento cuando corresponde. |
| F2 — Captura, simulación y precalificación | Identidad, ingresos, solicitud, producto, simulación y resultado. |
| F3 — Entrega, seguimiento y conversión | Lead, prioridad, cita, asesor, estado y evidencia histórica. |

La versión actualizada de la cadena registra 286 pasos de CU-08. Estos pasos sirven para justificar qué datos se crean, actualizan y consultan. No son 286 tablas ni 286 servicios. Por ejemplo, la simulación necesita monto, plazo y condiciones vigentes del producto; esos requisitos se transforman en atributos y relaciones de la Vista Lógica.

## 3. Vista Lógica — conceptos y estructura de datos

**Carpeta:** `Documentacion/Arquitectura/1-vista-logica/`

Es la vista con mayor evidencia documental directa de Base de Datos. Se pasó de las operaciones del negocio a entidades, atributos y relaciones, y luego a un modelo relacional verificable.

### 3.1. [DOM-01 — Modelo de dominio](https://github.com/CoreSystems-IA/Arquitectura-Software/blob/main/Documentacion/Arquitectura/1-vista-logica/04-modelo-de-dominio/modelo-de-dominio-etapa3.drawio)

El modelo conceptual identifica los objetos del negocio sin decidir todavía el motor de almacenamiento. Por ejemplo, distingue al prospecto, la oportunidad comercial y la solicitud de crédito. Sus conceptos y asociaciones sirven de fundamento para CLS-01. Esta fuente se consulta en `main`.


### 3.2. [CLS-01 — Diccionario de datos](Documentacion/Arquitectura/1-vista-logica/05-diccionario-de-datos/diccionario-de-datos-etapa3.md)

Identifica las clases, atributos, métodos y relaciones a partir del modelo de dominio y los casos de uso. A diferencia del diccionario físico de tablas, CLS-01 describe el modelo de análisis: cada método se vincula con una operación de CU-08 y su clase receptora. Documenta **18 clases, 53 métodos y 41 relaciones**.

| Tipo de clase | Responsabilidad |
|---|---|
| Borde | Comunicación con actores y sistemas externos. |
| Control | Coordinación de operaciones y casos de uso. |
| Entidad | Representación de información del negocio. |

Entre las entidades principales se encuentran `Prospecto`, `Lead`, `SolicitudCredito` y `Simulacion`. No todas las clases se convierten en tablas: algunas representan comportamientos o interfaces.

**Aporte:** identificación de los datos que requieren persistencia y de sus relaciones, como entrada para LIN-01 y DAT-01.

### 3.3. [CLS-02 — Diagrama de clases](https://github.com/CoreSystems-IA/Arquitectura-Software/blob/main/Documentacion/Arquitectura/1-vista-logica/06-diagrama-de-clases/diagrama-de-clases-etapa3.drawio)

Representa visualmente las clases y relaciones de CLS-01 mediante UML. Permite distinguir una entidad persistente de un objeto de control o de interfaz. Para Base de Datos, sus asociaciones y multiplicidades ayudan a decidir dónde ubicar las claves foráneas, cuándo se necesitan tablas hijas y qué registros pueden existir de forma independiente.

### 3.4. [ROB-01 — Diagramas de robustez](https://github.com/CoreSystems-IA/Arquitectura-Software/blob/main/Documentacion/Arquitectura/1-vista-logica/08-diagrama-de-robustez/diagramas-de-robustez-etapa3.drawio)

Relaciona los actores, las interfaces, los controles de July y las entidades. Permite reconocer qué objeto solicita una operación y qué información se consulta o cambia. Se mantiene alineado con CLS-02 y SEC-01; no representa directamente la estructura de las tablas.

**Ejemplo:** cuando el prospecto proporciona sus ingresos, el canal recibe el mensaje, el control coordina su procesamiento y la entidad de solicitud representa la información financiera. El modelo de datos establece cómo conservarla.

### 3.5. [LIN-01 — Linaje de datos](Documentacion/Arquitectura/1-vista-logica/09-linaje-de-datos/linaje-de-datos-july.md)

Describe el origen, las transformaciones, el uso y el destino de la información en los tres flujos de valor de July:

- F1: atracción y primer contacto.
- F2: captura, simulación y precalificación.
- F3: entrega y seguimiento comercial.

Relaciona las capacidades, los servicios de aplicación, los pasos de los casos de uso y los atributos del diccionario. La matriz C/A/L identifica quién crea, actualiza y lee los datos.

| Aspecto identificado | Solución en el modelo de referencia |
|---|---|
| Procedencia | Diferenciar datos `DECLARADO`, `CORE` y `VERIFICADO_AGENCIA`. |
| Versionado | Conservar las versiones de productos, plantillas y reglas utilizadas. |
| Auditoría | Registrar los cambios relevantes en la tabla `evento`. |
| Origen de operaciones | Mantener referencias al mensaje, capacidad y paso del caso de uso, cuando correspondan. |

El análisis abarca 42 capacidades de nivel 3, 12 fuentes, 8 destinos, 7 dominios de datos y 15 puntos de control de calidad. La matriz distingue 38 capacidades que crean o actualizan información y 4 que únicamente la leen. Los dominios agrupan conversaciones, identidad y consentimiento, leads, crédito, agenda, configuración y personal.

El marco de referencia de LIN-01 incluye DAMA-DMBOK (gestión de datos), W3C PROV-DM (procedencia) y ArchiMate (relación con capacidades). La protección de información personal se considera conforme a la LOPDP; estos son fundamentos del diseño, no una certificación.

Se identificaron **10 brechas de linaje**. Nueve se abordan en el modelo de referencia; B-09 se trata principalmente desde el panel. Su incorporación al diseño no equivale a aprobación o implementación definitiva.

**Aporte:** justificación de atributos, referencias, versionado y mecanismos de auditoría para DAT-01.

### 3.6. Diseño y validación del modelo relacional

#### [DAT-01 — Modelo de datos](Documentacion/Arquitectura/1-vista-logica/10-modelo-de-datos/modelo-de-datos-july.md)

Transforma las entidades del diccionario y las necesidades del linaje en un modelo relacional normalizado hasta tercera forma normal (3FN).

| Componente | Cantidad |
|---|---:|
| Tablas | 26 |
| Tipos enumerados | 17 |
| Claves foráneas | 39 |
| Restricciones CHECK con nombre | 28 |
| Funciones | 5 |
| Triggers | 6 |
| Vistas | 4 |

Las 12 entidades persistentes originan 13 tablas principales por la separación de la línea de crédito y sus versiones. Se añaden 10 tablas auxiliares y tres estructuras adicionales: `agencia`, `campana` y `evento`.

**Criterios principales:** normalización, integridad referencial, restricciones de dominio, versionado y trazabilidad. El modelo evita duplicación innecesaria y conserva las condiciones históricas de las operaciones.

##### Reparto por esquemas — sección 7.5

El modelo inicial utiliza un esquema único `july`. DAT-01 v1.2 documenta su adaptación a la arquitectura de microservicios:

| Relaciones originales | Tratamiento previsto |
|---|---|
| 15 claves foráneas internas | Permanecen dentro de los esquemas propietarios. |
| 24 relaciones entre servicios | Se gestionan mediante identificadores, contratos y eventos, sin FK físicas entre esquemas. |

Las 26 tablas corresponden al modelo de referencia, no necesariamente al total físico definitivo en Oracle. El reparto está documentado; falta implementar y validar el DDL distribuido.

**Aporte:** diseño de la estructura persistente y delimitación de la propiedad de los datos.

La normalización separa, por ejemplo, la línea de crédito de sus versiones y sus listas de plazos y requisitos. Así una simulación histórica puede conservar la referencia a la versión utilizada, aunque cambien las condiciones del producto. Las claves primarias identifican filas, las foráneas mantienen relaciones internas y los CHECK restringen valores inválidos; no reemplazan la evaluación de negocio.

#### [DAT-02 — Script SQL](Documentacion/Arquitectura/1-vista-logica/10-modelo-de-datos/modelo-de-datos-july.sql)

Materializa el modelo en un DDL ejecutable de referencia para PostgreSQL 16. Incluye tablas, restricciones, índices y mecanismos de auditoría, versionado y consulta.

##### Cinco funciones

| Función | Responsabilidad |
|---|---|
| `fn_evento_hash` | Calcula la huella SHA-256 del evento y su enlace anterior. |
| `fn_evento_encadenar` | Coordina inserciones, asigna secuencia y calcula la nueva huella. |
| `fn_evento_inalterable` | Rechaza operaciones ordinarias de modificación o eliminación de eventos, incluido TRUNCATE mediante su trigger. |
| `fn_evento_verificar` | Recalcula huellas y verifica los enlaces de la cadena. |
| `fn_configuracion_inmutable` | Protege las filas de configuración histórica, permitiendo cambiar la vigencia. |

##### Seis triggers

| Trigger | Operación | Finalidad |
|---|---|---|
| `tg_evento_encadenar` | INSERT | Prepara el nuevo evento. |
| `tg_evento_inalterable` | UPDATE / DELETE | Protege la bitácora. |
| `tg_evento_sin_truncate` | TRUNCATE | Impide el vaciado de la bitácora. |
| `tg_linea_inmutable` | UPDATE / DELETE | Protege versiones de líneas de crédito. |
| `tg_plantilla_inmutable` | UPDATE / DELETE | Protege versiones de plantillas. |
| `tg_regla_inmutable` | UPDATE / DELETE | Protege versiones de reglas. |

##### Cuatro vistas

| Vista | Información que proporciona |
|---|---|
| `v_asesor_carga` | Cantidad de leads activos por asesor. |
| `v_linea_vigente` | Condiciones, plazos y requisitos de productos vigentes. |
| `v_regla_vigente` | Reglas vigentes y sus parámetros. |
| `v_ficha_lead` | Información consolidada de una oportunidad comercial. |

**Validación:** DAT-01 reporta la ejecución en PostgreSQL 16.14 y el rechazo de 19 escenarios inválidos. La verificación de la cadena sin inconsistencias devuelve cero filas. La lógica de auditoría no genera automáticamente eventos de todas las tablas: los servicios deben emitirlos. SHA-256 verifica integridad, no cifra información ni sustituye los controles de acceso.

**Aporte:** evidencia ejecutable del modelo y base técnica de MS-14. La adaptación a Oracle está pendiente.

En el bloque de auditoría, `tg_evento_encadenar` activa `fn_evento_encadenar` antes de cada inserción; esta coordina la concurrencia, asigna secuencia, recupera la huella previa y utiliza `fn_evento_hash`. La función de verificación compara la cadena posteriormente. Los otros triggers reutilizan funciones para impedir modificaciones ordinarias de la bitácora y de las versiones de configuración. Las cuatro vistas son consultas de lectura derivadas, no tablas nuevas ni decisiones financieras.

Con el paso a Oracle, las vistas que cruzan propietarios deberán adaptarse a contratos o proyecciones. El script no implementa todavía esa separación distribuida.


#### [DAT-03 — Diagrama entidad-relación](Documentacion/Arquitectura/1-vista-logica/10-modelo-de-datos/modelo-de-datos-july.drawio)

Representa las tablas, atributos, claves y cardinalidades del modelo de referencia.

| Entidades relacionadas | Significado |
|---|---|
| Prospecto – Conversación | Una persona puede mantener varias conversaciones. |
| Conversación – Mensaje | Una conversación contiene varios mensajes. |
| Lead – Solicitud | La oportunidad comercial se relaciona con su información crediticia. |
| Solicitud – Simulación | Una solicitud puede tener varias simulaciones. |

El diagrama se interpreta junto con la distribución por esquemas de DAT-01. Las relaciones conceptuales se conservan aunque algunas dejen de ser claves foráneas físicas.

**Aporte:** visualización de la estructura y relaciones del modelo de datos.


## 4. Vista de Procesos — comportamiento e intercambio de información

**Carpeta:** `Documentacion/Arquitectura/2-vista-de-procesos/`

### [SEC-01 — Diagramas de secuencia](https://github.com/CoreSystems-IA/Arquitectura-Software/blob/main/Documentacion/Arquitectura/2-vista-de-procesos/07-diagrama-de-secuencia/diagramas-de-secuencia-etapa3.drawio)

La vista de procesos describe el orden temporal de las interacciones, mientras que la lógica describe su estructura. SEC-01 representa los tres flujos de valor y conserva la correspondencia de los mensajes con los pasos de CU-08 y los métodos de CLS-02. Es un insumo compartido que se consulta en `main`.

Desde Base de Datos interesa reconocer cuándo nace un registro, cuándo cambia y quién consume su información. Por ejemplo, la solicitud recibe datos financieros, la simulación utiliza las condiciones del producto y la precalificación utiliza las reglas vigentes. LIN-01 conserva la procedencia de los datos y DAT-01 define dónde persistirlos.

### Relación con la ejecución de los microservicios

```mermaid
flowchart LR
    A[Mensaje del prospecto] --> B[MS-02: Conversacion]
    B --> C[MS-06: Solicitud]
    C --> D[MS-07: Simulacion]
    E[MS-08: Catalogo] --> D
    C --> F[MS-09: Precalificacion]
    D --> F
    F --> G[MS-11: Entrega]
    G --> H[MS-12: Asignacion]
    B -. Evento .-> I[MS-14: Auditoria]
    C -. Evento .-> I
    F -. Evento .-> I
    H -. Evento .-> I
```

Este diagrama es una síntesis conceptual, no una reproducción literal de SEC-01 ni una secuencia obligatoria de todas las llamadas. Los procesos incluyen alternativas, interacciones de identidad y consentimiento y operaciones que pueden ocurrir en distintos momentos.

| Mecanismo | Relación con Base de Datos |
|---|---|
| Comunicación síncrona | Los servicios consultan datos de otros propietarios mediante contratos, no tablas ajenas. |
| Eventos asíncronos | Los cambios relevantes se publican mediante RabbitMQ y MS-14 puede consumirlos. |
| Outbox | La modificación del negocio y el mensaje pendiente se guardan en una transacción local. |
| Concurrencia | La bitácora de referencia coordina inserciones para mantener el orden de las huellas. |

La definición de estos mecanismos pertenece al diseño; el DDL PostgreSQL permite comprobar controles locales, pero la mensajería y los servicios completos todavía requieren implementación y pruebas.

## 5. Vista de Desarrollo / Implementación — organización del software

**Carpetas:** `Documentacion/Arquitectura/3-vista-de-desarrollo/` y `Documentacion/Complementarios/planes/`.

Esta es la vista principal de la exposición. Integra el modelo relacional con los componentes que lo utilizarán, la tecnología de persistencia y la ubicación de su código. SAD-03, SAD-05, SAD-06 y SAD-07 son los documentos centrales.


### 5.1. [SAD-03 — Microservicios](Documentacion/Arquitectura/3-vista-de-desarrollo/microservicios-july.md)

Define los 14 microservicios y delimita sus responsabilidades. La división se basa en capacidades, propiedad de los datos, escritor único, integración externa y responsabilidades transversales. El objetivo es que cada componente pueda evolucionar y desplegarse de manera independiente; el BFF constituye otro componente desplegable, no un microservicio propietario adicional. Desde persistencia, cada servicio propietario administra sus datos sin acceder directamente a las tablas de otros servicios.

| Servicio | Datos o responsabilidad principal |
|---|---|
| MS-01 — Canales | Campañas y entrada de canales. |
| MS-02 — Conversación | Conversaciones, mensajes y plantillas. |
| MS-03 — Comprensión | Interpretación del lenguaje; sin tablas de DAT-01 propias. |
| MS-04 — Prospectos | Identidad, procedencia y consentimiento. |
| MS-05 — Leads | Oportunidades comerciales. |
| MS-06 — Solicitud | Solicitudes, factores y documentos. |
| MS-07 — Simulación | Resultados de cálculos financieros. |
| MS-08 — Catálogo | Productos y versiones. |
| MS-09 — Precalificación | Configuraciones de evaluación. |
| MS-10 — Agenda | Citas y agencias. |
| MS-11 — Entrega | Preparación de la oportunidad comercial. |
| MS-12 — Asignación | Asesores y seguimiento. |
| MS-13 — Notificaciones | Envíos; persistencia adicional fuera de DAT-01. |
| **MS-14 — Auditoría** | **Bitácora de eventos y trazabilidad.** |

#### MS-14: responsabilidad principal del rol

```mermaid
flowchart TD
    A[MS-02, MS-05, MS-06, MS-09, MS-11 y MS-12] --> B[Outbox local]
    B --> C[RabbitMQ]
    C --> D[MS-14: Auditoria]
    D --> E[(Esquema ms14: evento)]
    E --> F[Verificacion SHA-256]
```

- **Outbox:** guarda el cambio del negocio y el mensaje pendiente de publicación dentro de la misma transacción local.
- **RabbitMQ:** transporta eventos entre componentes.
- **MS-14:** consume y almacena evidencia histórica; no publica eventos propios.
- **SHA-256:** vincula las huellas de los registros para detectar inconsistencias.

La bitácora está fundamentada en DAT-02; la integración completa de MS-14 con Oracle y RabbitMQ sigue pendiente.

### 5.2. [SAD-05 — Stack tecnológico PJL](Documentacion/Arquitectura/3-vista-de-desarrollo/stack_tecnologico_PJL.md)

Oracle es el motor objetivo adoptado por el equipo para alinearse con el entorno tecnológico de la cooperativa. PostgreSQL 16 permanece como motor del DDL de referencia validado.

| Tecnología | Finalidad |
|---|---|
| Oracle Database | Persistencia transaccional por esquemas. |
| EF Core 10 / ODP.NET Core | Acceso desde los servicios .NET. |
| PL/SQL | Controles de integridad y auditoría. |
| EF Core Migrations o Liquibase | Evolución versionada del esquema; elección pendiente. |
| Redis | Caché y deduplicación. |
| RMAN | Respaldos y recuperación. |
| Vault | Administración de secretos y claves. |
| TDE | Cifrado en reposo, según condiciones institucionales. |
| Oracle AI Vector Search | Búsqueda semántica si la versión es compatible. |

El stack adoptado aún requiere ratificación institucional. La traducción del DDL, la versión definitiva de Oracle y la herramienta de migraciones forman parte de los pendientes.

### 5.3. Organización de la implementación

#### [SAD-06 — Vista de desarrollo](Documentacion/Arquitectura/3-vista-de-desarrollo/vista-de-desarrollo-july.md)

Organiza los componentes, las dependencias y las responsabilidades de los roles en la arquitectura de July. SAD-06 relaciona los métodos del diccionario con sus componentes responsables, contratos y pruebas. La trazabilidad continúa desde el paso de CU-08 hacia el método, el código y su prueba. Integra los artefactos de la Vista Lógica con la construcción del software.

```mermaid
flowchart TD
    P[Presentacion: panel y widget] --> N[Negocio: BFF y microservicios]
    N --> D[(Persistencia: Oracle y esquemas propietarios)]
    N -. Eventos .-> A[MS-14: Auditoria]
    A --> D
```

| Regla | Aplicación |
|---|---|
| L2 | Cada servicio lee y escribe en su esquema propietario. |
| L3 | La persistencia garantiza integridad; las decisiones de negocio corresponden a los servicios. |

**Responsabilidades de Base de Datos (sección 11):** migraciones por esquema, configuración de Oracle, respaldos, MS-14 y apoyo a los repositorios de persistencia. Backend implementa las operaciones de negocio; Seguridad participa en los controles de protección; Arquitectura define límites y dependencias.

Por ejemplo, MS-07 calcula una cuota y la base almacena y comprueba la consistencia del resultado. MS-09 ejecuta la precalificación y la base conserva los datos y versiones de configuración correspondientes.

#### [SAD-07 — Plan de organización del monorrepositorio](Documentacion/Complementarios/planes/plan-organizacion-monorepositorio.md)

Establece la organización del código mediante Vertical Slice con reglas hexagonales: las funcionalidades se agrupan por casos de uso y se separan de los mecanismos de infraestructura.

**Estructura del monorrepositorio general relacionada con el rol:**

```text
Arquitectura-Software/
├── src/Services/Ms14.Auditoria/
├── deployments/configs/oracle/
├── tests/
└── Documentacion/
```

| Componente | Responsabilidad |
|---|---|
| `Ms14.Auditoria/` | Servicio de auditoría y trazabilidad. |
| `Data/` | Implementaciones de repositorios de persistencia. |
| `Contracts/` | Interfaces que separan los casos de uso de la tecnología de almacenamiento. |
| `Shared/Data/` | DbContext y componentes comunes de persistencia, como Outbox. |
| `deployments/configs/oracle/` | Configuración inicial de Oracle, usuarios y esquemas. |
| `tests/` | Pruebas de componentes y persistencia. |

La organización Vertical Slice agrupa los casos de uso y sus componentes; las interfaces de persistencia evitan que el dominio dependa directamente del proveedor Oracle. Un repositorio puede implementar una operación de guardar una solicitud mediante EF Core sin trasladar a SQL las decisiones de precalificación. La herramienta de migraciones sigue pendiente: EF Core por servicio o Liquibase con cambios por esquema. Las pruebas de integración deben comprobar las restricciones y el acceso real al motor.

Las rutas corresponden al diseño del monorrepositorio general; esta rama contiene una selección documental. La existencia de una carpeta no implica que su componente esté terminado.


## 6. Relación integral con el SAD y evidencia individual

[SAD-01 — Documento de Arquitectura de Software](https://github.com/CoreSystems-IA/Arquitectura-Software/blob/main/Documentacion/Complementarios/arquitectura/documento-arquitectura-software-july.docx) reúne las vistas del sistema. El índice oficial identifica su versión 0.5 (1 de diciembre de 2026), con la Vista de Implementación en la sección 7. Este README se limita a los escenarios y las vistas Lógica, de Procesos y de Implementación. El detalle del modelo y del linaje alimenta también su Vista de Datos, que el proyecto desarrolla dentro del análisis lógico.

| Artefacto del rol | Relación con las vistas |
|---|---|
| CLS-01 y LIN-01 | De requisitos y comportamiento a atributos y procedencia. |
| DAT-01, DAT-02 y DAT-03 | Modelo, integridad y referencia ejecutable de almacenamiento. |
| SAD-03 y SAD-05 | Límites de propiedad de los datos y tecnología objetivo. |
| SAD-06 y SAD-07 | Responsabilidades, organización del código y construcción. |


## 7. Ejemplo integrador: solicitud de crédito

| Etapa | Trazabilidad |
|---|---|
| Identificación | CLS-01 define los atributos financieros de la solicitud. |
| Procedencia | LIN-01 identifica los ingresos declarados por el prospecto. |
| Modelado | DAT-01 y DAT-03 establecen las estructuras y relaciones. |
| Validación | DAT-02 materializa las restricciones del modelo de referencia. |
| Negocio | MS-06 administra la solicitud, MS-07 calcula la simulación y MS-09 ejecuta la precalificación. |
| Implementación | SAD-05, SAD-06 y SAD-07 definen tecnologías, esquemas y repositorios. |
| Auditoría | MS-14 conserva evidencia de los eventos relevantes durante el proceso. |

## Fundamentos normativos del rol de Base de Datos

El diseño de la persistencia de July toma como referencia normas internacionales que permiten fundamentar la calidad, integridad, seguridad, trazabilidad y mantenibilidad de la información.

| Norma | Descripción | Aplicación en July |
|---|---|---|
| ISO/IEC 9075:2023 | Estándar internacional del lenguaje SQL. | Definición de tablas, consultas, restricciones y estructuras relacionales en DAT-02, considerando las particularidades de PostgreSQL y Oracle. |
| ISO/IEC 25012:2008 | Modelo de calidad de datos. | Consistencia, exactitud, completitud y trazabilidad de la información mediante el diccionario, linaje y modelo de datos. |
| ISO/IEC 27001:2022 | Sistema de gestión de seguridad de la información. | Fundamentación de la protección de información personal y financiera de los prospectos. |
| ISO/IEC 27002:2022 | Orientaciones sobre controles de seguridad de la información. | Control de acceso por esquemas, auditoría mediante MS-14, criptografía y mecanismos de respaldo. |
| ISO/IEC/IEEE 42010:2022 | Descripción de arquitecturas de sistemas y software. | Documentación arquitectónica mediante vistas y trazabilidad entre los artefactos de análisis e implementación. |
| ISO/IEC 25010:2023 | Modelo de calidad del producto de software. | Mantenibilidad, modularidad, fiabilidad y eficiencia de los componentes de persistencia y microservicios. |

### Controles específicos de ISO/IEC 27001:2022 e ISO/IEC 27002:2022

| Control | Descripción | Aplicación en Base de Datos |
|---|---|---|
| 5.15 | Control de acceso. | Separación de esquemas propietarios en Oracle. |
| 5.18 | Derechos de acceso. | Asignación de permisos según las responsabilidades de cada microservicio. |
| 8.3 | Restricción de acceso a la información. | Cumplimiento de la regla arquitectónica L2. |
| 8.11 | Enmascaramiento de datos. | Protección de información personal y financiera. |
| 8.13 | Respaldo de la información. | Respaldos y recuperación mediante Oracle RMAN. |
| 8.15 | Registro de eventos. | Bitácora histórica mediante MS-14. |
| 8.16 | Actividades de monitoreo. | Seguimiento de operaciones y detección de inconsistencias. |
| 8.24 | Uso de criptografía. | Integridad mediante SHA-256, cifrado mediante TDE y gestión de claves con Vault. |
| 8.32 | Gestión de cambios. | Migraciones versionadas mediante EF Core Migrations o Liquibase. |


