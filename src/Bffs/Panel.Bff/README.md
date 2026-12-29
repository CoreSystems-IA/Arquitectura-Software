# Panel.Bff · BFF del panel

> **Estado:** construido (SCRUM-93, etapa 3). Contrato propuesto: [`openapi/bff-panel`](../../Contracts/openapi/bff-panel/openapi.yaml).

`July.Panel.Bff` (ASP.NET Core y SignalR): une las bandejas de varios servicios, enmascara los datos según el rol y mantiene el canal en tiempo real. Es lo único que el panel consume. Sin base de datos ni Redis. Desplegable: imagen `bff-panel`. Responsable: Backend.

## Endpoints

- **Lecturas** `GET /v1/panel/…`: `leads`, `leads/{id}`, `conversaciones[/{id}]`, `citas`, `agencias`, `solicitudes[/{id}]`, `avisos`, `parametros/{clave}`, `configuracion/{tipo}`, `equipo`, `entregas`, `bitacora`, `bitacora/verificacion`, `recorrido/{lead}`, `embudo`. Cada una, solo para los roles de su servicio.
- **Escrituras:** la lista cerrada de `Features/Escrituras` (método, ruta, servicio, roles). Reenvía cuerpo, estado y error; no reintenta. Lo que no está en la lista no sale.
- **Tiempo real:** `/v1/panel/tiempo-real` (SignalR, solo WebSocket). Invoca `cambio` con `{tipo, idLead?, id?}`; `tipo` es la clave del evento sin el prefijo (`cita-reservada`). El asesor solo recibe lo de sus leads. Cada conexión recibe cada cambio una vez, aunque le toque por varios grupos.

Si falla el principal de una lectura: su 4xx se conserva y lo demás es 503 `BFF.NO_DISPONIBLE`. Si falla un secundario, la respuesta llega con esa parte en `null` y su nombre en `faltan` (un 404 es «no hay», no falta).

**Enmascarado** (por nombre de campo, a cualquier profundidad): solo el asesor asignado ve completos el lead y su ficha. A los demás: cédula y teléfono `******1234`, correo `a***@dominio`, nombres con iniciales del apellido; en los textos libres se tapan números largos y correos. El historial de conversación llega enmascarado a todos, también al asesor asignado. `motivoCierre` solo llega al asesor asignado y al jefe comercial.

## Configuración

| Clave | Para qué |
|---|---|
| `JwtInterno:*` | Audiencia `bff-panel` |
| `services:{servicio}:{http\|https}:0` | Direcciones (descubrimiento de Aspire) |
| `ConnectionStrings:rabbitmq`, `RabbitMq:Servicio` | Eventos para el tiempo real; con el broker caído el panel sigue respondiendo |

## Función, prueba y criterio

U = `July.Panel.Bff.UnitTests`, E = `July.Panel.Bff.EndToEndTests` (servicios simulados por HTTP y cliente SignalR real), C = `July.Contrato.Tests`.

| Función | Prueba | Criterio |
|---|---|---|
| Unir leads, asignación, ficha, citas, solicitud y conversación | E `El_asesor_asignado_ve_completa…`, `La_lista_de_leads_pide_las_asignaciones_en_una_sola_lectura`, `Al_jefe_no_se_le_pide…` | C1 |
| Principal caído o secundario caído | E `Si_falla_el_principal…`, `Sin_un_secundario…`, `Sin_las_asignaciones…` | C1 |
| Enmascarar según el rol | U `EnmascaradoTests`; E `Ningun_rol_salvo_el_asesor_asignado…` | C2 |
| Tiempo real | E `TiempoRealTests`; C `ContratosPanelEventosTests` | C3 |
| Configuración publicada | E `Las_tres_plantillas…` | C4 |
| Permisos de los 8 roles, 401 y 403 | E `Cada_lectura…`, `Cada_escritura…` | C5 |
| Escrituras cerradas, sin reintento | E `Una_escritura_reenvia…`, `Nada_fuera_de_la_lista…` | C5 |
| Contrato y destinos | E `Los_endpoints_coinciden_con_el_contrato`; C `ContratosPanelTests` | C5 |

## Pendiente (para Arquitectura)

- El BFF reenvía el JWT del colaborador y cada servicio valida su propia audiencia: WSO2 tiene que emitirlo con todas. Las políticas `azp` no aplican a un token de usuario.
- El BFF recuerda en memoria qué asesor tiene cada lead a partir de los eventos: tras reiniciar, un asesor no recibe cambios de sus leads hasta que un evento lo vuelva a nombrar (`shortcut:` en `Reparto`).
- El enmascarado de texto libre no reconoce nombres propios (p. ej. en `necesidad`).
- Ingresos y edad no son identificadores: el jefe los ve como los da el servicio.
- Las rutas de `/v1/panel` son propuesta; no están en CLS-01.
