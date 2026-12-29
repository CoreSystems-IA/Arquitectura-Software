# MS-12 · Asignación y seguimiento

> **Estado:** **construido** asignar, aceptar y reasignar (SCRUM-45, parte 45a: flujo 3 de CU-08, pasos 13 a 24 y 18d a 22d) y las reactivaciones (45b, pasos 33e a 35e y A6), según [PLA-04](../../../Documentacion/Complementarios/planes/prompt-backend-por-epicas.md).

Se activa con `LeadSincronizado` (y con `SincronizacionFallida`, alternativo A3): elige el asesor según línea, agencia y carga, le avisa por MS-13 y publica `AsesorAsignado`. Vigila el plazo de atención.

| Campo | Valor |
|---|---|
| Ficha completa | [SAD-03, sección 2](../../../Documentacion/Arquitectura/3-vista-de-desarrollo/microservicios-july.md#2-tabla-resumen-de-microservicios) |
| Tipo | Núcleo |
| Capacidad | 3.2 Asignación y seguimiento |
| Datos propios | `colaborador`, `asesor_comercial`, `asesor_linea`, `regla_negocio` de tipo ENRUTAMIENTO, `asignacion` |
| Esquema de Oracle | `ms12` |
| Sistemas externos | — (avisos por MS-13) |
| Desplegable | imagen `ms12-asignacion`, host `July.Services.Asignacion.Api` ([SAD-07, sección 6](../../../Documentacion/Complementarios/planes/plan-organizacion-monorepositorio.md#6-un-desplegable-por-microservicio)) |
| Responsable | Backend ([SAD-06, sección 11](../../../Documentacion/Arquitectura/3-vista-de-desarrollo/vista-de-desarrollo-july.md#11-reparto-del-trabajo)) |

## Qué hay en esta carpeta

```text
Ms12.Asignacion/
├── July.Services.Asignacion/
│   ├── Colaborador/   Colaborador y AsesorComercial
│   ├── ReglaNegocio/  reglas de enrutamiento
│   ├── Asignacion/    la asignación de cada lead, sus casos y consumidores
│   └── Shared/        Data (DbContext, migraciones), Extensions
├── July.Services.Asignacion.Api/   host: solo compone
└── Dockerfile         docker build -f src/Services/Ms12.Asignacion/Dockerfile .
```

Pruebas en `tests/Services/Ms12.Asignacion/`; contratos en `src/Contracts/openapi/ms12-asignacion/` y `src/Contracts/asyncapi/ms12-asignacion/`.

## API y eventos

| Operación | Quién | Errores propios |
|---|---|---|
| `PUT /v1/colaboradores/{id}` | ADMINISTRADOR | 400 `MS12.VALIDACION`, 409 `MS12.CORREO_EN_USO`, `MS12.ROL_DE_ASESOR` |
| `GET /v1/colaboradores?rol=` | ADMINISTRADOR, JEFE_COMERCIAL | 400 |
| `PUT /v1/asesores/yo/disponibilidad` | ASESOR (por `sub`) | 404 `MS12.ASESOR_NO_REGISTRADO` |
| `POST /v1/reglas-enrutamiento` | JEFE_COMERCIAL | 409 `MS12.REGLA_EXISTENTE` |
| `GET /v1/reglas-enrutamiento/vigente` | JEFE_COMERCIAL, ADMINISTRADOR | 404 `MS12.SIN_REGLA` |
| `GET /v1/asignaciones?estado=` | ASESOR (las suyas), JEFE_COMERCIAL (todas) | 400 |
| `GET /v1/asignaciones?lead={id}&lead={id}` | ASESOR (las suyas), JEFE_COMERCIAL | Lectura por lote, hasta 100 (BFF del panel); 400 (E `La_lectura_por_lote_trae_solo_los_leads_pedidos_y_al_asesor_solo_los_suyos`) |
| `POST /v1/asignaciones/{idLead}/aceptacion` | el ASESOR asignado | 404, 409 `MS12.ASIGNACION_NO_ACEPTABLE` |
| `POST /v1/asignaciones/{idLead}/reasignacion` | JEFE_COMERCIAL, con `idAsesorActual` | 404, 409 `MS12.ASIGNACION_NO_REASIGNABLE`, `MS12.SIN_REGLA`, `MS12.SIN_CANDIDATO` |

- Consume `LeadSincronizado`, `SincronizacionFallida`, `CitaReservada`, `CitaReprogramada`, `CitaConfirmada`, `RecordatorioSinRespuesta`, `CitaAtendida`, `SolicitudResuelta` y `LeadCerrado`, en cualquier orden. `CitaAtendida` avisa al asesor (paso 39) y corta la reactivación pendiente; `SolicitudResuelta` le avisa el resultado (paso 49). Sin asesor no hay aviso.
- Publica `AsesorAsignado`, `AsignacionAceptada`, `PlazoAtencionVencido`, `ReactivacionSolicitada`, `ReactivacionesAgotadas` y el comando `EnviarAviso`, por outbox. Los avisos nombran el lead por su id.

## Cómo asigna

1. Espera la cita hasta `Asignacion:EsperaCita` (24 h desde la activación); sin ella asigna sin preferencia de agencia.
2. Candidatos: disponible, atiende la línea, carga (ASIGNADO + EN_GESTION) menor que `cargaMaxima` y distinto del anterior. Primero la agencia de la cita, luego menor carga y luego el id.
3. Sin regla o sin candidato queda SIN_ASESOR, avisa una vez al JEFE_COMERCIAL y reintenta cada minuto.
4. Vencido `plazoAtencion` sin aceptación: `PlazoAtencionVencido`, reasigna y avisa al jefe.

El estado vive en Oracle (`PROXIMO_INTENTO_EN`); Quartz solo dispara cada 5 s. La carga máxima se sostiene porque dar un lead sube la `VERSION` del asesor, leída antes de contar su carga: de dos asignaciones a la vez una relee. `ASIGNACION.VERSION` hace lo mismo entre aceptar, vencer y dos réplicas.

## Reactivaciones

El consumidor de `RecordatorioSinRespuesta` solo anota; `AsignacionJob` lee `maxReactivaciones` de la regla vigente de MS-11 (`GET /v1/reglas-prioridad/vigente`) y suma un intento (`ReactivacionSolicitada`) o, sin intentos, publica `ReactivacionesAgotadas` y avisa al asesor. Si MS-11 no responde, reintenta en 1 minuto. Un evento repetido o viejo no suma; confirmar, reprogramar o cerrar corta lo pendiente.

## Configuración

| Clave | Qué es |
|---|---|
| `ConnectionStrings:ms12`, `ConnectionStrings:rabbitmq` | Oracle y RabbitMQ |
| `JwtInterno:Autoridad`, `JwtInterno:Audiencia` | JWT interno |
| `Cifrado:Llaves:n`, `Cifrado:LlaveIndice` | cifrado del correo |
| `Asignacion:EsperaCita` | 24 h por defecto |
| `services:ms11-entrega` | dirección de MS-11, por descubrimiento de servicios |

## Función, prueba y criterio

C1: se activa con `LeadSincronizado` y publica `AsesorAsignado`. C2: el aviso al asesor lo envía MS-13. C3: plazos con temporizadores.

Clases de prueba: `AsignacionTests`, `ManejadoresTests`, `ReactivacionTests` (unitarias), `AsignacionIntegracionTests`, `AsignacionApiTests`, `DependenciasTests`, y `ContratosAsignacionTests` en `tests/Contrato`.

| Función | Prueba | C |
|---|---|---|
| `Asignacion.Activar`, `RegistrarCita`, `Cerrar` y consumidores | `Espera_la_cita…`, `Una_cita_vieja…`, `Un_LeadSincronizado_posterior…`, `Cualquier_evento_crea_la_fila…`, `A3_…`, `Por_el_broker…` | C1, C3 |
| `Elegir`, `Asignar`, `QuedarSinAsesor`, `ProcesarAsignacionManejador` | `Elige_con_cupo…`, `Pasos_15_a_17…`, `Sin_regla_o_sin_candidato…`, `Quince_leads_a_la_vez…`, `Dos_replicas…` | C1, C2 |
| Vencimiento y `Aceptar` | `Se_acepta_solo_antes_de_vencer`, `A4_al_vencer…`, `Pasos_18_y_19…`, `Vencido_el_plazo…`, `Aceptar_justo_cuando_vence…` | C3 |
| Reasignación y lecturas | `El_jefe_reasigna…`, `Reasignar_rechaza…`, `El_asesor_ve_sus_leads…`, `Los_pendientes…`, `El_recorrido_por_la_API…` | |
| Perfiles, disponibilidad y regla | `El_perfil_…`, `La_disponibilidad…`, `La_lista_de_colaboradores…`, `La_regla_de_enrutamiento…`, `Publicar_la_regla…` | |
| Reactivaciones | `ReactivacionTests`, `Dos_replicas_cuentan_un_recordatorio…`, `MS11_cumple_el_pacto_con_MS12` | |
| Avisos de atención y resolución | `Pasos_39_y_49…`, `Sin_asesor_no_se_avisa`, `La_atencion_y_la_resolucion_llegan…`, `ContratosCierreTests` | SCRUM-46 |
| Permisos y contrato | `Sin_token_es_401…`, `Los_endpoints_coinciden_con_el_contrato` | |

`Program.cs` y `AsignacionJob` fuera de la composición del trabajo no tienen prueba propia.

## Pendiente para Arquitectura

- `ASIGNACION` (incluidas sus columnas de reactivación) y `COLABORADOR.CORREO_INDICE` no están en DAT-02; el correo va cifrado (en DAT-02 es texto). `AGENCIA_CODIGO` no tiene catálogo ni `LINEA_CODIGO` se valida contra MS-08.
- `Lead.asignar()` de CLS-01 está repartido: MS-12 elige y MS-05 guarda.
- El cuerpo `idAsesorActual` de la reasignación es una decisión para que repetir no vuelva a mover el lead.
- Un lead SIN_ASESOR tras un vencimiento excluye a quien lo dejó vencer: con un solo asesor espera a otro.
- Tras agotar los intentos MS-10 sigue publicando `RecordatorioSinRespuesta` hasta que pase la cita; aquí se ignora. Los intentos son por lead, no por cita.
- El token de servicio hacia MS-11 es de Seguridad (SCRUM-62): sin él la reactivación queda pendiente.
- Marcar no disponible no reasigna lo que ya tiene.
- Todo colaborador lo registra el ADMINISTRADOR con el `sub` de su token; no hay sincronización con el Identity Server.
- El correo no se devuelve por la API.
