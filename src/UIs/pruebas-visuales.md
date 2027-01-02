# Comparación visual de July en Chrome

Se comparó Frontend en [89f802f](https://github.com/CoreSystems-IA/Arquitectura-Software/commit/89f802f) con el borrador [PRO-02 v0.7 de UX/UI](https://github.com/CoreSystems-IA/Arquitectura-Software/tree/36a91ed/Documentacion/Complementarios/prototipo/paneles). Se abrieron cliente.html y comercial.html junto a las demos con datos ficticios, en marcos de las mismas dimensiones CSS. Las diferencias en datos y conteos son esperables.

| Vista | Tamaño | Resultado observado |
| --- | --- | --- |
| Widget | 1280 × 850 | El chat flotante verde aparece sobre la página de demostración. PRO-02 integra el chat azul junto a la solicitud, productos y agencias. |
| Widget | 390 × 844 | Al aceptar y simular con datos ficticios se completaron los cuatro pasos. Se compararon 12 y 24 meses. La tabla de 308 px dispone de 264 px visibles. |
| Widget | 320 × 844 | Sin consentimiento se muestran opciones generales sin campo libre. Al revisar el aviso y aceptar se pudo llegar a la precalificación y documentos. La tabla dispone de 194 de 308 px. El desplazamiento es interno. |
| Jefe comercial | 1280 × 850 y 390 × 844 | Angular muestra cuatro indicadores y separa vencimientos y fallos del CRM. PRO-02 muestra cinco indicadores y agrupa los casos urgentes con acceso al lead. En móvil Angular coloca primero el embudo. |
| Asesor | 1280 × 850 y 390 × 844 | Angular ofrece búsqueda y ordenación. En escritorio la conversación queda debajo del historial. PRO-02 coloca ficha y chat en paralelo y destaca la siguiente acción. A 390 px el botón Salir pasa a otra línea y la lista tiene desplazamiento propio. |
| Panel | 320 × 844 | Sin desbordamiento horizontal de página al entrar a Bandeja, Tablero, Agenda, Guiones, Catálogo, Reglas, Campañas y Privacidad. Se midió cada vista inicial, sin recorrer todas sus acciones. |

## Prioridades propuestas

1. SCRUM-75/76. Destacar la acción siguiente y dejar visible la conversación junto a la ficha en escritorio. Mantener la identificación de datos verificados y declarados.
2. SCRUM-79. Priorizar casos vencidos y fallos de sincronización antes del embudo en móvil. Confirmar permisos y datos disponibles antes de añadir accesos o indicadores.
3. SCRUM-72. Indicar que la tabla se desplaza y comprobar que el saldo se pueda consultar con teclado y tacto a 320 y 390 px.
4. SCRUM-69/70. Acordar con UX la paleta y la bienvenida del elemento incrustable. Conservar las restricciones de privacidad. La navegación del portal completo requiere confirmar el alcance con UX.

## Repetición

Ejecutar las demos según los README del [widget](widget-prospecto/README.md) y el [panel](panel-cooperativa/README.md). Abrir el prototipo desde una copia independiente. Repetir en Chrome con los tamaños indicados. En el widget usar «Simular un crédito», «Usar datos ficticios», confirmar, abrir la tabla y elegir 12 meses. En Angular alternar los perfiles de demostración con «Salir».

Esta revisión cubre las demos locales. Quedan fuera la autenticación WSO2, el flujo conversacional del backend real, el teclado virtual de dispositivos físicos y una auditoría completa de accesibilidad.
