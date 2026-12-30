# MS-02 · Conversación (orquestador)

> **Estado:** construido para el flujo 1 (SCRUM-33, etapa 1) y el flujo 2 hasta la cita, con abandono y retoma (SCRUM-38, pasos 1 a 86 y 24e a 33e) según [PLA-04](../../../Documentacion/Complementarios/planes/prompt-backend-por-epicas.md). Los parámetros con doble aprobación (SCRUM-94) están construidos. La cola (`EN_COLA`) es de otra historia. El contrato de MS-12 sigue siendo una propuesta. MS-08 ya existe (SCRUM-40).

Orquesta la conversación: con cada `MensajeRecibido` pide la intención a MS-03 y, según el paso, llama a MS-04, MS-05, MS-06, MS-07, MS-08, MS-09 y MS-10. Guarda el historial y el avance y deriva al asesor con el contexto.

| Campo | Valor |
|---|---|
| Ficha completa | [SAD-03, sección 2](../../../Documentacion/Arquitectura/3-vista-de-desarrollo/microservicios-july.md#2-tabla-resumen-de-microservicios) |
| Tipo | Núcleo |
| Capacidad | 1.2 Primer contacto · 2.1 Perfilamiento · 3.2 Asignación y seguimiento |
| Datos propios | `conversacion`, `mensaje`, `mensaje_opcion`, `mensaje_adjunto`, `plantilla_mensaje`, `plantilla_opcion`, `parametro`, `retiro_pendiente` |
| Esquema de Oracle | `ms02` |
| Desplegable | imagen `ms02-conversacion`, host `July.Services.Conversacion.Api` |
| Responsable | Arquitectura de software ([SAD-06, sección 11](../../../Documentacion/Arquitectura/3-vista-de-desarrollo/vista-de-desarrollo-july.md#11-reparto-del-trabajo)) |

## Qué hay en esta carpeta

`July.Services.Conversacion/` (slices `Conversacion/`, `PlantillaMensaje/`, `Parametro/` y `Shared/`), `July.Services.Conversacion.Api/` (solo compone) y `Dockerfile`. El espacio de nombres raíz es `July.Services.Conversaciones`: en singular chocaría con la clase `Conversacion` de CLS-01. Pruebas en `tests/Services/Ms02.Conversacion/`.

## API y eventos

Contratos: [OpenAPI](../../Contracts/openapi/ms02-conversacion/openapi.yaml) y [AsyncAPI](../../Contracts/asyncapi/ms02-conversacion/asyncapi.yaml).

| Entrada | Quién |
|---|---|
| `ms01.mensaje-recibido` | MS-01 |
| `ms12.asignacion-aceptada` ([propuesta](../../Contracts/asyncapi/ms12-asignacion/asyncapi.yaml)) | MS-12 |
| `ms10.recordatorio-vencido`, `ms12.reactivacion-solicitada` | MS-10, MS-12 |
| `ms05.lead-cerrado` | MS-05 |
| `POST /v1/plantillas`, `GET /v1/plantillas/vigentes` | rol ADMINISTRADOR |
| `GET /v1/parametros/{clave}` | rol ADMINISTRADOR o PRODUCTOS_CREDITO |
| `POST /v1/parametros` | rol ADMINISTRADOR |
| `POST /v1/parametros/{id}/aprobacion`, `.../rechazo` | rol PRODUCTOS_CREDITO |
| `GET /v1/conversaciones` | rol ASESOR: las que esperan asesor y las suyas sin cerrar, sin historial, hasta 100 (la usa el BFF; E `La_bandeja_trae_las_que_esperan_y_las_suyas_sin_historial`, I `La_bandeja_del_asesor_sale_de_Oracle`) |
| `GET /v1/conversaciones/{id}`, `POST .../aceptacion`, `POST .../mensajes` | rol ASESOR |

Publica `ConversacionIniciada`, `ConversacionDerivada`, `ConversacionAbandonada`, `ConversacionRetomada` y `ValorPublicado`, y los comandos `ms01.enviar-mensaje` y `ms13.enviar-aviso`, todo por outbox.

**Recordatorio y reactivación (flujo 3):** envía la plantilla `RECORDATORIO` o `REACTIVACION` publicada (variables `nombre`, `fechaCita`, `agencia`, `documentos`) como PLANTILLA, sin cambiar DERIVADA; la conversación la da el `GET /v1/leads/{id}` de MS-05. Sin consentimiento, con la conversación CERRADA o la cita pasada no envía nada; sin plantilla avisa al ADMINISTRADOR. 

**Respuesta al recordatorio (pasos 32 a 37g, SCRUM-46):** la conversación recuerda que espera respuesta (`ID_CITA_POR_CONFIRMAR`, `PASO_CITA`) sin dejar DERIVADA. Un «confirmo» claro (sin «no» ni preguntas; un «sí» solo no basta) confirma en MS-10; «Cambiar la cita» ofrece agencias y horarios, reprograma y vuelve a pedir confirmación. Cualquier otro texto sigue al asesor, y el retiro del consentimiento manda. Un recordatorio de un lead cerrado no sale.

**Cierre (paso 51):** con `LeadCerrado` la conversación pasa a CERRADA; el siguiente mensaje del prospecto abre otra.

**Mensaje que no se pudo atender:** si `ms01.mensaje-recibido` agota los intentos (un servicio no responde), July responde «No pude completar tu pedido. Escríbeme de nuevo tu último mensaje en unos minutos.» con las opciones que ya ofrecía, una vez por mensaje, sin cambiar paso ni estado y sin registrar el mensaje; este va igual a fallidos. Nada si la conversación está DERIVADA, salvo que July espere respuesta sobre la cita (`PASO_CITA`): entonces responde igual, sin cambiarlo, para que el prospecto repita «Confirmo», «Cambiar la cita» o el horario. Sin conversación abierta, o sin MS-04 para saber cuál es (WhatsApp), responde sin crearla ni guardar nada más: en ese último caso también puede llegar a una conversación DERIVADA.

**Retiro del consentimiento que MS-04 no registró (R2):** si ese mensaje es de texto y pide el retiro, además se anota en `RETIRO_PENDIENTE` (una fila por persona y canal, sin teléfono en claro), la conversación hallada queda en `1·37k` sin cita por confirmar y July responde, también en DERIVADA, «Recibí el retiro de tu consentimiento. Ya no te pediré datos personales. Te confirmaré cuando quede registrado.». Es retiro por palabras («retiro/revoco … consentimiento/autorización») o porque lo dice MS-03, al que solo se pregunta donde ya se hacía. No se anota en `1·18`, `1·24e` ni `1·37k`, ni en la web sin conversación; en `1·37k` con el retiro aún pendiente, repetirlo por palabras responde lo mismo sin otra fila. Un trabajo de Quartz (`RetirosPendientesJob`, cada minuto) lo registra en MS-04, lo confirma con el menú básico (sin menú si la conversación está CERRADA) y borra la fila; nunca se descarta. Si antes llega otro mensaje, se completa primero y luego se atiende el mensaje. Si no hubo ninguna conversación con aviso, solo se borra la fila.

Límites: por WhatsApp con MS-04 caído no se sabe cuál es la conversación, así que el retiro solo se reconoce por palabras; si no se reconoce, July pide repetir el mensaje. Si falla la base de MS-02 no se guarda nada y el mensaje queda en fallidos. El mensaje del retiro va igual a fallidos y no debe reprocesarse a mano una vez completado: volvería a retirar un consentimiento aceptado después.

Si MS-08 falla o no publica líneas, July dice que no puede mostrarlas y ofrece el menú vigente (con el asesor), conservando la necesidad. `POST /v1/plantillas` con un token cuyo `sub` no identifica a un colaborador responde 403 `MS02.SIN_COLABORADOR` sin guardar.

## Parámetros (SCRUM-94, CU-08 flujo 2, pasos 1p a 12p y 9q a 12q)

El Administrador propone (`idParametro` lo elige él: repetir no duplica ni vuelve a avisar) y otra persona del área de productos y crédito aprueba o rechaza. Solo lo aprobado rige: queda una versión nueva (`v1`, `v2`…) y la anterior se conserva sin vigencia. Las plantillas citan el valor como `{clave}`; si falta, una pregunta frecuente no se responde (queda la clave en el registro) y el guion o un menú no se envían (el mensaje se reintenta). El aviso de privacidad y las opciones no admiten variables. Las claves `tasa…` son el porcentaje anual (`16` o `15.60`).

Criterios de SCRUM-94: **C1** la propuesta no cambia lo que July responde; **C2** quien aprueba no es quien propone; **C3** versión nueva y la anterior se conserva; **C4** al rechazar sigue el valor anterior; **C5** publica `ValorPublicado` y MS-13 avisa a quien debe aprobar.

| Función | Prueba | Criterio |
|---|---|---|
| `ProponerCambioManejador` | U `Proponer_deja_pendiente…`, `Repetir_la_propuesta…`, `Si_otra_propuesta_toma_la_version…`, `Rechazar_no_descarta…` (sin colaborador); I `Dos_propuestas_simultaneas…` | C1, C5 |
| `ProponerCambioValidador` | U `El_validador_de_la_propuesta`, `El_validador_limita…`; E `Una_peticion_no_valida…` | — |
| `AprobarCambioManejador` | U `Aprobar_hace_vigente…`, `Aprobar_rechaza_a_quien_propuso…`, `Si_aprobar_pierde_la_carrera…`; I `Aprobar_conserva…`, `Dos_aprobaciones_simultaneas…`; E `Proponer_aprobar_y_rechazar…` | C2, C3, C5 |
| `RechazarCambioManejador` | U `Rechazar_borra…`, `Rechazar_no_descarta…`, `Si_rechazar_pierde_la_carrera…`; I `Entre_aprobar_y_rechazar…`; E `Proponer_aprobar_y_rechazar…` | C4 |
| `ConsultarParametroManejador` | U `Proponer_deja_pendiente…`, `Rechazar_borra…`; E `Proponer_aprobar_y_rechazar…` | C1, C4 |
| `Parametro` (modelo) | U `Solo_lo_pendiente…`, `La_version_sigue_a_la_mayor` | C2, C3 |
| Repositorio, migración, outbox y restricciones | I `La_migracion…`, `Aprobar_conserva…`, `Entre_aprobar_y_rechazar…`, `Las_restricciones_de_parametro…` | C3, C5 |
| Variables en las respuestas | U `Una_pregunta_frecuente_responde_el_valor_viejo…`, `…variable_sin_valor…`, `El_guion_y_los_menus…`, `Sin_variables…`, `Publicar_valida…` | C1 |
| Permisos y contrato | E `Sin_token_es_401…`, `Los_endpoints_coinciden…` | C2 |

## Máquina de estados (`ultimo_paso`)

| Paso | July espera | Siguiente |
|---|---|---|
| `1·18` | respuesta al aviso | Acepto → `1·24`; No acepto → `1·24e`; otra cosa, se repite |
| `1·24` | la necesidad | línea detectada → `1·28`; sin línea o MS-03 caído → `1·28g`; asesor → `1·26f`; pregunta frecuente, responde |
| `1·28` | Sí / No | Sí → `1·34`; No → `1·28g`; otra cosa como `1·24` |
| `1·28g` | una línea | línea → `1·34`; otra cosa como `1·24` |
| `1·34` | nada (lead registrado) | «Iniciar mi solicitud» (sin MS-03) o intención CREDITO → flujo 2; preguntas, asesor; en lo demás recuerda el número |
| `1·26f` | un asesor | Volver al menú → `1·24`; aceptación → `1·28f` (DERIVADA) |
| `1·24e`, `1·37k` | información general, sin MS-03 | Acepto → `1·24` (o `1·18` si el aviso cambió) |

El retiro del consentimiento se atiende desde cualquier paso posterior a aceptar, también `1·26f` y DERIVADA → `1·37k` (si MS-04 no responde, queda pendiente). Si MS-03 falla o responde `DESCONOCIDA`, basta con que el texto pida retirar o revocar el consentimiento o la autorización, sin negarlo (R2).

### Flujo 2: captura (CU-08, pasos 1 a 36, `FlujoDos`)

Al iniciar: `/v1/solicitudes` de MS-06 (identificador determinista por conversación), `/v1/leads/{id}/captura` de MS-05 y el campo pendiente de MS-06 dice por dónde seguir. El estado de la solicitud es de MS-06; aquí solo quedan el paso y `CAMPO_POR_CORREGIR`, el dato que July espera (así un reintento no escribe en otro campo). Un dato por mensaje.

| Paso | July espera | Siguiente |
|---|---|---|
| `2·6` | monto, plazo y destino (MS-03 puede traer los tres) | completos → `2·14`, o `2·14a` si es socio por WhatsApp con sus cuatro datos (A1) |
| `2·14` | nombres, cédula, correo o teléfono (MS-04) | rechazo del dato o core caído: se explica y se repite (A2, A3) |
| `2·14a` | «Sí, son correctos» o «Corregir un dato» | `2·24` o `2·31d` |
| `2·24` | ingresos y actividad (MS-06) | completa → `2·30` |
| `2·30` | «Todo está correcto» o «Corregir un dato» | confirmación → `2·36`, o `2·31d` (A4) |
| `2·31d` | qué dato y su valor | válido → resumen (o la captura, si faltan datos) |
| `2·36` | «Simular mi crédito» | simulación → `2·42` |

«Iniciar mi solicitud», con el lead registrado, se atiende en `1·24`, `1·34` y `1·26f` antes de mirar la intención (no en `1·18`, `1·24e` ni `1·37k`). Con el lead registrado, un texto que no se entiende repite el paso; ya no ofrece las líneas del flujo 1.

### Flujo 2: simulación, precalificación y cita (pasos 37 a 86, `FlujoDosSimulacion` y `FlujoDosCierre`)

Las simulaciones son de MS-07 (por solicitud y fecha) y la elegida, de MS-06. La comparación usa las de la línea actual: A es la penúltima y B la última; una alternativa SUGERIDA que no se eligió no cuenta. Aquí solo se añade `AGENCIA_PROPUESTA`.

| Paso | July espera | Siguiente |
|---|---|---|
| `2·42` | ver el costo total, comparar o seguir | costo, sigue en `2·42`; comparar → `2·45`; seguir → `2·52` (A7) |
| `2·45` | monto o plazo (MS-03); lo que falte sale de la última | `2·48`; fuera de rango se explica y se repite (A6) |
| `2·48` | «Opción A», «Opción B» u otra comparación | elegir → `2·52` |
| `2·52` | precalificar, ver líneas o requisitos | `2·72`, `2·74l` o `2·56` |
| `2·56` | una línea | `2·60`; la misma con simulación elegida → `2·52`; no vigente → vigentes (A8) |
| `2·60` | simular con la línea, requisitos u otra | `2·42` |
| `2·72` | ver documentos o agendar | `2·76` o `2·77` |
| `2·74l` | elegir la alternativa, simular otra vez o asesor (A12) | `2·52` o `2·45` |
| `2·76` | agendar | `2·77` |
| `2·77` | una agencia | `2·80`; sin horarios, otra agencia |
| `2·80` | un horario u «Otra agencia» | `2·86`; ocupado, pasado o no publicado → se explica y se ofrecen los libres |
| `2·86` | nada | preguntas, asesor y retiro; en lo demás recuerda la cita |

Los identificadores salen del mensaje (`simulacion:`, `cita:`, `alternativa:{idMensaje}`; la solicitud, de la conversación): un reintento no duplica. El horario se lee del texto de la opción, no de la lista libre (en un reintento ya no está libre), en hora de Ecuador y con la agencia: una opción de otra agencia solo repite las libres. Una opción pulsada tarde repite la pregunta del paso. El resultado siempre se dice preliminar y no vinculante. Si MS-04 falla en `consulta-socio` se precalifica igual (A10). Un 409 de negocio se explica y deja salida; lo demás se reintenta. Si MS-06 responde `LINEA_NO_VIGENTE` al iniciar (A8), se ofrecen las vigentes y la solicitud se inicia con la elegida.

En cada paso se atienden el retiro y pedir un asesor. MS-03 solo recibe texto en los pasos que no esperan identidad, ingresos o actividad (`2·6` y de `2·36` en adelante; «Iniciar mi solicitud» no pasa por él); en los demás se reconocen en local (asesor exige un verbo como «hablar» y «asesor», «persona» o «humano»: «asesor de ventas» es una actividad). Una pregunta frecuente exige «?». Volver del menú, de un asesor o con la solicitud a medias retoma con «Iniciar mi solicitud».

Todo grupo de 10 o más dígitos que escribe el prospecto se guarda, se publica y llega a MS-03 enmascarado (`••••••` y los últimos 4), y un correo, con su inicial y su dominio (`a***@ejemplo.test`); a MS-04 llegan completos. A MS-06, el destino y la actividad (texto libre) van enmascarados igual; monto, plazo e ingresos, tal cual (U `El_texto_libre_llega_a_MS06_enmascarado…`). Lo que MS-01 cifró se descifra al consumir `MensajeRecibido` (`DatosCifrados.Revelar`; U `Lo_que_MS01_cifro_se_revela…`). Los nombres quedan en claro en `mensaje.contenido`.

### Abandono y retoma (CU-08 flujo 2, A5, pasos 24e a 33e)

Un trabajo de Quartz (`AbandonoJob`, cada minuto, sin ejecuciones simultáneas, en memoria) solo dispara `VencerPlazoManejador`. Vence la conversación ACTIVA que espera una respuesta (`1·24`, `1·28`, `1·28g`, `1·34` y los `2·…` salvo `2·86`; no `1·26f`) y lleva `Conversacion:TiempoAbandono` sin actividad. La actividad es `FECHA_ULTIMA_ACTIVIDAD`, que mueve cada mensaje, también los de July: el plazo cuenta desde la última pregunta.

Cada una va en su propio alcance y transacción (estado ABANDONADA, `ConversacionAbandonada` y la plantilla RETOMA vigente como mensaje de tipo PLANTILLA); la concurrencia de `conversacion` deja un solo ganador entre réplicas o contra un mensaje que llega a la vez. La plantilla admite `{nombre}` (el primer nombre, o «de nuevo») y los parámetros. Sin plantilla o sin un valor que pide, se marca igual, se registra un aviso y no se envía. Una que falla se reintenta al minuto y no detiene a las demás.

Al llegar un mensaje vuelve a ACTIVA y publica `ConversacionRetomada`. Un saludo o una opción de la plantilla repiten la pregunta del último paso; cualquier otra cosa se atiende como respuesta a ese paso. Pedir asesor y el retiro mandan.

En el flujo 2, pulsar una opción del último mensaje de texto de July (las plantillas no cuentan) no pasa por MS-03. Una cita cuya hora pasó no se recuerda como vigente: July lo dice y ofrece «Agendar una cita» (`2·76`).

## Configuración

`ConnectionStrings:ms02` y `ConnectionStrings:rabbitmq`, `JwtInterno`, `RabbitMq:Servicio`, `Cifrado` (las mismas llaves que MS-01 y MS-04) y `Conversacion:TiempoAbandono` (`hh:mm:ss`, 15 minutos por defecto; fuera de 0 a 1 día no arranca). Los temporizadores (abandono y retiros pendientes) los añade `AddConversacionTemporizadores`, que solo llama el host. Las direcciones de MS-03, MS-04, MS-05, MS-06, MS-07, MS-08, MS-09 y MS-10 salen del descubrimiento de servicios. **El token de servicio de esas llamadas no está implementado** (Seguridad, SCRUM-62): se añade con un `DelegatingHandler`; hasta entonces los destinos responden 401. Para que July converse, el Administrador debe publicar `BIENVENIDA`, `AVISO_PRIVACIDAD`, `MENU` y `MENU_BASICO`; si falta una, el mensaje se reintenta y va a la cola de fallidos.

Resiliencia: los POST salientes son repetibles en su destino (`/v1/prospectos` por identificador o teléfono, consentimiento sin cambio, `consulta-socio`, `/v1/leads` por conversación; en MS-06, iniciar por identificador, datos y confirmación; simulaciones y citas por identificador), así que se deja la de ServiceDefaults; repetir `/v1/intenciones` solo duplica su evento informativo.

## Función, prueba y criterio

Criterios de SCRUM-33: **C1** decide el siguiente paso con cada `MensajeRecibido`; **C2** usa el guion y el menú vigentes; **C3** la derivación pasa el contexto; **C4** el asesor recibe historial y ficha y se avisa al prospecto; **C5** publica `ConversacionIniciada` y `ConversacionDerivada`. `U` unitarias, `I` integración, `E` de extremo a extremo.

| Función | Prueba | Criterio |
|---|---|---|
| `AtenderMensajeManejador` (abrir, origen, aviso a marketing) | U `El_primer_mensaje_abre…`, `El_aviso_a_marketing…`, `El_mismo_telefono…` | C1, C5, SCRUM-32 |
| Consentimiento y regla R1 | U `Sin_aceptar_el_aviso…`, `Aceptar_registra…`, `Rechazar_deja…`, `Desde_el_menu_basico…` | C1, C2 |
| Intención, línea y lead (A5, A7 a A10) | U `Un_credito_con_linea…`, `Sin_linea…`, `Con_MS03_caido…`, `Elegir_una_linea…`, `En_la_web…`, `Si_la_consulta_de_socio…` | C1, SCRUM-36 |
| Catálogo de MS-08 caído o vacío | U `Sin_catalogo_lo_dice…`, `Sin_catalogo_al_elegir_linea…` | C1 |
| Preguntas frecuentes, lead registrado | U `Una_pregunta_frecuente…`, `Con_el_lead_registrado…` | C1 |
| Derivación (A6) y DERIVADA | U `Pedir_un_asesor…`, `Derivada_guarda…` | C3, C5 |
| Retiro (A11) | U `El_retiro_se_registra…`, `Derivada_tambien_admite_el_retiro` | C1 |
| Retiro sin comprensión (R2) | U `Sin_comprension_el_retiro_evidente…`, `Sin_comprension_solo_cuenta…`, `En_el_aviso_no_hay_consentimiento…`, `Otra_intencion_de_MS03_manda…` | C1 |
| Audio e imagen (A2) | U `Audio_o_imagen…` | C1 |
| Fallos, reintentos y plantilla faltante | U `Un_mensaje_repetido…`, `Un_fallo_de_MS04…`, `Sin_una_plantilla…`; I `Del_saludo_al_numero…` | C1 |
| Datos personales fuera de registros, avisos y outbox | U `Los_registros_no_llevan…`; I `Del_saludo_al_numero…` | — |
| `AvisarFalloManejador`: anotar el retiro | U `Sin_atender_un_retiro_lo_anota…`, `Sin_atender_en_WhatsApp_sin_MS04…`, `Sin_atender_pregunta_a_MS03…`, `Sin_atender_en_un_paso_sensible…`, `Sin_atender_no_anota_donde…`, `Sin_atender_repetir_el_retiro…`; I `Si_la_conversacion_cambia_mientras_se_anota…` | C1 |
| Completar el retiro pendiente (`Retiro`, `CompletarRetiroManejador`, `CompletarRetirosManejador`) | U `El_trabajo_registra…`, `Un_retiro_que_no_se_puede…`, `Con_MS04_caido_el_retiro…`, `El_siguiente_mensaje_completa…`, `Sin_una_conversacion_con_aviso…`, `En_una_conversacion_CERRADA…`; I `Un_retiro_con_MS04_caido…`, `El_trabajo_de_retiros…`, `El_temporizador_de_Quartz…`, `Si_MS04_no_registra_el_retiro…` | C1 |
| `MensajeRecibidoConsumidor` e inbox | I `Del_saludo_al_numero…` | C1, C5 |
| `AceptarDerivacionManejador` | U `Aceptar_traspasa…`, `Solo_se_acepta…`; I `Dos_aceptaciones_simultaneas…`; E `El_asesor_ve_acepta_y_escribe…` | C4 |
| `ObtenerConversacionManejador` | U `Ver_la_conversacion…`; E `Otro_asesor…` | C3, C4 |
| `EnviarMensajeAsesorManejador` | U `El_asesor_asignado_escribe…`, `Escribir_sin_ser_el_asignado…` | C4 |
| Repetir con el mismo `idMensaje` | U `Repetir_el_mensaje_del_asesor…`, `El_identificador_de_un_mensaje_de_otra…`, `Si_una_repeticion_simultanea…`; E `Repetir_el_mensaje_responde_200…`; I `Dos_envios_simultaneos…` | C4 |
| `TraspasarLeadManejador` y su consumidor | U `La_asignacion_aceptada…`; I `La_asignacion_aceptada_traspasa…` | C4 |
| Confirmar y cambiar la cita, `CerrarConversacionManejador` y su consumidor | U `CitaCierreTests`; I `El_lead_cerrado_llega_por_el_broker…`; pactos con MS-05 y MS-10 | SCRUM-46 C1 |
| `PublicarPlantillaManejador`, vigentes y validadores | U `Publicar_guarda…`, `Publicar_valida…`, `Publicar_sin_un_colaborador…`; E `Publicar_con_un_sub…`; I `Publicar_deja_una_sola_vigente…`; E `El_Administrador_publica…` | C2 |
| Modelos (`Conversacion`, `Mensaje`, `PlantillaMensaje`) | U `ModelosYValidadoresTests` | — |
| Repositorios, migración y restricciones | I `La_migracion…`, `La_conversacion_y_su_historial…`, `No_caben_dos…`, `Las_restricciones…` | — |
| Clientes HTTP | I `Del_saludo_al_numero…`, `La_asignacion_aceptada_traspasa…` (contra dobles HTTP) | — |
| Permisos, 400 y contrato | E `Sin_token_es_401…`, `Una_peticion_no_valida…`, `Los_endpoints_coinciden…` | — |
| Capas | `DependencyTests` | — |

Criterio de SCRUM-38 en esta parte: **C1** cada paso guarda el avance en la misma transacción que el mensaje.

| Función | Prueba | Criterio |
|---|---|---|
| `FlujoDos`: iniciar y condiciones | U `Paso_1_…`, `Del_monto_a_la_confirmacion…`, `Paso_8_…`, `Sin_MS08…` | C1 |
| Identidad, socio y correcciones (A1 a A4) | U `A2_y_A3…`, `A1_…`, `A4_…` | C1 |
| Retiro, asesor, preguntas, audio y retoma | U `El_retiro_y_el_asesor…`, `Una_pregunta_frecuente_exige…`, `Un_audio_repite…`, `Volver_del_asesor…`, `Retomar_una_solicitud…` | C1 |
| `Mensaje.Enmascarar`, tablas, outbox, registros y reintento | U `Las_cedulas_y_telefonos…`; I `La_captura_del_flujo_2…` | C1 |
| `ProspectosHttp`, `LeadsHttp`, `SolicitudesHttp`, `CatalogoLineasHttp` | pactos con MS-03, MS-04, MS-05, MS-06 y MS-08 (`tests/Contrato`) | — |
| `FlujoDos`: «Iniciar mi solicitud» y línea no vigente al iniciar | U `B0_…` | C1 |
| `FlujoDosSimulacion`: simular, costo, comparar y elegir | U `Pasos_37_a_42…`, `Una_tabla_larga…`, `Pasos_43_a_52…`, `Pasos_45_a_51…`, `El_mismo_mensaje_no_duplica…`, `A6_…` | C1 |
| Líneas y requisitos | U `Pasos_53_a_62…`, `A8_…` | C1 |
| `FlujoDosCierre`: precalificación y alternativa | U `Pasos_63_a_72…`, `Un_rechazo_de_MS09…`, `A12_…` | C1 |
| Documentos, agencia, horario y cita | U `Pasos_73_a_86…`, `El_reintento_de_la_reserva…`, `Un_horario_ocupado…`, `Una_opcion_tardia…` | C1 |
| Pasos nuevos: repetir, asesor y retiro | U `Los_pasos_nuevos…` | C1 |
| `SimulacionesHttp`, `PrecalificacionesHttp`, `AgendaHttp` y lo nuevo de `SolicitudesHttp` y `CatalogoLineasHttp` | pactos con MS-06, MS-07, MS-08, MS-09 y MS-10 (`ContratosFlujoDosTests`) | — |

Criterios de SCRUM-38 sobre la retoma: **C2** una conversación sin actividad pasa a abandonada y publica `ConversacionAbandonada`; **C3** al volver, July retoma desde el último paso y publica `ConversacionRetomada`.

| Función | Prueba | Criterio |
|---|---|---|
| `VencerPlazoManejador` (plazo, lotes, fallos) y `AbandonoJob` | U `A5_al_cumplirse_el_plazo…`, `A5_el_fallo_de_una…`; I `El_temporizador_de_Quartz…` | C2 |
| `AbandonarConversacionManejador` (pasos, plantilla, destino) | U `A5_al_cumplirse_el_plazo…`, `A5_en_la_web…`, `A5_solo_corre_el_plazo…`, `A5_una_derivada…`, `A5_sin_plantilla…`, `A5_si_otra_peticion_gana…` | C2 |
| Carrera entre réplicas y contra un mensaje (Oracle) | I `Dos_replicas…`, `Si_el_mensaje_llega_mientras…`, `Si_el_trabajo_guarda_primero…` | C2, C3 |
| Retomar | U `Paso_33e_…`, `A5_la_respuesta_directa…`, `A5_al_retomar_siguen…`, `A5_un_audio…`, `A5_la_asignacion…` | C3 |
| `Conversacion:TiempoAbandono` | U `El_tiempo_de_abandono…`, `Un_tiempo_de_abandono_no_valido…` | C2 |
| Opciones ofrecidas sin MS-03 | U `C0_una_opcion_ofrecida…`, `C0_el_asesor_ofrecido…`, `C0_tras_la_plantilla…`; I `Las_opciones_ofrecidas…` | C1 |
| Alternativa ya elegida y cita pasada | U `C0_la_alternativa…`, `C0_el_reintento_de_elegir…`, `C0_una_cita_pasada…`, `C0_sin_ninguna_cita…` | C1 |

## Concurrencia

`conversacion.VERSION` es de concurrencia optimista: si dos réplicas deciden sobre el mismo estado, una falla y reintenta (o 409 en la API). Índices únicos: una conversación no CERRADA por prospecto y canal, `mensaje.id_externo` una plantilla vigente por tipo y clave, una versión de parámetro por clave y un solo parámetro vigente por clave. `parametro.APROBADO_POR` es de concurrencia: entre aprobar y rechazar gana el primero y el otro recibe 404 o 409.

## Pendiente para Arquitectura y Base de datos

- Columnas provisionales que DAT-02 no tiene: `LINEA_PROPUESTA`, `NECESIDAD`, `NUMERO_SEGUIMIENTO`, `VERSION_AVISO`, `CAMPO_POR_CORREGIR`, `AGENCIA_PROPUESTA`, `ID_CITA_POR_CONFIRMAR`, `PASO_CITA` y `VERSION`. `mensaje.CONTENIDO` y `plantilla_mensaje.CLAVE` admiten nulo porque Oracle trata `''` como nulo.
- `RETIRO_PENDIENTE` no está en DAT-02. MS-04 sigue viendo el consentimiento aceptado hasta que lo registra; en WhatsApp sin conversación hallada, el paso tampoco cambia hasta entonces.
- El aviso al Delegado del retiro (paso 38k) lo publica MS-04 al registrar el retiro; MS-02 no envía otro para no duplicarlo.
- La derivación no cambia el estado (DAT-02 exige asesor para DERIVADA): se marca con `ultimo_paso = 1·26f`.
- La ficha que ve el asesor es solo lo que MS-02 conoce; la completa es de MS-11.
- `etiquetarOrigen()` recibe etiqueta y código (propuesta B-06).
- Textos fijos en código (las preguntas y respuestas del flujo 2, confirmación de línea, número de seguimiento, derivación, retiro, traspaso): solo el guion, el aviso y los menús son publicables. Las opciones «Acepto», «No acepto», «Sí», «No» y «Volver al menú» son fijas.
- El mensaje de un asesor se envía aunque el prospecto haya retirado el consentimiento: falta definir la regla.
- Parámetros: rechazar borra la propuesta (DAT-02) y solo queda el aviso a quien propuso; repetir entonces el mismo `idParametro` crea otra. El formato de `tasa…`, los nombres reservados (`nombre`, `fechaCita`, `agencia`, `documentos`) y la prohibición de variables en aviso y opciones se decidieron aquí.
- `Parametro` no hereda de `Configuracion` (CLS-01), como `PlantillaMensaje`; la inmutabilidad de lo aprobado la garantiza el modelo, sin el trigger ni la clave foránea a `colaborador` de DAT-02.
- Flujo 2: MS-10 no limita las citas por lead; July solo ofrece otra si el lead no tiene ninguna futura al volver a iniciar. Dos agencias con el mismo nombre se distinguen por el código al elegir agencia, pero no en la opción de horario.
- Flujo 2: tras derivar, el texto libre sigue yendo a MS-03 como en el flujo 1 (enmascarado, pero puede llevar nombres o ingresos).
- Quartz usa almacén en memoria: SAD-05 pide clúster con almacén en Oracle. Con varias réplicas todas recorren las vencidas; no hay envíos dobles, pero sí trabajo repetido.
- El primer arranque del temporizador envía la retoma a todas las conversaciones vencidas, sin tope de antigüedad ni de la ventana de 24 horas de WhatsApp: falta definir la regla.
- `EnviarMensaje` no lleva `plantillaProveedor`: hace falta para enviar la plantilla por la API real de WhatsApp.
- Tras 15 minutos también vence el menú `1·24` y la confirmación `2·36`; el plazo es único para todos los pasos.
- Los textos que valen como «confirmo» o «cambiar la cita» son una lista fija: falta acordarla. Mientras espera la confirmación, el paso de la cita no vence.
- Migración de EF Core provisional (PO-04, SCRUM-52).
