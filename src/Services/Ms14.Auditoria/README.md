# MS-14 · Auditoría y trazabilidad

> **Estado:** construido para el flujo 3 (SCRUM-48), según [PLA-04](../../../Documentacion/Complementarios/planes/prompt-backend-por-epicas.md).

Escucha todos los eventos, los guarda en una bitácora de solo inserción encadenada con SHA-256 y con ella reconstruye el recorrido de cada lead y el embudo (SA-24). No publica eventos. Ficha en [SAD-03, sección 2](../../../Documentacion/Arquitectura/3-vista-de-desarrollo/microservicios-july.md#2-tabla-resumen-de-microservicios).

| Campo | Valor |
|---|---|
| Esquema de Oracle | `ms14`: `EVENTO`, `VINCULO`, `INBOX`, `OUTBOX` (sin uso) |
| Eventos | Consume la cola `ms14-auditoria.#`, enlazada a `#`; no publica |
| Contrato | [openapi](../../Contracts/openapi/ms14-auditoria/openapi.yaml) |
| Desplegable | imagen `ms14-auditoria`, host `July.Services.Auditoria.Api` |
| Responsable | Base de datos ([SAD-06, sección 11](../../../Documentacion/Arquitectura/3-vista-de-desarrollo/vista-de-desarrollo-july.md#11-reparto-del-trabajo)) |

## Cómo anota

- `Traduccion` convierte cada clave de enrutamiento en filas (entidad, id, atributo, valor nuevo, método, paso de CU-08, capacidad, agente) y en vínculos hijo → padre. Los comandos `ms01.enviar-mensaje` y `ms13.enviar-aviso` se descartan. Una clave desconocida o un JSON ilegible van a fallidos. Ninguna fila copia contenidos, teléfonos ni huellas de sesión.
- Al guardar, `AuditoriaDbContext` bloquea `EVENTO`, numera la fila, toma como valor anterior el último de la misma entidad, id y atributo, y calcula la huella con el orden de campos de `fn_evento_hash`. La marca del inbox va en la misma transacción.
- Oracle rechaza UPDATE, DELETE y TRUNCATE sobre `EVENTO`.

Un evento nuevo en `July.Services.Shared` se añade a la tabla de `Traduccion`; una prueba lo exige.

## Endpoints

| Endpoint | Rol | Qué devuelve |
|---|---|---|
| `GET /v1/bitacora?entidad=&id=&desde=&hasta=&despuesDe=` | PROTECCION_DATOS | Por secuencia, hasta 200; `siguiente` es el próximo `despuesDe`. Fechas sin zona en UTC |
| `GET /v1/bitacora/verificacion` | PROTECCION_DATOS | Íntegra, o la primera secuencia con `huella alterada` o `cadena rota` |
| `GET /v1/leads/{id}/recorrido` | PROTECCION_DATOS, JEFE_COMERCIAL | Lo del lead y lo vinculado, en orden de ocurrencia |
| `GET /v1/embudo?desde=&hasta=` | JEFE_COMERCIAL, MARKETING, PROTECCION_DATOS | Cuántos alcanzaron cada etapa, una vez cada uno |

Errores: 400 `MS14.VALIDACION`; 404 `MS14.RECORRIDO_NO_ENCONTRADO`; 401 y 403.

## Configuración

| Clave | Qué es |
|---|---|
| `ConnectionStrings:ms14`, `ConnectionStrings:rabbitmq` | Oracle y RabbitMQ |
| `JwtInterno:Autoridad`, `JwtInterno:Audiencia` | JWT interno |
| `RabbitMq:Servicio` | `ms14-auditoria`: nombre de la cola |

En `Development` aplica sus migraciones al arrancar. El usuario de Oracle necesita `CREATE TRIGGER`.

## Función, prueba y criterio

C1: escucha los eventos de todos los servicios. C2: cada registro se encadena con SHA-256 y es de solo inserción. C3: permite reconstruir el recorrido de un lead y el embudo.

Clases de prueba: `EventoBitacoraTests`, `TraduccionTests`, `ManejadoresTests` (unitarias), `AuditoriaIntegracionTests` (integración), `AuditoriaApiTests` (extremo a extremo), `DependenciasTests`. Pactos en [`tests/Contrato`](../../../tests/Contrato/README.md).

| Función | Prueba | Criterio |
|---|---|---|
| `Traduccion.Traducir` | `C1_todos_los_eventos…`, `C1_cada_evento_da_sus_filas…`, `Ninguna_fila_lleva_contenido…`, `C3_los_vinculos…`, `El_mensaje_web…`, `Lo_desconocido_o_ilegible_lanza` | C1, C3 |
| `AuditoriaConsumidor`, `RegistrarEventoManejador` | `Registrar_anota…`, `C1_a_C3_lo_que_pasa_por_el_broker…`, `El_valor_anterior…y_un_repetido_no_duplica`, `Una_clave_desconocida_o_un_JSON_ilegible_van_a_fallidos` | C1 |
| `EventoBitacora` | `La_fecha_queda_en_UTC…`, `Solo_el_colaborador…`, `C2_la_huella_usa_el_orden…`, `C2_revisar_detecta…` | C2 |
| `AuditoriaDbContext`, migración | `La_migracion_queda_aplicada`, `C2_Oracle_solo_deja_insertar`, `C2_veinte_eventos_a_la_vez…` | C2 |
| `VerificarCadenaManejador` | `C2_una_cadena_entera…`, `C2_una_fila_borrada…`, `C2_alterar_una_fila…` | C2 |
| `ConsultarRecorridoManejador` | `C3_el_recorrido…`, `El_recorrido_de_un_lead_sin_nada…` | C3 |
| `ConsultarEmbudoManejador` | `C3_el_embudo…` | C3 |
| `ConsultarBitacoraManejador`, `BitacoraRepositorio` | `La_bitacora_pagina…`, `C1_a_C3_lo_que_pasa_por_el_broker…` | C3 |
| Endpoints y permisos | `C2_y_C3_el_delegado…`, `Un_parametro_no_valido…`, `Un_lead_sin_nada…`, `Sin_token_es_401…`, `Los_endpoints_coinciden…` | — |

`Program.cs` no tiene prueba automática.

## Pendiente para Arquitectura

- Fuera de DAT-02: la tabla `VINCULO`; `capacidad` admite nulo (catálogo y parámetros); los valores son `NVARCHAR2(500)`; `id_colaborador` no tiene clave foránea; la huella la calcula la aplicación con la tabla bloqueada, no un trigger (una sola escritura a la vez). `tipo_agente` no está en CLS-01.
- `COLABORADOR` exige `id_colaborador`: `CatalogoPublicado` no lo trae y se anota como `JULY`. Las citas se anotan como `PROSPECTO`, porque el evento no dice quién las pidió; `CitaAtendida`, `SolicitudEnResolucion` y `SolicitudResuelta` traen `idColaborador` y se anotan como `COLABORADOR`. En `AsignacionAceptada`, `idAsesor` se toma como id del colaborador.
- Los mensajes no se vinculan a un lead: sus filas no salen en el recorrido.
- El embudo se calcula sobre `EVENTO`, sin proyección aparte.
- La verificación no detecta que se quiten las últimas filas: haría falta guardar fuera la última huella. Quien pueda desactivar triggers puede reescribir la cadena entera.
- La API es un contrato propuesto.
