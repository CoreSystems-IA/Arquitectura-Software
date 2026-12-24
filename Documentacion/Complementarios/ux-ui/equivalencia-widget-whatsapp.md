# Equivalencia entre el widget y WhatsApp

**ID:** UXI-07 · **Versión:** 1.0 · **Fecha:** 2026-12-24 · **Estado:** Borrador  
**Historia:** [SCRUM-83](https://coresystems-ia.atlassian.net/browse/SCRUM-83) · **Deriva de:** CU-08 (CU 1.1.1.1 y 1.1.1.2), CAP-03, UXI-01, UXI-06

La conversación es la misma en los dos canales. Cambia la forma, no el contenido. MS-01 Canales traduce cada mensaje al formato del canal; MS-02 Conversación no sabe por qué canal habla la persona.

## 1. Límites de WhatsApp

| Elemento | Límite | Qué hacemos |
|---|---|---|
| Botones de respuesta | 3 por mensaje, 20 caracteres cada uno | De 1 a 3 opciones van como botones |
| Lista | 10 filas en total | De 4 a 10 opciones van como lista |
| Título de cada fila | 24 caracteres | El nombre corto; lo demás va en la descripción |
| Descripción de cada fila | 72 caracteres | Una frase |
| Botón que abre la lista | 20 caracteres | «Ver opciones» |
| Texto de un mensaje con botones | 1024 caracteres | Si es más largo, va antes en otro mensaje |
| Ventana de atención | 24 horas desde el último mensaje de la persona | Fuera de ella solo se envían plantillas aprobadas por Meta |

Los límites de botones y listas salen de una [guía de un proveedor](https://omni.z-api.io/academy/articles/whatsapp-interactive-buttons-list-messages-limits/), no de la documentación de Meta, que no se pudo consultar. Hay que confirmarlos con el número de prueba.

## 2. Equivalencias

| En el widget | En WhatsApp |
|---|---|
| Lanzador y cabecera «July · Asistente virtual» | Nombre y foto del perfil de la cooperativa |
| Respuestas rápidas, de 1 a 3 | Botones |
| Respuestas rápidas, de 4 a 10 | Lista con el botón «Ver opciones» |
| Más de 10 opciones | Dos pasos: primero ciudad, después agencia |
| «Escribiendo…» | No se controla; se envía el mensaje de espera de UXI-05 |
| Indicador de avance | «Paso 2 de 4: tus datos», al inicio del mensaje |
| Campo con ayuda y error | Pregunta con ejemplo; el error llega como mensaje |
| Resumen editable | Texto con todos los datos y dos botones: «Todo está correcto» y «Corregir un dato» |
| Tarjeta de simulación | Texto con la cuota en negrita en la primera línea |
| Comparación | Dos bloques, «Opción A» y «Opción B», y dos botones |
| Tabla de amortización | Archivo PDF |
| Tarjeta de resultado | Texto con el resultado en negrita y hasta 3 botones |
| Aviso de privacidad y enlace | Texto con la dirección completa y los botones «Acepto» y «No acepto» |
| «Reintentar» un envío | Lo resuelve WhatsApp |
| Cabecera con el nombre del asesor | El nombre va al inicio del primer mensaje del asesor |

La persona siempre puede escribir en lugar de tocar. Una respuesta escrita vale igual que un botón.

## 3. Textos que no caben

Se usa el mismo texto corto en los dos canales, para no mantener dos versiones.

| Texto del prototipo | Caracteres | Texto propuesto | Caracteres |
|---|---|---|---|
| Revisar el aviso de privacidad | 30 | Ver el aviso | 12 |
| Seguir con esta simulación | 26 | Seguir con esta | 15 |
| Necesito cambiar la fecha | 25 | Cambiar la fecha | 16 |
| Qué documentos necesito | 23 | Ver documentos | 14 |
| Simular con esta línea | 22 | Simular esta línea | 18 |
| Confirmo mi asistencia | 22 | Confirmo la cita | 16 |
| Ver líneas de crédito | 21 | Ver líneas | 10 |
| Seguro de mis ahorros | 21 | Seguro de ahorros | 17 |

Filas de lista que pasan de 24 caracteres:

| Nombre | Título de la fila | Descripción |
|---|---|---|
| Crédito con depósito a plazo fijo (PRO-01) o Crédito garantizado con DPF (PRO-02) | Con plazo fijo | Crédito garantizado con tu depósito a plazo fijo |
| Crédito bajo convenio institucional | Por convenio | Crédito bajo convenio institucional |
| Nombres de agencia largos | El nombre sin la palabra «Agencia» | Dirección de la agencia |

## 4. La misma pantalla en los dos canales

**Menú**

| Widget | WhatsApp |
|---|---|
| Cinco botones a la vista | Mensaje con el botón «Ver opciones», que abre la lista de cinco filas |

**Simulación en WhatsApp**

> *Tu cuota: 180,76 USD al mes*
> Microcrédito de 5.000,00 USD a 36 meses
> Tasa nominal 18 % · Tasa efectiva 19,56 %
> Es una simulación, no una aprobación.
>
> [Precalificarme] [Cambiar monto] [Ver líneas]

**Corregir un dato en WhatsApp**

> Lista «¿Qué quieres corregir?»: Monto · Plazo · Destino · Nombres · Cédula · Correo · Teléfono · Ingresos · Actividad

Son nueve filas, así que cabe en una sola lista. La décima queda libre para «Volver».

## 5. Guion de la prueba en ambos canales

Dos personas hacen el mismo recorrido, una en el widget y otra con el número de prueba. Se anota lo que no coincide.

| Paso | Se comprueba |
|---|---|
| 1. Saludo y aviso | Mismo texto; el enlace abre; «No acepto» también funciona |
| 2. Menú | Cinco opciones en el mismo orden |
| 3. Pedir un crédito y simular | Misma cuota; la tabla abre |
| 4. Escribir un dato mal | El error dice qué hacer |
| 5. Corregir un dato | Vuelve al resumen con el cambio |
| 6. Precalificar | Mismo resultado y misma nota de no aprobación |
| 7. Pedir un asesor | El cambio se nota |
| 8. Volver después de 24 horas | En WhatsApp llega una plantilla aprobada |

## 6. Estado de los criterios

| Criterio | Estado |
|---|---|
| Cada componente tiene su equivalente | Diseñado: sección 2 |
| Se documentan los límites de WhatsApp | Documentados: sección 1; falta confirmarlos con Meta |
| Se prueba el flujo completo en ambos canales | Pendiente: necesita el widget y un número de WhatsApp de prueba |
