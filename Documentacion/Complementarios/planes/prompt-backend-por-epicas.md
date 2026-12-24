# Prompt: desarrollo del backend épica por épica

**ID:** PLA-04 · **Versión:** 1.0 · **Fecha:** 2026-12-24 · **Estado:** Borrador  
**Deriva de:** [PLA-02](backlog-epicas-historias-por-rol.md) (épicas BE-E1 a BE-E3) y [SAD-07](plan-organizacion-monorepositorio.md) (secciones 5, 7 y 10)

Instrucciones para que Claude Code desarrolle el backend de July, una épica por sesión y una rama por épica. Cada sesión lee este documento completo.

**Para empezar**, abre una sesión nueva con Opus en la carpeta del repositorio y pega:

```text
Lee completo Documentacion/Complementarios/planes/prompt-backend-por-epicas.md y ejecútalo desde la sección 3, con la primera épica pendiente. Autorizo lo que dice su sección 1.
```

---

## 1. Qué autoriza el usuario

- Abrir para el backend las etapas 0-B, 0-C y 1 a 4 de SAD-07, que `CLAUDE.md` tenía en pausa. Esto **no** cierra SCRUM-26 ni SCRUM-27: la aprobación sigue siendo de Arquitectura.
- Crear las ramas locales de la sección 2 y hacer commits en ellas.
- Añadir los paquetes NuGet que SAD-05, SAD-06 o SAD-07 ya nombran, y descargar las imágenes de Docker que usan las pruebas (`gvenzl/oracle-free`, `rabbitmq`, `redis`).
- Abrir una sesión nueva al terminar cada épica (sección 7).

**No autoriza:** hacer push, abrir pull requests, fusionar ramas, tocar `main`, cambiar Jira, ni detener o borrar contenedores de otros proyectos. Si algo de esto hace falta, se anota en el handoff.

## 2. Orden de trabajo

| # | Épica | Rama | Historias, en este orden |
|---|---|---|---|
| 1 | SCRUM-8 · Flujo 1 | `SCRUM-8-backend-flujo-1` | SCRUM-35 (MS-04) → 36 (MS-05) → 32 (MS-01) → 34 (MS-03) → 33 (MS-02) |
| 2 | SCRUM-9 · Flujo 2 | `SCRUM-9-backend-flujo-2` | SCRUM-94 (MS-02) → 40 (MS-08) → 37 (MS-06) → 39 (MS-07) → 41 (MS-09) → 42 (MS-10) → 38 (MS-02) |
| 3 | SCRUM-10 · Flujo 3 | `SCRUM-10-backend-flujo-3` | SCRUM-48 (MS-14) → 43 y 44 (MS-11) → 47 (MS-13) → 45 (MS-12) → 46 (MS-10, MS-05, MS-11) → 93 (BFF) |

**De dónde sale cada rama.** Las ramas se revisan una por una y no se fusionan solas, así que van encadenadas:

- **La primera** sale de `origin/main` si ya contiene el commit `d1540dc`. Si no, sale de `SCRUM-87-prototipo-paneles`, que lo tiene.
- **Cada una de las siguientes** sale de `origin/main` si la rama anterior ya se fusionó. Si no, sale de la rama anterior.
- Si la rama anterior recibió correcciones después de crear la nueva, se fusiona la anterior **en la nueva**, nunca al revés.

**Lo que aún no existe.** Un servicio que depende de otro de una épica posterior (MS-03 lee palabras clave de MS-08; MS-04 y MS-02 piden avisos a MS-13; MS-05 escucha a MS-09) se construye contra su contrato en `src/Contracts/`, con un doble en las pruebas. No se adelanta el otro servicio. El handoff anota qué doble hay que cambiar por el servicio real.

## 3. Arranque de cada sesión

1. Lee `CLAUDE.md`, este documento y la épica con sus historias en Jira (proyecto SCRUM, `coresystems-ia.atlassian.net`). Si Jira no está disponible, usa PLA-02 y dilo. Si Jira y PLA-02 no coinciden, gana Jira y se anota.
2. Si ya hay trabajo de backend, ejecuta la skill `handoff-review` **antes que nada**, en la rama de la épica anterior.
   - Corrige en esa misma rama **todos** los errores de la sección 5 del handoff, prueba y haz commit.
   - **No empieces la siguiente épica mientras quede un error abierto o una prueba en rojo.** Si un error depende de otra persona, no lo tapes: déjalo registrado como bloqueo, con su responsable, y sigue solo si no afecta a la épica nueva.
   - Si el handoff dice que la épica quedó incompleta, termínala en su rama. No crees otra.
3. Mira `git status`. Si hay cambios que no son tuyos, no los toques ni los incluyas. Excepción: este documento y su registro en `Documentacion/README.md`, que van en el primer commit si están sin confirmar.
4. Crea la rama de la épica según la sección 2.

**Solo en la primera épica**, antes de la primera historia y en su propio commit:

