# Biblioteca de componentes conversacionales

**ID:** UXI-06 · **Versión:** 1.0 · **Fecha:** 2026-12-24 · **Estado:** Borrador  
**Historia:** [SCRUM-89](https://coresystems-ia.atlassian.net/browse/SCRUM-89) · **Deriva de:** UXI-01, UXI-02, UXI-05, tokens (UXI-04)

Define las piezas del chat para que Frontend las construya una vez en el widget (SCRUM-71, 72 y 73). Las muestras se ven en [`biblioteca.html`](biblioteca.html): hay que servir la carpeta `Documentacion/Complementarios/` y abrir `ux-ui/componentes/biblioteca.html`.

```bash
python3 -m http.server 8000 --directory Documentacion/Complementarios
```

Las muestras son HTML y CSS de referencia, no el código del producto. Las tarjetas usan las mismas funciones del prototipo. Los nombres de los tokens son los de [`tokens.css`](../tokens/tokens.css).

## 1. Componentes

| Componente | Cuándo se usa | Estados | En WhatsApp |
|---|---|---|---|
| Burbuja de mensaje | Todo lo que se dice | July, prospecto, asesor, escribiendo, enviando, no se envió | Mensaje de texto |
| Respuestas rápidas | Cuando July ofrece salidas cerradas | Normal, cursor encima, foco, deshabilitada | Botones o lista (UXI-07) |
| Indicador de avance | Al pedir datos de la solicitud | Paso 1 a 4 | La línea «Paso 2 de 4: tus datos» |
| Campo con ayuda | Al pedir un dato que se escribe | Normal, foco, con error | Pregunta con ejemplo |
| Resumen editable | Antes de confirmar la solicitud | Normal, corrigiendo un dato | Lista de texto y «Corregir un dato» |
| Tarjeta de simulación | Después de simular | Una, dos lado a lado, tabla abierta | Texto y tabla en PDF |
| Tarjeta de resultado | Al comunicar la precalificación | Favorable, en revisión, por ahora no | Texto y botones |
| Lista y cita | Documentos y cita reservada | Normal | Texto con viñetas |

## 2. Reglas de cada componente

### Burbuja de mensaje
- Ocupa como máximo el 86 % del ancho. July y el asesor van a la izquierda; el prospecto, a la derecha.
- El nombre va en texto sobre la burbuja de July y del asesor. El color solo acompaña.
- La conversación es una región con `role="log"`: el lector de pantalla lee lo nuevo sin mover el foco.
- «Escribiendo» usa `role="status"` y se anuncia una vez. Con movimiento reducido, los puntos quedan quietos.

### Respuestas rápidas
- Cada opción es un `button` con un alto mínimo de 44 px (`--july-control-alto-minimo`).
- Los textos tienen como máximo 20 caracteres, para que sirvan también en WhatsApp.
- Al elegir, la opción pasa a ser una burbuja del prospecto y el grupo desaparece. Así no se puede responder dos veces.
- «Acepto» y «No acepto» tienen el mismo tamaño y estilo (UXI-02).

### Indicador de avance
- Cuatro pasos: tu crédito, tus datos, tus ingresos, revisa y confirma.
- Usa `progress` y siempre lleva el texto. Nunca se muestra solo la barra.

### Campo con ayuda
- La etiqueta es la pregunta de July. La ayuda y el error se unen al campo con `aria-describedby`.
- El error dice qué revisar (UXI-05), usa `aria-invalid` y no borra lo escrito.
- En el celular abre el teclado que toca: `inputmode="numeric"` para cédula y teléfono, `decimal` para montos.

### Resumen editable
- Muestra todos los datos que se van a enviar, cada uno con su botón «Corregir».
- El nombre del botón para el lector de pantalla incluye el dato: «Corregir monto».
- Al corregir se vuelve al resumen, no al inicio.

### Tarjeta de simulación
- La cuota es lo más grande. La siguen línea, monto, plazo, tasa nominal y tasa efectiva.
- La tabla de amortización empieza cerrada y tiene su propio desplazamiento.
- Los valores los calcula MS-07 Simulación financiera. El widget solo les da formato.

### Tarjeta de resultado
- El resultado se lee en texto en la cabecera. El color no es la única señal.
- «Por ahora no» usa gris, no rojo, y siempre ofrece «Hablar con un asesor».
- Lleva siempre la nota de resultado preliminar (UXI-08).

## 3. Qué necesita el widget de Backend

La entrega web de MS-01 Canales trae texto, opciones y adjuntos. Para las tarjetas y el indicador faltan datos con estructura: tipo de tarjeta, valores y paso actual. Sin ellos el widget muestra el mismo contenido como texto. El acuerdo es entre Frontend y Backend.

## 4. Estado de los criterios

| Criterio | Estado |
|---|---|
| Cada componente tiene estados y variantes | Hecho: secciones 1 y 2, y las muestras |
| Cada uno tiene su versión para WhatsApp | Hecho: sección 1; el detalle está en UXI-07 |
| Se entregan especificaciones a Frontend | Pendiente: falta que el responsable de Frontend las reciba y las confirme |
