# Handoff · Vuelta a SAD-05 y vista física con Kubernetes

**ID:** REA-04 · **Versión:** 1.0 · **Fecha:** 2026-12-10 · **Estado:** Borrador  
**Deriva de:** [SAD-09, vista física](../../Arquitectura/4-vista-fisica/vista-fisica-july.md) y PO-08 de [SAD-07](../planes/plan-organizacion-monorepositorio.md) (redibujar las figuras de despliegue)

Resumen para retomar el trabajo del 2026-12-10.

## 1. Objetivo

1. **Volver al stack de la cooperativa (SAD-05).** El usuario pidió dejar el repositorio como estaba antes del commit `07e2902` «Reconfiguracion de tecnologias a las estalecidas», que había pasado todo a SAD-04 (decisión D-07 de REV-04).
2. **Recuperar la vista física** (SAD-09), que había nacido en ese mismo commit, y **adaptarla a SAD-05**.
3. **Rehacer el diagrama de despliegue UML** sobre dos referencias que dejó el usuario en `Arquitectura/4-vista-fisica/refe/`:
   - `despliegue-refe.png`: Identity Server y API Manager separados.
   - `despliegue1-refe.png`: una base de datos por microservicio.
   
   Las reglas que dio el usuario:
   - La comunicación va de componente a componente, por una interfaz que indica quién consume a quién y qué puerto abre.
   - Ninguna línea sale de un nodo.
   - Ninguna conexión comparte tramo con otra: cada una va por su propio camino.
4. **Alinear el modelo ArchiMate** con el diagrama UML.
5. **Agregar Kubernetes** para administrar mejor los micros. El usuario eligió el nivel «Control plane y objetos».
6. **Preguntas que respondió esta sesión:**
   - Por qué MS-03 no tiene base: es un servicio sin estado (SAD-03).
   - Por qué el API Control Plane sí tiene base: guarda APIs, aplicaciones, suscripciones, llaves y políticas; el gateway y el Traffic Manager reciben ese estado del Control Plane.
   - Para las preguntas frecuentes se aplicó la opción recomendada, que el usuario no objetó: el índice vive en `BD ms02` y MS-02 se las pasa a MS-03.

## 2. Dónde me quedé

**Hecho:**
- Revert de `07e2902` aplicado con `git revert --no-commit 07e2902`. El árbol queda igual al de `07e2902^`, salvo el encabezado de tabla del `README.md` raíz, que llegó del merge `782fd45`.
- SAD-09 en la **v1.9**:
  - **Diagrama UML** (`diagrama-de-despliegue-july.drawio` y su PNG):
    - Identity Server, API Manager y Micro Integrator en nodos separados; una base Oracle por microservicio.
    - Kubernetes: plano de control ×3, `kube-system` con metrics-server, CoreDNS y External Secrets Operator, agentes de los nodos de trabajo, y por micro Deployment, Service, HPA, ConfigMap y Secret.
    - Ninguna línea sale de un nodo y ninguna comparte tramo con otra.
  - **Modelo ArchiMate (v1.7):** 219 elementos y 251 relaciones, con la exportación XML y su PNG regenerados con Archi 5.10.
- SAD-09 y su registro al día en [`Documentacion/README.md`](../../README.md).

**A medias:** el modelo ArchiMate va detrás del UML v1.9:
- No tiene el External Secrets Operator.
- No tiene NodeLocal DNSCache.
- Sus conexiones de servicio todavía terminan en nodos, por ejemplo en `namespace july-produccion`.

El usuario no ha respondido si se aplica la misma regla al modelo.

**Comprobaciones:**
- `python3 Documentacion/Complementarios/revisiones/verificar-trazabilidad.py`: OK en V1 a V10, V14 y V15.
- **Exportación Open Exchange:** Archi la validó («Validated!»).
- **Solapes en el UML:** el script de solapes da 0 tramos solapados. La v1.8 daba 896.
- **`make check`:** no se pudo correr porque `dotnet` no está instalado en la máquina.

**Git:**
- Rama `main`, último commit `782fd45`. **Nada confirmado.**
- **En el índice (staged):** el revert, 133 archivos.
- **Sin preparar (unstaged):** los 6 archivos de `4-vista-fisica/` y `Documentacion/README.md`.
- **Sin seguimiento:** `4-vista-fisica/refe/` y `4-vista-fisica/context.md` (vacío, del usuario).
- **Ajeno a esta sesión:** el cambio en `.gitignore` (`.claude/`) y la carpeta `.claude/` (skills, agents y `launch.json`) son del usuario.

