# July · Panel de la cooperativa

## Panel conectado · SCRUM-74 a SCRUM-79

Desde esta carpeta, con Node 24.11, ejecutar `npm ci`, `npm test` y `npm run build`. Servir dist/panel/browser en HTTPS y publicar /runtime.json en el mismo origen.

```json
{"demo":false,"authority":"https://identidad.example.org","clientId":"panel","scope":"openid profile","loadUserInfo":false}
```

Registrar la raíz del sitio como URI de entrada y salida de WSO2. El flujo usa código OIDC con PKCE y almacenamiento en memoria. El perfil debe incluir roles con los valores de RolesPanel y agencia para el rol AGENCIA. Si los atributos solo llegan por UserInfo, activar loadUserInfo y autorizar los scopes correspondientes. El menú toma el primer rol reconocido. El BFF y los servicios validan autorización y pertenencia. WSO2 debe incluir todas las audiencias requeridas.

Enrutar /v1/panel al Panel.Bff del mismo origen. Permitir WebSocket en /v1/panel/tiempo-real y excluir la consulta access_token de los registros del proxy. El cliente envía Bearer en HTTP, observa cambio por SignalR y vuelve a consultar la conversación seleccionada cada 15 segundos en primer plano. No repite escrituras automáticamente. El endpoint /bff se usa únicamente en la demo.

- SCRUM-75 y 76. El asesor consulta oportunidades y acepta asignaciones. La ficha compuesta muestra la procedencia de los datos, citas e historial. Una derivación puede tardar en aparecer. Las conversaciones se consultan también por separado.
- SCRUM-77. El asesor programa recordatorios, registra documentos y gestiona el cierre. El prospecto confirma o cambia la cita por su canal. Agencia consulta semanas en hora de Ecuador continental y registra atención desde la hora de la cita.
- SCRUM-78. Se editan versiones vigentes de bienvenida, menús, catálogo, precalificación, prioridad y enrutamiento. Conocimiento admite propuesta y revisión por roles distintos. El BFF 583ad07 no ofrece todo el historial de versiones, edición de campañas por Marketing ni publicación del aviso por Protección de Datos. Estos perfiles pueden consultar el embudo y Protección de Datos también verifica la bitácora.
- SCRUM-79. El jefe consulta el embudo, los vencimientos y las entregas fallidas. El resultado de un reintento se consulta de nuevo en el servidor.

## Prueba de integración

Se usó una copia aislada de July.Flujos.Tests del backend 583ad07 con Oracle, Redis, RabbitMQ, CRM simulado y credenciales de prueba. Se comprobó el cliente HTTP y SignalR con los ocho roles, incluyendo respuestas 401 y 403. También se probaron publicación, aprobación y rechazo. El reintento se comprobó sobre una entrega ya sincronizada. Queda validar la recuperación de un fallo externo, los canales externos y el acceso en navegador con WSO2 y MFA institucionales.

`live.mjs` es una prueba aparte que modifica datos ficticios. Requiere una plataforma desechable nueva con Panel.Bff en 127.0.0.1:5199, un asesor con una única oportunidad asignada con cita en TEST y un usuario Agencia de TEST, como en Oportunidades.cs. Ejecutar `node --experimental-strip-types live.mjs` pasando por entrada estándar un objeto JSON de tokens efímeros de TokensPrueba.ParaAudiencias por nombre del enum RolColaborador. No guardar tokens en el repositorio. La prueba acepta la asignación, envía un mensaje, programa un recordatorio, registra un documento, envía la solicitud a resolución y comprueba el evento del comité. Puede haber oportunidades de otras agencias asignadas al mismo asesor. También propone y aprueba un parámetro, consulta configuración, embudo y bitácora.

### Seguimiento y cierre (SCRUM-77)

La prueba `seguimiento.mjs` comprueba que el cierre sin aprobación devuelva 409 con `MS05.SOLICITUD_NO_APROBADA` y mantenga el lead en gestión. Modifica dos oportunidades ficticias en una plataforma desechable. Requiere el BFF local en 127.0.0.1:5199 y dos oportunidades asignadas con cita futura. Crear cada una con los auxiliares AsesorAsync y OportunidadAsync de July.Flujos.Tests. Usar la agencia QA77 para la primera y QA78 para la segunda.

Pasar por entrada estándar a `node --experimental-strip-types seguimiento.mjs` un JSON con los identificadores id y otroId y los tokens efímeros Asesor, Otro, Agencia (QA77), JefeComercial y ComiteCredito. No almacenar credenciales. Cuando el script emita RECORDATORIO y el identificador de cita, el entorno de prueba debe ejecutar AdelantarRecordatorioAsync, esperar el aviso del prospecto, responder «Confirmo» y ejecutar LlegarHoraDeLaCitaAsync antes de dos minutos. Así se comprueba el rechazo anticipado y después la atención sin esperar varios días.

Verificar en Oracle los cierres DESEMBOLSADO y PERDIDO, ambas conversaciones cerradas, la atención y la ausencia de próximos avisos. El segundo cierre detiene los recordatorios y puede conservar el estado RESERVADA de la cita. Los envíos registrados por MS-13 y la sincronización del CRM utilizan proveedores simulados. No acreditan entrega externa.

## Demo independiente

SCRUM-74. El servidor local concede sesiones de prueba por rol. El comportamiento descrito a continuación pertenece al prototipo con datos en memoria.
SCRUM-78. Edición de contenido de ejemplo por módulo con historial y versión vigente. Administrador gestiona guiones y plantillas. Productos gestiona catálogo y revisa conocimiento. Comité gestiona reglas, Jefe comercial enrutamiento, Marketing campañas y Protección de datos el aviso. En Conocimiento, enviar una propuesta como Administrador, salir e ingresar como Productos para aprobar o rechazar. La verificación compara identidades y versiones en el servidor. Los ejemplos son contenido de prueba, no modifican motores de crédito.

SCRUM-77. Abrir Seguimiento y cita en la ficha del asesor. Los horarios son de Ecuador continental. Agencia solo ve códigos y horarios. El CRM local es una réplica en memoria, sin envíos externos. Se registran recordatorios, sin notificaciones reales.

SCRUM-76. Abrir la vista del prospecto y simular mensajes antes y después de tomar una conversación. La demo emula MS-02 en memoria. Falta el canal de entrega de WhatsApp y del widget por el BFF.

SCRUM-75. Asesor comercial muestra las oportunidades asignadas con prioridad, vencimiento (hora continental de Ecuador), origen de datos, historial y estado CRM. Buscar por nombre, línea o código. El servidor filtra por identidad antes de responder.

Aplicación Angular 21 para SCRUM-18. Desde esta carpeta, con Node 24.11 y npm, ejecutar `npm ci`, `npm test` y `npm start`. Abrir http://127.0.0.1:4218 y elegir un rol. Solo datos ficticios. El servidor de pruebas conserva los cambios en memoria hasta reiniciarse. No desplegar demo.mjs.
