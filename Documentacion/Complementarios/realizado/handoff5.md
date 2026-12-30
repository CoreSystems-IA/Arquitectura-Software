# Handoff · Revisión final del backend (tres flujos)

**ID:** REA-08 · **Versión:** 1.0 · **Fecha:** 2026-12-29 · **Estado:** Borrador  
**Deriva de:** [PLA-04 · Prompt para desarrollar el backend por épicas](../planes/prompt-backend-por-epicas.md)

Resumen para retomar el trabajo del 2026-12-29.

## 1. Objetivo

Hacer la sesión final que pide PLA-04 (final de la sección 7): ejecutar `handoff-review` sobre [REA-07](handoff4.md), corregir lo pendiente del backend que se pueda reproducir, probar los tres flujos y dejar el orden de revisión de las ramas. El usuario no tomó decisiones nuevas.

## 2. Dónde me quedé

**El backend de PLA-04 está construido y los tres flujos pasan.** No quedan épicas.

| Comprobación (sobre el árbol de trabajo de esta sesión) | Resultado |
|---|---|
| `dotnet csharpier check .` | 774 archivos, correcto |
| `dotnet build July.slnx -p:TreatWarningsAsErrors=true` | 0 avisos, 0 errores |
| `dotnet test --solution July.slnx` | **2083 pruebas: 2083 correctas, 0 fallidas, 0 omitidas** (antes de los cambios, 2082 de 2082) |
| Pruebas de dependencias (el paso de `make check`) | 69 de 69 |
| `verificar-trazabilidad.py` | V1 a V10, V14 y V15 en OK |
| `docker build` de MS-04 | Correcto |

No hay SDK de .NET en el equipo: los pasos de `make check` se corrieron dentro de Docker, no como `make check`. `pruebas.js` no se corrió: no se tocó el prototipo, CU-08 ni CLS-02.

**Git.** Rama `SCRUM-10-backend-flujo-3`; su último commit, `d346991`, ya está en GitHub. Los cambios de esta sesión están **sin confirmar**. Aparte siguen sin versionar los dos archivos de `Complementarios/negocio/`, que no se agregan nunca.

## 3. Archivos modificados

| Área | Archivos (con su ID) |
|---|---|
| Comprobación local | [`Makefile`](../../../Makefile) |
| MS-04 | [`SistemaCoreSimulado.cs`](../../../src/Services/Ms04.Prospectos/July.Services.Prospectos/Shared/Clients/SistemaCoreSimulado.cs) y su [`README.md`](../../../src/Services/Ms04.Prospectos/README.md) |
| Pruebas | [`ValidadoresYCoreTests.cs`](../../../tests/Services/Ms04.Prospectos/July.Services.Prospectos.UnitTests/ValidadoresYCoreTests.cs) |
| Documentación | REA-08 (este documento), con su registro en [`README.md`](../../README.md) |

## 4. Qué cambió

- **`make check`** ya no se detiene en las pruebas de arquitectura: los proyectos sin pruebas de dependencias salían con código 8. Ahora se ignora ese código y se exige al menos una prueba en total.
- **Core simulado de MS-04:** en producción rechaza todo, como el CRM y las notificaciones. El servicio lo trata como core caído: `MS04.CORE_NO_DISPONIBLE` al validar la cédula y condición «por verificar» al consultar al socio. Cierra ese riesgo de REA-07.

## 5. Qué falló y por qué

**Errores del backend conocidos y sin resolver: ninguno reproducible.**

- Los dos fallos sin explicar de REA-07 (cierre del WebSocket en el flujo 1 y confirmación que no llegó en el flujo 2 por WhatsApp) no reaparecieron en las dos corridas completas. La causa sigue desconocida. Responsable: Backend.
- **Decisión pendiente del usuario:** la caché del catálogo en Redis para MS-08 (SAD-05); `StackExchange.Redis` solo está autorizado para MS-01.
- **Sin comprobar:** el AppHost de Aspire no se arrancó; `scripts/verificar-secretos.sh` no corre porque falta `gitleaks`; los AsyncAPI no tienen validador.
- **Bloqueos y límites:** siguen los de la [sección 5 de REA-07](handoff4.md), salvo `make check` y el core simulado. El principal: sin token de servicio entre microservicios (SCRUM-62, Seguridad), ningún flujo funciona desplegado.

## 6. Siguiente paso

PLA-04 termina aquí y no se abren más sesiones. Queda en manos del usuario:

1. Confirmar y subir los cambios de esta sesión.
2. Revisar las ramas **en este orden**, porque cada una sale de la anterior. Ninguna está fusionada en `origin/main`.

   | # | Rama | Commits propios | Punta |
   |---|---|---|---|
   | 1 | `SCRUM-8-backend-flujo-1` | 20 sobre `origin/main`, incluidos los que heredó de `SCRUM-87-prototipo-paneles` | `fa6ade4` |
   | 2 | `SCRUM-9-backend-flujo-2` | 9 | `e27a599` |
   | 3 | `SCRUM-10-backend-flujo-3` | 14, más los de esta sesión | `d346991` |

   `make check` y el core simulado se corrigen solo en la tercera rama: las dos primeras, por sí solas, conservan ambos problemas.
3. En Jira (no se cambió nada): los estados que indica la sección 6 de REA-07.
