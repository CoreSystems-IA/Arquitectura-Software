# Panel.Bff · BFF del panel

> **Estado:** organización hecha; el contenido llega en la **etapa 3 (flujo 3 de CU-08)** ([SAD-07, sección 10](../../../Documentacion/Complementarios/planes/plan-organizacion-monorepositorio.md#10-plan-de-migración-por-etapas)).

BFF del panel en NestJS (con su *gateway* de WebSocket): une las bandejas de varios servicios, enmascara los datos según el rol y mantiene el canal en tiempo real. Es lo único que el panel ve detrás del gateway. Desplegable: imagen `bff-panel`. Responsable: Backend.
