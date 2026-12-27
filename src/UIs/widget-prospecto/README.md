# widget-prospecto · chat del prospecto

> **SCRUM-69 y SCRUM-70.** Demo local con respuestas simuladas. Faltan el aviso institucional y la integración con WSO2, MS-01, MS-02 y MS-04.

## Prueba local

Desde esta carpeta con Node 24, ejecuta `npm ci` si faltan las dependencias y después `npm run dev -- --host 127.0.0.1 --port 5174`. Abre la URL que imprime Vite. Usa datos ficticios.

1. Continúa sin aceptar y comprueba que solo hay consultas generales locales, sin campo de texto.
2. Revisa el aviso, marca la casilla de fallo y acepta. El campo debe seguir oculto hasta confirmar el reintento.
3. Prueba las respuestas rápidas y la solicitud de asesor. La demo no transfiere conversaciones reales.
4. Simula un fallo al enviar un mensaje, reintenta y vuelve a abrir el chat. Debe aparecer una sola copia del mensaje. La sesión se conserva al minimizar y se pierde al recargar.

Ejecuta `npm test` para probar la sesión y `npm run build` para comprobar tipos y generar `dist/july.js`. La simulación de la página de prueba no forma parte de la biblioteca.

## Integración provisional

SCRUM-73 muestra el resultado al elegir un plazo. Cambia el selector de prueba de la página antes de elegirlo para recorrer APTO, A_REVISAR y NO_APTO. El servidor no evalúa a personas. Muestra documentos de ejemplo según la línea y permite reservar o cambiar el horario en la misma agencia. Vuelve al chat y pulsa «Precalificarme» para recuperar la cita durante la sesión. Al recargar se pierde el acceso desde el navegador.

Las operaciones resultado, horarios, reservar y reprogramar de la demo representan la futura coordinación de MS-08, MS-09 y MS-10. No se deben enviar demoResult ni los datos de ejemplo a producción. Las citas se guardan solo en memoria y no bloquean agendas reales. Para probar otra línea, recarga y cambia la selección del paso 3. Ninguna de estas pruebas certifica la conexión con WSO2.

SCRUM-72 compara el plazo solicitado con otra opción. El servidor de desarrollo conserva hasta 100 solicitudes de ejemplo con sus escenarios durante una ventana de acceso de 30 minutos. Solo guarda importes, línea, plazos e identificadores. La tasa de prueba es ficticia. La operación simular recibe idSolicitud y entrega los escenarios con amortizacion. En producción MS-02 debe obtenerlos de MS-07 y MS-08. No exponer el JWT interno en el navegador.

SCRUM-71 añade captura en tres grupos y un resumen editable. Tras aceptar, pulsa «Simular un crédito» y «Usar datos ficticios». Prueba un plazo de 61 meses para comprobar el rechazo del servidor local y corrígelo a 12. Las restricciones de la demo no son políticas de la cooperativa.

La página de pruebas inyecta la función `service(action,data)` antes de conectar el elemento. La operación validar devuelve idSolicitud o errores por campo. El plugin de Vite solo sirve la demo. Para producción se requiere un adaptador autenticado del gateway que coordine MS-04 y MS-06. El canal de MS-01 propuesto en SCRUM-9 responde 202 y entrega por WebSocket, distinto del transporte provisional de SCRUM-69.

```html
<script defer src="/july.js"></script>
<july-chat gateway="https://gateway.example.org/widget"
  aviso="https://example.org/privacidad" version-aviso="v1"></july-chat>
```

Sustituir los ejemplos por la URL y versión aprobadas. El archivo privacidad.html es exclusivo de la demo. La aceptación envía la versión en avisoAceptado y requiere la misma versión en avisoRegistrado. El servidor deberá verificar el consentimiento en cada sesión antes de tratar datos y gestionar la transferencia al asesor.

El adaptador de `src/chat.ts` supone POST /sesiones con respuesta `{token}` y POST /mensajes con Bearer, `{idExterno,texto}` y respuesta `{respuesta}`. Confirmar rutas, autenticación, caducidad, deduplicación y entrega asíncrona antes de usar el gateway real. El reintento conserva idExterno.

React 19 con Vite en modo biblioteca y Shadow DOM, para incrustarlo en el sitio de la cooperativa sin chocar con sus estilos. Habla con el gateway, no con el BFF. Responsables: Frontend y UI/UX.
