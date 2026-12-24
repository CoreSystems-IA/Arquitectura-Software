# Plan de trabajo de UX/UI

**ID:** PLA-05 · **Versión:** 1.0 · **Fecha:** 2026-12-24 · **Estado:** Borrador  
**Deriva de:** [PLA-02](backlog-epicas-historias-por-rol.md) (épicas SCRUM-19, SCRUM-20 y SCRUM-21), CU-08, INF-04, SAD-05

Reparte las 11 historias de UX/UI en entregas verificables. Para cada una dice qué se genera, por qué, dónde queda, cuándo, qué se gana y en qué se fundamenta.

## 1. Qué hace UX/UI y qué no

UX/UI decide cómo se ve July, qué dice y cómo se usa. Frontend lo construye y Backend lo alimenta.

| Tema | UX/UI | Otro rol |
|---|---|---|
| Chat del prospecto | Guion, tono, menú, avisos, mensajes y diseño de cada tarjeta | Frontend programa el widget (SCRUM-69 a 73) |
| Panel de la cooperativa | Mapa de pantallas por rol, ficha del lead y prototipo navegable | Frontend programa el panel (SCRUM-74 a 79) |
| Identidad visual | Tokens de color, letra, espacio y contraste | Frontend los importa en React y Angular |
| Textos de July | Los redacta y los prueba con personas | Backend los guarda y los envía desde MS-02 Conversación |
| Accesibilidad | Audita y escribe los hallazgos | Frontend los corrige en el producto |

Este plan no toca `src/`: la etapa de interfaz de SAD-07 sigue cerrada.

## 2. Entregas

Los sprints son de dos semanas y son una estimación. UX/UI va un sprint por delante de Frontend.

| Historia | Qué se genera | Por qué | Qué se gana | Sprint |
|---|---|---|---|---|
| SCRUM-80 | Guion de bienvenida, guía de tono y menú | Sin textos publicados, MS-02 Conversación no puede saludar | El prospecto sabe qué puede hacer desde el primer mensaje | 0 |
| SCRUM-81 | Aviso de privacidad corto y texto completo | R1 prohíbe pedir datos sin consentimiento | Un consentimiento que la persona entiende | 0 |
| SCRUM-85 | Mapa de pantallas de los 8 roles y sus flujos | Cada rol debe ver solo lo suyo | Frontend sabe qué menú y rutas construir | 0 |
| SCRUM-88 | Tokens de diseño y su verificación de contraste | El widget y el panel usan tecnologías distintas | Una sola marca, y un color se cambia en un solo lugar | 0 |
| SCRUM-82 | Catálogo de mensajes de espera, error y derivación | Un error sin salida hace abandonar el chat | La persona siempre sabe qué hacer después | 1 |
| SCRUM-89 | Biblioteca de componentes conversacionales | Frontend necesita medidas y estados, no solo una imagen | Menos idas y vueltas al programar | 1 |
| SCRUM-83 | Equivalencia entre el widget y WhatsApp | WhatsApp limita botones, listas y caracteres | La misma conversación en los dos canales | 2 |
| SCRUM-84 | Textos de cada resultado y prueba de comprensión | Una precalificación no es una aprobación | Menos falsas expectativas | 2 |
| SCRUM-86 | Diseño de la ficha del lead | El asesor debe saber en qué dato confiar | Atención más rápida y con contexto | 2 |
| SCRUM-87 | Prototipo del panel y su guion de prueba | Corregir en el prototipo cuesta menos que en Angular | Pantallas validadas antes de programar | 3 |
| SCRUM-90 | Auditoría WCAG 2.2 AA | Se pide en cada entrega | Nadie queda excluido | Cada sprint |

## 3. Fundamento y conexión con los otros roles

| Historia | Caso de uso | Documento | Norma | Bloquea en Frontend | Backend |
|---|---|---|---|---|---|
| SCRUM-80 | CU 1.2.1.1 | CU-08, INF-04 | ISO 24495-1 | SCRUM-70 | MS-02 Conversación |
| SCRUM-81 | CU 1.2.1.2, R1 y R2 | CU-08, SAD-02 | LOPDP, ISO/IEC 29184 | SCRUM-70 | MS-02 Conversación, MS-04 Prospectos y consentimiento |
| SCRUM-82 | CU 1.1.2.2, 1.2.1.3, 3.2.1.3 | CU-08 | ISO 9241-110 | SCRUM-69, 70, 71, 76 | MS-01 Canales, MS-02 Conversación |
| SCRUM-83 | CU 1.1.1.1, 1.1.1.2 | CAP-03 | Límites de WhatsApp | SCRUM-69 | MS-01 Canales |
| SCRUM-84 | CU 2.3.2.1 | CU-08, NEG-01 | ISO 24495-1 | SCRUM-73 | MS-09 Precalificación |
| SCRUM-85 | CU 3.1 y 3.2 | CLS-02, SAD-04 | ISO 9241-110 | SCRUM-74 | BFF del panel (SCRUM-93) |
| SCRUM-86 | CU 3.1.1.1 a 3.1.1.3 | CU-08, CLS-01 | ISO 9241-110 | SCRUM-75 | MS-11 Entrega de oportunidades |
| SCRUM-87 | Flujos 2 y 3 | PRO-01, PRO-02 | ISO 9241-11 | SCRUM-75, 77, 79 | BFF del panel (SCRUM-93) |
| SCRUM-88 | Todo lo visible | SAD-05 | WCAG 2.2 | SCRUM-69, 74 | Ninguna |
| SCRUM-89 | Flujos 1 y 2 | PRO-01 | WCAG 2.2 | SCRUM-71, 72, 73 | MS-01 Canales |
| SCRUM-90 | Todo lo visible | INF-04 | ISO/IEC 40500 | SCRUM-69 a 79 | Ninguna |

Los enlaces «bloquea a» están también en Jira. SCRUM-90 se enlaza como «se relaciona con».

## 4. Cómo se trabaja en la rama

- Todo va en la rama `Ux-Ui`, con un commit por historia que empieza con su clave (`SCRUM-80: …`).
- Los documentos quedan en `Documentacion/Complementarios/ux-ui/` y el prototipo en `Documentacion/Complementarios/prototipo/`.
- Cada commit registra su documento en `Documentacion/README.md`.
- La rama se mezcla en `main` con una sola solicitud de cambio, cuando el responsable de UX/UI lo decida.

## 5. Qué solo pueden hacer personas

Una historia pasa a «En revisión» cuando su documento está listo, y a «Finalizado» solo cuando se cumplen todos sus criterios.

| Historia | Falta | Con quién |
|---|---|---|
| SCRUM-80 | Probar el guion con 5 personas o más | Prospectos |
| SCRUM-81 | Validar el aviso | Delegado de protección de datos |
| SCRUM-83 | Probar el flujo completo en ambos canales | Equipo, con el widget y un número de WhatsApp de prueba |
| SCRUM-84 | Aprobar los textos y probar la comprensión | Comité de crédito y prospectos |
| SCRUM-85 | Validar el mapa | Frontend |
| SCRUM-86 | Aprobar el prototipo de la ficha | Cooperativa |
| SCRUM-87 | Probar el panel con 3 colaboradores o más | Cooperativa |
| SCRUM-88 | Confirmar el verde, que es propuesta del prototipo | Cooperativa |
| SCRUM-90 | Repetir la auditoría sobre el producto | UX/UI y Frontend |
