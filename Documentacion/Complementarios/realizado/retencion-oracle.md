# REA-12 · Retención y retiro de consentimiento en Oracle

| Campo | Valor |
|---|---|
| Versión y fecha | 1.0 · 2026-12-28 |
| Historia | [SCRUM-57](https://coresystems-ia.atlassian.net/browse/SCRUM-57) · BD-E3.H2 · Borrador de laboratorio |
| Rama | `SCRUM-57-retencion-supresion` desde `origin/SCRUM-56-cifrado-datos-personales@ebde9c7` |
| Deriva de | DAT-01 §7.5, §10 y D1, DAT-02, LIN-01, SAD-02, PLA-02, [REA-09](bitacora-oracle.md), [REA-10](proyecciones-oracle.md) y [REA-11](cifrado-oracle.md) |

## Decisión pendiente

D1 designa al delegado de protección de datos (DPD) para definir conservación y disposición. En la matriz, **D1 significa plazo, inicio del cómputo y excepciones pendientes de confirmación**. No autoriza conservar indefinidamente ni ejecutar un borrado. Los responsables son propietarios técnicos propuestos. Las acciones y excepciones son puntos de revisión salvo las pruebas indicadas. El laboratorio utiliza decisiones sintéticas por objeto. Ningún plazo de prueba se traslada a la cooperativa.

## Matriz de disposición

Cada fila cubre la misma tabla en los esquemas indicados. Las evidencias son verificaciones previstas o ensayadas, sin datos de clientes. El inventario incluye tablas de configuración para evitar que un campo de autoría quede fuera.

| Esquema | Tabla | Dato personal o vínculo | Finalidad | Responsable | Plazo | Mecanismo propuesto | Excepción por revisar | Evidencia |
|---|---|---|---|---|---|---|---|---|
| MS01 | CAMPANA | Publicador | Atribución | Canales | D1 | Separar autor del historial | Versión publicada | Autoría revisada |
| MS02 | CONVERSACION | Prospecto, sesión, necesidad, asesor | Atención | Conversación | D1 | Invalidar sesión y desvincular tras tratar hijos | Antes del aviso o sin aceptación | Sesión inválida y recuentos |
| MS02 | MENSAJE | Texto, emisor, destino, ID externo | Diálogo | Conversación | D1 | Suprimir texto y referencias tras hijos | Reclamo documentado | Sin contenido recuperable |
| MS02 | MENSAJE_ADJUNTO | URL y archivo | Soporte | Conversación | D1 | Retirar objeto, copias y URL | Custodia acreditada | Objeto inaccesible |
| MS02 | MENSAJE_OPCION | Respuesta vinculada | Diálogo | Conversación | D1 | Suprimir con mensaje | Misma del mensaje | Sin hijos huérfanos |
| MS02 | PLANTILLA_MENSAJE | Publicador | Evidencia de aviso | Conversación | D1 | Restringir autoría | Prueba de versión | Versión verificable |
| MS02 | PLANTILLA_OPCION | Texto genérico | Interfaz | Conversación | D1 | Revisar contenido libre | Versión histórica | Muestreo sin identidad |
| MS02 | PARAMETRO | Publicador y aprobador | Configuración | Conversación | D1 | Separar referencias | Auditoría de cambios | Historial revisado |
| MS04 | PROSPECTO | Identidad, contacto, índices, perfil y aviso | Consentimiento y atención | Prospectos | D1 | Suprimir identidad, perfil e índices y acotar evidencia | Nueva aceptación, rechazo inicial, otra finalidad | Ensayo de retiro y concurrencia |
| MS05 | LEAD | Prospecto, conversación, necesidad, seguimiento | Gestión comercial | Leads | D1 | Cancelar seguimiento y desvincular | Lead perdido o en gestión | Sin vínculo activo |
| MS06 | SOLICITUD_CREDITO | Prospecto, ingresos, finalidad, actividad | Evaluación | Solicitudes | D1 | Suprimir atributos y enlaces tras dependientes | Expediente en curso | Inventario por solicitud |
| MS06 | SOLICITUD_FACTOR | Descripción ligada al caso | Explicación | Solicitudes | D1 | Suprimir o reducir al mínimo | Revisión de decisión | Sin texto identificable |
| MS06 | SOLICITUD_DOCUMENTO | Recepción y registrador | Soporte | Solicitudes | D1 | Retirar referencia y verificar custodia aparte | Evidencia requerida | Conciliación documental |
| MS07 | SIMULACION | Cuotas y montos vinculados | Simular | Simulación | D1 | Suprimir vínculo y detalle | Oferta documentada | Sin enlace con solicitud |
| MS08 | LINEA_CREDITO | Código de catálogo | Productos | Catálogo | D1 | Excluir si solo es catálogo | Uso fuera del modelo | Revisar columnas |
| MS08 | LINEA_CREDITO_VERSION | Publicador | Versionado | Catálogo | D1 | Restringir autoría | Histórico inmutable | REA-08 |
| MS08 | LINEA_TASA | Aprobador | Aprobación | Catálogo | D1 | Restringir autoría | Histórico inmutable | REA-08 |
| MS08 | LINEA_PALABRA_CLAVE | Texto de catálogo | Clasificar | Catálogo | D1 | Comprobar ausencia de identidad | Texto libre | Revisión de valores |
| MS08 | LINEA_PLAZO | Parámetro general | Ofertas | Catálogo | D1 | Excluir si no hay titular | Cambio de uso | Revisar columnas |
| MS08 | LINEA_REQUISITO | Texto de catálogo | Informar | Catálogo | D1 | Comprobar ausencia de identidad | Texto libre | Revisión de valores |
| MS09,MS11,MS12 | REGLA_NEGOCIO | Publicador | Versionado | Propietario de la regla | D1 | Separar autoría y reglas | Reconstrucción histórica | REA-08 |
| MS09,MS11,MS12 | REGLA_PARAMETRO | Valor configurable | Parametrizar | Propietario de la regla | D1 | Evitar identificadores | Texto libre | Revisión de valores |
| MS02,MS08,MS09,MS11,MS12 | VERSION_EN_ALTA | ID técnico de versión | Control transaccional | Propietario de versión | Hasta fin de transacción | ON COMMIT DELETE ROWS | Sin identidad de prospecto | REA-08 y catálogo temporal |
| MS10 | AGENCIA | Referencia organizativa | Localizar | Agenda | D1 | Revisar campos de contacto | Datos corporativos | Revisar columnas |
| MS10 | HORARIO_AGENCIA | Publicador | Agenda | Agenda | D1 | Restringir autoría | Versionado | Historial revisado |
| MS10 | CITA | Lead, lugar, hora | Atención | Agenda | D1 | Desvincular reserva y avisos | Cita vigente | Sin recordatorios |
| MS12 | COLABORADOR | Nombre, correo, rol, agencia | Acceso interno | Asignación e IAM | D1 | Desactivar y separar identidad | Relación laboral | Baja conciliada |
| MS12 | ASESOR_COMERCIAL | Colaborador y disponibilidad | Asignación | Asignación | D1 | Retirar perfil tras reasignar | Casos abiertos | Sin carga pendiente |
| MS12 | ASESOR_LINEA | Asesor y especialidad | Enrutamiento | Asignación | D1 | Retirar asociación | Reasignación | Sin rutas al asesor |
| MS14 | EVENTO | IDs enlazables y valores filtrados | Trazabilidad | Auditoría | D1 | Minimizar al ingreso y limitar lectura | Integridad y custodia | REA-09 y verificación de cadena |
| MS14 | EVENTO_CABEZA | Secuencia y huella técnica | Integridad | Auditoría | D1 | Tratar con cadena completa | Cierre de cadena | Verificación de cabecera |
| MS11,MS12,MS14 | LECTURA_EVENTO | Referencias, factores, montos o hitos | Reconstruir vistas | Dueño de lectura | D1 | Retirar historia autorizada e impedir reingreso | Retención local específica | Reentrega rechazada |
| MS11,MS12,MS14 | LECTURA_ACTUAL | Referencias a historia | Paneles | Dueño de lectura | D1 | Retirar punteros antes del historial | Datos de otros titulares | Reconstrucción |
| MS04,MS11,MS12,MS14 | ORDEN_RETIRO | Evento, objeto y decisión enlazables | Evitar reinserción | Dueño local y DPD | D1 | Restringir acceso y retirar tras horizonte de copias y eventos | Restauraciones pendientes | Marca de ejecución |
| MS01,MS02,MS04,MS05,MS06,MS07,MS08,MS09,MS10 | INBOX | ID de entrega | Idempotencia | Backend | D1 | Depurar tras ventana acordada | Reintentos | Verificar duplicados |
| MS01,MS02,MS04,MS05,MS06,MS07,MS08,MS09,MS10 | OUTBOX | Payload, trazas, errores e IDs | Entrega | Backend | D1 | Minimizar y depurar tras confirmaciones | Retiro pendiente o reintentos | Conciliar entregas |
| MS01,MS02,MS04,MS05,MS06,MS07,MS08,MS09,MS10 | __EFMigrationsHistory | Versión técnica | Despliegues | Backend | D1 | Excluir si solo contiene versiones | Cambios de esquema | Historial EF |

## Límites entre responsabilidades

El [manejador de Backend en b7b11ce](https://github.com/CoreSystems-IA/Arquitectura-Software/blob/b7b11ceea09434e1842ff436177f25fb941e5f43/src/Services/Ms04.Prospectos/July.Services.Prospectos/Prospecto/Features/RegistrarConsentimiento/v1/RegistrarConsentimiento.cs) ya publica `ConsentimientoRetirado` y solicita avisar a Protección de Datos cuando una aceptación pasa a retiro. Un rechazo inicial no genera ese evento. [Seguridad](https://github.com/CoreSystems-IA/Arquitectura-Software/blob/3cbcda3/Seguridad.md) define R1 y R2. La evidencia de finalidad, versión, canal, fecha, titular e identificador externo corresponde a [SCRUM-65](https://coresystems-ia.atlassian.net/browse/SCRUM-65). El registro de MS04 conserva la última decisión, sin reconstruir el historial completo. Las diferencias de [REA-07](ddl-oracle-backend.md) siguen abiertas. VERSION_AVISO no permite inferir ID_AVISO_PRIVACIDAD ni TIPO_AVISO.

1. El consumidor de Backend deberá reconocer `ms04.consentimiento-retirado` y resolver cada ámbito local. El evento por sí mismo no acredita permiso para suprimir todos los tratamientos. Un responsable distinto del consumidor debe registrar la decisión, los objetos afectados, la fecha de ejecución y las excepciones. La [orden](../../../deployments/configs/oracle/retencion/orden.sql) nace suspendida. El ensayo usa únicamente identificadores ficticios.
2. En [MS04](../../../deployments/configs/oracle/retencion/MS04.sql), enlazar los dos RAW de APLICAR_RETIRO con el identificador del evento y del prospecto según el orden de bytes de Guid de .NET. La rutina comprueba la ruta y los identificadores en OUTBOX, la versión, el canal, el estado y la fecha exacta de retirada registrada en PROSPECTO. No autorizar basándose solo en el último estado negativo. Mantener el evento original hasta conciliar la operación. Si falta, detener y revisar sin reconstruirlo. Conceder al consumidor solo EXECUTE.
3. La actualización quita cifrados, procedencias, índices ciegos, datos de socio y perfil. Quedan ID, canal, creación y evidencia de la decisión. Se trata de supresión selectiva. Estos vínculos impiden afirmar anonimización irreversible. Antes de activar, Backend debe evitar que otras escrituras tardías repongan el perfil y validar el tratamiento de nuevos contactos.
4. Para [lecturas](../../../deployments/configs/oracle/retencion/lectura.sql), resolver en cada servicio los identificadores del titular, conversaciones, leads, solicitudes, simulaciones y citas. El ID del objeto de lectura sigue el UUID de SCRUM-55. MS12 y MS14 requieren los leads porque sus proyecciones no conservan el prospecto. Bloquear antes de reconstruir, retirar primero las referencias actuales y después su historial. La protección contra reentrega depende de conservar las marcas de retiro y de una lista completa de objetos. No hay consultas entre esquemas. La evaluación recorre el historial bajo bloqueo exclusivo de escritura. Antes de producción, medir duración y contención con el volumen previsto.
5. Confirmar el trabajo de cada propietario y su inbox en una sola transacción local. Ante error revertir. No confirmar el mensaje como procesado mientras falte una decisión o un objeto por conciliar. La misma entrega confirmada no repite la operación. Los errores 20090 y 20091 indican orden ausente, suspendida o futura. 20092 y 20093 indican evento o consentimiento incompatible. 20094 indica intento de reincorporar un objeto retirado. Registrar solo códigos y recuentos, sin el cuerpo del mensaje. Separar reintentos transitorios de entregas rechazadas de forma definitiva.

## Bitácora, copias y restauración

MS14 mantiene EVENTO y su cabecera de solo inserción según [SCRUM-48](https://coresystems-ia.atlassian.net/browse/SCRUM-48). El ensayo comprueba el enmascaramiento de contacto y la integridad de la cadena antes y después de retirar las proyecciones. Los IDs aún son vinculables. El DPD debe especificar campos, base, plazo, excepciones y disposición al cierre de la cadena. No hay autorización para alterar registros históricos ni una validación jurídica de su contenido.

El DBA debe incluir respaldos, instantáneas, réplicas y archivos de recuperación en la política. Registrar vigencias y órdenes pendientes en un inventario protegido independiente de la copia restaurada. Restaurar en cuarentena, recuperar las decisiones posteriores, aplicar los retiros por propietario, reconstruir lecturas y verificar bitácora y recuentos antes de habilitar accesos o reproducir colas. Si no se puede conciliar una orden, mantener el entorno aislado. La reconstrucción de vistas del ensayo no equivale a restaurar un respaldo físico.

Incluir además adjuntos externos, cachés, exportaciones, mensajes fallidos, registros de envío de MS13 y trazas en la revisión del DPD. MS03 carece de tabla propia en DAT-01. Confirmar por separado el tratamiento de entradas anteriores al aviso, el primer mensaje, la negativa inicial y las conversaciones sin aceptación que señala LIN-01. No se ejecuta ninguna limpieza sobre esos sistemas.

## Evidencias del 28 de diciembre de 2026

El segundo ensayo de `make test-retencion-oracle` terminó con código 0 en FREEPDB1 de Oracle Free. Se verificaron doce migraciones en nueve historiales y la matriz coincidió con las 76 tablas del laboratorio. La primera ejecución detectó cinco tablas temporales omitidas. Se incorporaron al inventario y se comprobó su duración transaccional. Las 61 diferencias previas de REA-07 se mantienen. Este resultado no habilita la promoción del DDL.

MS04 rechazó solicitudes sin orden, suspendidas, futuras, sin evento concordante o con estado cambiado. Dos sesiones concurrentes y una reentrega completaron una única orden. La reversión preservó ambas identidades. Tras confirmar, solo la identidad autorizada quedó sin datos de contacto ni índices. En MS11, MS12 y MS14 la reconstrucción no repuso datos retirados y las reentregas se rechazaron. El segundo lead de MS14 permaneció visible, la comprobación de cadena devolvió 0 y el contacto seguía enmascarado.

## Reproducción y revisión

Ejecutar `make test-retencion-oracle` en la raíz con Docker, Git Bash, GNU Make, Python 3.13, .NET 10, las herramientas del manifiesto restauradas y el commit de Backend disponible. El [ejecutor](../../../scripts/probar-oracle.sh) genera las migraciones en un directorio temporal y las instala en una instancia nueva sin puertos publicados. Reutiliza los ensayos de versionado, bitácora y lectura. La [prueba](../../../tests/Shared/Oracle/prueba_retencion.py) instala los complementos en esa instancia, comprueba los permisos y compara el catálogo real con la matriz. Al salir se retira el contenedor con su volumen anónimo. Ningún script se incorpora al arranque de desarrollo.

La prueba inserta un evento sintético en OUTBOX con la forma del contrato. Ejecuta el procedimiento desde una cuenta con permiso de ejecución, prueba la concurrencia con dos sesiones y comprueba que un segundo prospecto queda intacto. En las lecturas trabaja como propietario local. Las pruebas usan valores binarios ficticios para verificar la retirada. El cifrado se ensaya por separado en SCRUM-56. Quedan fuera RabbitMQ, el consumo HTTP y la integración de los servicios. Las pruebas unitarias de la matriz y del aislamiento se ejecutan con `py -X utf8 -B tests/Shared/Oracle/test_retencion.py`.

**Propuesta de PR dependiente de SCRUM-56.** Revisar el control de órdenes y la supresión selectiva de MS04 en `d2b5076`, la retirada local de lecturas y la cobertura del inventario. Validar con Backend la llamada transaccional, el mapeo binario, la resolución de objetos relacionados y la vida de OUTBOX. Confirmar la política con el DPD, la custodia y recuperación con el DBA y los campos de evidencia con Seguridad. La integración de SonarScanner depende de PO-05. Mantener SCRUM-57 abierta hasta disponer de plazos autorizados, validar las excepciones y comprobar el circuito completo.
