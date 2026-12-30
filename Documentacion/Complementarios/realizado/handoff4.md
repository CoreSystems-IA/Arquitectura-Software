# Handoff · Backend del flujo 3 (épica SCRUM-10)

**ID:** REA-07 · **Versión:** 1.1 · **Fecha:** 2026-12-29 · **Estado:** Borrador  
**Deriva de:** [PLA-04 · Prompt para desarrollar el backend por épicas](../planes/prompt-backend-por-epicas.md)

Resumen para retomar el trabajo del 2026-12-29.

## 1. Objetivo

Construir y probar el backend de la tercera y última épica de PLA-04, SCRUM-10 (flujo 3 de CU-08, del lead precalificado al desembolso o la pérdida): MS-11 a MS-14, el cierre del lead y el BFF del panel. Antes se ejecutó `handoff-review`: REA-06 no dejaba errores del backend pendientes.

Decisiones del usuario:

- Siguen vigentes las de [REA-06](handoff3.md): solo backend, nada en `main`, sin push, pull request, fusión ni cambios en Jira; los dos archivos sin versionar de `Documentacion/Complementarios/negocio/` no se agregan nunca y el `git stash` no se toca.
- `StackExchange.Redis` sigue autorizado **solo para MS-01**.
- Después del cierre (v1.1): implementar las dos decisiones que quedaban abiertas, el desembolso solo con la solicitud aprobada y el retiro del consentimiento que se reintenta solo.

## 2. Dónde me quedé

**La épica está terminada.** Las seis historias están construidas y probadas, y el flujo 3 pasa de punta a punta con MS-01 a MS-14 y el BFF reales.

| Historia | Servicio | Estado | Commit |
|---|---|---|---|
| SCRUM-48 | MS-14 Auditoría | Terminada | `9b7474c` |
| SCRUM-43 | MS-11, ficha y prioridad | Terminada | `7dc43b5` |
| SCRUM-44 | MS-11, CRM y reintentos | Terminada | `aa8ea2f` |
| SCRUM-47 | MS-13 Notificaciones | Terminada | `91fa74e` |
| SCRUM-45 | MS-12 Asignación | Terminada | `fecc60a` |
| SCRUM-38 | MS-02, corrección de un error (ver sección 5) | Corregida | `f7e88a9` |
| SCRUM-46 | MS-10, 06, 05, 11, 12 y 02: cita, resolución y cierre | Terminada | `2b58850` |
| SCRUM-93 | BFF del panel | Terminada | `03fc4a3` |
| Cierre | Flujo 3 completo en `tests/E2E` | Terminado | `5230ff1` |
| SCRUM-46 (v1.1) | MS-05: DESEMBOLSADO exige la solicitud aprobada | Terminada | `ad9b29f` |
| SCRUM-33 (v1.1) | MS-02: el retiro del consentimiento no se pierde si MS-04 falla | Terminada | `1d0238b` |

**Git.** Rama `SCRUM-10-backend-flujo-3`, creada desde `SCRUM-9-backend-flujo-2` (`e27a599`), que no está fusionada en `origin/main`. Está en GitHub hasta `583ad07` (REA-07 v1.0), igual que `SCRUM-9-backend-flujo-2` hasta `e27a599`. Los commits de la v1.1 son **solo locales**; los sube el usuario:

```bash
git push
```

Sin confirmar solo quedan los dos archivos de `Complementarios/negocio/`.

**Comprobaciones de la v1.1:**

| Comprobación | Resultado |
|---|---|
| `dotnet csharpier check .` | 774 archivos, correcto |
| `dotnet build July.slnx -p:TreatWarningsAsErrors=true` | 0 avisos, 0 errores |
| `dotnet test --solution July.slnx` | 2082 pruebas: 2068 correctas y 14 fallidas en la última corrida completa, todas de integración de MS-08 porque agotó la espera del candado de Oracle con otra corrida en paralelo; repetidas solas, 14 de 14 dos veces. `tests/E2E` completa en verde |
| `verificar-trazabilidad.py` | V1 a V10, V14 y V15 en OK |

**Comprobaciones del cierre (v1.0):**

| Comprobación | Resultado |
|---|---|
| `dotnet csharpier check .` | 767 archivos, correcto |
| `dotnet build July.slnx -p:TreatWarningsAsErrors=true` | 0 avisos, 0 errores |
| `dotnet test --solution July.slnx` | **2057 pruebas: 2057 correctas, 0 fallidas, 0 omitidas** |
| De ellas, `tests/Contrato` y `tests/E2E` | 122 y 23 |
| `tests/E2E` repetida | 23 de 23 en dos corridas seguidas, además de la completa |
| `verificar-trazabilidad.py` | V1 a V10, V14 y V15 en OK |
| `docker build` de MS-11, 12, 13, 14 y el BFF | Correcto en los cinco |