- Cambia en `CLAUDE.md`, sección «Código», la regla de la etapa 0-A: las etapas 0-B, 0-C y 1 a 4 quedan abiertas solo para el backend, según PLA-04.
- Corrige las vulnerabilidades NU1903 de `Microsoft.Bcl.Cryptography` 10.0.2 y `YamlDotNet` 18.1.0, fijando una versión sin ellas en `Directory.Packages.props`. Va primero: mientras existan, el comando de la sección 6 falla al restaurar. No desactives la auditoría de NuGet.
- Después, comprueba la base con ese comando. Debe compilar sin avisos y pasar sus 15 pruebas.

## 4. Quién hace qué

| Agente | Modelo | Qué hace |
|---|---|---|
| **Líder** (la sesión principal) | Opus | Planifica, reparte, revisa cada diff, decide, hace los commits y escribe el handoff |
| **`implementer`** | Sonnet | Escribe el código y las pruebas |
| **`Explore`** (el lector) | Haiku | Lee y localiza: pasos de CU-08, métodos de CLS-02, tablas de DAT-01, contratos y código existente |

- El líder **no escribe código** mientras `implementer` avance. Interviene solo si este se atasca: tras 3 intentos fallidos con el mismo error, o si entrega dos veces algo que no cumple lo pedido. Entonces lo resuelve él, y anota la causa en el handoff.
- Antes de cada historia, pide a `Explore` el contexto. No leas documentos enteros en la sesión principal.
- Cada encargo a `implementer` lleva: la historia y sus criterios, los pasos de CU-08, las clases y métodos de CLS-02, las tablas, los archivos que puede tocar, las pruebas que se esperan y la frase «la etapa está abierta para el backend según PLA-04».
- Un solo `implementer` a la vez sobre los mismos archivos.
- El líder comprueba el resultado por su cuenta: lee el diff y corre las pruebas. No da por bueno el reporte.

## 5. Alcance: solo backend

**Sí:** `src/Services/`, `src/Bffs/Panel.Bff`, `src/BuildingBlocks/`, los contratos de los servicios que se construyen en `src/Contracts/`, `tests/` de lo anterior, el `Dockerfile` de cada servicio, `July.slnx`, `Directory.Packages.props` y el AppHost para registrar los servicios. En documentación, solo los `README.md` de esas carpetas, los handoffs y su registro.

**No:** el widget y el panel (`src/UIs/`), UX, el prototipo, los diagramas y documentos de `Arquitectura/`, WSO2, Vault, Jenkins, Helm, ni las historias de otros roles. En particular, la firma del webhook (SCRUM-59), los bots (60), la inyección de instrucciones (61) y OIDC (62) son de Seguridad: MS-01, MS-03 y el BFF dejan el punto de conexión, sin implementarlo.

**Cómo se construye:**

- Estructura de SAD-07, sección 5: Vertical Slice, un proyecto de servicio y un host `.Api` que solo compone. Reglas L1 a L5 y R-D1 a R-D5 de SAD-06. Stack de SAD-05.
- Los nombres de clases, métodos, enumeraciones y tablas son los de CLS-01, CLS-02 y DAT-01, con los mismos parámetros. Si falta uno o algo se contradice, no lo inventes: elige lo mínimo, sigue y anótalo en el handoff para Arquitectura.
- **Migraciones: EF Core, de forma provisional**, en `Shared/Data/Migrations/` y solo para el esquema del servicio. PO-04 (SCRUM-52) sigue abierta y es de Base de datos; se anota en cada handoff.
- Los contratos nuevos quedan como propuesta para que los revise Arquitectura (SCRUM-28).
- El core, el CRM, WhatsApp, las notificaciones y el proveedor de LLM se simulan detrás de su puerto. Sin llamadas ni credenciales reales.
- Cédula y teléfono, siempre cifrados con `July.BuildingBlocks.Security`. Datos de prueba ficticios.
- Sin código para después, ni proyectos vacíos.

## 6. Pruebas

**Cada función se prueba.** Todo método público del dominio, manejador, validador, endpoint, consumidor y repositorio tiene al menos una prueba del caso correcto y una de cada fallo o límite que pueda tener. Cada criterio de aceptación de la historia tiene al menos una prueba que lo demuestra.

| Tipo (SAD-07, sección 7) | Qué comprueba |
|---|---|
| `UnitTests` | Un caso por paso de CU-08 e invariantes de cada entidad |
| `IntegrationTests` | Repositorio, migraciones, outbox e inbox con Oracle, RabbitMQ y Redis reales en Testcontainers |
| `EndToEndTests` | La API del servicio en memoria: respuestas correctas, errores y permisos |
| `DependencyTests` | Reglas de capas y dependencias |
| `tests/Contrato/` | Cada llamada, comando o evento entre servicios que ya existen |

Al cerrar la épica se añade una prueba del flujo completo entre sus servicios.

