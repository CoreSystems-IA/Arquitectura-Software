# widget-prospecto · chat del prospecto

> El elemento usa HTTP y WebSocket según el contrato de MS-01 en SCRUM-10, commit 583ad07. La prueba con los servicios institucionales sigue pendiente.

## Prueba local

Desde esta carpeta con Node 24, ejecuta `npm ci` si faltan las dependencias y después `npm run dev -- --host 127.0.0.1 --port 5174`. Abre la URL que imprime Vite. Usa datos ficticios.

1. Continúa sin aceptar y comprueba que solo hay consultas generales locales, sin campo de texto.
2. Revisa el aviso, marca la casilla de fallo y acepta. El campo debe seguir oculto hasta confirmar el reintento.
3. Prueba las respuestas rápidas y la solicitud de asesor. La demo no transfiere conversaciones reales.
4. Simula un fallo al enviar un mensaje, reintenta y vuelve a abrir el chat. Debe aparecer una sola copia del mensaje. La sesión se conserva al minimizar y se pierde al recargar.

Ejecuta `npm test` para probar la sesión y `npm run build` para comprobar tipos y generar `dist/july.js`. La simulación de la página de prueba no forma parte de la biblioteca.

## Flujos simulados en index.html

SCRUM-73 muestra el resultado al elegir un plazo. Cambia el selector de prueba de la página antes de elegirlo para recorrer APTO, A_REVISAR y NO_APTO. El servidor no evalúa a personas. Muestra documentos de ejemplo según la línea y permite reservar o cambiar el horario en la misma agencia. Vuelve al chat y pulsa «Precalificarme» para recuperar la cita durante la sesión. Al recargar se pierde el acceso desde el navegador.

Las operaciones resultado, horarios, reservar y reprogramar de la demo representan la futura coordinación de MS-08, MS-09 y MS-10. No se deben enviar demoResult ni los datos de ejemplo a producción. Las citas se guardan solo en memoria y no bloquean agendas reales. Para probar otra línea, recarga y cambia la selección del paso 3. Ninguna de estas pruebas certifica la conexión con WSO2.

SCRUM-72 compara el plazo solicitado con otra opción. El servidor de desarrollo conserva hasta 100 solicitudes de ejemplo con sus escenarios durante una ventana de acceso de 30 minutos. Solo guarda importes, línea, plazos e identificadores. La tasa de prueba es ficticia. La operación simular recibe idSolicitud y entrega los escenarios con amortizacion. En producción MS-02 debe obtenerlos de MS-07 y MS-08. No exponer el JWT interno en el navegador.

SCRUM-71 añade captura en tres grupos y un resumen editable. Tras aceptar, pulsa «Simular un crédito» y «Usar datos ficticios». Prueba un plazo de 61 meses para comprobar el rechazo del servidor local y corrígelo a 12. Las restricciones de la demo no son políticas de la cooperativa.

## Canal conectado

Para probar el contrato con datos ficticios, ejecutar `npm run contract` y abrir http://127.0.0.1:5186/. El servidor local sirve la biblioteca compilada. El mensaje «fallar» provoca un 503 una vez, «cortar» interrumpe el WebSocket y «expirar» provoca un 401. Este servidor no ejecuta los microservicios .NET.

Para probar WSO2, definir VITE_JULY_GATEWAY y VITE_JULY_AVISO en .env.local con URL públicas HTTPS, reiniciar Vite y abrir /integracion.html. No usar secretos ni tokens en esas variables. La página principal sigue disponible para la demo independiente. Para incrustar la biblioteca en el sitio:

```html
<script defer src="/july.js"></script>
<july-chat gateway="https://gateway.example.org/july" aviso="https://example.org/privacidad"></july-chat>
```

El gateway es la base anterior a /v1/canales/web. Debe admitir el origen del sitio, POST, Content-Type, X-Token-Sesion y la actualización a WebSocket. El JWT interno corresponde al gateway. El cliente no llama directamente a MS-04 ni a MS-06 a MS-10.

