# REA-13 · Datos sintéticos para los tres flujos de July

| Campo | Valor |
|---|---|
| Versión y fecha | 1.0 · 2026-12-29 |
| Historia | [SCRUM-58](https://coresystems-ia.atlassian.net/browse/SCRUM-58) · BD-E3.H3 · Borrador de laboratorio |
| Rama propia | `SCRUM-58-datos-sinteticos` desde `origin/SCRUM-57-retencion-supresion@0218d75` |
| Deriva de | PRO-01, CU-08, PLA-02, DAT-01, DAT-02, [REA-07](ddl-oracle-backend.md), [REA-08](versionado-oracle.md), [REA-09](bitacora-oracle.md), [REA-10](proyecciones-oracle.md), [REA-12](retencion-oracle.md) |

## Carga de prueba

Ejecutar desde la raíz con Docker local en modo Linux, Git, Bash, GNU Make, Python 3.13, .NET 10 y las herramientas del manifiesto restauradas con `dotnet tool restore`. La revisión de Backend debe estar disponible en Git. El comando prepara una instancia nueva de Oracle Free con FREEPDB1, genera e instala las migraciones y los complementos locales, comprueba los datos y retira el contenedor, su volumen anónimo y la red de prueba.

```sh
make test-sinteticos-oracle
```

El ensayo automático no publica puertos. El [ejecutor](../../../scripts/probar-oracle.sh) genera una marca aleatoria por ejecución. El [control de entorno](../../../tests/Shared/Oracle/Sinteticos/entorno.py) comprueba la marca, el identificador completo del contenedor, la imagen, la red, el volumen y la ausencia de Compose y de puertos no autorizados. No se proporciona una cadena de conexión, un archivo de clientes ni un destino externo. Repetir el comando crea otro laboratorio, sin vaciar tablas existentes.

## Demostración en DBeaver

1. Ejecutar `make demo-sinteticos-oracle` en una terminal interactiva. Esperar a que finalicen la carga y las comprobaciones.
2. Escribir una clave temporal exclusiva del ensayo de entre 16 y 30 caracteres alfanuméricos, comenzando con una letra. La entrada se oculta. No reutilizar credenciales de desarrollo ni guardar la clave en DBeaver.
3. Crear una conexión Oracle nueva con host `127.0.0.1`, el puerto aleatorio indicado en la terminal, servicio `FREEPDB1` y usuario `DEMO_58`. La cuenta tiene lectura de los objetos de demostración y ejecución de la función que verifica la bitácora.
4. Abrir [verificar.sql](../../../tests/Shared/Oracle/Sinteticos/verificar.sql) y ejecutar el script. Las consultas cruzan esquemas únicamente en este lector temporal de comprobación. Cada escritura corresponde al propietario local.
5. Desconectar DBeaver y pulsar Intro en la terminal para retirar el laboratorio. La base de desarrollo conserva su volumen y su puerto.

## Procedencia y límites

El [generador de SCRUM-58](../../../tests/Shared/Oracle/Sinteticos/Program.cs) de `913363e` compila en una extracción temporal del mismo [Backend b7b11ce](https://github.com/CoreSystems-IA/Arquitectura-Software/tree/b7b11ceea09434e1842ff436177f25fb941e5f43) que aporta las migraciones. Llama a Simulacion.Calcular, ReglaNegocio.Publicar, SolicitudCredito.Precalificar y DerivarARevision. Las entradas se basan en los [casos de prueba de MS09](https://github.com/CoreSystems-IA/Arquitectura-Software/blob/b7b11ceea09434e1842ff436177f25fb941e5f43/tests/Services/Ms09.Precalificacion/July.Services.Precalificacion.TestShared/Dobles.cs). El resultado JSON debe coincidir en dos ejecuciones antes de cargar. Las horas de inserción de auditoría y las huellas derivadas varían.

Los datos de la línea DEMO, sus versiones y los parámetros se usan solo para probar. No constituyen productos ni reglas autorizados. Las versiones locales de prioridad y enrutamiento sirven para enlazar registros. La asignación y la cita están preparadas para el caso APTO. No se decide un crédito, se mueve dinero ni se invoca un CRM. Los cuatro prospectos se distinguen por UUID. No tienen nombre, teléfono, cédula, correo ni índices de contacto. Los colaboradores usan etiquetas SINTETICO y correos bajo `example.invalid`.

Se respetan los límites de [Seguridad](https://github.com/CoreSystems-IA/Arquitectura-Software/blob/3cbcda3/Seguridad.md). La transición de consentimiento del cuarto prospecto se representa con una aceptación seguida del retiro. La supresión bajo orden se prueba por separado en SCRUM-57. Los identificadores de EF se escriben en el orden binario de Guid. Las proyecciones y el vínculo del asesor usan el orden del UUID del mensaje de SCRUM-55.

## Guion para la exposición del 6 de enero

Las acciones describen el recorrido de usuario que representa cada conjunto de filas. La carga invoca modelos de dominio y procedimientos de Oracle. Construye muestras de eventos para las proyecciones, sin publicar en RabbitMQ. Esta cobertura no incluye la interfaz, las APIs completas ni el envío de notificaciones. Los números remiten a las consultas de `verificar.sql`.

| Flujo y acción representada | Servicio y tabla | Evento de referencia | Consulta | Resultado esperado |
|---|---|---|---|---|
| 1 · Iniciar una conversación web y escribir | MS02.CONVERSACION y MENSAJE, MS04.PROSPECTO | ConversacionIniciada | 01 | Cuatro conversaciones con mensaje y prospecto |
| 1 · Aceptar el aviso o retirar el consentimiento | MS04.PROSPECTO | ConsentimientoAceptado y ConsentimientoRetirado | 02 | Cuatro sin identidad directa y un retiro sin lead |
| 1 · Registrar interés en un producto | MS05.LEAD | LeadRegistrado | 03 | Tres leads con aceptación |
| 2 · Confirmar solicitud y elegir el escenario | MS06.SOLICITUD_CREDITO, MS07.SIMULACION, MS08.LINEA_CREDITO_VERSION | SolicitudConfirmada, SimulacionCalculada y EscenarioElegido | 04 | Tres simulaciones enlazadas a su solicitud y versión vigente |
| 2 · Obtener la precalificación | MS09.REGLA_NEGOCIO y MS06.SOLICITUD_CREDITO | PrecalificacionEmitida | 04 | APTO, A_REVISAR con número de caso y NO_APTO |
| 3 · Reservar cita y aceptar la asignación | MS10.CITA y AGENCIA, MS05.LEAD, MS12.ASESOR_LINEA | CitaReservada y AsignacionAceptada | 05 | Una asignación con cita |
| 3 · Consultar la ficha, carga y embudo | MS11.V_FICHA_LEAD, MS12.V_ASESOR_CARGA, MS14.V_EMBUDO_CAPTACION | LeadPrecalificado y eventos de lectura | 06 | Tres fichas, cargas 0 y 1, tres altas |
| 3 · Verificar la auditoría | MS14.EVENTO | Ingesta por REGISTRAR_EVENTO | 07 | Once registros y primer error 0 |

## Resultados en Oracle Free

El 29 de diciembre de 2026, `make test-sinteticos-oracle` finalizó con código 0. Oracle aceptó 14 conexiones, verificó 12 migraciones en nueve historiales y recibió datos en 11 esquemas. La comparación previa a la carga encontró 236 columnas, 18 claves foráneas locales y las 61 diferencias con DAT de REA-07. La paridad del DDL sigue pendiente.

| Resultado calculado y persistido | Monto | Plazo en meses | Cuota | Capacidad de pago | Total |
|---|---:|---:|---:|---:|---:|
| APTO | 2000 | 12 | 177,70 | 210,00 | 2132,37 |
| A_REVISAR | 2250 | 12 | 199,91 | 210,00 | 2398,92 |
| NO_APTO | 2500 | 12 | 222,12 | 210,00 | 2665,48 |

Las consultas 01 a 03 devolvieron cuatro contactos, cuatro filas sin datos de identidad directa, un retiro sin lead y tres leads con consentimiento. Las consultas 04 y 05 devolvieron los tres resultados de la tabla en ese orden y una cita asignada. La consulta 06 confirmó tres fichas, cargas de 0 y 1 y tres altas. La consulta 07 contó 11 registros y devolvió 0 al verificar la cadena. El ejecutor comparó por separado importes de MS06, MS07 y MS11 y revisó los permisos del lector. Las consultas se ejecutaron con SQL*Plus mediante la cuenta temporal. La sesión gráfica de DBeaver queda para la presentación.

**Propuesta de PR dependiente de SCRUM-57.** Revisar la carga reproducible para los tres flujos de July, los límites de la cuenta de demostración y la correspondencia con MS07 y MS09. No se propone alterar servicios, contratos ni base persistente. Antes de integrar, acordar con Backend la revisión definitiva, validar la correspondencia de UUID y realizar el recorrido con los servicios de aplicación. Sigue pendiente la configuración de SonarScanner indicada en PO-05.

## Matriz de integración de Base de Datos

Los vínculos reúnen los archivos y evidencias de cada entrega en orden de dependencia. Los estados indican alcance técnico y no cambian Jira. Las pruebas de cada historia se detallan en su registro.

| Historia | Rama | Archivos y registro | Criterio | Pruebas | Estado | Dependencias |
|---|---|---|---|---|---|---|
| SCRUM-51 | SCRUM-51-usuarios-oracle-infra | [REA-06](oracle-local.md) · 01-usuarios.sh | Usuarios y permisos | test-oracle | Laboratorio | DBA para volumen existente |
| SCRUM-52 | SCRUM-52-migraciones-oracle | [PLA-06](../planes/migraciones-oracle.md) | Estrategia de migración | Revisión de EF y DDL | Propuesta | PO-04 y DBA |
| SCRUM-50 | SCRUM-50-referencias-entre-esquemas | [PLA-07](../planes/referencias-entre-esquemas.md) | Separar FK locales y referencias entre servicios | Contraste DAT | Análisis | Integridad entre servicios a cargo de Backend |
| SCRUM-49 | SCRUM-49-ddl-oracle-esquemas | [REA-07](ddl-oracle-backend.md) · ddl_oracle.py | Instalar y comparar | test-ddl-oracle | Paridad pendiente | 61 diferencias con DAT |
| SCRUM-53 | SCRUM-53-versionado-configuracion | [REA-08](versionado-oracle.md) · versionado_oracle.py | Publicación atómica e historial | test-versionado-oracle | Laboratorio | DDL y contratos de publicación |
| SCRUM-54 | SCRUM-54-bitacora-eventos | [REA-09](bitacora-oracle.md) · cadena.sql | Bitácora verificable | test-bitacora-oracle | Laboratorio | Ingesta y custodia |
| SCRUM-55 | SCRUM-55-proyecciones-lectura | [REA-10](proyecciones-oracle.md) · lectura.sql | Reconstruir vistas | test-proyecciones-oracle | Laboratorio | Consumidores de Backend |
| SCRUM-56 | SCRUM-56-cifrado-datos-personales | [REA-11](cifrado-oracle.md) · cifrado/MS04.sql | Búsqueda protegida, TDE y rotación | test-cifrado-oracle | Laboratorio | Seguridad, Vault y DBA |
| SCRUM-57 | SCRUM-57-retencion-supresion | [REA-12](retencion-oracle.md) · orden.sql | Retiro y reconstrucción | test-retencion-oracle | Parcial | D1 del delegado e integración del consumidor |
| SCRUM-58 | SCRUM-58-datos-sinteticos | [Generador y consultas](../../../tests/Shared/Oracle/Sinteticos/) | Tres resultados sin identidad personal | test-sinteticos-oracle | Laboratorio | Modelos y migraciones de la revisión indicada |
