# Handoff · Backend del flujo 2 (épica SCRUM-9)

**ID:** REA-06 · **Versión:** 1.0 · **Fecha:** 2026-12-24 · **Estado:** Borrador  
**Deriva de:** [PLA-04 · Prompt para desarrollar el backend por épicas](../planes/prompt-backend-por-epicas.md)

Resumen para retomar el trabajo del 2026-12-24.

## 1. Objetivo

Construir y probar el backend de la segunda épica de PLA-04, SCRUM-9 (flujo 2 de CU-08, del interés a la cita): MS-06 a MS-10, los parámetros con doble aprobación y la orquestación en MS-02. Antes, corregir los tres errores que REA-05 dejó pendientes.

Decisiones del usuario:

- Siguen vigentes las de [REA-05](handoff2.md): solo backend, nada en `main`, sin pull request, fusión ni cambios en Jira; los dos archivos sin versionar de `Documentacion/Complementarios/negocio/` no se agregan nunca y el `git stash` no se toca.
- `StackExchange.Redis` sigue autorizado **solo para MS-01**.
- El 2026-12-24 el usuario subió a GitHub `SCRUM-8-backend-flujo-1` y `SCRUM-9-backend-flujo-2` (esta, hasta `b7b11ce`).

## 2. Dónde me quedé

**La épica está terminada.** Las siete historias están construidas y probadas, y el flujo 2 pasa de punta a punta con MS-01 a MS-10 reales.

| Historia | Servicio | Estado | Commit |
|---|---|---|---|
| SCRUM-94 | MS-02, parámetros con doble aprobación | Terminada | `78b642d` |
| SCRUM-40 | MS-08 Catálogo | Terminada | `50f5cef` |
| SCRUM-37 | MS-06 Solicitud | Terminada | `60bd867` |
| SCRUM-39 | MS-07 Simulación | Terminada | `da1c923` |
| SCRUM-41 | MS-09 Precalificación | Terminada | `a931d4d` |
| SCRUM-42 | MS-10 Agenda | Terminada | `b7b11ce` |
| SCRUM-38 | MS-02, flujo 2, abandono y retoma | Terminada | `255be4b` |
| Cierre | Flujo 2 completo, contratos y cifrado en MS-01 | Terminado | `158ecf4` |

**Git.** Rama `SCRUM-9-backend-flujo-2`, creada desde `SCRUM-8-backend-flujo-1` (`fa6ade4`). Último commit de código: `158ecf4`; después solo va el de este handoff. En GitHub está hasta `b7b11ce`: los commits posteriores son solo locales. Sin fusión. Sin confirmar solo quedan los dos archivos de `Complementarios/negocio/`.

Para subir lo que falta, lo ejecuta el usuario:

```bash
git push -u origin SCRUM-9-backend-flujo-2
```

**Comprobaciones del cierre**, sobre el contenido de `158ecf4`:

| Comprobación | Resultado |
|---|---|
| `dotnet csharpier check .` | 498 archivos, correcto |
| `dotnet build July.slnx -p:TreatWarningsAsErrors=true` | 0 avisos, 0 errores |
| `dotnet test --solution July.slnx` | **1513 pruebas: 1513 correctas, 0 fallidas, 0 omitidas** |
| De ellas, `tests/Contrato` y `tests/E2E` | 39 y 14 |
| `verificar-trazabilidad.py` | V1 a V10, V14 y V15 en OK |
| `docker build` de MS-01, 02 y 04 a 10 | Correcto en los nueve; MS-02 se repitió con el contenido final. de MS-03 solo cambió su README |

`make check` no se corrió como tal: se corrieron sus pasos dentro de Docker, porque no hay SDK de .NET en el equipo.

## 3. Archivos modificados

| Área | Archivos (con su ID) |
|---|---|
| Servicios nuevos | [`src/Services/`](../../../src/Services/README.md): `Ms06.Solicitud`, `Ms07.Simulacion`, `Ms08.Catalogo`, `Ms09.Precalificacion` y `Ms10.Agenda` (proyecto, `.Api`, `Dockerfile` y `README.md` con su tabla función → prueba → criterio) |
| Servicios ampliados | `Ms01.Canales` (cifrado de datos personales), `Ms02.Conversacion` (parámetros y flujo 2), `Ms04.Prospectos` (lectura para MS-06), `Ms05.Leads` (captura, línea y precalificación) y `Shared/July.Services.Shared` |
| Base común | [`src/BuildingBlocks/`](../../../src/BuildingBlocks/README.md) y `src/Aspire/` (MS-06 a MS-10 en el AppHost) |
| Contratos propuestos | [`src/Contracts/`](../../../src/Contracts/README.md): `openapi` y `asyncapi` de MS-06 a MS-10; cambios en MS-01, MS-02, MS-04 y MS-05 |
| Pruebas | `tests/Services/Ms06.Solicitud` a `Ms10.Agenda`, ampliadas las de MS-01 a MS-05, [`tests/Contrato/`](../../../tests/Contrato/README.md) y [`tests/E2E/`](../../../tests/E2E/README.md) |
| Solución | `July.slnx`, `Directory.Packages.props` (`Quartz.Extensions.Hosting` 3.22.15) |
| Documentación | REA-06 (este documento), con su registro en [`README.md`](../../README.md) |