1. Al conectar se crea una sesión con paginaOrigen sin parámetros ni fragmento. El token solo se conserva en memoria.
2. El primer mensaje de /conexion incluye tokenSesion y, al reanudar, desde. Las entregas se deduplican por idMensaje. No se incluyen tokens en la URL.
3. «Iniciar conversación» envía Hola. POST /mensajes usa idExterno y contenido. HTTP 202 confirma la recepción en cola. Las respuestas llegan por WebSocket. Un reintento conserva el identificador.
4. MS-02 publica el aviso y las opciones Acepto y No acepto. La interfaz habilita el texto tras aceptar y recibir opciones sin Acepto. Es una inferencia del menú de MS-02, no una prueba de registro en MS-04. El servidor debe aplicar el consentimiento. Sin enlace al aviso se bloquea Acepto.
5. HTTP 401 y cierre 1008 requieren iniciar otra sesión explícitamente. No se transfieren mensajes pendientes. Cerrar el panel minimiza la conversación y desmontar el elemento cierra la conexión.

## Solicitud de crédito desde el chat (SCRUM-71 a SCRUM-73)

La integración sigue el flujo conversacional de MS-02 en SCRUM-10, revisión 583ad07. Configurar únicamente el gateway y el aviso. Tras aceptar, escribir «Quiero un crédito de consumo», confirmar la línea y elegir «Iniciar mi solicitud». Contestar las preguntas, revisar el resumen y confirmar. Los datos se envían como mensajes de texto por HTTPS a MS-01. El historial del widget oculta correos y números de identificación o teléfono de diez dígitos. Usar solo datos ficticios en pruebas.

MS-02 dirige los pasos y entrega las opciones por WebSocket. El widget conserva las etiquetas para seleccionar escenarios, consultar documentos y elegir agencia y horario. Muestra la tabla y la comparación con los importes recibidos sin hacer cálculos financieros. Cuando el servidor abrevia una tabla, indica las cuotas faltantes. Si cambia el formato, conserva el texto original con el enmascaramiento local.

### Verificación

- Ejecutar npm test y npm run build. Los servicios de npm run contract son simulados. El atributo flujo-credito="/prueba-credito" pertenece exclusivamente a esa prueba local heredada.
- Para probar los servicios reales se necesita una plataforma de pruebas desechable con los datos de July.Flujos.Tests, la línea de consumo, Agencia Oeste con horarios futuros y un gateway local que autentique las peticiones a MS-01. El script crea una solicitud y reserva una cita de prueba. No usar en producción.
- Con Node 24, en PowerShell, asignar a $env:JULY_QA_GATEWAY la URL local (por ejemplo http://127.0.0.1:5198) y ejecutar node --experimental-strip-types tests/live.mjs. La prueba comprueba el retiro de consentimiento y su repetición en una sesión independiente antes de iniciar la solicitud. Usa WebChannel con HTTP y WebSocket sin sustituir respuestas. No cubre CORS, WSO2 ni el aviso institucional.
- Para extender el recorrido, configurar JULY_QA_RECORDATORIO=1 antes de iniciar la prueba y programar el recordatorio de la cita dentro de los 150 segundos siguientes a la reserva. Debe quedar otro horario libre. El cliente espera la opción «Cambiar la cita», reprograma y confirma la asistencia.

### Evidencia de integración local

Con el backend 583ad07, en una copia aislada de July.Flujos.Tests, se usaron Oracle, Redis y RabbitMQ reales, datos ficticios y autenticación de prueba en lugar de WSO2. El cliente completó la solicitud, recibió las 24 cuotas con saldo final cero y comparó otra oferta de 12 meses. Tras obtener el resultado y los documentos, reservó una cita. En un segundo recorrido se adelantó el recordatorio directamente en la base de prueba y se verificó el estado CONFIRMADA en Oracle tras cambiar el horario. La programación del aviso por el asesor, la transferencia a un asesor y las políticas del gateway institucional quedan fuera de esta prueba.
