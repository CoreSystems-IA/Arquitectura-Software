# UX/UI de July

Entregas de las épicas SCRUM-19, SCRUM-20 y SCRUM-21, según [PLA-05](../planes/plan-trabajo-ux-ui.md). Aquí va lo que UX/UI decide: textos, estructura de pantallas, tokens, componentes y revisiones. El código del widget y del panel va en `src/UIs/` y lo escribe Frontend.

| Épica | Historias | Qué contiene |
|---|---|---|
| SCRUM-19 · Experiencia conversacional | SCRUM-80 a 84 | Guion, aviso de privacidad, mensajes, equivalencia con WhatsApp y explicación del resultado |
| SCRUM-20 · Panel de la cooperativa | SCRUM-85 a 87 | Mapa por rol, ficha del lead y pruebas del prototipo |
| SCRUM-21 · Sistema de diseño | SCRUM-88 a 90 | Tokens, componentes y auditoría de accesibilidad |

## Entregas

| Historia | Documento | Falta de las personas |
|---|---|---|
| SCRUM-80 | [Guion de bienvenida, tono y menú](guion-bienvenida-y-menu.md) | Prueba con 5 personas |
| SCRUM-81 | [Aviso de privacidad](aviso-de-privacidad.md) | Validación del Delegado de protección de datos |
| SCRUM-82 | [Mensajes de espera, error y derivación](mensajes-espera-error-derivacion.md) | Que Backend acepte los textos |
| SCRUM-83 | [Equivalencia con WhatsApp](equivalencia-widget-whatsapp.md) | Prueba en los dos canales |
| SCRUM-84 | [Explicación del resultado](explicacion-del-resultado.md) | Aprobación del Comité y prueba con usuarios |
| SCRUM-85 | [Arquitectura de información por rol](arquitectura-informacion-por-rol.md) | Validación de Frontend |
| SCRUM-86 | [Ficha del lead](ficha-del-lead.md) | Aprobación del prototipo |
| SCRUM-87 | [Prueba con colaboradores](pruebas-con-colaboradores.md) | Prueba con 3 colaboradores |
| SCRUM-88 | [Tokens de diseño](tokens/README.md) | Que la cooperativa confirme el verde |
| SCRUM-89 | [Biblioteca de componentes](componentes/biblioteca.md) | Que Frontend la reciba y confirme |
| SCRUM-90 | [Auditoría de accesibilidad](auditoria-wcag.md) | Prueba con lector de pantalla; repetir con el producto |

Los documentos usan el prefijo `UXI` y se registran en [`Documentacion/README.md`](../../README.md). El prototipo navegable sigue en [`prototipo/`](../prototipo/README.md).
