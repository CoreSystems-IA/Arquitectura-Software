# July · Panel de la cooperativa

SCRUM-79. Como Jefe comercial, revisar el embudo, vencidos y errores de CRM. Reintentar una falla retira el registro de la lista de la demo. El embudo local asume una progresión lineal de etapas. En producción se requieren las trazas de MS-14 y la confirmación de sincronización de MS-11.

Las seis historias usan el prototipo SCRUM-87 como referencia visual. Las pruebas locales no sustituyen la revisión UX/UI, la autenticación con WSO2 ni las pruebas con Panel.Bff, MS-02, MS-05, MS-10 a MS-14 y el CRM real.

SCRUM-78. Edición de contenido de ejemplo por módulo con historial y versión vigente. Administrador gestiona guiones y plantillas. Productos gestiona catálogo y revisa conocimiento. Comité gestiona reglas, Jefe comercial enrutamiento, Marketing campañas y Protección de datos el aviso. En Conocimiento, enviar una propuesta como Administrador, salir e ingresar como Productos para aprobar o rechazar. La verificación compara identidades y versiones en el servidor. Los ejemplos son contenido de prueba, no modifican motores de crédito.

SCRUM-77. Abrir Seguimiento y cita en la ficha del asesor. Los horarios son de Ecuador continental. Agencia solo ve códigos y horarios. El CRM local es una réplica en memoria, sin envíos externos. Se registran recordatorios, sin notificaciones reales.

SCRUM-76. Abrir la vista del prospecto y simular mensajes antes y después de tomar una conversación. La demo emula MS-02 en memoria. Falta el canal de entrega de WhatsApp y del widget por el BFF.

SCRUM-75. Asesor comercial muestra las oportunidades asignadas con prioridad, vencimiento (hora continental de Ecuador), origen de datos, historial y estado CRM. Buscar por nombre, línea o código. El servidor filtra por identidad antes de responder.

Aplicación Angular 21 para SCRUM-18. Desde esta carpeta, con Node 24.11 y npm, ejecutar `npm ci`, `npm test` y `npm start`. Abrir http://127.0.0.1:4218 y elegir un rol. Solo datos ficticios. El servidor de pruebas conserva los cambios en memoria hasta reiniciarse. No desplegar demo.mjs.

## SCRUM-74

El perfil local se limita a 127.0.0.1. El servidor concede sesiones efímeras de prueba y verifica permisos en cada operación. Los ocho nombres de rol proceden de RolesPanel.cs. Política provisional hasta validar con Seguridad.

En producción servir solo dist/panel/browser y proporcionar /runtime.json con demo false, authority (emisor HTTPS de WSO2), clientId y scope. Registrar la raíz del sitio para ingreso y salida. La SPA usa código OIDC con PKCE y mantiene el token en memoria. MFA se configura en WSO2. Las llamadas POST /bff con Bearer y {page,action,data} son una propuesta de contrato. session devuelve {role,name}. Panel.Bff debe validar los tokens, roles, titularidad y permisos en servidor. Sustituir este adaptador por el cliente generado cuando Backend publique OpenAPI. No hay verificación institucional todavía.
