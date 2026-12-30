# MS-04 · Prospectos y consentimiento

> **Estado:** **construido** (SCRUM-35) según [PLA-04](../../../Documentacion/Complementarios/planes/prompt-backend-por-epicas.md). El sistema core está simulado y en producción rechaza todo; los avisos los entrega MS-13.

Registra el consentimiento con la versión del aviso, guarda la identidad y el contacto, valida la cédula y consulta al core si la persona es socia. MS-09 le pide edad, actividad y condición de socio; publica `ConsentimientoAceptado` y `SocioReconocido`.

| Campo | Valor |
|---|---|
| Ficha completa | [SAD-03, sección 2](../../../Documentacion/Arquitectura/3-vista-de-desarrollo/microservicios-july.md#2-tabla-resumen-de-microservicios) |
| Tipo | Núcleo |
| Capacidad | 1.2 Primer contacto · 2.1 Perfilamiento |
| Datos propios | `prospecto` (cédula y teléfono cifrados) |
| Esquema de Oracle | `ms04` |
| Sistemas externos | Sistema core |
| Eventos que publica | `ConsentimientoAceptado`, `ConsentimientoRetirado`, `SocioReconocido`, `IdentidadValidada` |
| Desplegable | imagen `ms04-prospectos`, host `July.Services.Prospectos.Api` ([SAD-07, sección 6](../../../Documentacion/Complementarios/planes/plan-organizacion-monorepositorio.md#6-un-desplegable-por-microservicio)) |
| Responsable | Backend ([SAD-06, sección 11](../../../Documentacion/Arquitectura/3-vista-de-desarrollo/vista-de-desarrollo-july.md#11-reparto-del-trabajo)) |

## Qué hay en esta carpeta

```text
Ms04.Prospectos/
├── July.Services.Prospectos/
│   ├── Prospecto/          Models, ValueObjects, Features/<Caso>/v1, Contracts, Data, Dtos/v1
│   └── Shared/             Data (DbContext, migraciones), Clients (core simulado), Extensions
├── July.Services.Prospectos.Api/   host: solo compone
└── Dockerfile              docker build -f src/Services/Ms04.Prospectos/Dockerfile .
```

Los espacios de nombres omiten el segmento `Prospecto` para no chocar con la clase. Pruebas en `tests/Services/Ms04.Prospectos/`; contratos en `src/Contracts/openapi/ms04-prospectos/` y `src/Contracts/asyncapi/ms04-prospectos/`.

## API

JWT interno; el claim `azp` debe ser `ms02-conversacion` (el `GET` admite también `ms06-solicitud` y `ms09-precalificacion`).

| Operación | Cuerpo | Errores propios |
|---|---|---|
| `POST /v1/prospectos` | `idProspecto`, `canal`, `telefono?` | 400 |
| `POST /v1/prospectos/{id}/consentimiento` | `aceptado`, `versionAviso` | 400, 404 |
| `PATCH /v1/prospectos/{id}/identidad` | `nombres?`, `cedula?`, `correo?`, `telefono?` | 400 `MS04.CEDULA_NO_VALIDA` y `MS04.TELEFONO_DEL_CANAL`, 404, 409 `MS04.SIN_CONSENTIMIENTO`, 502 `MS04.CORE_NO_DISPONIBLE` |
| `POST /v1/prospectos/{id}/consulta-socio` | — | 404, 409 |
| `GET /v1/prospectos/{id}` | — | 404 |

El teléfono va como `09` y ocho dígitos: quien llama convierte el `+593` de WhatsApp.

## Configuración

| Clave | Qué es |
|---|---|
| `ConnectionStrings:ms04`, `ConnectionStrings:rabbitmq` | Oracle y RabbitMQ |
| `Cifrado:VersionVigente`, `Cifrado:Llaves:N`, `Cifrado:LlaveIndice` | Llaves de 32 bytes en Base64 (secretos; nunca en el repositorio) |
| `JwtInterno:Autoridad`, `JwtInterno:Audiencia` | JWT interno |
| `SistemaCore:TiempoMaximoRespuesta` | Máximo de espera al core (3 s) |
| `SistemaCore:Socios`, `SistemaCore:CedulasNoValidas` | Datos ficticios del core simulado |

En `Development` el servicio aplica sus migraciones al arrancar.

## Función, prueba y criterio

CA1: el consentimiento guarda versión, canal y fecha. CA2: sin consentimiento no se piden datos (R1). CA3: captura identidad y contacto y valida la cédula en el core. CA4: la consulta al core devuelve condición y fecha de ingreso. CA5: cédula y teléfono cifrados.

Clases de prueba: `ProspectoTests`, `ManejadoresTests`, `ValidadoresYCoreTests` (unitarias), `ProspectoPersistenciaTests` (integración), `ProspectosApiTests` (extremo a extremo).

| Función | Prueba | CA |
|---|---|---|
| `Prospecto.Crear` | `Paso_5_el_prospecto_de_WhatsApp_nace_por_verificar…`, `Crear_rechaza_un_id_vacio…` | CA1 |
| `Prospecto.RegistrarConsentimiento` | `Paso_20_y_20e_guardan…`, `Repetir_la_respuesta_no_cambia…`, `El_consentimiento_exige_una_version…` | CA1 |
| `Prospecto.RegistrarIdentidad` | `Sin_consentimiento_no_se_registra…`, `Paso_16_…`, `Repetir_un_dato_del_core…`, `Con_otra_cedula…`, `Identidad_no_valida…`, `En_WhatsApp_el_telefono…` | CA2, CA3 |
| `Prospecto.CompletarDesdeCore` | `Paso_31_…`, `La_edad_va_de_0_a_120`, `Solo_un_socio_tiene_fecha…` | CA4 |
| `Formatos.EsCedula`, `EsCorreo`, `EsTelefono` | `La_cedula_exige…`, `El_correo_tiene…`, `El_telefono_es…` | CA3 |
| `CrearProspectoManejador` | `Paso_5_crea…`, `Paso_5_WhatsApp_reutiliza…`, `Paso_5_un_telefono_escrito_en_la_web…`, `Paso_5_si_otra_peticion_gana_el_alta…`; I `Dos_altas_simultaneas…` | CA1 |
| `RegistrarConsentimientoManejador` | `Paso_20_registra…`, `Repetir_la_respuesta_no_publica…`, `Paso_20e_…`, `Paso_36k_y_38k_…` | CA1 |
| `RegistrarIdentidadManejador` | `Sin_consentimiento_no_se_piden…`, `Pasos_14_a_19_…`, `Sin_cedula_no_se_llama…`, `Paso_19c_…`, `Si_el_core_no_responde…`, `En_WhatsApp_otro_telefono…` | CA2, CA3 |
| `ConsultarSocioManejador` | `Paso_30_y_31_…`, `Un_no_socio…`, `Paso_31i_…`, `Paso_30j_…`, `Si_quien_llama_cancela…` | CA2, CA4 |
| `ObtenerProspectoManejador` | `Obtener_devuelve…`, `Los_casos_de_uso_de_un_prospecto_que_no_existe…` | — |
| `CrearProspectoValidador` | `El_validador_de_alta…` | CA1 |
| `ConsentimientoValidador` | `El_validador_de_consentimiento…` | CA1 |
| `IdentidadValidador` | `El_validador_de_identidad…` | CA3 |
| `SistemaCoreSimulado` | `El_core_simulado_valida…`, `El_core_simulado_completa…`, `El_core_simulado_rechaza_todo_en_produccion` | CA3, CA4 |
| Los cinco endpoints | `El_recorrido_completo…`, `Una_peticion_no_valida…`, `Un_prospecto_que_no_existe…`, `Sin_consentimiento_es_409…`, `Si_el_core_no_responde…`, `Sin_token_es_401…`, `MS06_y_MS09_solo_pueden_leer`, `Los_endpoints_coinciden…` | CA1 a CA4 |
| `ProspectoRepositorio.ObtenerAsync`, `GuardarAsync` | `Todas_las_columnas…`, `Un_prospecto_sin_datos…`, `El_cambio_y_el_evento…` | CA1, CA5 |
| `ProspectoRepositorio.CrearAsync` | `Dos_altas_simultaneas…` | CA1 |
| `ProspectoRepositorio.BuscarPorTelefonoWhatsappAsync` | `Busca_por_telefono…` | CA5 |
| `ProspectosDbContext` (cifrado, índice ciego, restricciones, migración) | `Cedula_telefono_nombres_y_correo_no_quedan_en_claro`, `El_indice_ciego_se_actualiza…`, `Las_restricciones_de_DAT_02…`, `La_migracion_queda_aplicada…` | CA5 |

`AddProspectos` y `Program.cs` no tienen prueba automática: se comprobaron arrancando la imagen (`/alive` 200 y 401 sin token).

## Pendiente para Arquitectura

- `Canal` del prospecto no está en CLS-01 ni en DAT-01; `OrigenDato` es la brecha B-01.
- Se guarda `VERSION_AVISO` en lugar de la referencia a la plantilla de DAT-02 (B-02).
- El teléfono de WhatsApp se guarda al crear el prospecto, antes del consentimiento (lo trae el canal; conciliar con R1).
- El esquema usa `NVARCHAR2` en `ACTIVIDAD_REGISTRADA` y en las tablas `OUTBOX` e `INBOX`, con nombres de columna de la base común.
- Sin control de concurrencia en las actualizaciones (el alta simultánea del mismo id sí se resuelve).
