# REA-10 · Proyecciones de lectura en Oracle

| Campo | Valor |
|---|---|
| Versión y fecha | 1.0 · 2026-12-28 |
| Historia y estado | [SCRUM-55](https://coresystems-ia.atlassian.net/browse/SCRUM-55) · BD-E2.H3 · Borrador de Base de Datos |
| Rama propia | `SCRUM-55-proyecciones-lectura`, creada desde `origin/SCRUM-54-bitacora-eventos@3b8ab26` |
| Commits | `df43627` para las proyecciones, `ff842f2` para la precisión temporal y `a6762a4` para las pruebas |
| Referencias | DAT-01, DAT-02 §9, CLS-01, SAD-03, PLA-02, [REA-07](ddl-oracle-backend.md) y [REA-09](bitacora-oracle.md) |

## Qué existe en Backend

Se revisaron las ramas Backend, SCRUM-8 y SCRUM-9. MS11, MS12 y MS14 solo tienen su definición de servicio en esas ramas. Se tomaron las claves y los campos del [AsyncAPI de Backend en b7b11ce](https://github.com/CoreSystems-IA/Arquitectura-Software/tree/b7b11ceea09434e1842ff436177f25fb941e5f43/src/Contracts/asyncapi) y los registros de July.Services.Shared. Esta entrega se limita a Oracle y pruebas. El consumo de RabbitMQ, el inbox, los contratos publicados y la confirmación del mensaje siguen a cargo de Backend.

| Vista | Alimentación y semántica |
|---|---|
| [MS11.V_FICHA_LEAD](../../../deployments/configs/oracle/proyecciones/MS11.sql) | El alta de MS05 crea la ficha. Se correlacionan conversación de MS02, condición de socio de MS04, elección de MS06, simulación de MS07, precalificación de MS05 y MS09 y citas de MS10. Cada cita conserva su última reserva, reprogramación o confirmación. Se muestra la primera fecha de las citas conocidas. |
| [MS12.V_ASESOR_CARGA](../../../deployments/configs/oracle/proyecciones/MS12.sql) | Usa COLABORADOR y ASESOR_COMERCIAL de SCRUM-49. Cuenta una vez cada lead en ASIGNADO o EN_GESTION, incluidos asesores con carga cero. `ms12.asignacion-aceptada` representa EN_GESTION según CLS-01. El contrato sigue en propuesta. La rutina local ACTUALIZAR_CARGA permite ensayar asignaciones, cambios de asesor y cierres sin inventar rutas de mensajería. |
| [MS14.V_EMBUDO_CAPTACION](../../../deployments/configs/oracle/proyecciones/MS14.sql) | Cuenta leads distintos registrados por hito observado. Incluye alta, elección, solicitud confirmada, precalificación, reserva y aceptación. Una etapa sin observaciones no genera fila. Un lead puede figurar en varias etapas. Esta cuenta no representa un saldo ni una tasa de conversión. El embudo solo conserva claves de correlación y fechas. La bitácora de SCRUM-54 mantiene su propia finalidad de auditoría. |

La ficha expone las 36 columnas de DAT-02. Se reservan valores nulos para número de seguimiento, necesidad, prioridad, campaña, edad, actividad registrada, orígenes de datos personales, destino, ingresos, actividad económica y tasa cuando los contratos no los publican. DATOS_FALTANTES únicamente informa sobre la elección de simulación observada. Una lista vacía no certifica la completitud del expediente. La falta de eventos de atención o cancelación impide retirar una cita por esos motivos. Validar con Backend los contratos faltantes y el ciclo completo de carga antes de usar estas cifras en producción.

## Interfaz de actualización y consistencia

1. El consumidor valida el contrato y utiliza una conexión del propietario. En la misma transacción que su inbox llama a [APLICAR_EVENTO](../../../deployments/configs/oracle/proyecciones/aplicar_evento.sql) con la clave de enrutamiento y el JSON de integración mediante parámetros enlazados. El sobre contiene `id` y `ocurridoEn` con zona. Para MS12, la operación local recibe ID de cambio, instante ISO con zona, ID de lead, ID de asesor y estado.
2. La [persistencia local](../../../deployments/configs/oracle/proyecciones/lectura.sql) guarda en LECTURA_EVENTO el subconjunto proyectado. Un mismo ID con igual información se ignora. Un ID repetido con distintos datos proyectados falla con ORA-20071. Los UUID se convierten a RAW(16) en orden hexadecimal del texto. Acordar la conversión con el proveedor .NET antes de integrar.
3. LECTURA_ACTUAL apunta a una fila por tema y objeto. Ordena por instante con siete decimales y desempata por ID. Es un orden determinista, sujeto a la calidad de los relojes de origen. El consumidor confirma el conjunto antes de reconocer la entrega. Si hay error, revierte la transacción. Los datos relacionados pueden llegar antes del alta y se hacen visibles cuando coinciden las claves.
4. Para reconstruir se usa RECONSTRUIR_LECTURA con el propietario. Toma un bloqueo exclusivo del historial con espera de hasta 30 segundos y recompone las referencias en una transacción. Confirmar tras verificar o revertir ante error. No recupera hechos que jamás llegaron. Definir retención y supresión con Seguridad, en especial para factores y cifras de MS11.

Cada instalación es local. El ejecutor concede CREATE VIEW y CREATE PROCEDURE durante la instalación y los retira incluso si falla. No se crean sinónimos, enlaces ni permisos de lectura cruzada. Para despliegue, separar permisos de consumo, consulta y reconstrucción y acordar el mecanismo de migración de PO-04.

Ejemplo para el adaptador de Backend con variables enlazadas en la sesión del propietario. La transacción y la decisión de reintento corresponden al consumidor. El parámetro de evento recibe el cuerpo de integración completo. En MS14 la misma transacción puede registrar la evidencia de auditoría mediante la interfaz de REA-09.

```sql
BEGIN
    aplicar_evento(:clave_enrutamiento, :evento_json);
END;
/
```

Las lecturas de detalle se pueden limitar por las claves de la vista. El índice primario de LECTURA_ACTUAL selecciona un evento vigente por tema y objeto. IX_LECTURA_ORDEN agrupa la historia para la reconstrucción. La clave foránea se limita al registro del mismo esquema.

```sql
-- MS11
SELECT id_lead, estado, resultado, proxima_cita FROM v_ficha_lead WHERE id_lead = :id_lead;
-- MS12
SELECT id_colaborador, carga_actual FROM v_asesor_carga WHERE disponible = TRUE;
-- MS14
SELECT etapa, total_leads FROM v_embudo_captacion ORDER BY etapa;
```

## Repetición y evidencia

Usar los [prerrequisitos de SCRUM-49](ddl-oracle-backend.md#repetición-local-y-controles) y `make test-proyecciones-oracle`. En PowerShell sin Make, desde la raíz del repositorio, ejecutar lo siguiente.

```powershell
py -B -X utf8 tests/Shared/Oracle/test_proyecciones.py
if ($LASTEXITCODE) { throw 'Fallaron los controles de SCRUM-55' }
& 'C:/Program Files/Git/bin/bash.exe' scripts/probar-oracle.sh --proyecciones
if ($LASTEXITCODE) { throw 'Falló la integración en Oracle' }
```

La [prueba](../../../tests/Shared/Oracle/prueba_proyecciones.py) usa datos sintéticos y una instancia temporal. El arranque de desarrollo no instala estas vistas. En el ensayo local se contrastaron mensajes de 11 rutas con el sobre y los esquemas AsyncAPI de la revisión fijada.

| Caso | Evidencia en Oracle Free 23-slim |
|---|---|
| MS11 | El alta duplicada generó una sola ficha. Se verificaron moneda y escala, versiones, factores, cambio de cita, zona, rechazo de datos inválidos y ausencia de cruces entre solicitudes. Una propiedad de prueba no autorizada quedó fuera del historial. |
| MS12 | Se comprobaron carga cero, reasignación, cierre y empate. Dos sesiones concurrentes confirmaron que una actualización atrasada no reabre un lead cerrado. |
| MS14 | Se observaron seis hitos con dos altas. Dos citas de un mismo lead contaron una sola vez. La proyección se mantuvo separada del contenido de EVENTO. |
| Reconstrucción | Se recuperaron los mismos identificadores vigentes en 8 claves de MS11, 1 de MS12 y 7 de MS14. |

En un ensayo se observó que un parámetro temporal de PL/SQL redondeaba la fracción `.1234567` a `.1234570`. Se corrigió la conversión y se incorporó la verificación de los siete decimales. En otra ejecución se agotaron los 40 segundos de espera de MS14. La prueba compartida verifica el bloqueo entre las dos sesiones mediante V$SESSION o una espera TX en V$LOCK. El máximo de espera es de 90 segundos. Si el segundo escritor falla o termina sin esperar, la prueba falla.

## Propuesta de PR

**SCRUM-55 · Proyectar la ficha del lead, la carga de asesores y el embudo en Oracle.** Revisar como cambio dependiente de SCRUM-54. Coordinar con Backend el alcance de las suscripciones, los campos ausentes y las transiciones de MS12. Medir el rendimiento con volumen representativo. El proyecto aún tiene pendiente configurar SonarScanner en Jenkins según PO-05.
