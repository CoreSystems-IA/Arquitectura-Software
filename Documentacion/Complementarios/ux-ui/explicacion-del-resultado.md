# Explicación del resultado de la precalificación

**ID:** UXI-08 · **Versión:** 1.0 · **Fecha:** 2026-12-24 · **Estado:** Borrador, sin la aprobación del Comité de crédito  
**Historia:** [SCRUM-84](https://coresystems-ia.atlassian.net/browse/SCRUM-84) · **Deriva de:** CU-08 (CU 2.3.2.1), NEG-01, UXI-06

Define cómo comunica July el resultado de MS-09 Precalificación. La persona debe terminar sabiendo tres cosas: qué salió, por qué, y que **todavía no es una aprobación**.

## 1. Reglas

1. Primero el resultado, después el motivo y al final qué puede hacer.
2. Nunca se usan «aprobado», «rechazado», «garantizado» ni «felicidades».
3. No se muestran los códigos internos (`APTO`, `A_REVISAR`, `NO_APTO`).
4. La nota de resultado preliminar va siempre, a la vista, en los tres casos.
5. El motivo habla del monto y del plazo, no de la persona.
6. «Por ahora no» siempre ofrece hablar con un asesor.

**Nota fija:** «Es un resultado preliminar. La aprobación la decide la cooperativa después de revisar tus documentos.»

## 2. Textos por resultado

| Resultado | Etiqueta | Mensaje | Motivo | Botones |
|---|---|---|---|---|
| `APTO` | Favorable | Tu resultado preliminar es favorable. Todavía no es una aprobación. | Tu cuota entra en lo que puedes pagar al mes. | Ver documentos · Agendar una cita |
| `A_REVISAR` | En revisión | Tu caso necesita que lo revise una persona del Comité de crédito. Tu número de caso es {número}. | Tu cuota está en el límite de lo que puedes pagar al mes. | Ver documentos · Agendar una cita |
| `NO_APTO` con alternativa | Por ahora no | Con {monto} a {plazo} meses no alcanza por ahora. Sí podrías pedir {monto alterno} a {plazo alterno} meses, con una cuota de {cuota}. | La cuota supera lo que puedes pagar al mes. | Usar la alternativa · Hablar con un asesor · Terminar por ahora |
| `NO_APTO` sin alternativa | Por ahora no | Por ahora no podemos avanzar con esta solicitud. Un asesor puede revisar tu caso y contarte otras opciones. | La cuota supera lo que puedes pagar al mes. | Hablar con un asesor · Terminar por ahora |
| `NO_APTO` por edad | Por ahora no | Esta línea es para personas de {mínima} a {máxima} años. Un asesor puede contarte otras opciones. | La edad registrada está fuera del rango de esta línea. | Hablar con un asesor · Terminar por ahora |

### Notas que se suman

| Caso | Texto |
|---|---|
| Falta confirmar la edad | Falta confirmar tu edad. El resultado puede cambiar cuando un asesor la revise. |
| No es socio | Aún no eres socio. El crédito incluye afiliarte. |
| Cómo se calculó | Tu cuota sería de {cuota}. Según los ingresos que nos dijiste, podrías pagar hasta {capacidad} al mes. |

## 3. Qué cambia frente al prototipo

| Hoy | Propuesta | Por qué |
|---|---|---|
| «Apto», «A revisar», «No apto» | «Favorable», «En revisión», «Por ahora no» | «No apto» suena a un juicio sobre la persona |
| «Tu cuota entra con holgura en tu capacidad de pago» | «Tu cuota entra en lo que puedes pagar al mes» | «Capacidad de pago» es un término del sector |
| «Preliminar y no vinculante» | «Es un resultado preliminar. La aprobación la decide la cooperativa…» | «No vinculante» es un término legal |
| La nota está solo en la tarjeta | También en el mensaje cuando es favorable | Es donde hay más riesgo de entender una aprobación |

El prototipo se cambia cuando el Comité apruebe los textos.

## 4. Para aprobar con el Comité de crédito

| Pregunta | Respuesta |
|---|---|
| ¿Los tres textos dicen lo que el Comité quiere comunicar? | |
| ¿Se puede mostrar a la persona cuánto podría pagar al mes? | |
| ¿July puede sugerir otro monto o plazo? | |
| ¿En cuánto tiempo se revisa un caso «En revisión»? Hoy no se promete ningún plazo | |
| ¿Se puede decir que el motivo es la edad? | |

Aprobado por: ____________________ Fecha: ____________

## 5. Prueba de comprensión

Con 5 prospectos que no conozcan el proyecto. Cada quien ve los tres resultados, en distinto orden, y contesta con sus palabras.

| Pregunta | Se entendió si dice |
|---|---|
| ¿Qué te dijo July? | El resultado, sin confundirlo con otro |
| ¿Ya tienes el crédito? | Que no, que falta que la cooperativa lo apruebe |
| ¿Por qué salió así? | Que depende de la cuota y de sus ingresos |
| ¿Qué harías ahora? | Una de las salidas que ofrece el mensaje |

**Se aprueba** si las 5 personas contestan que todavía no tienen el crédito y al menos 4 contestan bien las demás. Si alguien cree que ya está aprobado, el texto se corrige y se repite la prueba. No se guardan datos personales: cada persona se anota como P1 a P5.

## 6. Estado de los criterios

| Criterio | Estado |
|---|---|
| Cada resultado tiene un texto aprobado por el Comité de crédito | Textos listos; falta la aprobación: sección 4 |
| `NO_APTO` ofrece hablar con un asesor | Diseñado: sección 2 |
| Se prueba la comprensión con usuarios | Prueba lista; falta hacerla: sección 5 |