## 3. Archivos modificados

| Área | Archivos (con su ID) |
|---|---|
| Revert de `07e2902` (staged) | `CLAUDE.md`; raíz .NET (`July.slnx`, `Directory.Build.props`, `Directory.Packages.props`, `global.json`, `nuget.config`, `version.json`, `.config/dotnet-tools.json`, `.csharpier*`, `Jenkinsfile`, `Makefile`, `.editorconfig`, `.gitignore`, `.dockerignore`, `.gitleaks.toml`); `.husky/`, `.vscode/`; `src/` (Aspire, BuildingBlocks, Services/Shared y los `README.md` de MS-01 a MS-14); `tests/`; `deployments/` (docker-compose con Oracle, `configs/oracle/init/01-usuarios.sh`, chart `july-servicio`); `scripts/`; `README.md` de la raíz |
| Revert, documentación (staged) | DAT-01 a DAT-03 (`10-modelo-de-datos/`), SAD-03 (`microservicios-july.md`), SAD-04 (`stack-tecnologico-july.md`), SAD-05 (`stack_tecnologico_PJL.md`), SAD-06 (`vista-de-desarrollo-july.md`), SAD-07 (`plan-organizacion-monorepositorio.md`), SAD-01 (`documento-arquitectura-software-july.docx`), INF-01 a INF-06 (`informesROL/`), PRE-01 (`guion-presentacion-readme.md`), REA-01, REA-02 y REA-03, REV-04 y `verificar-trazabilidad.py` |
| Vista física (unstaged) | SAD-09: [`vista-fisica-july.md`](../../Arquitectura/4-vista-fisica/vista-fisica-july.md), [`diagrama-de-despliegue-july.drawio`](../../Arquitectura/4-vista-fisica/diagrama-de-despliegue-july.drawio), [`Archi/despliegue-july.archimate`](../../Arquitectura/4-vista-fisica/Archi/despliegue-july.archimate), [`Archi/despliegue-july.xml`](../../Arquitectura/4-vista-fisica/Archi/despliegue-july.xml), [`imagenes/diagrama-de-despliegue-july.png`](../../Arquitectura/4-vista-fisica/imagenes/diagrama-de-despliegue-july.png), [`imagenes/despliegue-july-archimate.png`](../../Arquitectura/4-vista-fisica/imagenes/despliegue-july-archimate.png) |
| Registro | [`Documentacion/README.md`](../../README.md): filas de SAD-09 y REA-04, y entradas del registro de cambios |
| Este traspaso | REA-04 (`handoff1.md`) |

## 4. Qué cambió

**Revert.**
- Vuelve SAD-05 como stack vigente (D-01 de REV-04): Angular, React, .NET 10, Oracle y Jenkins con Groovy.
- Vuelve la primera versión .NET de 0-B y 0-C, en pausa.
- `CLAUDE.md` vuelve a citar SAD-05.

**SAD-09, versión por versión:**

| Versión | Qué cambió |
|---|---|
| 1.4 | Se recupera desde `07e2902` y se traduce a SAD-05: contenedores .NET 10, Oracle de July y de WSO2 (TDE, AI Vector Search, RMAN, puerto TCPS `:2484`), Quartz.NET, Micro Integrator con Groovy y Jenkins. |
| 1.5 | El UML se rehace sobre las referencias: puertos, interfaces (bola y socket) con su puerto, Identity Server y API Manager separados, una base por micro. |
| 1.6 | El ArchiMate se alinea con el UML. |
| 1.7 | Kubernetes (UML y ArchiMate): plano de control ×3 (`kube-apiserver :6443`, `etcd :2379`, `kube-scheduler`, `kube-controller-manager`); `kube-system` (`metrics-server :443`, `CoreDNS :53`); agentes de nodo (`kubelet :10250`); por micro, Deployment, HPA, ConfigMap y Secret, con el Service ClusterIP `:8080` como interfaz. |
| 1.8 | Ninguna línea sale de un nodo (UML). |
| 1.9 | Cada conexión con su propio camino (UML). |

