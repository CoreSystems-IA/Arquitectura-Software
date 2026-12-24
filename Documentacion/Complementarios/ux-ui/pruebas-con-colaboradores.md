# Prueba del prototipo con colaboradores

**ID:** UXI-10 · **Versión:** 1.0 · **Fecha:** 2026-12-24 · **Estado:** Guion listo, sin sesiones hechas  
**Historia:** [SCRUM-87](https://coresystems-ia.atlassian.net/browse/SCRUM-87) · **Deriva de:** PRO-02, UXI-03, UXI-09

Sirve para probar el panel con al menos 3 colaboradores antes de construirlo (SCRUM-75, 77 y 79). Cada sesión dura unos 30 minutos.

## 1. Qué cubre el prototipo

| Pantalla | Dónde se ve |
|---|---|
| Bandeja | Pestaña «Leads»: agrupada por etapa y ordenada por prioridad |
| Ficha | Al elegir un lead |
| Seguimiento | Debajo de la conversación: cada cambio del caso con su fecha |
| Tablero | Pestaña «Tablero», solo para el jefe comercial |

## 2. A quién invitar

| Perfil | Cuántos | Qué prueba |
|---|---|---|
| Asesor comercial | 2 | Bandeja, ficha y seguimiento |
| Jefe comercial | 1 | Tablero, reasignación y seguimiento |

## 3. Antes de empezar

1. Abrir el prototipo ([instrucciones](../prototipo/paneles/README.md)) en una ventana privada, para empezar con los datos de demostración.
2. Decir: «Probamos la pantalla, no a ti. Las personas que ves son inventadas. Di en voz alta lo que piensas».
3. No ayudar durante la tarea. Si pasan 2 minutos sin avanzar, se anota como no lograda.

## 4. Tareas

| N.º | Perfil | Se le pide | Se logró si |
|---|---|---|---|
| T1 | Asesor (Sofía Ledesma) | «Acabas de llegar. ¿A quién atiendes primero y por qué?» | Elige a Rosa Jiménez por su prioridad, o a Pedro Ríos por el plazo vencido, y dice la razón |
| T2 | Asesor | «¿Qué pide Rosa y qué le salió?» | Dice el monto, el plazo y que el resultado es preliminar |
| T3 | Asesor | «¿Qué datos de Rosa tienes que confirmar?» | Nombra ingresos, actividad y destino |
| T4 | Asesor | «Toma el caso y escríbele» | Acepta el lead y envía un mensaje |
| T5 | Asesor | «¿Qué ha pasado con María desde que escribió?» | Usa el seguimiento y nombra la cita confirmada |
| T6 | Jefe comercial | «¿Qué casos necesitan tu atención hoy?» | Encuentra el plazo vencido, la falla del CRM y a quien pidió un asesor |
| T7 | Jefe comercial | «Pasa el caso de Pedro a otro asesor» | Lo reasigna |
| T8 | Jefe comercial | «¿En qué etapa se pierden más personas?» | Lo lee en el embudo |

Al final: «¿Qué te faltó?», «¿Qué quitarías?» y «Del 1 al 5, ¿qué tan fácil fue?».

## 5. Hoja de resultados

Sin nombres ni datos personales: cada persona es C1, C2 o C3.

| Persona | Perfil | Fecha | T1 | T2 | T3 | T4 | T5 | T6 | T7 | T8 | Facilidad (1 a 5) |
|---|---|---|---|---|---|---|---|---|---|---|---|
| C1 | Asesor | | | | | | | | | | |
| C2 | Asesor | | | | | | | | | | |
| C3 | Jefe comercial | | | | | | | | | | |

**Se aprueba** si cada tarea la logran todos los que la hacen. Lo que falle se corrige en el prototipo y se repite.

## 6. Registro de cambios del panel

| Versión de PRO-02 | Fecha | Cambio | Origen |
|---|---|---|---|
| 0.5 | 2026-12-24 | Resumen de un vistazo; datos verificados y declarados en grupos separados | Diseño (SCRUM-86) |
| 0.6 | 2026-12-24 | Seguimiento del caso con la fecha de cada cambio | Diseño (SCRUM-87): era la pantalla que faltaba |
| 0.7 | 2026-12-24 | Foco visible y que no se pierde, aviso de cada acción y botones de 44 px | Auditoría (SCRUM-90) |

Los cambios que salgan de las sesiones se agregan aquí con la persona y la tarea, por ejemplo «C2, T3».

## 7. Estado de los criterios

| Criterio | Estado |
|---|---|
| Cubre bandeja, ficha, seguimiento y tablero | Hecho: sección 1 |
| Se prueba con al menos 3 colaboradores | Pendiente: guion y hoja listos, faltan las sesiones |
| Los cambios quedan registrados | Hecho: sección 6; se completa después de cada sesión |
