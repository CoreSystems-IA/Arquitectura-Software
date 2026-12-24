# Mensajes de espera, error y derivación

**ID:** UXI-05 · **Versión:** 1.0 · **Fecha:** 2026-12-24 · **Estado:** Borrador  
**Historia:** [SCRUM-82](https://coresystems-ia.atlassian.net/browse/SCRUM-82) · **Deriva de:** CU-08 (CU 1.1.2.2, 1.2.1.3, 2.1.2.1 y 3.2.1.3), UXI-01

Dice qué ve la persona cuando July tarda, falla o la pasa con un asesor. Frontend usa los estados del widget en SCRUM-69, 71 y 76. Backend usa los textos en MS-01 Canales y MS-02 Conversación.

## 1. Cómo se escribe un mensaje de error

Tres partes, en este orden: **qué pasó**, **qué puede hacer la persona** y **una salida** (un botón o el asesor). Sin códigos, sin «error» y sin culpar a la persona.

> No pude leer ese monto. Escríbelo solo con números, por ejemplo: 5000.

## 2. Espera

| Momento | Qué se ve | Texto | Quién lo muestra |
|---|---|---|---|
| Envía un mensaje | La burbuja aparece enseguida, con el estado «Enviando» | Enviando… | Widget |
| July prepara su respuesta | Burbuja con tres puntos. El lector de pantalla dice el texto una sola vez | July está escribiendo | Widget |
| Pasan 10 segundos sin respuesta | El texto reemplaza a los puntos | Sigo aquí, estoy buscando tu respuesta. | Widget |
| Hay muchas personas (A4 del flujo 1) | Mensaje de July | Estamos recibiendo muchos mensajes. Te responderé en unos {minutos} minutos. No hace falta que escribas de nuevo. | MS-01 Canales |
| Fuera del horario de los asesores | Mensaje de July, después de avisar al asesor | Nuestros asesores atienden de lunes a viernes. Te escribirán por este chat cuando vuelvan. | MS-02 Conversación |

Los 10 segundos son una propuesta de diseño. Se ajustan al medir el tiempo real de respuesta. En WhatsApp no se controla la burbuja de espera, así que ahí solo valen los mensajes de July.

## 3. Errores

| Situación | Texto | Salida | Quién |
|---|---|---|---|
| El mensaje no se envió | No se envió. Revisa tu conexión. | Botón «Reintentar» junto a la burbuja | Widget |
| Se cayó la conexión | Sin conexión. Seguiré donde quedamos cuando vuelva. | Reconecta solo y no borra lo escrito | Widget |
| La sesión venció | Tu sesión terminó por seguridad. Puedes empezar de nuevo. | Botón «Empezar de nuevo» | Widget |
| No se pudo abrir el chat | No pude abrir el chat. También puedes escribirnos por WhatsApp o llamar a tu agencia. | Botón «Reintentar» | Widget |
| July no entendió (1.ª vez) | No te entendí bien. {pregunta anterior} | Las mismas opciones | MS-02 Conversación |
| July no entendió (2.ª vez seguida) | Sigo sin entenderte. ¿Prefieres hablar con una persona? | «Hablar con un asesor» · «Volver al menú» | MS-02 Conversación |
| Monto fuera del rango (A6 del flujo 2) | Para esta línea puedes pedir de {mínimo} a {máximo}. ¿Qué monto quieres simular? | Campo de texto | MS-06 Solicitud de crédito |
| Dato con formato no válido (A2) | {Qué revisar, con un ejemplo}. Escríbelo otra vez, por favor. | Campo de texto | MS-06 Solicitud de crédito |
| La cédula no consta (A3) | Esa cédula no consta en nuestro sistema. Revísala y escríbela otra vez, por favor. | Campo de texto · «Hablar con un asesor» | MS-04 Prospectos y consentimiento |
| No carga el catálogo | Ahora no puedo mostrarte las líneas de crédito. Un asesor puede contártelas. | «Hablar con un asesor» · «Volver al menú» | MS-02 Conversación |
| Llega un audio o una imagen | Todavía no puedo abrir audios ni imágenes. ¿Me lo escribes? | Campo de texto | MS-02 Conversación |

### Ejemplos por dato

| Dato | Texto |
|---|---|
| Monto | No pude leer ese monto. Escríbelo solo con números, por ejemplo: 5000. |
| Plazo | Dime el plazo en meses, por ejemplo: 24. |
| Cédula | La cédula tiene 10 números. Revísala y escríbela otra vez, por favor. |
| Correo | A ese correo le falta algo. Debe verse así: nombre@correo.com. |
| Teléfono | El celular tiene 10 números y empieza con 09. |
| Ingresos | Dime cuánto ganas al mes, solo con números, por ejemplo: 600. |

## 4. Paso a un asesor

```mermaid
stateDiagram-v2
  July --> Avisado: pide un asesor
  Avisado --> ConAsesor: el asesor acepta
  Avisado --> July: vuelve al menú
  ConAsesor --> Cerrada: termina el caso
```

| Estado | Cabecera del chat | Mensaje |
|---|---|---|
| Con July | July · Asistente virtual de la cooperativa | |
| Avisado | July · Un asesor te atenderá en breve | Ya avisé a un asesor y le pasé lo que conversamos. Te escribirá por este chat. |
| Con asesor | {Nombre} · Asesor de la cooperativa | Desde ahora te acompaña {nombre}, del equipo comercial. Ya tiene lo que conversamos, no hace falta repetirlo. |
| Cerrada | July · Asistente virtual de la cooperativa | Esta conversación terminó. Si necesitas algo más, escríbeme cuando quieras. |

- El cambio se ve en tres lugares: la cabecera, el mensaje y el color de las burbujas. El nombre de quien escribe va siempre en texto.
- Después del traspaso July deja de responder.
- No se promete una hora exacta. El plazo de atención es un dato interno del asesor.

## 5. Qué cambia para Backend

Estos textos hoy están escritos en el código de la rama `SCRUM-8-backend-flujo-1`. UX/UI propone el cambio y Backend decide cuándo aplicarlo.

| Servicio | Texto actual | Texto propuesto |
|---|---|---|
| MS-01 Canales | Estamos recibiendo muchos mensajes. Te responderemos en aproximadamente {minutos} minutos. | Estamos recibiendo muchos mensajes. Te responderé en unos {minutos} minutos. No hace falta que escribas de nuevo. |
| MS-02 Conversación | Avisé a un asesor. Te escribirá por este mismo medio. | Ya avisé a un asesor y le pasé lo que conversamos. Te escribirá por este chat. |
| MS-02 Conversación | Ahora no puedo mostrarte las líneas de crédito. | Ahora no puedo mostrarte las líneas de crédito. Un asesor puede contártelas. |
| MS-02 Conversación | Registré el retiro de tu consentimiento. Ya no te pediré datos personales. | Listo, retiré tu consentimiento. Ya no te pediré datos y el Delegado de protección de datos quedó avisado. |

Para la cabecera, el widget necesita saber quién escribe. Hoy la entrega web de MS-01 Canales no incluye el emisor ni la hora del mensaje.

## 6. Estado de los criterios

| Criterio | Estado |
|---|---|
| Indicador de escritura y mensaje de cola con tiempo estimado | Diseñado: sección 2 |
| Los errores dicen qué hacer | Diseñado: sección 3 |
| El traspaso al asesor es visible | Diseñado: sección 4; en el widget depende de que MS-01 Canales envíe el emisor |