## 4. Qué cambió

**Servicios**

- **MS-02, parámetros (SCRUM-94).** Una persona propone un valor y otra lo aprueba; al publicarse, sale el evento `ValorPublicado`.
- **MS-08 Catálogo.** Líneas versionadas, requisitos por condición de socio y tasa tomada del parámetro publicado.
- **MS-06 Solicitud.** Captura un dato a la vez, lo valida contra la línea vigente, confirma y guarda la simulación elegida y el resultado.
- **MS-07 Simulación.** Cuota y tabla con sistema francés, varios escenarios y una alternativa que cabe en la capacidad de pago.
- **MS-09 Precalificación.** Regla versionada que publica el Comité. Tres resultados (apto, a revisar y no apto) con sus factores y su explicación, siempre como preliminar.
- **MS-10 Agenda.** Agencias, horarios y citas. Dos personas no pueden tomar el mismo horario.
- **MS-02, flujo 2 (SCRUM-38).** Lleva los pasos 1 a 86. El estado del crédito se lee de su servicio; la conversación solo guarda el paso. Tras 15 minutos sin respuesta (`Conversacion:TiempoAbandono`), queda ABANDONADA y recibe una sola plantilla de retoma.
- **MS-01, corrección de seguridad.** La prueba completa mostró que la cédula, el teléfono y el correo escritos en el chat quedaban en claro en Redis, en el outbox y en el evento `MensajeRecibido`. Ahora MS-01 los cifra al entrar y MS-02 los descifra al consumir. **MS-02 se despliega antes que MS-01, o a la vez, con las mismas llaves.** Lo que ya estuviera guardado en claro no se corrige solo. El destino y la actividad llegan a MS-06 enmascarados; un nombre escrito ahí llega tal cual.

**Decisiones donde los documentos no alcanzan (para Arquitectura)**

- Los contratos nuevos son propuestas (SCRUM-28). Cambia el contenido de `MensajeRecibido`: cada dato personal va cifrado entre U+0002 y U+0003.
- **MS-02.** Rechazar un parámetro borra la propuesta. `Parametro` no hereda de `Configuracion`. Quien propuso puede rechazar su propia propuesta. Una propuesta antigua que se aprueba después pasa a ser la vigente. Las plantillas de aviso ya publicadas no se revalidan si cambian sus variables.
- **MS-06.** Confirmar no vuelve a validar si el catálogo cambió entretanto. El 503 `NoDisponible` es un tipo de error nuevo en la base común.
- **MS-07.** Los intereses son la suma de la tabla y difieren en centavos del prototipo. La forma de calcular el seguro está sin decidir: se usa la del prototipo (monto × tasa mensual × plazo) y July lo muestra como «por definir».
- **MS-08.** No hay operación para retirar una línea ni `buscar()`. Dos códigos que solo cambian en `_` no conviven.
- **MS-09.** Los valores de la regla (15 % de los ingresos, umbral de revisión, edades) solo están en el prototipo: el Comité debe fijarlos. No hay regla sembrada; sin ella, July ofrece un asesor. `CasoRevisionAbierto` no tiene consumidor.
- **MS-10.** No limita las citas por lead ni permite retirar un horario. Desactivar una agencia no cancela sus citas. El aviso a la agencia no lleva datos del prospecto (paso 84).
- **Quartz.NET** guarda su programación en memoria; SAD-05 pide un clúster con almacén en Oracle. Con varias réplicas se repite trabajo, pero no hay envíos dobles.
- **Retoma.** El primer arranque la enviaría a todas las conversaciones vencidas, sin tope de antigüedad ni de la ventana de 24 horas de WhatsApp. `EnviarMensaje` no lleva la plantilla del proveedor, que la API real de WhatsApp necesitará.
- Los textos de July del flujo 2 están en el código: solo el guion, el aviso, los menús y la retoma son publicables.

El detalle de cada servicio está en la sección «Pendiente» de su `README.md`.

## 5. Qué falló y por qué

**Errores del backend sin resolver: ninguno conocido.**

**Pendiente de una decisión del usuario**

1. **Caché del catálogo en Redis.** SAD-05 la pone en MS-08, pero `StackExchange.Redis` está autorizado solo para MS-01. MS-08 lee de Oracle en cada consulta.

**Bloqueos y riesgos de otros roles**

