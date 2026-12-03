# July – Vista de Implementación | Frontend

**Equipo:** CoreSystems-AI  
**Responsable:** Jean Pool Zapata Carpio  
**Rol:** Frontend  
**Arquitectura:** Modelo 4+1 de Kruchten

## 1. Objetivo del rol

Organizar y desarrollar la capa de presentación del sistema July, garantizando interfaces funcionales, accesibles, mantenibles y alineadas con la arquitectura del software.

## 2. Vista de implementación

Permite conocer la organización del código, sus componentes, responsabilidades y dependencias, facilitando el desarrollo y mantenimiento de las interfaces.

- [Vista de desarrollo](Documentacion/Arquitectura/3-vista-de-desarrollo/vista-de-desarrollo-july.md)
- [Plan de organización del monorrepositorio](Documentacion/Complementarios/planes/plan-organizacion-monorepositorio.md)

## 3. Organización del Frontend

La capa de presentación se encuentra organizada dentro de `src/UIs/`, separando las interfaces según sus responsabilidades.

| Componente | Responsabilidad | Etapa |
|---|---|---|
| Widget prospecto | Interacción conversacional con el prospecto | 1 |
| Panel cooperativa | Gestión y seguimiento de oportunidades comerciales | 3 |

- [Capa de presentación](src/UIs/README.md)
- [Widget del prospecto](src/UIs/widget-prospecto/README.md)
- [Panel de la cooperativa](src/UIs/panel-cooperativa/README.md)

## 4. Stack tecnológico

| Tecnología | Aplicación |
|---|---|
| Angular 21 | Panel de la cooperativa |
| Angular Material | Componentes visuales del panel |
| React 19 | Widget conversacional |
| TypeScript | Desarrollo tipado |
| Vite | Empaquetado del widget |
| Shadow DOM | Aislamiento de estilos |
| OpenAPI | Contratos de comunicación |
| Vitest | Pruebas de componentes |

[Consultar stack tecnológico oficial](Documentacion/Arquitectura/3-vista-de-desarrollo/stack_tecnologico_PJL.md)

## 5. Diagrama de componentes

![Diagrama de componentes de July](Documentacion/Arquitectura/3-vista-de-desarrollo/imagenes/componentes-july.png)

## 6. Integración con Backend

La comunicación se realiza mediante las APIs publicadas en el API Gateway WSO2.

- Widget: consume las APIs publicadas en el Gateway.
- Panel: se comunica mediante el Gateway y el BFF.
- Backend: procesa las reglas de negocio.
- Frontend: captura, valida formatos y presenta información.

Las interfaces no acceden directamente a la base de datos.

[Consultar documentación de microservicios](Documentacion/Arquitectura/3-vista-de-desarrollo/microservicios-july.md)

## 7. Reutilización y mantenimiento

La arquitectura contempla:

- Componentes reutilizables.
- Contratos OpenAPI compartidos.
- Generación de clientes de API.
- Tokens de diseño compartidos.
- Separación de responsabilidades.
- Organización modular del código.

## 8. Usabilidad y accesibilidad

Se consideran los siguientes estándares como referencias:

- ISO 9241-11: usabilidad.
- ISO/IEC 25010: calidad del software.
- WCAG 2.2 AA: accesibilidad web.

## 9. Contribución individual

- Participación en el levantamiento del prototipo.
- Análisis de los requerimientos desde la perspectiva del usuario.
- Organización y documentación de la capa de presentación.
- Identificación de tecnologías, componentes y dependencias del frontend.
- Trazabilidad entre las interfaces y la arquitectura.

## 10. Estado actual

La organización inicial de la capa de presentación se encuentra realizada.

La implementación definitiva del widget está prevista para la etapa 1 y la del panel para la etapa 3.

La integración con los servicios reales y la validación de los estándares de calidad se encuentran pendientes.

---
CoreSystems-AI | Arquitectura de Software | UTPL
