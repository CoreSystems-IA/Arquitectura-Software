# MS-07 · Simulación financiera

> **Estado:** **construido** para el flujo 2 (SCRUM-39) según [PLA-04](../../../Documentacion/Complementarios/planes/prompt-backend-por-epicas.md). La orquestación que lo usa desde la conversación es de MS-02 (SCRUM-38).

Calcula la cuota, la tabla de amortización, el total a pagar y la comparación de escenarios con aritmética decimal exacta. Lee la tasa y la versión vigentes de MS-08 y devuelve la simulación a MS-02.

| Campo | Valor |
|---|---|
| Ficha completa | [SAD-03, sección 2](../../../Documentacion/Arquitectura/3-vista-de-desarrollo/microservicios-july.md#2-tabla-resumen-de-microservicios) |
| Tipo | Núcleo |
| Capacidad | 2.2 Simulación financiera |
| Datos propios | `simulacion` (copia la tasa y la versión de la línea) |
| Esquema de Oracle | `ms07` |
| Sistemas externos | — |
| Eventos que publica | `SimulacionCalculada` |
| Desplegable | imagen `ms07-simulacion`, host `July.Services.Simulacion.Api` ([SAD-07, sección 6](../../../Documentacion/Complementarios/planes/plan-organizacion-monorepositorio.md#6-un-desplegable-por-microservicio)) |
| Responsable | Backend ([SAD-06, sección 11](../../../Documentacion/Arquitectura/3-vista-de-desarrollo/vista-de-desarrollo-july.md#11-reparto-del-trabajo)) |

## Qué hay en esta carpeta

```text
Ms07.Simulacion/
├── July.Services.Simulacion/
│   ├── Simulacion/        Models, ValueObjects, Features/<Caso>/v1, Contracts, Data, Dtos/v1
│   └── Shared/            Clients (MS-08), Data (DbContext, migraciones), Extensions
├── July.Services.Simulacion.Api/   host: solo compone
└── Dockerfile             docker build -f src/Services/Ms07.Simulacion/Dockerfile .
```

Los espacios de nombres son `July.Services.Simulaciones.*`, sin el segmento `Simulacion`, para no chocar con la clase. Pruebas en `tests/Services/Ms07.Simulacion/`; contratos en `src/Contracts/openapi/ms07-simulacion/` y `src/Contracts/asyncapi/ms07-simulacion/`.

## API y eventos

| Operación | Quién | Respuesta y errores |
|---|---|---|
| `POST /v1/simulaciones` {`idSimulacion`, `idSolicitud`, `linea`, `monto`, `plazo`} | MS-02 | La simulación; publica `SimulacionCalculada`. 409 `MS07.FUERA_DE_RANGO` (con el motivo de MS-08), `MS07.LINEA_NO_VIGENTE`, `MS07.SIMULACION_EXISTENTE` |
| `GET /v1/simulaciones/{id}` | MS-02, MS-06, MS-09 | Lo guardado; 404 `MS07.SIMULACION_NO_ENCONTRADA` |
| `GET …/{id}/amortizacion` | MS-02 | Una fila por cuota (`numero`, `cuota`, `capital`, `interes`, `saldo`), recalculada |
| `GET /v1/simulaciones?solicitud={id}` | MS-02 | Todas las de la solicitud, por fecha |
| `POST …/{id}/alternativa` {`idSimulacion`, `capacidadPago`} | MS-02 | `simulacion`, o nula si ninguna cabe |

Si MS-08 no responde: 503 `MS07.CATALOGO_NO_DISPONIBLE`, sin guardar nada. 409 `MS07.SIMULACION_CAMBIO` si tres escrituras seguidas chocan.

## Cálculo

Sistema francés, todo en `decimal`, dos decimales con `AwayFromZero`. La última cuota paga todo el saldo. `intereses` es la suma de la tabla; `seguros` = monto × tasa mensual del seguro × plazo (forma sin decidir); `totalPagar` = monto + intereses + seguros + cargos. La alternativa usa la línea vigente: primero el primer plazo mayor con el mismo monto cuya cuota redondeada quepa; si no, el plazo máximo y el mayor múltiplo de 50 que quepa, sin pasar del monto original ni de los límites de la línea.

## Configuración

| Clave | Qué es |
|---|---|
| `ConnectionStrings:ms07`, `ConnectionStrings:rabbitmq` | Oracle y RabbitMQ |
| `JwtInterno:Autoridad`, `JwtInterno:Audiencia` | JWT interno |

MS-08 se resuelve por descubrimiento de servicios (`https+http://ms08-catalogo`). En `Development` el servicio aplica sus migraciones al arrancar.

## Función, prueba y criterio

C1: el cálculo usa aritmética decimal exacta. C2: la tasa y la versión vienen de MS-08 y se copian. C3: se pueden comparar al menos dos escenarios. C4: se publica `SimulacionCalculada`.

Clases de prueba: `SimulacionTests`, `ManejadoresTests`, `ClientesHttpTests` (unitarias), `SimulacionIntegracionTests` (integración), `SimulacionApiTests` (extremo a extremo), `DependenciasTests`; pactos en `tests/Contrato/`.

| Función | Prueba | Criterio |
|---|---|---|
| `Simulacion.Calcular` | `Pasos_38_y_44…`, `Sin_interes…`, `C1_la_tabla_suma…` | C1, C2 |
| `Simulacion.GenerarTablaAmortizacion` | `Paso_40_…`, `C1_la_tabla_suma…` | C1 |
| `Simulacion.SugerirAlternativa` | `Paso_72l_sugiere…`, `La_alternativa_no_pasa…`, `Si_ninguna_cabe…` | C1 |
| `CalcularSimulacionManejador` y validador | `C2_y_C4_…`, `C3_la_segunda…`, `Repetir…`, `El_mismo_identificador…`, `A6_…`, `Sin_linea_vigente…`, `Si_otra_peticion…`, `El_validador_del_calculo` | C2, C3, C4 |
| `SugerirAlternativaManejador` y validador | `Paso_72l_guarda…`, `La_alternativa_falla…`, `El_validador_de_la_alternativa` | C2, C4 |
| Consultas (una, tabla, lista) | `Las_consultas…`, `C3_la_segunda…` | C1, C3 |
| Endpoints, permisos y errores | `El_recorrido_completo…`, `Un_cuerpo_no_valido…`, `Listar_sin_solicitud…`, `…no_existe_es_404`, `Los_conflictos…`, `Sin_token…`, `MS06_y_MS09…`, `Los_endpoints_coinciden…` | C2, C3 |
| `CatalogoLineasHttp` | `ClientesHttpTests`; `MS08_cumple_el_pacto_con_MS07` | C2 |
| `SimulacionRepositorio` | `Todas_las_columnas…`, `Repetir_el_identificador…` | C2, C3 |
| `SimulacionDbContext` (migración, restricciones), `AddSimulacion` | `La_migracion…`, `Las_restricciones_de_DAT_02…` | C1 |
| `SimulacionCalculada` por outbox | `C4_dos_peticiones_simultaneas…` | C4 |
| Lectura que consume MS-06 | `MS07_cumple_el_pacto_con_MS06` | — |

`Program.cs` no tiene prueba automática.

## Pendiente para Arquitectura

- `LINEA_CODIGO` y `LINEA_VERSION` no están en DAT-02. `simulacion` no tiene claves foráneas a otros esquemas ni el `UNIQUE (id_simulacion, id_solicitud)` que usaba la de MS-06.
- `calcular(solicitud, monto, plazo)` de CLS-01 recibe aquí el id de la solicitud y la línea: MS-07 no llama a MS-06 (R-D1).
- `elegir()` lo implementa y guarda MS-06 (SAD-06).
- La forma del cálculo del seguro está sin decidir; se usa la del prototipo.
- `intereses` es la suma de la tabla, no cuota × plazo − monto como el prototipo (difieren en centavos).
- Dos primeras simulaciones simultáneas de una solicitud quedan las dos como SOLICITADA.
- La API y `SimulacionCalculada` son contratos propuestos.
- El token de servicio hacia MS-08 es de Seguridad (SCRUM-62): sin él esa llamada responde 401 y MS-07 devuelve 503.