El `README.md` de cada proyecto de servicio lleva la tabla **función → prueba → criterio de aceptación**. Una función sin fila es una función sin probar.

No hay SDK de .NET en el equipo: se usa Docker, desde la raíz del repositorio.

```bash
mkdir -p ~/.nuget/packages && docker run --rm --network host \
  --user $(id -u):$(id -g) --group-add $(stat -c %g /var/run/docker.sock) \
  -v /var/run/docker.sock:/var/run/docker.sock \
  -e HOME=/tmp -e NUGET_PACKAGES=/nuget -e DOTNET_CLI_TELEMETRY_OPTOUT=1 \
  -v "$PWD":/src -v ~/.nuget/packages:/nuget -w /src \
  mcr.microsoft.com/dotnet/sdk:10.0 sh -c "dotnet tool restore && dotnet csharpier check . && dotnet build July.slnx -p:TreatWarningsAsErrors=true && dotnet test --solution July.slnx"
```

- Quedan unos 4 GB de memoria libres: un solo contenedor de Oracle a la vez, compartido por las pruebas del servicio.
- Prohibido omitir, borrar o aflojar una prueba para que pase. Si una prueba no se pudo correr, el handoff lo dice.

## 7. Ciclo de trabajo

**Por cada historia:**

1. `Explore` reúne el contexto y el líder escribe el encargo.
2. `implementer` escribe el código con sus pruebas.
3. El líder revisa el diff contra los criterios y corre **todas** las pruebas, no solo las nuevas.
4. Si algo falla, vuelve a `implementer`, con la regla de los 3 intentos.
5. Con todo en verde, un commit por historia: `SCRUM-35: consentimiento y reconocimiento de socio` (primera línea de 10 a 72 caracteres). Agrega los archivos por su ruta, **nunca con `git add .` ni `git add -A`**: en `Complementarios/negocio/` hay un informe con datos personales que no se debe subir, porque el repositorio es público.

**Al terminar la épica:**

1. Corre la comprobación completa de la sección 6, `verificar-trazabilidad.py` y `docker build` de cada servicio nuevo.
2. Revisa el diff completo de la rama contra su base: errores, seguridad, funciones sin probar y cambios fuera del alcance. Corrige lo que encuentres.
3. Ejecuta la skill `handoff`. Además de sus secciones, el handoff incluye:
   - En la 2: rama, rama base, estado de cada historia y cifras exactas de pruebas.
   - En la 5: todo error, prueba que no se corrió y bloqueo, con su responsable. Si no hay, «Nada».
   - En la 6: la siguiente épica, los dobles por reemplazar y los estados de Jira que el usuario debería cambiar.
4. Haz commit del handoff y su registro. La rama queda terminada y **local**. El handoff incluye el comando `git push -u origin <rama>` para que lo ejecute el usuario.
5. Abre **una** sesión nueva con `mcp__ccd_session__start_session`:
   - `initiation: "user_asked"`, `context: "fresh"`, `use_worktree: false` (la carpeta `.claude/` no está en Git y un *worktree* no la tendría), sin `model`, para que siga en Opus.
   - `prompt`: «Lee completo `Documentacion/Complementarios/planes/prompt-backend-por-epicas.md`. Ejecuta primero la skill `handoff-review`: corrige y prueba los errores pendientes en la rama actual. Solo cuando no quede ninguno, sigue con la siguiente épica de la sección 2.»
   - `background`: la épica terminada, su rama, el último commit y la ruta del handoff.
   - Si la aplicación rechaza el inicio, usa `initiation: "own_initiative"`: queda una tarjeta que el usuario pulsa. Si la herramienta no existe, muestra ese prompt para que lo pegue.
6. Termina el turno y **no toques más el repositorio**: la sesión nueva usa la misma carpeta. Si más tarde llega un aviso de que terminó, responde en una línea y no continúes el trabajo.

**Si la épica no cabe en la sesión**, no recortes pruebas: cierra la historia en curso, haz el handoff como incompleta y abre la sesión nueva, que seguirá en la misma rama.

**Después de SCRUM-10**, la sesión nueva solo ejecuta `handoff-review`, corrige lo pendiente, prueba los tres flujos y deja un handoff final con el orden de revisión de las ramas. No abre más sesiones.

## 8. Cuándo parar y preguntar

Solo si falta algo que nadie más puede decidir y que bloquea toda la épica, si haría falta una credencial real, o si habría que borrar trabajo ajeno. En lo demás, elige la opción más simple que cumpla los documentos, anótala en el handoff y sigue.

## 9. Una épica está terminada cuando

- Todos los criterios de aceptación de sus historias tienen una prueba en verde.
- Formato, compilación sin avisos y todas las pruebas pasan, incluidas las de las épicas anteriores.
- La tabla función → prueba de cada servicio está completa.
- No hay cambios fuera del backend ni archivos sin confirmar que sean de la sesión.
- El handoff está escrito y en un commit, y `main` sigue igual.
