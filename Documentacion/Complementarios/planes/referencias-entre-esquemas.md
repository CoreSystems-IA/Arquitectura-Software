# PLA-07 · Referencias de datos entre servicios

Versión 1.0 · 2026-12-27 · Borrador de SCRUM-50. Deriva de DAT-01 §7.5, DAT-02, SAD-03 C3 y PLA-02. Relacionado con LIN-01, CLS-01, SCRUM-49 y SCRUM-52.

## Recuento y corrección propuesta

DAT-02 contiene 39 cláusulas REFERENCES. Al repartirlas por DAT-01 hay 24 que siempre cruzan servicios, 14 siempre internas y una condicional, `regla_negocio.publicado_por`. Esta última es interna para MS12. Al copiar regla_negocio y regla_parametro en MS09 y MS11 se agregan dos referencias lógicas de publicación y dos FK internas de parámetros. La distribución física esperada para estas relaciones es **26 referencias externas y 17 FK internas**, sin contar nuevas tablas técnicas. No se crean FK Oracle externas.

La lista de DAT-01 §7.5 no explicita `fk_solicitud_simulacion_elegida` del ALTER TABLE de DAT-02. Propuesta para Arquitectura y Backend antes de modificar DAT-01: incluir la fila 22, separar la publicación de reglas según su dueño y exigir que la simulación elegida pertenezca a la solicitud. Mantener la relación lógica compuesta de CLS-01. Verificar con Backend los campos reales de cada mensaje. Los eventos de SAD-03 describen intención y no demuestran que el contrato esté implementado.

## Matriz de aceptación

El propietario del destino es su único escritor. Cada prueba de la última columna queda pendiente del contrato y del DDL. En todos los casos externos comprobar que se guarda el identificador y que no existe FK cruzada. Las referencias recibidas de IAM deben proceder de una identidad autenticada. No confiar en el identificador enviado en el cuerpo por el cliente.

| N.º | Esquema y origen | Dueño y destino lógico | Mecanismo previsto | Prueba de integración |
|---|---|---|---|---|
| 1 | MS12 colaborador.agencia_codigo | MS10 agencia.codigo | Catálogo de agencias | Validar código contra catálogo |
| 2 | MS08 linea_credito_version.publicado_por | MS12 colaborador.id_colaborador | IAM del panel | Conservar autor de la versión |
| 3 | MS02 plantilla_mensaje.publicado_por | MS12 colaborador.id_colaborador | IAM del panel | Conservar autor de plantilla |
| 4 | MS01 campana.publicado_por | MS12 colaborador.id_colaborador | IAM del panel | Conservar autor de campaña |
| 5 | MS12 asesor_linea.linea_codigo | MS08 linea_credito.codigo | Catálogo de productos | Verificar línea ofrecida |
| 6 | MS04 prospecto.(id_aviso_privacidad, tipo_aviso) | MS02 plantilla_mensaje.(id_plantilla, tipo) | Comando de consentimiento | Mantener versión del aviso aceptado |
| 7 | MS02 conversacion.id_prospecto | MS04 prospecto.id_prospecto | Primer mensaje y alta en MS04 | Correlacionar identidad devuelta por MS04 |
| 8 | MS02 conversacion.campana_codigo | MS01 campana.codigo | MensajeRecibido | Probar campaña y acceso directo |
| 9 | MS02 conversacion.id_asesor_asignado | MS12 asesor_comercial.id_colaborador | AsesorAsignado | Comprobar traspaso de conversación |
| 10 | MS02 mensaje.id_colaborador_emisor | MS12 colaborador.id_colaborador | Identidad del panel | Verificar emisor autenticado |
| 11 | MS02 mensaje.id_colaborador_destino | MS12 colaborador.id_colaborador | Destinatario del panel | Verificar destinatario y caso sin colaborador |
| 12 | MS05 lead.linea_codigo | MS08 linea_credito.codigo | Consulta de catálogo | Conservar código elegido |
| 13 | MS05 lead.id_asesor | MS12 asesor_comercial.id_colaborador | AsesorAsignado | Comparar asesor del lead y del evento |
| 14 | MS05 lead.(id_conversacion, id_prospecto) | MS02 conversacion.(id_conversacion, id_prospecto) | Comando de MS02 | Rechazar par de conversaciones y prospectos distintos |
| 15 | MS05 lead.(id_regla_prioridad, tipo_regla_prioridad) | MS11 regla_negocio.(id_regla, tipo) | PrioridadCalculada | Conservar regla de PRIORIDAD |
| 16 | MS05 lead.(id_regla_enrutamiento, tipo_regla_enrutamiento) | MS12 regla_negocio.(id_regla, tipo) | AsesorAsignado | Conservar regla de ENRUTAMIENTO |
| 17 | MS06 solicitud_credito.id_lead | MS05 lead.id_lead | Comando de MS02 | Verificar correspondencia y unicidad local |
| 18 | MS06 solicitud_credito.(id_regla_precalificacion, tipo_regla_precalificacion) | MS09 regla_negocio.(id_regla, tipo) | PrecalificacionEmitida | Conservar versión de PRECALIFICACION |
| 19 | MS06 solicitud_documento.registrado_por | MS12 colaborador.id_colaborador | IAM del panel | Verificar autor del registro |
| 20 | MS07 simulacion.id_solicitud | MS06 solicitud_credito.id_solicitud | Comando de MS02 | Asociar escenario a la solicitud indicada |
| 21 | MS07 simulacion.id_linea_version | MS08 linea_credito_version.id_linea_version | Catálogo vigente al calcular | Publicar otra versión y comprobar la referencia histórica |
| 22 | MS06 solicitud_credito.(id_simulacion_elegida, id_solicitud) | MS07 simulacion.(id_simulacion, id_solicitud) | Confirmar par con MS07 antes de EscenarioElegido, pendiente de acuerdo | Rechazar escenario de otra solicitud |
| 23 | MS10 cita.id_lead | MS05 lead.id_lead | Comando de MS02 | Correlacionar CitaReservada con el lead |
| 24 | MS14 evento.id_colaborador | MS12 colaborador.id_colaborador | Contexto auditado del panel | Verificar actor cuando corresponda |
| 25 | MS09 regla_negocio.publicado_por | MS12 colaborador.id_colaborador | IAM del panel | Atribuir publicación de precalificación |
| 26 | MS11 regla_negocio.publicado_por | MS12 colaborador.id_colaborador | IAM del panel | Atribuir publicación de prioridad |