La corrida completa se hizo sobre el contenido del commit de cierre, salvo tres líneas de `README.md` corregidas después. `make check` no se corrió como tal: se corrieron sus pasos dentro de Docker, porque no hay SDK de .NET en el equipo. Las imágenes de MS-01 a MS-10 no se reconstruyeron en esta épica.

## 3. Archivos modificados

| Área | Archivos (con su ID) |
|---|---|
| Servicios nuevos | [`src/Services/`](../../../src/Services/README.md): `Ms11.Entrega`, `Ms12.Asignacion`, `Ms13.Notificaciones` y `Ms14.Auditoria` (proyecto, `.Api`, `Dockerfile` y `README.md` con su tabla función → prueba → criterio) |
| BFF | [`src/Bffs/Panel.Bff/`](../../../src/Bffs/Panel.Bff/README.md) |
| Servicios ampliados | `Ms02.Conversacion`, `Ms05.Leads`, `Ms06.Solicitud`, `Ms10.Agenda` y `Shared/July.Services.Shared` |
| Base común | [`src/BuildingBlocks/`](../../../src/BuildingBlocks/README.md) (`IdempotentConsumer` avisa al agotar los intentos; `ConsumidorEfimero`) y `src/Aspire/` |
| Contratos propuestos | [`src/Contracts/`](../../../src/Contracts/README.md): `openapi` y `asyncapi` de MS-11 a MS-14, `openapi/bff-panel` y cambios en MS-02, 05, 06 y 10 |
| Pruebas | `tests/Services/Ms11.Entrega` a `Ms14.Auditoria`, `tests/Bffs/Panel.Bff`, ampliadas las de los servicios tocados, [`tests/Contrato/`](../../../tests/Contrato/README.md) y [`tests/E2E/`](../../../tests/E2E/README.md) (`FlujoTresTests`, `Oportunidades`) |
| Solución | `July.slnx`, `Directory.Packages.props` (`Microsoft.AspNetCore.SignalR.Client` 10.0.15, solo para pruebas) |
| Documentación | REA-07 (este documento), con su registro en [`README.md`](../../README.md) |

## 4. Qué cambió

**Servicios**

- **MS-14 Auditoría.** Bitácora de solo inserción con huellas encadenadas, recorrido de un lead y embudo por etapa.
- **MS-11 Entrega.** Ficha del lead con sus datos cifrados, prioridad según la regla del Jefe comercial y sincronización con el CRM: reintentos, aviso al jefe al agotarse y reintento a mano.
- **MS-13 Notificaciones.** Entrega los avisos internos por rol, colaborador o agencia, con registro de envíos y fallas.
- **MS-12 Asignación.** Elige asesor por agencia, línea y carga; reasigna si vence el plazo; envía reactivaciones y avisa al agotarlas.
- **SCRUM-46.** El prospecto confirma o cambia su cita desde el chat, la agencia registra la atención, el asesor registra documentos y envía a resolución, el Comité resuelve y el asesor cierra el lead. El motivo de pérdida no sale en eventos ni avisos.
- **BFF del panel.** Lecturas unidas y una lista cerrada de 24 acciones, siempre con el token del colaborador; el servicio dueño vuelve a autorizar. Solo el asesor asignado ve los datos personales completos. Los cambios llegan por SignalR (`/v1/panel/tiempo-real`) solo con tipo e identificadores.
- **MS-02.** Si otro servicio falla y se agotan los intentos, July pide al prospecto que repita el mensaje.

**Decisiones donde los documentos no alcanzan (para Arquitectura)**

