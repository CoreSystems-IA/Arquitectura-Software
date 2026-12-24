# Arquitectura de información del panel por rol

**ID:** UXI-03 · **Versión:** 1.0 · **Fecha:** 2026-12-24 · **Estado:** Borrador, sin validar por Frontend  
**Historia:** [SCRUM-85](https://coresystems-ia.atlassian.net/browse/SCRUM-85) · **Deriva de:** CLS-02 (`PanelCooperativa`, `RolColaborador`), CU-08 (flujos 2 y 3), SAD-04 (sección 3.1), PRO-02

Dice qué pantallas tiene el panel, quién ve cada una y en qué orden trabaja. Frontend construye con esto el menú y las rutas de SCRUM-74.

## 1. Principios

1. **Cada rol entra a su tarea, no a un inicio genérico.** La primera pantalla es la que usa todos los días.
2. **Lo que un rol no puede usar no aparece.** No se muestra desactivado. El BFF aplica el mismo permiso.
3. **El menú tiene cuatro entradas o menos por rol.** Los nombres son sustantivos de su trabajo.
4. **Cada aviso abre la pantalla exacta** del caso, no una lista donde haya que buscarlo.

## 2. Pantallas por rol

La primera entrada de cada fila es la pantalla de inicio.

| Rol | Menú | Qué hace ahí | Servicios (vía BFF) | Historia de Frontend |
|---|---|---|---|---|
| Asesor (`ASESOR`) | **Leads** · Citas · Mi disponibilidad | Acepta y atiende sus leads, conversa, programa recordatorios y cierra | MS-02 Conversación, MS-05 Leads, MS-10 Agenda y citas, MS-11 Entrega de oportunidades, MS-12 Asignación y seguimiento | SCRUM-75, 76, 77 |
| Jefe comercial (`JEFE_COMERCIAL`) | **Tablero** · Leads | Ve lo demorado y lo que falló, reasigna y reintenta el CRM | MS-05 Leads, MS-11 Entrega de oportunidades, MS-12 Asignación y seguimiento, MS-14 Auditoría y trazabilidad | SCRUM-79 |
| Comité de crédito (`COMITE_CREDITO`) | **Casos por resolver** · Resueltos | Revisa los casos «a revisar» y registra la resolución | MS-06 Solicitud de crédito, MS-09 Precalificación | Sin historia |
| Personal de agencia (`AGENCIA`) | **Citas de hoy** · Agenda | Registra quién asistió y publica sus horarios | MS-10 Agenda y citas | Sin historia |
| Área de productos y crédito (`PRODUCTOS_CREDITO`) | **Cambios por aprobar** · Líneas de crédito | Aprueba o rechaza los valores propuestos | MS-08 Catálogo de productos | SCRUM-78 |
| Administrador del asistente (`ADMINISTRADOR`) | **Base de conocimiento** · Textos de July | Propone valores y mantiene las plantillas | MS-02 Conversación, MS-08 Catálogo de productos | SCRUM-78 |
| Equipo de marketing (`MARKETING`) | **Origen de los leads** | Ve de qué campaña llega cada conversación | MS-01 Canales, MS-14 Auditoría y trazabilidad | Sin historia |
| Delegado de protección de datos (`PROTECCION_DATOS`) | **Retiros** · Consentimientos | Atiende los retiros y consulta quién aceptó qué versión | MS-04 Prospectos y consentimiento, MS-14 Auditoría y trazabilidad | Sin historia |

## 3. Mapa de navegación

```mermaid
flowchart LR
  I[Ingreso] --> R{Rol}
  R --> AS[Asesor: Leads]
  R --> JE[Jefe comercial: Tablero]
  R --> CO[Comité: Casos por resolver]
  R --> AG[Agencia: Citas de hoy]
  R --> PR[Productos: Cambios por aprobar]
  R --> AD[Administrador: Base de conocimiento]
  R --> MK[Marketing: Origen de los leads]
  R --> PD[Delegado: Retiros]
  AS --> FI[Ficha del lead]
  JE --> FI
  FI --> CH[Conversación]
  FI --> SE[Seguimiento]
  CO --> CA[Caso y resolución]
  AG --> CI[Detalle de la cita]
```

La **ficha del lead** es una sola pantalla para el asesor y el jefe. Cambia lo que cada uno puede hacer: el asesor atiende y el jefe solo reasigna.

## 4. Flujos de tarea

### Asesor: de un lead nuevo a su cierre

CU-08, flujo 3, pasos 17 a 55.

```mermaid
flowchart TD
  A[Aviso de lead asignado] --> B[Abre la ficha]
  B --> C{¿Lo acepta a tiempo?}
  C -- No --> X[July lo reasigna]
  C -- Sí --> D[Conversa con el prospecto]
  D --> E[Programa el recordatorio de la cita]
  E --> F[Registra los documentos]
  F --> G[Espera la resolución del Comité]
  G --> H[Cierra: desembolsado o perdido, con motivo]
```

### Jefe comercial: resolver lo que está detenido

CU-08, flujo 3, pasos 11c y 18d a 22d.

```mermaid
flowchart TD
  A[Tablero] --> B[Necesitan tu atención]
  B --> C{¿Qué pasó?}
  C -- Plazo vencido --> D[Reasigna a otro asesor]
  C -- Falló el CRM --> E[Reintenta el registro]
  C -- Pidió un asesor --> F[Abre la ficha y ve quién lo atiende]
```

### Comité de crédito: resolver un caso

CU-08, flujo 2, pasos 72k y 73k, y flujo 3, pasos 45 a 48.

```mermaid
flowchart TD
  A[Aviso de caso por resolver] --> B[Lee el resultado preliminar y sus factores]
  B --> C[Compara lo declarado con los documentos]
  C --> D[Aprueba o niega, con motivo]
  D --> E[July avisa al asesor]
```

## 5. Reglas comunes

- **Estado de cada lista:** cargando, vacía con una frase que diga cuándo se llenará, y error con el botón «Reintentar».
- **Datos personales:** la cédula y el teléfono salen enmascarados y se muestran completos solo a quien atiende el caso.
- **Datos retirados:** si la persona retira su consentimiento, el caso muestra solo ese hecho.
- **Teléfono:** en pantallas angostas, la lista y la ficha se ven una a la vez.

## 6. Preguntas abiertas

| N.º | Pregunta | Para quién |
|---|---|---|
| 1 | Los roles Comité, agencia, marketing y Delegado no tienen una historia de Frontend. ¿Se crean o quedan fuera de esta entrega? | Equipo |
| 2 | CU-08 deja fuera del reto la edición de guiones y reglas (SA-20 a SA-23) y el embudo (SA-24), pero SCRUM-78 y SCRUM-79 los piden. ¿Cuál vale? | Arquitectura |
| 3 | SAD-04 da las reglas de negocio al Administrador, pero en CU-08 las publican el Comité (precalificación) y el Jefe comercial (prioridad y enrutamiento). ¿Quién las edita? | Arquitectura |

## 7. Estado de los criterios

| Criterio | Estado |
|---|---|
| Mapa de navegación de los 8 roles | Cumplido: secciones 2 y 3 |
| Flujos de tarea del asesor, el jefe comercial y el Comité | Cumplido: sección 4 |
| Validado con el equipo de Frontend | Pendiente |
