# MS-13 · Notificaciones

> **Estado:** construido para el flujo 3 (SCRUM-47), con el servicio de notificaciones simulado.

Envía los avisos internos a asesores, agencias, jefe comercial y Delegado de protección de datos cuando se lo piden MS-02, MS-04, MS-09, MS-10, MS-11 o MS-12, y registra cada envío y cada falla. Ficha completa en [SAD-03, sección 2](../../../Documentacion/Arquitectura/3-vista-de-desarrollo/microservicios-july.md#2-tabla-resumen-de-microservicios). Responsable: Backend.

| Campo | Valor |
|---|---|
| Esquema de Oracle | `ms13`: `AVISO`, `AVISO_ENVIO`, `AVISO_LECTURA` |
| Sistemas externos | Servicio de notificaciones (puerto `IServicioNotificaciones`) |
| Consume | `EnviarAviso` (`ms13.enviar-aviso`) |
| Publica | `NotificacionEnviada`, `NotificacionFallida` (sin contenido) |
| Endpoints (cualquier rol del panel) | `GET /v1/avisos?soloNoLeidos=&antesDe=`, `POST /v1/avisos/{id}/lectura` |
| Desplegable | imagen `ms13-notificaciones`, host `July.Services.Notificaciones.Api` |

Un aviso a un rol lo ve y lo lee cada persona con ese rol; al rol AGENCIA con `agencia`, solo la del claim `agencia`. Uno sin destino único o sin contenido va a la cola de fallidos.

## Función, prueba y criterio

C1 envía a asesores, agencias, jefe comercial y Delegado; C2 registra cada envío y falla; C3 publica los eventos.

| Función | Prueba | Criterio |
|---|---|---|
| `Aviso.Crear`, `Fallar`, `Reclamar`, `Enviado` | `AvisoTests` | C1, C2 |
| `RecibirAvisoManejador` y `EnviarAvisoConsumidor` | `Un_aviso_repetido_no_crea_otro_ni_se_reenvia`, `Por_el_broker_un_aviso_repetido…` | C1 |
| `EntregarAvisoManejador` | `C1_y_C3_envia_a_cada_destino…`, `C2_la_caida_del_servicio…`, `C2_y_C3_agotados_los_intentos…` | C1, C2, C3 |
| `EntregarPendientesManejador`, `EntregaJob` | `El_trabajo_entrega_los_pendientes…`, `Dos_replicas_del_trabajo…`, `Por_el_broker…` | C2 |
| `NotificacionesSimuladas` | `El_simulador_falla_cuando_se_le_pide…` | C2 |
| `Lector.Visibles`, `ListarAvisosManejador`, `GET /v1/avisos` | `Cada_quien_ve_solo_lo_de_su_rol_y_agencia`, `Cada_token_lista_solo_lo_suyo`, `La_consulta_filtra…`, `La_lista_va_de_50_en_50…` | C1 |
| `MarcarLeidoManejador`, `POST /v1/avisos/{id}/lectura` | `Leer_es_por_persona…`, `Leer_marca_una_vez_un_ajeno_es_404…` | C1 |

## Configuración

| Clave | Por defecto |
|---|---|
| `Notificaciones:MaxIntentos` | 5 |
| `Notificaciones:EsperaInicial` | 30 s, se duplica en cada fallo |
| `Notificaciones:Simulado:FallosIniciales`, `FallarSiempre` | 0, `false`. En producción el simulador rechaza todo |

Además, `ConnectionStrings:ms13` y `rabbitmq`, `RabbitMq:Servicio` y `JwtInterno`. No usa llaves de cifrado: los avisos no llevan datos personales.

## Pendiente

- Las tablas `AVISO`, `AVISO_ENVIO` y `AVISO_LECTURA` no están en DAT-01/DAT-02. No hay plantillas de aviso interno (SAD-03 las menciona): cada emisor manda el texto.
- Falta el adaptador real del servicio de notificaciones. La entrega es al menos una vez: debe deduplicar por `IdAviso` y su tiempo de espera ser menor que la reclamación (2 min).
- El cursor `antesDe` es `creadoEn`: dos avisos en el mismo microsegundo al borde de página se saltarían.
- Nadie consume todavía `NotificacionFallida` salvo la bitácora (MS-14); el aviso fallido sigue visible en el panel.