- Los contratos nuevos son propuestas (SCRUM-28). Las rutas de `/v1/panel` no están en CLS-01.
- **Cierre.** Desde la v1.1, DESEMBOLSADO exige la solicitud APROBADA (409 `MS05.SOLICITUD_NO_APROBADA`) por decisión del usuario; CU-08 no lo pide y **falta que lo confirmen Arquitectura y el Comité de crédito**. La aprobación llega a MS-05 por evento: un cierre inmediato puede dar 409 y basta repetirlo. El envío a resolución no exige documentos, porque CU-08 no lo pide. Registrar un documento no publica evento: no sale en la bitácora.
- **MS-12.** Si solo hay un asesor para una línea y deja vencer el plazo, no vuelve a recibir ese lead, tampoco a mano. Hasta que haya otro candidato, el anterior sigue viendo la ficha y el lead. Marcarse no disponible no reasigna lo que ya tiene. `PUT /colaboradores` exige el correo y las lecturas no lo devuelven.
- **MS-11.** Dos leads de un prospecto comparten registro en el CRM: queda el último enviado.
- **MS-10.** No hay forma de cancelar una cita. Reprogramar borra el recordatorio. No se registra la atención antes de la hora de la cita.
- **MS-02, retiro del consentimiento (v1.1).** Si MS-04 no lo registra, queda en `RETIRO_PENDIENTE`, July lo confirma a la persona (también en DERIVADA) y un trabajo lo reintenta cada minuto sin descartarlo nunca. El siguiente mensaje de la persona lo completa primero. La tabla no está en DAT-02. **Falta que lo revisen Seguridad y el Delegado de protección de datos.**
- **Consumidores (v1.1).** Lo que se hace al agotar los intentos (`AlAgotarAsync`) también se reintenta 3 veces.
- **MS-02.** Los textos que valen como «confirmo» o «cambiar la cita» son una lista fija por acordar.
- **MS-14.** No detecta que se borren las últimas filas de la bitácora si no se guarda fuera la última huella. Los mensajes no se vinculan a un lead.
- **BFF.** El Jefe comercial ve ingresos y edad. El enmascarado de texto libre no reconoce nombres propios.
- SAD-03 no lista a MS-09 entre los servicios que piden avisos.

El detalle de cada servicio está en la sección «Pendiente» de su `README.md`.

## 5. Qué falló y por qué

**Errores del backend conocidos y sin resolver: ninguno reproducible.**

**Sin explicar: dos fallos que ocurrieron una sola vez**

En la primera corrida completa de SCRUM-47, con la máquina saturada (los flujos tardaron 15 minutos en lugar de 4), fallaron 2 de 1742 pruebas:

| Prueba | Qué se vio | Qué se hizo |
|---|---|---|
| Flujo 1, retiro del consentimiento | MS-01 cerró el WebSocket y el cliente de pruebas leyó ese cierre como un JSON vacío | El cliente de pruebas ahora se reconecta y anota cada cierre. **No se sabe por qué cerró MS-01** |
| Flujo 2 por WhatsApp | «Tu solicitud quedó confirmada» no llegó en 60 segundos | **Causa desconocida.** Al buscarla se encontró el error de MS-02 de abajo, pero no está probado que fuera eso |

No se repitieron: ni en corridas con la CPU limitada a 1,5 y 0,8 núcleos, ni en las corridas completas posteriores. Si reaparecen, los mensajes de la prueba ya muestran los cierres y los últimos registros. Responsable: Backend.

**Pendiente de una decisión del usuario**

1. **Caché del catálogo en Redis.** SAD-05 la pone en MS-08, pero `StackExchange.Redis` está autorizado solo para MS-01. MS-08 lee de Oracle en cada consulta.

**Bloqueos y riesgos de otros roles**

| Qué | Efecto hoy | Responsable |
|---|---|---|
| Token de servicio entre microservicios (SCRUM-62) | Fuera de las pruebas, las llamadas entre servicios reciben 401: ningún flujo funciona desplegado | Seguridad |
| Token del colaborador para el BFF | El BFF reenvía el JWT y cada servicio valida su propia audiencia: WSO2 debe emitirlo con todas, con `sub` en forma de Guid y el claim `agencia` | Seguridad |
| CRM y servicio de notificaciones | Solo hay simulados, que en producción rechazan todo. Falta su adaptador real | Backend, con quien administre esos sistemas |
| Core simulado de MS-04 | A diferencia de los anteriores, no se rechaza en producción: hay que revisarlo antes de desplegar | Backend y Seguridad |
| Retiro del consentimiento | Lo que ya está en el CRM no se borra | Delegado de protección de datos |
| Migraciones de EF Core provisionales (PO-04, SCRUM-52) | Tablas y columnas que DAT-02 no tiene: ver «Pendiente» en los README de MS-02, 05, 06 y 10 a 14. La de MS-05 (`CierreLead`) falla si hubiera leads PERDIDO sin motivo. No se probaron sobre una base con datos | Base de datos |
| Los de REA-05 y REA-06 | Siguen abiertos | Los que indican |

**Límites conocidos**

