# widget-prospecto · chat del prospecto

> **SCRUM-69 en desarrollo.** Demo local con respuestas simuladas. Falta validar el contrato con MS-01 y WSO2.

## Prueba local

Desde esta carpeta con Node 24, ejecuta `npm ci` si faltan las dependencias y después `npm run dev -- --host 127.0.0.1 --port 5174`. Abre la URL que imprime Vite. Usa datos ficticios.

Marca la casilla de fallo, envía un mensaje, reintenta y vuelve a abrir el chat. Debe aparecer una sola copia del mensaje. La sesión se conserva al minimizar, se pierde al recargar y no se escribe en almacenamiento local.

Ejecuta `npm test` para probar la sesión y `npm run build` para comprobar tipos y generar `dist/july.js`. La simulación de la página de prueba no forma parte de la biblioteca.

## Integración provisional

```html
<script defer src="/july.js"></script>
<july-chat gateway="https://gateway.example.org/widget"></july-chat>
```

El adaptador de `src/chat.ts` supone POST /sesiones con respuesta `{token}` y POST /mensajes con Bearer, `{idExterno,texto}` y respuesta `{respuesta}`. Confirmar rutas, autenticación, caducidad, deduplicación y entrega asíncrona antes de usar el gateway real. El reintento conserva idExterno.

React 19 con Vite en modo biblioteca y Shadow DOM, para incrustarlo en el sitio de la cooperativa sin chocar con sus estilos. Habla con el gateway, no con el BFF. Responsables: Frontend y UI/UX.