| Qué | Efecto hoy | Responsable |
|---|---|---|
| Token de servicio entre microservicios (SCRUM-62) | Fuera de las pruebas, las llamadas entre servicios reciben 401: el flujo 2 no funciona desplegado. El abandono por WhatsApp tampoco se completa y se reintenta cada minuto | Seguridad |
| Claim `agencia` en el token (SCRUM-62) | MS-10 lo exige para publicar horarios; lo debe emitir Identity Server | Seguridad |
| Texto libre hacia MS-03 | Va enmascarado, pero puede llevar nombres o ingresos, también tras pedir un asesor | Seguridad y Arquitectura |
| Datos que quedan en claro | Ingresos en MS-06 y nombres escritos en el chat en MS-02, como define DAT-02; MS-04 sí cifra los nombres | Seguridad y Base de datos |
| Migraciones de EF Core provisionales (PO-04, SCRUM-52) | Columnas y tablas que DAT-02 no tiene. MS-02: `CAMPO_POR_CORREGIR`, `AGENCIA_PROPUESTA`. MS-06: `ID_PROSPECTO`, `LINEA_CODIGO`, `VERSION_REGLAS`, `SIMULACION_ELEGIDA_EN`. MS-07: `LINEA_CODIGO`, `LINEA_VERSION`. MS-08: `LINEA_TASA`. MS-10: `HORARIO_AGENCIA`, `VERSION` | Base de datos |
| CHECK de Oracle | El proveedor no escapa las comillas dentro de `CREATE TABLE`: van dobles ahí y sencillas en `ALTER TABLE`. Hay que revisarlo al regenerar migraciones | Backend, con Base de datos |
| Los de REA-05 | Siguen abiertos la firma del webhook (SCRUM-59), la protección contra bots (SCRUM-60), la inyección de instrucciones (SCRUM-61), los datos del core en la web, los mensajes sin cola y Redis en producción | Los que indica REA-05 |

**No se comprobó**

- El AppHost de Aspire compila, pero no se arrancó; tampoco los `Program.cs` como procesos separados. `tests/E2E` compone los mismos servicios en un proceso.
- A8 (la línea elegida deja de estar vigente) no se puede provocar por API, porque no hay forma de retirar una línea. Lo cubren pruebas unitarias.
- `scripts/verificar-secretos.sh` no corre porque `gitleaks` no está instalado; solo se hizo una búsqueda manual en el diff.
- Los AsyncAPI no tienen validador. Las frases de July no se cotejaron una a una con el prototipo.

**Riesgo menor conocido**

- Al insertar varias filas de una tabla, Oracle envuelve el error de clave repetida (ORA-00001) en ORA-24381. MS-09 y MS-10 miran los dos; los demás repositorios solo el primero, porque sus choques ocurren en una fila única.

**Fallos de la sesión ya resueltos**

- Los tres errores de REA-05 (retiro sin MS-03, altas simultáneas en MS-04 y mensajes del asesor idempotentes): corregidos antes de empezar la épica.
- MS-09: volver a un escenario ya elegido dejaba a MS-06 sin resultado. Se guarda cuándo se eligió y el identificador depende de ello.
- MS-02: los botones del flujo 2 pasaban por MS-03, que podía entender «Agendar una cita» como pedir un asesor. Una opción ofrecida ya no pasa por él.
- `git push` falló dentro de la sesión porque no hay credenciales de GitHub: lo hizo el usuario en su terminal.

## 6. Siguiente paso

1. Seguir con la épica **SCRUM-10 (flujo 3)**, etapas 3 y 4 de SAD-07: SCRUM-48 (MS-14) → 43 y 44 (MS-11) → 47 (MS-13) → 45 (MS-12) → 46 (MS-10, MS-05 y MS-11) → 93 (BFF del panel). La rama `SCRUM-10-backend-flujo-3` sale de `origin/main` si esta rama ya se fusionó; si no, de `SCRUM-9-backend-flujo-2`. **Resultado verificable:** prueba del flujo 3 completo.
2. Cambiar estos dobles por el servicio real cuando exista:

   | Doble | Dónde | Servicio real |
   |---|---|---|
   | Evento `ms12.asignacion-aceptada` | Pruebas de MS-02 y `tests/E2E` | MS-12 (SCRUM-45) |
   | Comando `ms13.enviar-aviso` (se comprueba en el broker) | Pruebas de MS-02, MS-04 y MS-10, y `tests/E2E` | MS-13 (SCRUM-47) |

   Core, WhatsApp y modelo de lenguaje siguen simulados detrás de su puerto. Con cada servicio nuevo hay que añadir sus pactos en `tests/Contrato`, también los de los eventos que hoy nadie consume.
3. `Plataforma.cs` de `tests/E2E` ya compone diez servicios sobre un solo Oracle: el flujo 3 se añade ahí, sin levantar otra.
4. Para el usuario, en Jira: pasar SCRUM-37, 38, 39, 40, 41, 42 y 94 al estado de revisión que use el tablero. No se cambió nada en Jira. SCRUM-26, 27, 28, 52 y 62 siguen abiertas.
