# Auditoría de accesibilidad WCAG 2.2 AA

**ID:** UXI-11 · **Versión:** 1.0 · **Fecha:** 2026-12-24 · **Estado:** Primera ronda, sobre el prototipo  
**Historia:** [SCRUM-90](https://coresystems-ia.atlassian.net/browse/SCRUM-90) · **Deriva de:** INF-04, ISO/IEC 40500, tokens (UXI-04), biblioteca (UXI-06)

Esta ronda revisa el **prototipo**, porque el widget y el panel aún no tienen pantallas. No demuestra que el producto cumpla. Deja corregido el diseño y lista la revisión que Frontend repetirá en SCRUM-69 a 79.

## 1. Qué se revisó

| Pantalla | Automática (axe-core 4) | Teclado | Ancho de 320 px |
|---|---|---|---|
| Panel del cliente, al inicio y conversando | Sin fallas | Sí | Sin desborde |
| Panel comercial, tablero del jefe | Sin fallas | Sí | Sin desborde |
| Panel comercial, ficha del asesor | Sin fallas | Sí | Sin desborde |
| Portada de los paneles | Sin fallas | No revisado | No revisado |
| PRO-01, prototipo técnico | Sin fallas | No revisado | No revisado |
| Biblioteca de componentes | Sin fallas | No revisado | No revisado |

Reglas de axe-core usadas: WCAG 2.0, 2.1 y 2.2, niveles A y AA. Las herramientas automáticas encuentran solo una parte de los problemas. Los hallazgos de abajo salieron de la revisión manual y del cálculo de contraste.

## 2. Hallazgos

| N.º | Problema | Criterio | Gravedad | Estado |
|---|---|---|---|---|
| H1 | En la cabecera oscura del panel comercial, el borde del foco casi no se ve: contraste de 1,51 a 1 | 1.4.11, 2.4.7 | Alta | Corregido: borde blanco |
| H2 | Al aceptar un lead, el botón desaparece y el foco se pierde | 2.4.3 | Alta | Corregido: el foco pasa a «Qué sigue» |
| H3 | El panel comercial no anuncia que una acción se hizo | 4.1.3 | Alta | Corregido: mensaje con `role="status"` |
| H4 | Al elegir una respuesta rápida en el chat, el foco se pierde | 2.4.3 | Alta | Corregido: el foco pasa a los mensajes |
| H5 | El detalle del lead se repinta cada minuto y quita el foco del teclado | 2.4.3 | Media | Corregido: el foco vuelve al mismo control |
| H6 | Botones de 33 a 42 px de alto. Cumple el mínimo de 24 px, pero no los 44 px de nuestros tokens | 2.5.8 (cumple) | Baja | Corregido: 44 px |
| H7 | El borde de los campos tenía poco contraste | 1.4.11 | Media | Corregido en SCRUM-88: 3,97 a 1 |

H4 sigue igual en PRO-01, que es el prototipo técnico y no se entrega a usuarios.

## 3. Tareas para el producto

Cada hallazgo se convierte en un requisito de la historia que construye esa pantalla.

| Requisito | Historia de Frontend |
|---|---|
| Foco visible con al menos 3 a 1 sobre cualquier fondo, también dentro del Shadow DOM | SCRUM-69 |
| El foco entra al chat al abrirlo y vuelve al lanzador al cerrarlo con Escape | SCRUM-69 |
| Los mensajes nuevos se anuncian con `role="log"`, sin mover el foco | SCRUM-69 |
| Al elegir una respuesta rápida el foco no se pierde | SCRUM-71 |
| Los errores se unen al campo con `aria-describedby` y `aria-invalid` | SCRUM-71 |
| Los datos ya escritos no se vuelven a pedir (criterio 3.3.7) | SCRUM-71 |
| El resultado se entiende sin color | SCRUM-73 |
| El inicio de sesión permite pegar la contraseña y usar un gestor (criterio 3.3.8) | SCRUM-74 |
| Las acciones del panel anuncian su resultado y conservan el foco | SCRUM-75, 77 |
| Los gráficos del tablero tienen sus valores en texto | SCRUM-79 |

## 4. Resultado por criterio

| Criterio | Prototipo |
|---|---|
| 1.1.1 Contenido no textual | Cumple: los símbolos decorativos están ocultos al lector |
| 1.3.1 Información y relaciones | Cumple: títulos, listas y tablas con su etiqueta |
| 1.4.1 Uso del color | Cumple: los estados llevan texto; declarado y verificado, también símbolo y borde |
| 1.4.3 y 1.4.11 Contraste | Cumple: 21 pares calculados en UXI-04; H1 y H7 corregidos |
| 1.4.4 Texto al 200 % | Cumple: cliente, tablero y ficha sin desborde, con una ventana equivalente a 200 % de zoom |
| 1.4.10 Reajuste a 320 px | Cumple en cliente, tablero y ficha del asesor |
| 1.4.12 Espaciado del texto | Cumple: sin desbordes ni textos cortados en cliente, tablero y ficha |
| 2.1.1 y 2.1.2 Teclado | Cumple en el recorrido revisado |
| 2.4.3 Orden del foco | Cumple después de H2, H4 y H5 |
| 2.4.7 Foco visible | Cumple después de H1 |
| 2.4.11 Foco no tapado | Cumple en el tablero; falta revisar las demás pantallas |
| 2.5.8 Tamaño del objetivo | Cumple: 44 px en los controles de los paneles |
| 3.3.1 y 3.3.3 Errores y sugerencias | Cumple: los errores llegan en texto y dicen qué hacer |
| 3.3.7 Entrada redundante | Cumple: July no repite preguntas ya contestadas |
| 3.3.8 Autenticación accesible | No aplica: el prototipo no tiene inicio de sesión |
| 4.1.2 Nombre, función y valor | Cumple según axe-core |
| 4.1.3 Mensajes de estado | Cumple después de H3 |
| Lector de pantalla (NVDA y TalkBack) | **Sin probar**: necesita a una persona |

Los demás criterios A y AA no tienen una revisión manual en esta ronda.

## 5. Cómo se repite en cada entrega

1. Pasar axe (extensión o `axe-core`) en cada pantalla, con las reglas A y AA. Cero fallas.
2. Completar la tarea principal solo con el teclado. El foco siempre se ve y nunca se pierde.
3. Repetir al 200 % de zoom y con 320 px de ancho.
4. Repetir con NVDA en Windows y TalkBack en Android.
5. Anotar los hallazgos en una tabla como la de la sección 2, con su historia, y subir la versión de este documento.

| Ronda | Fecha | Alcance | Hallazgos | Abiertos |
|---|---|---|---|---|
| 1 | 2026-12-24 | Prototipo: PRO-01, PRO-02 v0.7 y biblioteca | 7 | 0 en los paneles; falta la prueba con lector de pantalla |

## 6. Estado de los criterios

| Criterio | Estado |
|---|---|
| Se revisan los criterios WCAG 2.2 AA en widget y panel | Parcial: revisado el prototipo; el producto, cuando existan sus pantallas |
| Los hallazgos quedan como tareas | Hecho: secciones 2 y 3, ligadas a las historias de Frontend |
| Se repite en cada entrega | Procedimiento listo: sección 5 |
