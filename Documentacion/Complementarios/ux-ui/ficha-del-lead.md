# Ficha del lead

**ID:** UXI-09 · **Versión:** 1.0 · **Fecha:** 2026-12-24 · **Estado:** Borrador  
**Historia:** [SCRUM-86](https://coresystems-ia.atlassian.net/browse/SCRUM-86) · **Deriva de:** CU-08 (CU 3.1.1.1 a 3.1.1.3), CLS-02, UXI-03, tokens (UXI-04)

Es la pantalla que abre el asesor antes de llamar. En pocos segundos debe saber quién es, qué pide, qué le salió y qué le toca hacer. Se construye en el panel (SCRUM-75) con los datos de MS-11 Entrega de oportunidades.

**Prototipo:** servir `Documentacion/Complementarios/prototipo/`, abrir `paneles/comercial.html` y elegir «Asesor: Sofía Ledesma» ([cómo abrirlo](../prototipo/paneles/README.md)).

## 1. Orden de la información

| Zona | Responde a | Contenido |
|---|---|---|
| 1. Cabecera | ¿Quién es y qué tan urgente? | Nombre, línea, estado, prioridad, «Pidió un asesor» |
| 2. De un vistazo | ¿Qué pide y qué le salió? | Monto y plazo, cuota frente a lo que podría pagar, precalificación, cita |
| 3. Qué sigue | ¿Qué hago ahora? | Un solo botón principal según la etapa |
| 4. Datos verificados | ¿En qué puedo confiar? | Lo confirmado con la cooperativa o el canal |
| 5. Datos declarados | ¿Qué debo confirmar? | Lo que dijo la persona: ingresos, actividad, destino |
| 6. Caso | ¿Cómo lo ubico? | Número de seguimiento, CRM, origen, qué pedir para la visita |
| 7. Conversación e historial | ¿Qué se habló y qué pasó? | Chat completo y seguimiento del caso |

## 2. Declarado y verificado

| | Verificado | Declarado |
|---|---|---|
| Símbolo | ✓ en un círculo lleno | ? en un círculo vacío |
| Borde del grupo | Continuo | Punteado |
| Título | Datos verificados | Datos declarados |
| Ayuda | Confirmados con el sistema de la cooperativa o el canal | Los dijo la persona. Confírmalos antes de enviar al Comité |

Se distinguen por título, símbolo y borde. Así se entienden también sin color y con lector de pantalla. Un dato que falta no se mezcla con ellos: va en la línea «Falta pedir: …».

| Dato | Cuándo está verificado |
|---|---|
| Cédula | La persona es socia, o el caso ya pasó a un asesor |
| Teléfono | La persona es socia, o escribió por WhatsApp |
| Correo | La persona es socia |
| Ingresos, actividad y destino | Nunca: siempre los confirma el asesor |

Estas reglas son las del prototipo. Backend y Seguridad deben confirmarlas.

## 3. Estados de la pantalla

| Estado | Qué se ve |
|---|---|
| Por aceptar | «Aceptar el lead» como único botón |
| Plazo vencido | Marca «Plazo vencido» en la bandeja y en el tablero del jefe |
| Pidió un asesor sin dejar datos | «Cliente sin identificar», lo que falta pedir y la conversación |
| Retiró su consentimiento | Solo el aviso: ni la ficha ni la conversación se muestran |
| Falla del CRM | «Pendiente de sincronizar»; el jefe tiene el botón «Reintentar» |
| Cerrado | Motivo del cierre, sin botones |

## 4. Qué necesita Frontend de MS-11

| Dato | Para qué |
|---|---|
| Por cada dato personal, si está verificado y con qué fuente | Zonas 4 y 5 |
| Prioridad, estado y fecha límite de atención | Cabecera y marca de plazo |
| Simulación elegida, capacidad de pago y resultado | De un vistazo |
| Acciones permitidas para ese usuario | Qué sigue |
| Fecha y descripción de cada cambio del caso | Seguimiento |

## 5. Estado de los criterios

| Criterio | Estado |
|---|---|
| Distingue visualmente datos declarados y verificados | Hecho en el prototipo: sección 2 |
| Muestra prioridad, simulación, resultado e historial | Hecho en el prototipo: sección 1 |
| Prototipo navegable aprobado | Pendiente: lo aprueban los colaboradores en la prueba de SCRUM-87 |
