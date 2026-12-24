# Aviso de privacidad comprensible

**ID:** UXI-02 · **Versión:** 1.0 · **Fecha:** 2026-12-24 · **Estado:** Borrador, sin validar por el Delegado  
**Historia:** [SCRUM-81](https://coresystems-ia.atlassian.net/browse/SCRUM-81) · **Deriva de:** CU-08 (CU 1.2.1.2, reglas R1 y R2), SAD-02 (sección 6.5), PRO-01

Es lo que la persona lee antes de dar cualquier dato. Frontend lo muestra en SCRUM-70, MS-02 Conversación lo envía y MS-04 Prospectos y consentimiento guarda qué versión se aceptó.

> **No se publica todavía.** Es una propuesta de redacción de UX/UI. El Delegado de protección de datos debe confirmar el contenido legal y llenar los campos entre corchetes.

## 1. Versión corta (plantilla AVISO_PRIVACIDAD)

> Antes de seguir: usaré tus datos solo para atender tu consulta de crédito y comunicarme contigo. Puedes retirar tu permiso cuando quieras escribiendo «retiro mi consentimiento».
>
> Lee el aviso completo: [enlace al aviso completo]
>
> ¿Aceptas el aviso de privacidad?

| Opción | Caracteres |
|---|---|
| Acepto | 6 |
| No acepto | 9 |

El código de MS-02 Conversación fija las dos opciones y acepta la frase de retiro de CU-08 (A11). Si se cambian, se cambian en los dos lados.

## 2. Reglas de diseño

- «Acepto» y «No acepto» tienen el mismo tamaño, color y borde. Ninguno sale marcado (ISO/IEC 29184).
- El campo de texto sigue activo: se puede responder escribiendo.
- El enlace abre en una pestaña nueva y dice adónde va. No se usa «clic aquí».
- Si la persona no acepta, July no insiste: muestra el menú básico y una sola opción para volver al aviso.
- Si el aviso cambia de versión, se vuelve a pedir permiso en la conversación siguiente.
- El retiro se confirma en el momento. Además del chat, el panel del cliente tiene el botón «Retirar mi consentimiento».

## 3. Versión completa

> **Aviso de privacidad de July**
>
> **¿Quién usa mis datos?** La Cooperativa de Ahorro y Crédito Padre Julián Lorente. Puedes escribir a su Delegado de protección de datos: [correo y teléfono del Delegado].
>
> **¿Qué datos pide July?** Tu nombre, cédula, correo, teléfono, lo que ganas al mes y a qué te dedicas. También guarda lo que escribes en el chat y desde qué canal llegaste.
>
> **¿Para qué los usa?** Para atender tu consulta, calcular una cuota, darte un resultado preliminar, agendar tu cita y ponerte en contacto con un asesor. No los usa para otra cosa.
>
> **¿Quién decide sobre mi crédito?** Siempre una persona. July da un resultado preliminar; la aprobación la da la cooperativa. Puedes pedir que un asesor revise tu caso.
>
> **¿Quién más los ve?** El personal de la cooperativa que atiende tu solicitud. Si escribes por WhatsApp, tus mensajes pasan por ese servicio. [Confirmar otros encargados, incluido el proveedor del modelo de lenguaje, y si hay envío de datos fuera del país].
>
> **¿Cuánto tiempo los guardan?** [Plazo que defina la cooperativa].
>
> **¿Qué puedo pedir?** Ver tus datos, corregirlos, eliminarlos, oponerte a su uso o llevarlos a otra entidad. Escribe al Delegado.
>
> **¿Puedo cambiar de opinión?** Sí. Escribe «retiro mi consentimiento» en este chat. July dejará de pedirte datos y avisará al Delegado.
>
> Versión [número] · Vigente desde [fecha]

## 4. Preguntas para el Delegado

1. ¿La versión corta alcanza como primera capa del aviso, con el enlace a la completa?
2. ¿Quiénes son los encargados del tratamiento y alguno está fuera del Ecuador?
3. ¿Cuánto tiempo se guardan los datos de quien no llega a ser socio?
4. ¿La lista de derechos está completa y con los nombres correctos?
5. ¿En qué dirección se publica el aviso completo?

## 5. Prueba de comprensión

Con las mismas personas de [UXI-01](guion-bienvenida-y-menu.md), después de leer solo la versión corta:

| Pregunta | Respuesta esperada |
|---|---|
| ¿Para qué usarán tus datos? | Para la consulta de crédito y comunicarse |
| ¿Qué pasa si tocas «No acepto»? | Sigue con información general |
| Si mañana cambias de opinión, ¿qué haces? | Escribe que retira su consentimiento |

**Se aprueba si** 4 de cada 5 personas responden bien las tres.

## 6. Estado de los criterios

| Criterio | Estado |
|---|---|
| Versión corta con enlace a la completa | Redactadas; falta la dirección del enlace |
| Lenguaje claro para distintos niveles | Redactado según ISO 24495-1; falta la prueba de la sección 5 |
| Validado con el Delegado de protección de datos | Pendiente |