- Retiro por WhatsApp con MS-04 caído: solo se reconoce si lo dice con palabras claras («retiro mi consentimiento», «revoco la autorización»); si no, July pide repetirlo. Hasta que MS-04 vuelva, la conversación no cambia de paso.
- El mensaje de un retiro pendiente va igual a fallidos: no se reprocesa a mano, porque volvería a retirar un consentimiento aceptado después.
- WhatsApp con MS-04 caído: el aviso de fallo puede llegar a una conversación que ya atiende un asesor. Evitarlo exige guardar una huella del teléfono.
- Mientras July espera la respuesta sobre la cita, un texto para el asesor que agote los intentos también recibe el aviso de fallo.
- BFF: qué asesor tiene cada lead se recuerda en memoria. Tras reiniciar, un asesor no recibe en tiempo real los cambios de citas de sus leads hasta que otro evento lo nombre; al recargar, el panel sí los muestra.
- BFF: el aviso en tiempo real puede llegar un instante antes de que MS-13 lo guarde.
- MS-10 sigue publicando `RecordatorioSinRespuesta` tras agotar las reactivaciones; MS-12 lo ignora.
- Quartz.NET sigue con almacén en memoria (ver REA-06).

**No se comprobó**

- `make check` se detiene en las pruebas de arquitectura: pasan las 69, pero el filtro devuelve el código 8 porque 47 proyectos no tienen ninguna. Ya ocurría en `583ad07`; sin corregir.
- El AppHost de Aspire compila, pero no se arrancó; tampoco los `Program.cs` como procesos separados. `tests/E2E` compone los mismos servicios en un proceso y, para no esperar plazos, mueve fechas en Oracle.
- Los pactos HTTP del BFF cubren una lectura por servicio; las demás rutas se comparan con el OpenAPI de su dueño. Los pactos de eventos del BFF usan el tipo del evento, no el código que lo publica.
- `scripts/verificar-secretos.sh` no corre porque `gitleaks` no está instalado; solo se hizo una búsqueda manual en el diff. Los AsyncAPI no tienen validador.

**Fallos de la sesión ya resueltos**

- v1.1: el retiro del consentimiento se perdía si MS-04 fallaba tres veces seguidas; en DERIVADA July ni respondía. Reproducido con pruebas y corregido.
- v1.1: `Dos_replicas_no_envian_dos_veces…` (integración de MS-11) falla o pasa según la carpeta donde esté el repositorio, porque de ella sale el orden de las pruebas: en `583ad07` falla 3 de 3 en la ruta del repositorio y pasa 2 de 2 en otra. El CRM falso repetía identificadores entre pruebas que comparten la base. Era de la prueba, no del servicio; ahora son únicos.
- MS-02 no respondía nada al prospecto si otro servicio fallaba tres veces seguidas. Reproducido con tres pruebas de integración y corregido en `f7e88a9`; SCRUM-46 lo extendió a la confirmación de la cita.
- MS-11: retirar el consentimiento dejaba datos personales en la ficha. Corregido en `aa8ea2f`.
- MS-05: una precalificación que llegaba después de la asignación se perdía. Corregido en SCRUM-45.
- BFF: quien tenía dos roles recibía dos veces el mismo cambio en tiempo real. Corregido antes de su commit.

## 6. Siguiente paso

PLA-04 no tiene más épicas. La sesión siguiente, según el final de su sección 7:

1. Ejecuta `handoff-review` y corrige lo pendiente que sea del backend y se pueda reproducir. **No abre más sesiones.**
2. Prueba los tres flujos: `tests/E2E/July.Flujos.Tests` y la solución completa.
3. Deja un handoff final con el orden de revisión de las ramas, que es el de creación, porque cada una sale de la anterior: `SCRUM-8-backend-flujo-1` → `SCRUM-9-backend-flujo-2` → `SCRUM-10-backend-flujo-3`.

**Dobles que quedan por reemplazar**

| Doble | Dónde | Real |
|---|---|---|
| CRM, servicio de notificaciones, core, WhatsApp y modelo de lenguaje | Detrás de su puerto en MS-11, 13, 04, 01 y 03 | Sistemas externos |
| Emisor de tokens y token de servicio | Pruebas y `tests/E2E` | Identity Server y WSO2 (SCRUM-62) |

Ya no queda ningún doble de MS-12 ni de MS-13.

**Para el usuario, en Jira:** pasar SCRUM-43, 44, 45, 46, 47, 48 y 93 al estado de revisión que use el tablero, y anotar en SCRUM-38 la corrección `f7e88a9`. No se cambió nada en Jira. SCRUM-26, 27, 28, 52 y 62 siguen abiertas.
