# MS-09 · Precalificación

> **Estado:** **construido** para el flujo 2 (SCRUM-41) según [PLA-04](../../../Documentacion/Complementarios/planes/prompt-backend-por-epicas.md). La orquestación que lo usa desde la conversación es de MS-02 (SCRUM-38).

Decide, con las reglas que publica el Comité de crédito, si la simulación elegida queda APTO, A_REVISAR o NO_APTO y lo explica. Sin modelo de lenguaje (DA-05). No guarda la precalificación: la publica y la guarda MS-06 (SAD-03, D3).

| Campo | Valor |
|---|---|
| Ficha completa | [SAD-03, sección 2](../../../Documentacion/Arquitectura/3-vista-de-desarrollo/microservicios-july.md#2-tabla-resumen-de-microservicios) |
| Tipo | Núcleo |
| Capacidad | 2.3 Precalificación |
| Datos propios | `regla_negocio` y `regla_parametro` de tipo PRECALIFICACION |
| Esquema de Oracle | `ms09` |
| Sistemas externos | Sistema core (por MS-04) |
| Eventos que publica | `PrecalificacionEmitida`, `CasoRevisionAbierto`; comando `EnviarAviso` al Comité |
| Desplegable | imagen `ms09-precalificacion`, host `July.Services.Precalificacion.Api` ([SAD-07, sección 6](../../../Documentacion/Complementarios/planes/plan-organizacion-monorepositorio.md#6-un-desplegable-por-microservicio)) |
| Responsable | Backend ([SAD-06, sección 11](../../../Documentacion/Arquitectura/3-vista-de-desarrollo/vista-de-desarrollo-july.md#11-reparto-del-trabajo)) |

## Qué hay en esta carpeta

```text
Ms09.Precalificacion/
├── July.Services.Precalificacion/
│   ├── ReglaNegocio/      Models, Features/<Caso>/v1, Contracts, Data, Dtos/v1
│   ├── SolicitudCredito/  Models (la decisión), Features/Precalificar/v1, Contracts, Data, Dtos/v1
│   └── Shared/            Clients (MS-04, MS-06, MS-07), Data (DbContext, migraciones), Extensions
├── July.Services.Precalificacion.Api/   host: solo compone
└── Dockerfile             docker build -f src/Services/Ms09.Precalificacion/Dockerfile .
```

Los espacios de nombres son `July.Services.Precalificaciones.*`. Pruebas en `tests/Services/Ms09.Precalificacion/`; contratos en `src/Contracts/openapi/ms09-precalificacion/` y `src/Contracts/asyncapi/ms09-precalificacion/`.

## API

| Operación | Quién | Respuesta y errores |
|---|---|---|
| `POST /v1/reglas-precalificacion` {`idRegla`, `porcentajeMaximoCuota`, `edadMinima`, `edadMaxima`, `umbralRevision`} | COMITE_CREDITO | La versión `v1`, `v2`…; la anterior deja de estar vigente. 409 `MS09.REGLA_EXISTENTE` |
| `GET /v1/reglas-precalificacion/vigente` | MS-02, COMITE_CREDITO | La vigente; 404 `MS09.SIN_REGLA` |
| `POST /v1/precalificaciones` {`idSolicitud`} | MS-02 | `resultado`, `capacidadPago`, `resultadoCondicionado`, `factores`, `explicacion`, `versionReglas`, `numeroCasoRevision`. 404 `MS09.SOLICITUD_NO_ENCONTRADA`; 409 `MS09.SOLICITUD_SIN_CONFIRMAR`, `MS09.SIN_SIMULACION`, `MS09.SIMULACION_NO_VALIDA`, `MS09.SIN_PROSPECTO`, `MS09.SIN_REGLA`; 503 `MS09.SOLICITUDES_NO_DISPONIBLE`, `MS09.SIMULACIONES_NO_DISPONIBLE`, `MS09.PROSPECTOS_NO_DISPONIBLE` |

## Decisión

`capacidadPago` = ingresos × porcentaje, a 2 decimales. Edad conocida fuera del rango: NO_APTO. Si no, cuota ≤ capacidad × umbral: APTO; cuota ≤ capacidad: A_REVISAR; si no, NO_APTO. Sin edad o con la condición POR_VERIFICAR, `resultadoCondicionado`. La actividad entra como factor sin repetir su texto.

Los identificadores de los eventos y el número de caso (`REV-` y 10 hexadecimales) se derivan con SHA-256 de solicitud, simulación, versión de la regla, resultado y capacidad: repetir, también a la vez, no publica de nuevo. El de `PrecalificacionEmitida` incluye además cuándo se eligió la simulación y los factores: si el resultado vuelve a calcularse tras regresar a un escenario o tras verificarse el socio, sale otra vez, con el mismo caso y sin otro aviso.

## Configuración

| Clave | Qué es |
|---|---|
| `ConnectionStrings:ms09`, `ConnectionStrings:rabbitmq` | Oracle y RabbitMQ |
| `JwtInterno:Autoridad`, `JwtInterno:Audiencia` | JWT interno |

MS-04, MS-06 y MS-07 se resuelven por descubrimiento de servicios. En `Development` el servicio aplica sus migraciones al arrancar.

## Función, prueba y criterio

C1: capacidad de pago, edad, actividad y condición de socio con reglas versionadas. C2: el resultado lleva la versión de la regla y su explicación. C3: A_REVISAR abre un caso para el Comité. C4: se publica `PrecalificacionEmitida`.

Clases de prueba: `SolicitudCreditoTests`, `ManejadoresTests`, `ClientesHttpTests` (unitarias), `PrecalificacionIntegracionTests` (integración), `PrecalificacionApiTests` (extremo a extremo), `DependenciasTests`; pactos en `tests/Contrato/`.

| Función | Prueba | Criterio |
|---|---|---|
| `SolicitudCredito.Precalificar` | `La_cuota_frente_a_la_capacidad…`, `Con_umbral_1…`, `La_capacidad_se_redondea…`, `C1_la_edad…`, `A10_sin_edad…` | C1 |
| `SolicitudCredito.ExplicarResultado` | `C1_y_C2_explica…`, `Explicar_exige…` | C2 |
| `SolicitudCredito.DerivarARevision`, `Identificador` | `C3_el_numero_de_caso…`, `Solo_A_REVISAR…` | C3 |
| `PrecalificarManejador` y validador | `C2_y_C4…`, `C3_A_REVISAR…`, `Al_volver_a_un_escenario…`, `Con_otra_version…`, `No_precalifica…`, `Si_un_servicio…`, `Ante_choques…`, `C3_y_C4_dos_peticiones_simultaneas…` | C2, C3, C4 |
| `PublicarReglaManejador` y validador | `Publica_versiones…`, `No_publica`, `El_validador_de_la_regla`, `Los_validadores_exigen…`, `Dos_publicaciones_simultaneas…` | C1 |
| `ObtenerReglaVigenteManejador` | `Consulta_la_regla_vigente_o_404` | C1 |
| Endpoints, permisos y errores | `El_recorrido_completo…`, `Un_cuerpo_no_valido…`, `Sin_regla_404…`, `Sin_token…`, `Ni_MS02_publica…`, `Los_endpoints_coinciden…` | — |
| `SolicitudesHttp`, `SimulacionesHttp`, `ProspectosHttp` | `ClientesHttpTests`; `MS06_`, `MS07_` y `MS04_cumple_el_pacto_con_MS09` | C1 |
| `ReglaRepositorio`, `EmisionRepositorio`, migración | `C1_las_reglas_van_y_vuelven…`, `Las_restricciones…`, `La_migracion…` | C1 |
| `PrecalificacionEmitida` | `MS09_publica_PrecalificacionEmitida_como_MS05_la_espera` (y `…MS06…`) | C4 |

`Program.cs` no tiene prueba automática.

## Pendiente para Arquitectura

- `umbralRevision` solo existe en el prototipo; no está en CLS-01. Los valores de la regla los fija el Comité: no hay datos semilla.
- La capacidad de pago (y la cuota, dentro de los factores) viaja en `PrecalificacionEmitida`.
- `SolicitudCredito.precalificar()` de CLS-01 aquí solo calcula: no pasa el lead a PRECALIFICADO (lo hace MS-05 al consumir el evento) ni guarda (MS-06). `derivarARevision()` lo decide MS-09 y publica `CasoRevisionAbierto`, que aún no tiene consumidor.
- La edad es la que devolvió el core (MS-04), no se calcula con una fecha de nacimiento.
- La condición de socio es la guardada en MS-04: MS-02 consulta antes al core (pasos 66 y 67).
- Los identificadores derivados dependen de que el outbox no se depure.
- La API y los eventos son contratos propuestos. El token de servicio hacia MS-04, MS-06 y MS-07 es de Seguridad (SCRUM-62): sin él esas llamadas responden 401 y MS-09 devuelve 503.