**Restricciones que se conservan**. MS02 mantiene cuatro FK (opciones de plantilla, mensaje, opciones y adjuntos). MS06 conserva dos (factores y documentos). MS08 conserva cuatro (versión, plazos, palabras clave y requisitos). MS10 mantiene cita → agencia. MS12 mantiene asesor → colaborador, asesor_linea → asesor y autor de regla → colaborador. Cada uno de MS09, MS11 y MS12 conserva regla_parametro → regla_negocio. Las cascadas entre servicios desaparecen con su FK y requieren una política de ciclo de vida aprobada para SCRUM-57.

## Prueba de trazabilidad de las referencias

Desde la raíz ejecutar `py -X utf8 scripts/verificar-referencias-oracle.py` en Windows o `python3 scripts/verificar-referencias-oracle.py` en Linux. El verificador lee el reparto de DAT-01, expande las reglas según el tipo y compara los extremos y las columnas de la matriz con DAT-02. El resultado es estático. No acredita consumo de eventos.

El 2026-12-27 la comparación confirmó las 39 FK de referencia y el reparto en 26 referencias lógicas y 17 FK internas. Dos controles negativos en memoria rechazaron una columna de simulación equivocada y el cambio del propietario de la regla de MS09 a MS12.

## Comprobación física en FREEPDB1

Ejecutar como administrador tras aplicar la migración. Revisar cada fila y su estado contra el inventario. Ninguna fila debe tener propietarios distintos, estar deshabilitada ni quedar sin validar. Si no hay filas, la evidencia es insuficiente. El verificador de SCRUM-51 comprueba también la ausencia de FK entre esquemas.

```sql
SELECT c.owner, c.table_name, c.constraint_name, c.r_owner, p.table_name destino,
       c.status, c.validated
FROM dba_constraints c
JOIN dba_constraints p ON p.owner = c.r_owner AND p.constraint_name = c.r_constraint_name
WHERE c.constraint_type = 'R' AND REGEXP_LIKE(c.owner, '^MS[0-9]{2}$|^QUARTZ$')
ORDER BY c.owner, c.table_name, c.constraint_name;
```

El 2026-12-27 se ejecutó esta consulta en FREEPDB1. Devolvió cero filas porque todavía no hay tablas de negocio. La verificación física queda pendiente de SCRUM-49.

**PR propuesto · SCRUM-50**. Revisar el reparto y la referencia compuesta ausente en la lista de DAT-01 con Arquitectura y Backend. La matriz anticipa las pruebas de contrato. La sustitución física y la actualización del modelo siguen pendientes.
