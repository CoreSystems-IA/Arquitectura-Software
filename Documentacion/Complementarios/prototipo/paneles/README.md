# Prototipo de los dos paneles de July

**ID:** PRO-02 · **Versión:** 0.7 · **Fecha:** 2026-12-24 · **Estado:** Borrador  
**Deriva de:** [PRO-01](../README.md), «Informe Call Center: productos y servicios» (cooperativa), [CU-08](../../../Arquitectura/0-escenarios/03-especificacion-casos-de-uso/especificaciones-casos-de-uso.md) y [PLA-02](../../planes/backlog-epicas-historias-por-rol.md)

Separa lo que ve el cliente de lo que ven el jefe comercial y el asesor, con los datos del informe de la cooperativa. Reutiliza el motor de July de PRO-01, que sigue siendo el prototipo técnico (pasos, métodos y casos de falla).

## Cómo abrirlo

Desde la raíz del repositorio, inicia el servidor y abre <http://localhost:8080/paneles/>:

```bash
python3 -m http.server 8080 --bind 127.0.0.1 --directory Documentacion/Complementarios/prototipo
```

Abre cada panel en su ventana, en el mismo navegador: lo que ocurre en uno aparece al instante en el otro.

## Qué ve cada quien

| Panel | Ve | No ve |
|---|---|---|
| **Cliente** (`cliente.html`) | Chat con July y luego con su asesor, avance de su solicitud, cita, documentos, productos y agencias | Prioridad, capacidad de pago, avisos internos y otros clientes |
| **Jefe comercial** (`comercial.html`) | Tablero con indicadores, casos que necesitan su atención (plazos vencidos, fallas del CRM y pedidos de asesor), embudo y carga del equipo; y todos los leads. Reasigna y reintenta el CRM | — (no atiende al cliente: eso le toca al asesor) |
| **Asesor** (`comercial.html`) | Solo sus leads: resumen de un vistazo, ficha con los datos verificados separados de los declarados, conversación, seguimiento con la fecha de cada cambio, recordatorio y cierre; y el tiempo promedio de respuesta de July (simulado) | Tablero y leads de otros asesores |

Cuando el cliente pide un asesor, July le dice con quién queda y de qué agencia. El caso aparece con la marca «Pidió un asesor» en los leads de ese asesor y en el tablero del jefe comercial.

Lo que depende del Comité, de la agencia o del paso del tiempo se simula con botones señalados como tales.

## Datos del informe y puntos por confirmar

Los datos están en `js/datos-cooperativa.js`. Alimentan a la vez las respuestas del chat y la sección Productos.

| Punto | Qué hace el prototipo |
|---|---|
| Plazo del microcrédito | El informe no lo da: usa hasta 36 meses, de referencia |
| Tasa y montos del crédito emergente y del garantizado con DPF | El informe no los da: usa valores de referencia y lo avisa |
| Crédito bajo convenio institucional | Está en la página web (PRO-01), pero no en el informe: se omite |
| Plazo del crédito emergente | 6 meses según el informe; PRO-01 usaba 12 |
| Calificación mayor a 700 puntos | Se informa al cliente y al asesor, pero July no la consulta ni la usa para precalificar |
| Teléfono de Santo Domingo | El informe le pone el código 07, que es de otra zona: se muestra sin código |
| Riobamba, Licto, Cebadas y Guayaquil | El informe no trae teléfono fijo |
| Tiempo promedio de respuesta de July | Simulado: 1,8 segundos fijos, no se mide |
| Capacidad de pago (15 % de los ingresos) y edad máxima (75 años) | Siguen siendo supuestos de PRO-01 |

El informe trae correos y celulares del personal. No se copian al repositorio por ser datos personales, y los asesores son ficticios.

## Límites

- **Sin seguridad real:** el rol se elige en una lista y todo se guarda en el navegador (`localStorage`). En el producto, el BFF filtra por rol.
- **Preguntas a mitad de la solicitud:** mientras July espera un dato no responde preguntas frecuentes, como en CU-08.

## Pruebas

```bash
node Documentacion/Complementarios/prototipo/paneles/pruebas/pruebas.js
```
