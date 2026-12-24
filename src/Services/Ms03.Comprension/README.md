# MS-03 · Comprensión del lenguaje

> **Estado:** **construido** para el flujo 1 (SCRUM-34) según [PLA-04](../../../Documentacion/Complementarios/planes/prompt-backend-por-epicas.md), **con un modelo simulado**: el proveedor real de LLM no está conectado y MS-08 aún no existe.

Servicio sin estado: recibe un texto de MS-02 y devuelve la intención y los valores extraídos (monto, plazo, destino), validados contra las palabras clave de MS-08. Es el único que habla con el proveedor de LLM; no calcula ni decide.

| Campo | Valor |
|---|---|
| Ficha completa | [SAD-03, sección 2](../../../Documentacion/Arquitectura/3-vista-de-desarrollo/microservicios-july.md#2-tabla-resumen-de-microservicios) |
| Tipo | Soporte |
| Capacidad | 1.2 Primer contacto |
| Datos propios | Ninguno (sin estado). Lee palabras clave de MS-08 y preguntas frecuentes de MS-02 |
| Esquema de Oracle | — (sin estado) |
| Sistemas externos | Proveedor de LLM |
| Eventos que publica | `IntencionDetectada` |
| Desplegable | imagen `ms03-comprension`, host `July.Services.Comprension.Api` ([SAD-07, sección 6](../../../Documentacion/Complementarios/planes/plan-organizacion-monorepositorio.md#6-un-desplegable-por-microservicio)) |
| Responsable | Backend ([SAD-06, sección 11](../../../Documentacion/Arquitectura/3-vista-de-desarrollo/vista-de-desarrollo-july.md#11-reparto-del-trabajo)) |

## Qué hay en esta carpeta

```text
Ms03.Comprension/
├── July.Services.Comprension/
│   ├── Features/DetectarIntencion/v1/   caso de uso, endpoint, puerto del catálogo y comprobación del texto
│   └── Shared/                          Clients (MS-08 y modelo simulado), Extensions
├── July.Services.Comprension.Api/       host: solo compone
└── Dockerfile                           docker build -f src/Services/Ms03.Comprension/Dockerfile .
```

Pruebas en `tests/Services/Ms03.Comprension/`; contratos en `src/Contracts/openapi/ms03-comprension/`, `src/Contracts/asyncapi/ms03-comprension/` y, para lo que consume de MS-08, `src/Contracts/openapi/ms08-catalogo/`.

## API y eventos

| Operación | Quién | Cuerpo | Respuesta y errores |
|---|---|---|---|
| `POST /v1/intenciones` | JWT interno con `azp` = `ms02-conversacion` | `idConversacion`, `texto` (1 a 4096) | `intencion`, `lineaCodigo`, `monto`, `plazo` (meses), `destino`; 400 `MS03.VALIDACION` |

- `intencion`: `CREDITO`, `PREGUNTA_FRECUENTE`, `HABLAR_CON_ASESOR`, `RETIRAR_CONSENTIMIENTO` o `DESCONOCIDA`.
- El modelo propone y el código comprueba: la línea debe ser vigente y el texto debe nombrarla (código, nombre o palabra clave); monto y plazo deben estar en el texto. No se comparan con los límites de la línea.
- `CREDITO` sin línea reconocida es `DESCONOCIDA` (A7) y conserva los valores.
- Si fallan MS-08 o el modelo, la respuesta es 200 `DESCONOCIDA`; se registra solo el tipo de error.
- Publica `IntencionDetectada` (`ms03.intencion-detectada`) sin texto, monto ni destino. Sin outbox: si el broker no confirma, se pierde el evento y queda un aviso.

## Datos personales

Antes de llamar al modelo, correos, teléfonos ecuatorianos y cédulas o RUC se sustituyen por `[CORREO]`, `[TELEFONO]` y `[CEDULA]`. **No se detectan** nombres, direcciones, datos escritos con palabras ni cédulas con espacios. Ni el texto ni la respuesta del modelo se registran.

## Lo que no está hecho

- **Proveedor de LLM:** solo está `ClienteLlmSimulado` (reglas fijas, sin red), en todos los entornos. Falta el adaptador hacia el AI Gateway de WSO2.
- **Inyección de instrucciones** (SCRUM-61, Seguridad): solo hay validación de la salida; el punto está marcado en el manejador.
- **Token de servicio hacia MS-08** (SCRUM-62, Seguridad): la llamada sale sin autenticación.
- Cifras en palabras («cinco mil», «un año»), miles con espacio («15 000») y «2 años y 6 meses» no se reconocen.

## Configuración

| Clave | Qué es |
|---|---|
| `ConnectionStrings:rabbitmq` | RabbitMQ |
| `JwtInterno:Autoridad`, `JwtInterno:Audiencia` | JWT interno |
| `services:ms08-catalogo:https:0` (o `http:0`) | Dirección de MS-08 (descubrimiento de servicios) |
| `Comprension:LimiteLlm`, `Comprension:LimiteCatalogo` | Tiempo máximo de cada llamada (10 s y 5 s) |
| `RabbitMq:LimitePublicacion` | Tiempo máximo de la publicación (5 s) |

## Función, prueba y criterio

CA1: sin estado y único que habla con el LLM. CA2: devuelve la intención y los valores (monto, plazo, destino). CA3: validados contra las palabras clave de MS-08. CA4: no calcula ni decide. CA5: publica `IntencionDetectada`.

Clases de prueba: `ManejadorTests`, `TextoProspectoTests`, `ClientesTests` (unitarias), `ComprensionIntegracionTests` (integración), `ComprensionApiTests` (extremo a extremo), `DependenciasTests` (dependencias) y, del publicador, `PublicadorDirectoTests` en `tests/BuildingBlocks`.

| Función | Prueba | CA |
|---|---|---|
| `DetectarIntencionManejador`, pasos 25 a 27 | `Pasos_25_a_27_…`, `Las_demas_intenciones…`, `La_linea_sale_con_el_codigo…` | CA2, CA5 |
| Validación de línea y A7 | `A7_un_credito_sin_linea_valida…` | CA3, CA4 |
| Validación de monto, plazo y destino | `Los_valores_no_validos…`, `Un_destino_vacio…`, `El_destino_admite_200…`, `Un_numero_anonimizado…` | CA3, CA4 |
| Datos personales y mensaje separado | `Al_modelo_no_llegan_datos_personales…` | CA1 |
| Fallos, límites y cancelación | `Una_respuesta_no_valida…`, `Si_el_modelo_falla…`, `…agotan_el_tiempo…`, `Si_el_catalogo_falla…`, `La_cancelacion_del_cliente…`, `Si_publicar_falla…` | CA1, CA5 |
| `DetectarIntencionValidador` | `El_validador_exige…` | CA2 |
| `TextoProspecto.Anonimizar` | `Anonimizar_sustituye…`, `Anonimizar_no_toca_los_montos` | CA1 |
| `TextoProspecto.ContieneMonto`, `ContienePlazo` | `ContieneMonto_…`, `ContienePlazo_cuenta_en_meses` | CA3 |
| `TextoProspecto.Normalizar`, `Menciona` | `Menciona_…` | CA3 |
| `CatalogoLineasHttp.VigentesAsync` | `El_catalogo_lee…`, `Un_fallo_de_MS_08…`, `Lee_el_catalogo_por_descubrimiento…` | CA3 |
| `ClienteLlmSimulado` | `El_modelo_simulado_…` | CA1 |
| Endpoint `POST /v1/intenciones` | `Detectar_devuelve…`, `Un_fallo_del_modelo…`, `Una_peticion_no_valida…`, `Un_texto_de_mas…`, `Sin_token_es_401…`, `Los_endpoints_coinciden…` | CA2 |
| `IntencionDetectada` en el broker | `Lee_el_catalogo_…_y_publica…`, `El_contrato_del_evento…` | CA5 |
| `PublicadorDirecto.PublishAsync`, `AddJulyMensajeriaSinEstado` | `PublicadorDirectoTests` | CA5 |
| Sin estado y sin otros servicios | `No_tiene_estado`, `No_depende_de_otros_servicios`, `Features_no_depende…` | CA1, CA4 |
| `AddComprension` | `ComprensionIntegracionTests` compone el servicio con ella | — |

`Program.cs` no tiene prueba automática.

## Pendiente para Arquitectura

- `Intencion` no está en CLS-01; `IntencionDetectada` y los dos contratos HTTP son propuestos.
- Las preguntas frecuentes de MS-02 no se leen: MS-03 solo clasifica el mensaje como pregunta frecuente.
