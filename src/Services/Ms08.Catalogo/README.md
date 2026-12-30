# MS-08 · Catálogo de productos

> **Estado:** **construido** para el flujo 2 (SCRUM-40) según [PLA-04](../../../Documentacion/Complementarios/planes/prompt-backend-por-epicas.md). La orquestación que lo usa desde la conversación es de MS-02 (SCRUM-38).

Publica las líneas de crédito versionadas (tasas, plazos, montos, palabras clave y requisitos) con una sola versión vigente. Lo leen, entre otros, MS-03 (palabras clave), MS-06 (rangos) y MS-07 (tasa); avisa los cambios con `CatalogoPublicado`.

| Campo | Valor |
|---|---|
| Ficha completa | [SAD-03, sección 2](../../../Documentacion/Arquitectura/3-vista-de-desarrollo/microservicios-july.md#2-tabla-resumen-de-microservicios) |
| Tipo | Soporte |
| Capacidad | 2.2 Simulación financiera · 2.3 Precalificación |
| Datos propios | `linea_credito`, `linea_credito_version`, `linea_plazo`, `linea_palabra_clave`, `linea_requisito`, `linea_tasa` (no está en DAT-02) |
| Esquema de Oracle | `ms08` |
| Sistemas externos | — |
| Eventos que publica | `CatalogoPublicado` |
| Desplegable | imagen `ms08-catalogo`, host `July.Services.Catalogo.Api` ([SAD-07, sección 6](../../../Documentacion/Complementarios/planes/plan-organizacion-monorepositorio.md#6-un-desplegable-por-microservicio)) |
| Responsable | Backend ([SAD-06, sección 11](../../../Documentacion/Arquitectura/3-vista-de-desarrollo/vista-de-desarrollo-july.md#11-reparto-del-trabajo)) |

## Qué hay en esta carpeta

```text
Ms08.Catalogo/
├── July.Services.Catalogo/
│   ├── LineaCredito/  Models, Features/<Caso>/v1, Contracts, Data, Dtos/v1
│   └── Shared/        Data (DbContext, migraciones), Extensions
├── July.Services.Catalogo.Api/   host: solo compone
└── Dockerfile         docker build -f src/Services/Ms08.Catalogo/Dockerfile .
```

Los espacios de nombres omiten el segmento `LineaCredito` para no chocar con la clase. Pruebas en `tests/Services/Ms08.Catalogo/`; contratos en `src/Contracts/openapi/ms08-catalogo/` y `src/Contracts/asyncapi/ms08-catalogo/`.

## API y eventos

| Operación | Quién | Respuesta y errores |
|---|---|---|
| `GET /v1/lineas-credito` | Lectores | Las vigentes, ordenadas por código |
| `GET /v1/lineas-credito/{codigo}` | Lectores | La vigente; 404 `MS08.LINEA_NO_VIGENTE` |
| `GET …/{codigo}/condiciones?monto=&plazo=` | Lectores | `motivo` (nulo si vale) y `linea`; `plazo` es opcional |
| `GET …/{codigo}/requisitos?condicion=` | Lectores | `SOCIO`, `NO_SOCIO` o `POR_VERIFICAR`; los dos últimos suman la afiliación |
| `POST /v1/lineas-credito` | Rol `PRODUCTOS_CREDITO` | La versión publicada; 400 `MS08.VALIDACION`, 403 `MS08.SIN_COLABORADOR`, 409 `MS08.SIN_TASA`, `MS08.LINEA_EXISTENTE`, `MS08.CODIGO_AMBIGUO`, `MS08.LINEA_CAMBIO` |

Lectores: JWT interno con `azp` = `ms02-conversacion`, `ms03-comprension`, `ms05-leads`, `ms06-solicitud` o `ms07-simulacion`, o el rol `PRODUCTOS_CREDITO` del panel.

- El cuerpo del `POST` lleva `idLineaVersion` (lo elige quien llama), `codigo`, `nombre`, `montoMinimo`, `montoMaximo`, `plazos`, `palabrasClave`, `requisitos`, `requisitosAfiliacion`, `seguroTasaMensual` y `cargosFijos`. **No admite `tasa`** (400).
- La tasa sale del parámetro aprobado `tasa<Línea>` de MS-02 (`tasaMicroAgro` es la de `MICRO_AGRO`: la clave no admite `_`). Puede llegar antes que la línea.
- Consume `ValorPublicado`: el porcentaje pasa a fracción («15.60» → 0.1560). Si la línea está vigente y la tasa cambia, publica una versión nueva a nombre de quien aprobó. Un evento anterior al guardado no retrocede la tasa; un valor no numérico va a `july.fallidos`.
- Publica `CatalogoPublicado` por outbox.

## Configuración

| Clave | Qué es |
|---|---|
| `ConnectionStrings:ms08`, `ConnectionStrings:rabbitmq` | Oracle y RabbitMQ |
| `JwtInterno:Autoridad`, `JwtInterno:Audiencia` | JWT interno |

En `Development` el servicio aplica sus migraciones al arrancar.

## Función, prueba y criterio

C1: una sola versión vigente por línea. C2: la tasa no se edita en el catálogo; llega de la base de conocimiento y genera una versión nueva. C3: cada línea publica sus palabras clave. C4: los requisitos se consultan desde la conversación. C5: un cambio publica `CatalogoPublicado`.

Clases de prueba: `LineaCreditoTests`, `ManejadoresTests` (unitarias), `CatalogoIntegracionTests` (integración), `CatalogoApiTests` (extremo a extremo), `DependenciasTests`; pactos en `tests/Contrato/`.

| Función | Prueba | Criterio |
|---|---|---|
| `LineaCredito.Publicar`, `ConTasa`, `Retirar`, `Coincide` | `Publicar_deja…`, `ConTasa_copia…`, `Coincide_solo…` | C1, C2, C3 |
| `LineaCredito.ValidarCondiciones` | `ValidarCondiciones_vale…`, `Paso_40f_…`, `El_motivo_con_un_solo_plazo…` | C4 |
| `LineaCredito.RequisitosPara` | `Paso_74_…` | C4 |
| `LineaTasa.Normalizar`, `Parametro`, `Registrar`, `Actualizar`, `Usar` | `La_clave_de_la_tasa…`, `La_tasa_no_retrocede…` | C2 |
| Consultas (vigentes, línea, condiciones, requisitos) | `Las_consultas_devuelven…`, `A8_…`, `Publicar_y_consultar…`, `Las_condiciones_y_los_requisitos…`, `Una_consulta_no_valida…` | C1, C3, C4 |
| `PublicarLineaManejador` | `Publicar_copia_la_tasa…`, `Repetir_el_identificador…`, `Sin_tasa…`, `Dos_codigos…`, `Sin_colaborador…`, `Si_otra_escritura…` | C1, C2, C5 |
| `PublicarLineaValidador` | `El_validador_de_publicacion`, `La_tasa_no_se_edita…`, `Un_cuerpo_no_valido…` | C2 |
| `AplicarTasaManejador` | `Una_tasa_publicada…`, `La_misma_tasa…`, `Un_evento_anterior…`, `…guion_bajo…`, `Otra_clave…`, `Un_valor_que_no_es_tasa…` | C2, C5 |
| `ValorPublicadoConsumidor` | `ValorPublicado_entregado_dos_veces…`, `Una_tasa_no_numerica…` | C2, C5 |
| Endpoints y permisos | `Leen_los_servicios…`, `Sin_token…`, `Los_endpoints_coinciden…`, `ServiciosORol…` | — |
| `LineaRepositorio` (todos sus métodos) | `Todas_las_columnas…`, `Solo_una_version…`, `Una_clave_repetida…` | C1 |
| `CatalogoDbContext` (migración, restricciones) | `La_migracion…`, `Las_restricciones_de_DAT_02…`, `Solo_una_version…` | C1 |
| Carrera entre publicar y cambiar la tasa | `Un_cambio_de_tasa_durante…`, `Una_publicacion_durante…`, `Dos_publicaciones_simultaneas…` | C1, C2 |
| `GET /v1/lineas-credito` para MS-02 y MS-03; `ValorPublicado` | `MS08_cumple_el_pacto_con_MS02`, `…_MS03`, `MS02_publica_ValorPublicado…` | C2, C3 |
| `RepositorioConCache` | `La_consulta_sale_de_la_cache…`, `Sin_Redis…` | — |
| `AddCatalogo` | todo `CatalogoIntegracionTests` compone el servicio con ella | — |

`Program.cs` no tiene prueba automática.

## Caché

Las cuatro consultas leen las líneas vigentes de Redis (`ms08:vigentes:<generación>`, 5 minutos). Cada publicación o cambio de tasa confirmado avanza la generación. Si Redis no responde, se lee de Oracle; `/health` no lo comprueba. MS-08 necesita `ConnectionStrings:redis`.

## Concurrencia

Publicar una versión y cambiar la tasa escriben la fila de `LINEA_TASA`, cuya columna `REVISION` es token de concurrencia: quien llega segundo falla y relee (el `POST` hasta 3 veces; el consumidor con sus reintentos). La «una sola vigente» la garantiza además el índice `UX_LINEA_VIGENTE`.

## Pendiente para Arquitectura

- `LINEA_TASA` no está en DAT-02. Las versiones no tienen `FK` a `colaborador` (otro esquema) y su inmutabilidad la da el modelo, sin el trigger de DAT-02.
- `LineaCredito.buscar()` de CLS-01 no se construye: la coincidencia por palabras clave ya la hace MS-03.
- No hay operación para retirar una línea sin sustituirla.
- Dos líneas cuyos códigos solo cambian en los guiones bajos no pueden convivir.
- `GET /{codigo}/condiciones`, `…/requisitos`, el cuerpo del `POST` y `CatalogoPublicado` son contratos propuestos.
- El token de servicio de quienes leen es de Seguridad (SCRUM-62).
