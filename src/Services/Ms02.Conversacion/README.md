# MS-02 · Conversación (orquestador)

> **Estado:** construido para el flujo 1 (SCRUM-33, etapa 1) según [PLA-04](../../../Documentacion/Complementarios/planes/prompt-backend-por-epicas.md). Los parámetros con doble aprobación (SCRUM-94) están construidos. Abandono, retoma, cola (`EN_COLA`) y la orquestación del flujo 2 son de otras historias. MS-08 y MS-12 aún no existen: sus contratos son propuestas y en local las líneas de crédito no responden.

Orquesta la conversación: con cada `MensajeRecibido` pide la intención a MS-03 y, según el paso, llama a MS-04, MS-05 y MS-08. Guarda el historial y el avance y deriva al asesor con el contexto.

| Campo | Valor |
|---|---|
| Ficha completa | [SAD-03, sección 2](../../../Documentacion/Arquitectura/3-vista-de-desarrollo/microservicios-july.md#2-tabla-resumen-de-microservicios) |
| Tipo | Núcleo |
| Capacidad | 1.2 Primer contacto · 2.1 Perfilamiento · 3.2 Asignación y seguimiento |
| Datos propios | `conversacion`, `mensaje`, `mensaje_opcion`, `mensaje_adjunto`, `plantilla_mensaje`, `plantilla_opcion`, `parametro` |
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
| `POST /v1/plantillas`, `GET /v1/plantillas/vigentes` | rol ADMINISTRADOR |
| `GET /v1/parametros/{clave}` | rol ADMINISTRADOR o PRODUCTOS_CREDITO |
| `POST /v1/parametros` | rol ADMINISTRADOR |
| `POST /v1/parametros/{id}/aprobacion`, `.../rechazo` | rol PRODUCTOS_CREDITO |
| `GET /v1/conversaciones/{id}`, `POST .../aceptacion`, `POST .../mensajes` | rol ASESOR |

Publica `ConversacionIniciada`, `ConversacionDerivada` y `ValorPublicado`, y los comandos `ms01.enviar-mensaje` y `ms13.enviar-aviso`, todo por outbox.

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
| `1·34` | nada (lead registrado) | preguntas, asesor; en lo demás recuerda el número |
| `1·26f` | un asesor | Volver al menú → `1·24`; aceptación → `1·28f` (DERIVADA) |
| `1·24e`, `1·37k` | información general, sin MS-03 | Acepto → `1·24` (o `1·18` si el aviso cambió) |

El retiro del consentimiento se atiende desde cualquier paso posterior a aceptar, también `1·26f` y DERIVADA → `1·37k`. Si MS-03 falla o responde `DESCONOCIDA`, basta con que el texto pida retirar o revocar el consentimiento o la autorización, sin negarlo (R2).

## Configuración

`ConnectionStrings:ms02` y `ConnectionStrings:rabbitmq`, `JwtInterno`, `RabbitMq:Servicio` y `Cifrado` (las mismas llaves que MS-01 y MS-04). Las direcciones de MS-03, MS-04, MS-05 y MS-08 salen del descubrimiento de servicios. **El token de servicio de esas llamadas no está implementado** (Seguridad, SCRUM-62): se añade con un `DelegatingHandler`; hasta entonces los destinos responden 401. Para que July converse, el Administrador debe publicar `BIENVENIDA`, `AVISO_PRIVACIDAD`, `MENU` y `MENU_BASICO`; si falta una, el mensaje se reintenta y va a la cola de fallidos.

Resiliencia: los POST salientes son repetibles en su destino (`/v1/prospectos` por identificador o teléfono, consentimiento sin cambio, `consulta-socio`, `/v1/leads` por conversación), así que se deja la de ServiceDefaults; repetir `/v1/intenciones` solo duplica su evento informativo.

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
| `MensajeRecibidoConsumidor` e inbox | I `Del_saludo_al_numero…` | C1, C5 |
| `AceptarDerivacionManejador` | U `Aceptar_traspasa…`, `Solo_se_acepta…`; I `Dos_aceptaciones_simultaneas…`; E `El_asesor_ve_acepta_y_escribe…` | C4 |
| `ObtenerConversacionManejador` | U `Ver_la_conversacion…`; E `Otro_asesor…` | C3, C4 |
| `EnviarMensajeAsesorManejador` | U `El_asesor_asignado_escribe…`, `Escribir_sin_ser_el_asignado…` | C4 |
| Repetir con el mismo `idMensaje` | U `Repetir_el_mensaje_del_asesor…`, `El_identificador_de_un_mensaje_de_otra…`, `Si_una_repeticion_simultanea…`; E `Repetir_el_mensaje_responde_200…`; I `Dos_envios_simultaneos…` | C4 |
| `TraspasarLeadManejador` y su consumidor | U `La_asignacion_aceptada…`; I `La_asignacion_aceptada_traspasa…` | C4 |
| `PublicarPlantillaManejador`, vigentes y validadores | U `Publicar_guarda…`, `Publicar_valida…`, `Publicar_sin_un_colaborador…`; E `Publicar_con_un_sub…`; I `Publicar_deja_una_sola_vigente…`; E `El_Administrador_publica…` | C2 |
| Modelos (`Conversacion`, `Mensaje`, `PlantillaMensaje`) | U `ModelosYValidadoresTests` | — |
| Repositorios, migración y restricciones | I `La_migracion…`, `La_conversacion_y_su_historial…`, `No_caben_dos…`, `Las_restricciones…` | — |
| Clientes HTTP | I `Del_saludo_al_numero…`, `La_asignacion_aceptada_traspasa…` (contra dobles HTTP) | — |
| Permisos, 400 y contrato | E `Sin_token_es_401…`, `Una_peticion_no_valida…`, `Los_endpoints_coinciden…` | — |
| Capas | `DependencyTests` | — |

## Concurrencia

`conversacion.VERSION` es de concurrencia optimista: si dos réplicas deciden sobre el mismo estado, una falla y reintenta (o 409 en la API). Índices únicos: una conversación no CERRADA por prospecto y canal, `mensaje.id_externo` una plantilla vigente por tipo y clave, una versión de parámetro por clave y un solo parámetro vigente por clave. `parametro.APROBADO_POR` es de concurrencia: entre aprobar y rechazar gana el primero y el otro recibe 404 o 409.

## Pendiente para Arquitectura y Base de datos

- Columnas provisionales que DAT-02 no tiene: `LINEA_PROPUESTA`, `NECESIDAD`, `NUMERO_SEGUIMIENTO`, `VERSION_AVISO` y `VERSION`. `mensaje.CONTENIDO` y `plantilla_mensaje.CLAVE` admiten nulo porque Oracle trata `''` como nulo.
- El aviso al Delegado del retiro (paso 38k) lo publica MS-04 al registrar el retiro; MS-02 no envía otro para no duplicarlo.
- La derivación no cambia el estado (DAT-02 exige asesor para DERIVADA): se marca con `ultimo_paso = 1·26f`.
- La ficha que ve el asesor es solo lo que MS-02 conoce; la completa es de MS-11.
- `etiquetarOrigen()` recibe etiqueta y código (propuesta B-06).
- Textos fijos en código (confirmación de línea, número de seguimiento, derivación, retiro, traspaso): solo el guion, el aviso y los menús son publicables. Las opciones «Acepto», «No acepto», «Sí», «No» y «Volver al menú» son fijas.
- El mensaje de un asesor se envía aunque el prospecto haya retirado el consentimiento: falta definir la regla.
- Parámetros: rechazar borra la propuesta (DAT-02) y solo queda el aviso a quien propuso; repetir entonces el mismo `idParametro` crea otra. El formato de `tasa…`, los nombres reservados (`nombre`, `fechaCita`, `agencia`, `documentos`) y la prohibición de variables en aviso y opciones se decidieron aquí.
- `Parametro` no hereda de `Configuracion` (CLS-01), como `PlantillaMensaje`; la inmutabilidad de lo aprobado la garantiza el modelo, sin el trigger ni la clave foránea a `colaborador` de DAT-02.
- Migración de EF Core provisional (PO-04, SCRUM-52).
