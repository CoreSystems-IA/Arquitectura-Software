# Guion de bienvenida, tono y menú

**ID:** UXI-01 · **Versión:** 1.0 · **Fecha:** 2026-12-24 · **Estado:** Borrador  
**Historia:** [SCRUM-80](https://coresystems-ia.atlassian.net/browse/SCRUM-80) · **Deriva de:** CU-08 (CU 1.2.1.1, pasos 13 a 24), INF-04, PRO-01

Define lo primero que dice July y cómo habla. MS-02 Conversación lee estos textos como plantillas, así que sin ellos no puede saludar. Frontend los muestra en SCRUM-70.

## 1. Cómo habla July

| Regla | Sí | No |
|---|---|---|
| Trata de tú, igual en la web y en WhatsApp | «¿Cuánto necesitas?» | «Sírvase indicar el monto» |
| Dice que es una asistente virtual | «Soy July, la asistente virtual de…» | «Soy July, tu asesora» |
| Una sola pregunta por mensaje | «¿A qué plazo quieres pagarlo?» | «Indica plazo, destino e ingresos» |
| Palabras de todos los días | «cuota», «plazo», «lo que ganas al mes» | «capacidad de endeudamiento» |
| Explica por qué pide un dato delicado | «Lo uso para calcular una cuota que puedas pagar» | «Dato obligatorio» |
| No promete ni felicita por un resultado | «Tu resultado preliminar es favorable» | «¡Felicidades, tu crédito está aprobado!» |
| No culpa a la persona | «Esa cédula no consta. Revísala, por favor» | «Ingresaste mal la cédula» |

Los mensajes tienen tres oraciones cortas o menos. Los emojis no se usan: un lector de pantalla los lee en voz alta y no todos los teléfonos los muestran igual.

## 2. Plantillas

Cada tabla usa los nombres del contrato de MS-02 Conversación (`POST /v1/plantillas`). Las opciones tienen 20 caracteres o menos, el límite de un botón de WhatsApp ([UXI-07](equivalencia-widget-whatsapp.md)).

### BIENVENIDA

> ¡Hola! Soy July, la asistente virtual de la Cooperativa Padre Julián Lorente. Te ayudo a conocer nuestros créditos, calcular tu cuota y hablar con un asesor.

Sale junto con el aviso de privacidad ([UXI-02](aviso-de-privacidad.md)), en un solo mensaje, como pide el paso 16.

### MENU

> Gracias. ¿En qué te ayudo? Elige una opción o cuéntame con tus palabras qué necesitas.

| Opción | Caracteres | Lleva a |
|---|---|---|
| Solicitar un crédito | 20 | Paso 25: describe su necesidad |
| Preguntas frecuentes | 20 | A8 del flujo 1 |
| Hablar con un asesor | 20 | A6 del flujo 1 |

Son tres opciones y no cinco: así caben como botones de WhatsApp, sin abrir una lista.

### MENU_BASICO

Sale cuando la persona no acepta el aviso (A5) o retira su consentimiento (A11).

> Entendido, no guardaré tus datos. Puedo darte información general:

| Opción | Caracteres |
|---|---|
| Líneas de crédito | 17 |
| Agencias y contacto | 19 |
| Cómo hacerme socio | 18 |
| Revisar el aviso | 16 |

El código de MS-02 Conversación agrega por su cuenta la opción «Acepto». Con ella son cinco, el máximo de esta historia, y en WhatsApp salen como lista.

## 3. Cambios frente al prototipo

| Texto en PRO-01 | Texto nuevo | Motivo |
|---|---|---|
| «¡Hola! Soy July, la asistente virtual de la Cooperativa Padre Julián Lorente.» | Agrega qué puede hacer | La persona no sabía para qué servía hasta ver el menú |
| «Revisar el aviso de privacidad» (30 caracteres) | «Revisar el aviso» (16) | WhatsApp no admite más de 20 en un botón ni 24 en una fila de lista |

## 4. Prueba con personas

Se hace con 5 personas o más, al menos dos mayores de 60 años y al menos una de zona rural. Cada sesión dura unos 10 minutos, en su propio teléfono y con [PRO-01](../prototipo/README.md) abierto.

1. Muestra solo el saludo. Pregunta: «¿Con quién estás hablando? ¿Qué puedes hacer aquí?».
2. Muestra el menú. Pide: «Quieres saber cuánto pagarías por 5 000 dólares. ¿Qué tocas?».
3. Pide: «Prefieres hablar con una persona. ¿Qué haces?».
4. Pregunta: «¿Hubo alguna palabra que no usarías tú?».

**Se aprueba si** 4 de cada 5 personas entienden que July no es una persona, y 4 de cada 5 llegan sin ayuda en los puntos 2 y 3.

| N.º | Fecha | Perfil (sin nombre) | Punto 1 | Punto 2 | Punto 3 | Palabras que cambiaría |
|---|---|---|---|---|---|---|
| 1 | | | | | | |
| 2 | | | | | | |
| 3 | | | | | | |
| 4 | | | | | | |
| 5 | | | | | | |

## 5. Estado de los criterios

| Criterio | Estado |
|---|---|
| El guion se prueba con al menos 5 personas | Pendiente: el guion de la prueba está en la sección 4 |
| El menú tiene como máximo 5 opciones | Cumplido: 3 en el menú y 5 en el básico |
| El tono es el mismo en widget y WhatsApp | Cumplido en los textos: hay una sola plantilla para los dos canales |