**Cómo se logra la v1.9:**
- Cada conexión tiene puerto, carril y punto de llegada propios.
- RabbitMQ, Redis y OpenTelemetry ofrecen su interfaz por un puerto por servicio.
- El **External Secrets Operator** es el único consumidor de Vault y llena los Secret; los micros ya no llaman a Vault. Es una decisión nueva: se tomó para no tirar 15 líneas hasta Vault y encaja con los artefactos «ConfigMap · Secret».

**Preguntas frecuentes:**
- El índice de AI Vector Search pasa a `BD ms02`; MS-03 sigue sin base. Así se respeta la regla L2: ningún servicio lee la base de otro.
- SAD-05 §2.3 y §8 todavía dicen que MS-03 las lee directamente. No se cambió.

**Imágenes:**
- El UML se renderizó con el draw.io que trae la extensión de VS Code (`~/.vscode/extensions/hediet.vscode-drawio-1.22.0/drawio/src/main/webapp`), servido en local, y se exportó a PNG desde el panel del navegador.
- El ArchiMate se exportó con la línea de comandos de Archi. Archi está en `~/Downloads/Archi/Archi`, no en el `PATH`:

```bash
~/Downloads/Archi/Archi -application com.archimatetool.commandline.app -consoleLog -nosplash --loadModel <modelo>.archimate --saveModel <modelo>.archimate --xmlexchange.export despliegue-july.xml --html.createReport /tmp/informe-july
```

## 5. Qué falló y por qué

- **`make check`.** Falla con `dotnet: command not found` porque .NET no está instalado. Solo corrió la parte de trazabilidad.
- **Primer export de Archi.** Rechazado con `cvc-id.2: There are multiple occurrences of ID value 'id-dep-artifact-28'`. El modelo ya usaba artefactos hasta el 29; se corrigió numerando desde el 30.
- **Fin de línea del XML.** Archi escribe el XML con CRLF; se convirtió a LF para no ensuciar el diff.
- **`xmllint`.** No está instalado; los XML se validaron con `xml.etree.ElementTree` de Python.
- **Dos versiones que el usuario corrigió.**
  - v1.7: había líneas que salían del borde del clúster (hacia Vault, OpenTelemetry, el registro y CoreDNS).
  - v1.8: las conexiones compartían tramos («buses»).
- **Generadores fuera del repositorio.** Los scripts que generan el `.drawio`, alinean el `.archimate` y buscan solapes quedaron en el scratchpad de la sesión (`/tmp/claude-1000/s/469283248801/scratchpad/`: `gen_despliegue.py`, `k8s_archimate.py`, `alinear_archimate.py`, `solapes.py`, `render.html`, `servidor.py`). Se pierden al reiniciar. Las fuentes que valen son el `.drawio` y el `.archimate`.
- **Pendientes de alineación.**
  - El modelo ArchiMate no tiene el External Secrets Operator ni NodeLocal DNSCache, y sus conexiones de servicio terminan en nodos.
  - SAD-05 contradice a SAD-09 sobre las preguntas frecuentes.

## 6. Siguiente paso

Plan vigente: SAD-07, **PO-08** «Redibujar las figuras de despliegue y de componentes». La etapa de código sigue en 0-A; 0-B y 0-C están en pausa.

1. **Confirmar con el usuario** si el revert y los cambios de SAD-09 se commitean juntos o por separado. Hoy el revert está en el índice y SAD-09 sin preparar. Si se versiona `4-vista-fisica/refe/`, moverla a `imagenes/`, como pide `CLAUDE.md`.
2. **Errores pendientes de la sección 5:**
   - Pasar al modelo ArchiMate el External Secrets Operator y NodeLocal DNSCache.
   - Si el usuario lo pide, llevar las conexiones del modelo de nodo a componente.
   - Regenerar la exportación y el PNG con el comando de la sección 4.
   - Corregir SAD-05 §2.3 y §8 (preguntas frecuentes en `BD ms02`).
3. **PO-08:** reemplazar la figura 14 de SAD-01 (`4-vista-fisica/imagenes/despliegue-july.png`, todavía con 6 desplegables) por la vista de SAD-09 al regenerar SAD-01, y revisar `3-vista-de-desarrollo/imagenes/componentes-july.png` (PV-06 de SAD-06).
   - **Resultado verificable:** la figura de despliegue de SAD-01 muestra los 15 desplegables de SAD-09, y la de componentes, el stack de SAD-05 con su fuente editable en el repositorio.
4. **Cerrar comprobando:**

```bash
python3 Documentacion/Complementarios/revisiones/verificar-trazabilidad.py
```
