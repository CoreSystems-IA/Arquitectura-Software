# MS-01 · Canales

> **Estado:** construido para el flujo 1 (SCRUM-32, etapa 1) según [PLA-04](../../../Documentacion/Complementarios/planes/prompt-backend-por-epicas.md). La firma del webhook se verifica (SCRUM-59, Seguridad); el envío a WhatsApp está simulado.

Recibe el webhook de WhatsApp y los mensajes del widget, verifica la firma, descarta duplicados por `idExterno` y los unifica en un solo formato de mensaje en la cola de entrada. También envía las respuestas de July por el canal correcto. Publica `MensajeRecibido` para MS-02.

| Campo | Valor |
|---|---|
| Ficha completa | [SAD-03, sección 2](../../../Documentacion/Arquitectura/3-vista-de-desarrollo/microservicios-july.md#2-tabla-resumen-de-microservicios) |
| Tipo | Genérico |
| Capacidad | 1.1 Canales de contacto |
| Datos propios | `campana`; deduplicación por `idExterno` y cola de entrada (Redis) |
| Esquema de Oracle | `ms01` |
| Sistemas externos | WhatsApp Business API, Widget web |
| Eventos que publica | `MensajeRecibido`, `MensajeEntregado` |
| Desplegable | imagen `ms01-canales`, host `July.Services.Canales.Api` ([SAD-07, sección 6](../../../Documentacion/Complementarios/planes/plan-organizacion-monorepositorio.md#6-un-desplegable-por-microservicio)) |
| Responsable | Backend ([SAD-06, sección 11](../../../Documentacion/Arquitectura/3-vista-de-desarrollo/vista-de-desarrollo-july.md#11-reparto-del-trabajo)) |

## Qué hay en esta carpeta

```text
Ms01.Canales/
├── July.Services.Canales/
│   ├── Canal/         Contracts (puertos), Models, Features/<Caso>/v1, Data, Dtos/v1
│   └── Shared/        Clients (Redis y simulados), Data (DbContext, migraciones), Extensions
├── July.Services.Canales.Api/   host: solo compone
└── Dockerfile
```

Los espacios de nombres omiten el segmento `Canal`. Pruebas en `tests/Services/Ms01.Canales/`; contratos (propuesta para Arquitectura, SCRUM-28) en `src/Contracts/openapi/ms01-canales/` y `src/Contracts/asyncapi/ms01-canales/`.

## API y mensajes

| Operación | Entrada | Respuesta y errores |
|---|---|---|
| `POST /v1/canales/web/sesiones` | `paginaOrigen` (http o https, ≤ 2048) | `tokenSesion`; 400 `MS01.VALIDACION` |
| `POST /v1/canales/web/mensajes` | `X-Token-Sesion`; `idExterno` (≤ 63), `contenido` (≤ 4096) | 202, también si es duplicado; 400; 401 `MS01.SESION_INVALIDA` |
| `POST /v1/canales/whatsapp/webhook` | formato de Meta Cloud API, ≤ 256 KB | 200; 400 `MS01.VALIDACION` o `MS01.CUERPO_DEMASIADO_GRANDE`; 401 `MS01.FIRMA_INVALIDA` |
| `GET /v1/canales/web/conexion` (WebSocket) | primer mensaje `{tokenSesion, desde?}`, en 5 s y ≤ 4 KB; después el cliente no envía nada | entregas `{id, mensaje}`; 400 sin WebSocket; cierre 1008 (saludo, sesión o mensaje de más), 1001 (parada), 1011 (fallo interno) |

Publica `MensajeRecibido` y `MensajeEntregado`; consume el comando `EnviarMensaje`. Todos los endpoints exigen JWT interno; aún sin restringir el `azp`. El token de sesión no va en la URL ni en un subprotocolo, para que no quede en registros.

El adaptador real de WhatsApp debe usar el **texto de la opción como `id` del botón**, porque MS-02 compara `Opciones[0]` con el texto de sus opciones. Los límites de WhatsApp en largo y cantidad de botones **no están tratados**.

## Firma del webhook

`X-Hub-Signature-256` debe ser `sha256=` y el HMAC-SHA256 del cuerpo crudo con el secreto de la app; se compara en tiempo constante. Una firma inválida es 401. Con firma válida, un mensaje repetido, sin hora o a más de `VentanaWebhook` se descarta con 200, para que Meta no lo reenvíe. Cada rechazo se registra como `WebhookRechazado` con su motivo (`FIRMA_INVALIDA`, `FUERA_DE_VENTANA`, `REPETIDO`) y la huella del mensaje, sin datos personales.

## Redis

| Clave | Contenido | Vida |
|---|---|---|
| `ms01:entrada` | Stream de la cola de entrada, grupo `ms01`. Sin `MAXLEN`; lo confirmado se borra | hasta confirmar |
| `ms01:visto:<idExterno>` | marca de duplicado | 7 días |
| `ms01:sesion:<huella>` | página de origen | 24 h |
| `ms01:salida:<huella>` | Stream de respuestas al widget, hasta 200 | 24 h desde la última |
| `ms01:aviso:<remitente>` | aviso de espera ya enviado | `VigenciaAviso` |

Las claves no llevan token ni teléfono. El `wamid` de WhatsApp lleva el teléfono en base64, así que el `idExterno` de WhatsApp es su SHA-256 desde que entra: ni Redis, ni el evento, ni el outbox, ni MS-02 ven el original. El contenido del mensaje sí va en los streams y nunca se registra. La cola de entrada vive solo en Redis: en producción necesita persistencia (AOF) y `maxmemory-policy noeviction`.

## Configuración

| Clave | Qué es |
|---|---|
| `ConnectionStrings:ms01`, `ConnectionStrings:rabbitmq`, `ConnectionStrings:redis` | Oracle, RabbitMQ y Redis (el host arranca sin Redis) |
| `JwtInterno:Autoridad`, `JwtInterno:Audiencia` | JWT interno |
| `Cifrado:*` | Llaves del teléfono cifrado |
| `Canales:CapacidadPorMinuto` (600), `TamanoLote` (100), `IntervaloPublicacion` (1 s) | Salida de la cola de entrada, por réplica |
| `Canales:UmbralAviso` (1 min), `VigenciaAviso` (1 h) | Aviso de tiempo de espera |
| `Canales:InactividadReclamo` (1 min) | Tras cuánto sin confirmar otra réplica toma una entrada |
| `Canales:SecretoAppWhatsapp` | Secreto de la app de Meta (secreto; nunca en el repositorio). Sin él todo webhook se rechaza |
| `Canales:VentanaWebhook` (5 min) | Diferencia máxima entre la hora del mensaje y la actual |
| `Canales:OmitirFirmaWebhook` (false) | Solo en `Development`: acepta el webhook sin firma |

## Función, prueba y criterio

CA1: el webhook responde de inmediato y deja el mensaje en la cola de entrada. CA2: los duplicados por `idExterno` se descartan. CA3: ambos canales producen el mismo formato y publican `MensajeRecibido`. CA4: en un pico el mensaje se encola y el prospecto recibe el tiempo de espera. CA5: cada conversación queda con su campaña o como origen directo (la guarda MS-02). En la tabla, `I` son pruebas de integración y `E` de extremo a extremo.

| Función | Prueba | CA |
|---|---|---|
| `AbrirSesionManejador`, `AbrirSesionValidador`, `Huella.De` | `Paso_1a_y_2a_…`, `El_validador_de_la_sesion…`, `La_pagina_de_origen…` | CA3 |
| `RecibirMensajeWebManejador`, `CuerpoMensajeWebValidador` | `Paso_3a_a_6a_…`, `Un_mensaje_web_repetido…`, `Un_token_ausente…`, `Una_sesion_vencida…`, `El_validador_del_mensaje_web…` | CA1, CA2, CA3 |
| `RecibirMensajeWhatsappManejador` | `Paso_2_a_5_…`, `Cada_tipo_admitido…`, `Lo_que_no_se_admite…`, `Un_identificador…`, `Varios_mensajes…`, `Los_statuses…`, `Un_cuerpo_ilegible…`, `El_cuerpo_admite…`, `Paso_4c_y_5c_…`, `La_campana_de_WhatsApp…` | CA1, CA2, CA3 |
| `VerificadorFirmaWhatsapp` (SCRUM-59) | `La_firma_es_el_HMAC_SHA256…`, `Un_byte_cambiado…`, `Sin_secreto_se_rechaza…`, `Sin_firma_valida…`; E `El_webhook_firmado_se_encola…` | CA1 |
| Ventana y eventos de seguridad (SCRUM-59) | `Solo_se_admiten_mensajes_a_5_minutos…`, `Sin_una_hora_valida…`, `Un_mensaje_repetido_queda…`, `Paso_4c_y_5c_…`; E `El_webhook_firmado_pero_viejo…` | CA1, CA2 |
| `Campanas.Etiqueta`, `Campana.EstaVigente` | `La_etiqueta_…`, `Una_campana_no_vigente…`, `La_vigencia_se_mira…`, `El_repositorio_solo_devuelve…` | CA5 |
| `PublicarEntrantesManejador`, `CupoPorMinuto` | `Paso_5_a_7_…`, `Si_falla_el_guardado…`, `Una_entrada_ya_guardada…`, `Una_entrada_ilegible…`, `La_salida_se_limita…`, `Del_webhook_al_broker…` | CA3, CA4, CA5 |
| `PublicadorEntrantesTrabajador` | `El_trabajador_sigue_tras_un_ciclo_fallido`, `Del_webhook_al_broker…` | CA3 |
| `AvisoEspera` | `Paso_11d_a_14d_…`, `No_avisa_si…`, `Un_aviso_que_falla…` | CA4 |
| `EnviarMensajeManejador`, `EnviarMensajeConsumidor` | `Paso_11_y_12_…`, `Un_comando_sin_destinatario…` (unitaria e integración), `EnviarMensaje_entregado_dos_veces…` | CA3 |
| `CanalWhatsappSimulado` | `El_WhatsApp_simulado…` | CA4 |
| `CampanasRepositorio`, `RegistroEntrantes`, `CanalesDbContext` | `El_repositorio_solo_devuelve…`, `La_base_rechaza…`, `La_migracion_queda_aplicada…`, `Una_entrada_ya_guardada_en_el_outbox…` | CA3, CA5 |
| `AddCanales`, `AddCanalesCasosDeUso` | todo `CanalesIntegracionTests` y `ManejadoresTests` | — |
| `ColaEntradaRedis` | I `Lo_encolado_se_lee…`, `El_mismo_idExterno_a_la_vez…`, `Si_falla_el_XADD…`, `Lo_no_confirmado…`, `Dos_replicas…`, `Lo_de_una_replica_caida…`, `Una_entrada_ilegible…`, `El_grupo_se_crea…` | CA1, CA2 |
| `SesionesWebRedis`, `SalidaWebRedis`, `AvisosEsperaRedis` | I `La_sesion_se_guarda…`, `La_salida_web_va_en_orden…`, `…como_mucho_200…`, `El_aviso_se_marca…` | CA3, CA4 |
| `AddCanalesRedis` y datos personales en Redis | I `Sin_Redis_los_puertos…`, `Ni_el_telefono_ni_el_token…` | — |
| Endpoints HTTP, permisos, firma y contrato | E `Abrir_sesion_y_enviar…`, `Una_peticion_web_no_valida…`, `Sin_una_sesion_valida…`, `Sin_JWT…`, `La_firma_del_webhook…`, `El_webhook_ilegible…`, `Los_endpoints_coinciden…` | CA1, CA2 |
| `MapEntregarWeb` | E `Con_un_token_valido…`, `Un_saludo_no_valido…`, `Una_posicion_no_valida…`, `…mas_de_4_KB…`, `Sin_primer_mensaje…`, `No_admite_mas_mensajes…`, `Al_vencer_la_sesion…`, `Un_fallo_al_leer_la_salida…`, `Al_parar_el_host…`, `La_conexion_sin_WebSocket…` | CA3, CA4 |
| `idExterno` sin teléfono | I `Ni_el_wamid_ni_el_telefono_quedan_en_Redis…` | CA2 |
| Flujo completo (webhook y widget → broker; `EnviarMensaje` → WebSocket) | I `Del_widget_y_del_webhook_al_broker…` | CA1, CA2, CA3 |

## Pendiente

- Verificación `hub.challenge` de Meta (Seguridad): hace falta para dar de alta el webhook; no está en los criterios de SCRUM-59.
- Los eventos de seguridad del webhook (`WebhookRechazado`, id 5900) salen solo en el registro del servicio: MS-14 aún no existe para guardarlos.
- Si MS-01 está caído más de `VentanaWebhook`, los reenvíos de Meta conservan la hora original y se descartan.
- Protección contra bots del widget (SCRUM-60, Seguridad).
- Restringir el `azp` al gateway: su identificador aún no está definido.
- El cupo de salida de la cola es por réplica.
- La entrega web sondea Redis cada 500 ms y comprueba la sesión en cada vuelta.
- Límite de conexiones WebSocket por sesión: no hay.

## Pendiente para Arquitectura

- El widget limita `idExterno` a 63 caracteres para que, con la huella delante, quepa en `mensaje.id_externo` (128) de DAT-02.
- `CAMPANA` sin clave foránea a `colaborador` y sin escritor.
- El envío a WhatsApp o al widget es «al menos una vez»: un fallo al guardar después de enviar lo repite.
