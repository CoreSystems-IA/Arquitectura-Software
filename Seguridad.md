<div align="center">

# 🛡️ Punto de Vista de Seguridad (Viewpoint) — Asistente Virtual «July»

**Integrante:** Alex Santiago · **Rol:** Seguridad · **Equipo:** CoreSystems-AI  
**Reto CBL · Arquitectura de Software** — Cooperativa de Ahorro y Crédito Padre Julián Lorente

> *«Cuanta más autonomía, más importante es que cada acción sea controlada, trazable y reversible.»*

</div>

---

## 1. 🏦 Contexto de Negocio y Tesis de Seguridad

En una cooperativa de ahorro y crédito, **prestar mal cuesta más que no prestar** debido al impacto de las provisiones por morosidad sobre el excedente ([NEG-01](./Documentacion/Complementarios/negocio/guia-negocio-cooperativa-y-captacion.md)). Por diseño de negocio:

- **July solo capta, simula y precalifica preliminarmente**; **nunca aprueba créditos ni mueve dinero** (`APROBADA` y `NEGADA` son exclusivas del Comité de Crédito).
- **La formalización del crédito es presencial en agencia** con cédula física y respaldos documentales, en cumplimiento de la debida diligencia de la **UAFE**.

Esto acota el riesgo real del sistema a **tres únicos daños posibles**:
1. **Filtrar datos personales** de prospectos o información protegida por el sigilo societario.
2. **Ensuciar el embudo comercial** con *leads* falsos o automatizados que ocupen a los asesores.
3. **Agotar recursos y presupuesto (*denial of wallet*)** en mensajes pagados de WhatsApp Business API (Meta) y *tokens* del modelo de lenguaje (LLM).

Toda la arquitectura de seguridad de July está diseñada de forma **proporcional** contra esos tres daños, colocando fricción únicamente donde hay un activo real que proteger ([INF-06](./Documentacion/Complementarios/informesROL/Informe%20por%20rol%20(Viewpoint)%20-%20Seguridad%20-%20July.docx) · [SAD-02](./Documentacion/Complementarios/arquitectura/seguridad-bots-suplantacion-y-veracidad.md)).

---

## 2. ⚖️ Marco Legal y Estándares de Referencia

Cada control técnico se sustenta en tres niveles normativos *(usados como marco de referencia y diseño; de 36 normas evaluadas en el proyecto: **9 reflejadas**, **11 parciales** y **16 pendientes** como la Evaluación de Impacto)*:

| Nivel | Normas principales | Aplicación concreta en July |
|---|---|---|
| **1. Obligatorio en Ecuador** | **LOPDP (2021)** (arts. 10, 20, 26, 37, 42, 43, 46), **Resolución SPDP-SPD-2026-0009-R**, **COMF** (sigilo), **SEPS**, **UAFE** y **COIP** (arts. 212 y 234). | Consentimiento previo (`R1`) y retiro (`R2`); **art. 20 LOPDP** garantizado llevando `A_REVISAR` al Comité y ofreciendo asesor humano en `NO_APTO` (`A12`); no exposición de condición de socio (`COMF`); verificación presencial en agencia (`UAFE`). |
| **2. Normas ISO/IEC** | `ISO/IEC 27001:2022`, `27002`, `27005` (riesgos), `27034`, `27035` (incidentes), `27036` (proveedores), `27701`, `29184`, `TS 27560` (consentimiento), `29115`, `42001` (IA) e `ISO/IEC/IEEE 15026-2` (aseguramiento). | Clasificación y cifrado de activos, estructura probatoria del consentimiento, gobierno del componente de IA y trazabilidad mediante Caso de Aseguramiento (`A1–A10`). |
| **3. Estándares Técnicos** | **NIST SP 800-63-4** (identidad), **NIST SP 800-207** (*Zero Trust*), **NIST SP 800-218** (SSDF), **OWASP ASVS 5.0 Nivel 2**, **OWASP Top 10 Web (2025)**, **API (2023)**, **LLM (2025)** y **Mobile (2024) / MASVS**. | Verificación progresiva por niveles 0–4, revalidación de JWT interno en cada microservicio (`L5`), defensa antibots multicapa, aislamiento del LLM contra *prompt injection* y pipeline DevSecOps. |

---

## 3. 🔐 Aportes Centrales del Rol de Seguridad

### 3.1 Modelo de Amenazas STRIDE + LINDDUN
| Amenaza | Riesgo concreto en July | Control principal |
|---|---|---|
| **S — Spoofing** | Tercero usa cédula/teléfono de un socio para ver datos del *core*; *webhook* falso de WhatsApp. | Nivel 2 (OTP al contacto registrado en el *core*) antes de mostrar datos (`H1`); verificación `HMAC-SHA256` en tiempo constante + `idExterno`. |
| **T — Tampering** | Alteración de tasas o reglas de precalificación; *prompt injection* sobre el LLM. | Configuración versionada e inmutable (`fn_configuracion_inmutable`) con `MFA FIDO2`; el LLM solo clasifica y el cálculo es determinista (`REV-01`). |
| **R — Repudiation** | *«Nunca acepté el aviso de privacidad»* o negación de cambios de estado. | Evidencia `ISO/IEC TS 27560` (versión, fecha, canal, `idExterno`) en bitácora de solo inserción encadenada con `SHA-256` (`evento`). |
| **I — Information Disclosure** | Enumeración de socios; envío de PII al LLM o *logs*; XSS en el panel. | Respuestas neutras (`H2`); enmascaramiento previo en `AI Gateway` y *logs*; cifrado `AES-256-GCM` por columna; salida en texto plano (`H5`). |
| **D — Denial of Service** | Ataque de *bots* que satura conversaciones y agota presupuesto (*denial of wallet*). | `WAF`, cuotas `HTTP 429` en `WSO2 Traffic Manager`, cola en `Redis`, reto invisible en widget y tope de *tokens* en `AI Gateway`. |
| **E — Elevation of Privilege** | Colaborador sin rol de Comité registra `APROBADA` o asesor ve *leads* de otra agencia. | JWT interno revalidado en cada servicio (`L5`), RBAC de 8 roles (`RolColaborador`) y filtro obligatorio por `agencia`. |

### 3.2 Verificación de Identidad Proporcional por Etapa (Niveles 0 a 4)
En Ecuador conocer una cédula no demuestra titularidad y las preguntas de conocimiento no son válidas (`NIST SP 800-63A-4`). Por ello la verificación sube según el riesgo de cada etapa:

```mermaid
flowchart LR
    N0["Nivel 0 · Anónimo<br/>FAQ y simulación genérica<br/>(solo antibots)"] --> N1["Nivel 1 · Declarado (IAL1)<br/>Módulo 10 + Registro Civil<br/>(captura con lo declarado)"]
    N1 --> N2["Nivel 2 · Posesión (AAL1)<br/>OTP 6 dígitos / 5 min / 3 intentos<br/>al contacto YA registrado en el core"]
    N2 --> N3["Nivel 3 · Biométrico (Opcional)<br/>Selfie + prueba de vida ISO 30107-3<br/>(fuera de alcance: dato sensible LOPDP)"]
    N3 --> N4["Nivel 4 · Presencial (IAL2/3)<br/>Agencia: cédula física, huella<br/>y soportes UAFE antes del desembolso"]
```

### 3.3 Hallazgos de Seguridad sobre el Diseño (`H1` a `H5`) y Caso de Aseguramiento (`A1–A10`)
- **`H1` (Alta — Suplantación en `Flujo 2, A1`, pasos `14a–15a`):** El flujo alternativo muestra datos del socio antes de comprobar posesión del canal. *Propuesta:* exigir Nivel 2 (OTP), mostrar datos enmascarados (`******1234`) y pedir completar en lugar de confirmar.
- **`H2` (Media — Enumeración de socios en `Flujo 1`, pasos `30–31`):** Consultar condición de socio sin revelar diferencia en el diálogo hasta Nivel 2.
- **`H3` (Estructural en `CLS-01`):** Incorporar interfaz `ServicioIdentidad` (`validarIdentidad`, `enviarCodigo`, `verificarCodigo`) y `Prospecto.nivelIdentidad`.
- **`H4` (= Brecha `B-01` de `LIN-01`):** Distinguir en la ficha dato `DECLARADO` vs. `CORE` / `VERIFICADO_AGENCIA` (ya implementado físicamente en `DAT-01`).
- **`H5` (Práctica segura verificada en `PRO-01`):** Renderizado con `textContent` sin `innerHTML` contra XSS almacenado en el panel del asesor.
- **Caso de Aseguramiento (`A1`–`A10`, `ISO/IEC/IEEE 15026-2`):** Cada afirmación de seguridad enlaza un requisito de `OWASP ASVS 5.0 Nivel 2` con su prueba automatizada, métrica SIEM o verificación criptográfica ([ver tabla completa en SAD-02 §8](./Documentacion/Complementarios/arquitectura/seguridad-bots-suplantacion-y-veracidad.md#8-cómo-lo-evidenciamos-el-caso-de-aseguramiento)).

---

## 4. 🗺️ Trazabilidad de Seguridad en Cada Artefacto y Diagrama (Modelo 4+1)

### 01 · Mapa de Capacidades (`+1 Escenarios`)
- **Archivos:** [mapa-capacidades-y-casos-de-uso-etapa3.png](./Documentacion/Arquitectura/0-escenarios/01-mapa-capacidades/mapa-capacidades-y-casos-de-uso-etapa3.png) · [Modelo ArchiMate](./Documentacion/Arquitectura/0-escenarios/01-mapa-capacidades/Archi/mapa-capacidades-y-casos-de-uso-etapa3.archimate)
- **Qué destaca desde Seguridad:** Capacidad `1.1.2.3` (autenticidad de *webhooks*), `1.1.2.2` (encolamiento ante picos/bots), `1.2.1.2` (consentimiento LOPDP) y el paquete inferior de gobierno con **`SA-24` (auditoría y trazabilidad)** y **`SA-25` (derechos sobre datos personales)**.

![Mapa de Capacidades](./Documentacion/Arquitectura/0-escenarios/01-mapa-capacidades/mapa-capacidades-y-casos-de-uso-etapa3.png)

---

### 02 y 03 · Casos de Uso y Especificación Paso a Paso (`+1 Escenarios`)
- **Archivos:** [Flujo 1](./Documentacion/Arquitectura/0-escenarios/02-casos-de-uso/casos-de-uso-flujo-01-atraccion-y-primer-contacto.png) · [Flujo 2](./Documentacion/Arquitectura/0-escenarios/02-casos-de-uso/casos-de-uso-flujo-02-captura-simulacion-y-precalificacion.png) · [Flujo 3](./Documentacion/Arquitectura/0-escenarios/02-casos-de-uso/casos-de-uso-flujo-03-entrega-seguimiento-y-conversion.png) · [Especificación CU-08](./Documentacion/Arquitectura/0-escenarios/03-especificacion-casos-de-uso/especificaciones-casos-de-uso.md)
- **Qué destaca desde Seguridad:**
  - Los actores críticos (`SistemaCore`, `CRM`, `Comité de crédito`) solo intervienen en casos incluidos de **Nivel 3**, nunca expuestos directamente al `Prospecto`, y `CU 1.2.1.3` garantiza salida a un humano.
  - **Regla transversal `R1`:** Sin consentimiento aceptado (`F1: 20`), July jamás pide ni guarda datos personales (solo menú básico `F1·A5`).
  - **Regla transversal `R2`:** Si el titular retira su consentimiento en cualquier flujo, se registra `false`, se detiene la captura y se notifica al **Delegado de protección de datos**.
  - **Alternativos clave:** `F1·A3` (rechazo por firma HMAC inválida) y `F2·A11` / `F2·A12` (`A_REVISAR` pasa al Comité y `NO_APTO` ofrece revisión con asesor humano por **art. 20 LOPDP**).

---

### 04 · Modelo de Dominio (`Vista Lógica`)
- **Archivos:** [modelo-de-dominio-etapa3.png](./Documentacion/Arquitectura/1-vista-logica/04-modelo-de-dominio/modelo-de-dominio-etapa3.png) · [Guía DOM-02](./Documentacion/Arquitectura/1-vista-logica/04-modelo-de-dominio/modelo-de-dominio-etapa3.md)
- **Qué destaca desde Seguridad (Identificación de Activos):**
  - **`Prospecto`:** Datos personales (`nombres`, `cedula`, `telefono`, `correo`, `condicionSocio`) y evidencia legal de consentimiento (`consentimientoAceptado`, `versionAviso`, `fechaConsentimiento`).
  - **`SolicitudCredito`:** Datos financieros declarados (`ingresosMensuales`) e integridad del estado crediticio.
  - **`Colaborador`:** Atributos `rol` y `agencia` para aplicar mínimo privilegio, y asociación **`publica`** hacia tasas y reglas para auditar quién autorizó cada versión.

![Modelo de Dominio](./Documentacion/Arquitectura/1-vista-logica/04-modelo-de-dominio/modelo-de-dominio-etapa3.png)

---

### 05 y 06 · Diccionario de Datos y Diagrama de Clases UML (`Vista Lógica`)
- **Archivos:** [Diccionario CLS-01](./Documentacion/Arquitectura/1-vista-logica/05-diccionario-de-datos/diccionario-de-datos-etapa3.md) · [diagrama-de-clases-etapa3.drawio](./Documentacion/Arquitectura/1-vista-logica/06-diagrama-de-clases/diagrama-de-clases-etapa3.drawio) · [PNG](./Documentacion/Arquitectura/1-vista-logica/06-diagrama-de-clases/diagrama-de-clases-etapa3.png)
- **Qué destaca desde Seguridad:**
  - **4 métodos críticos de control:** `Canal.verificarAutenticidad()`, `Prospecto.registrarConsentimiento()`, `SistemaCore.validarCedula()` y `SistemaCore.consultarSocio()`.
  - **RBAC formalizado:** Enumeración `RolColaborador` con los **8 roles del panel** (`MARKETING`, `ADMINISTRADOR`, `PRODUCTOS_CREDITO`, `COMITE_CREDITO`, `JEFE_COMERCIAL`, `AGENCIA`, `PROTECCION_DATOS`, `ASESOR`).

---

### 07 y 08 · Diagramas de Secuencia (`Vista de Procesos`) y Robustez (`Vista Lógica`)
- **Archivos Secuencia:** [SEC-01 draw.io](./Documentacion/Arquitectura/2-vista-de-procesos/07-diagrama-de-secuencia/diagramas-de-secuencia-etapa3.drawio) · [Flujo 1 PNG](./Documentacion/Arquitectura/2-vista-de-procesos/07-diagrama-de-secuencia/diagrama-de-secuencia-flujo-01-atraccion-y-primer-contacto.png) · [Flujo 2 PNG](./Documentacion/Arquitectura/2-vista-de-procesos/07-diagrama-de-secuencia/diagrama-de-secuencia-flujo-02-captura-simulacion-y-precalificacion.png)
- **Archivos Robustez:** [ROB-01 draw.io](./Documentacion/Arquitectura/1-vista-logica/08-diagrama-de-robustez/diagramas-de-robustez-etapa3.drawio) · [Flujo 1 PNG](./Documentacion/Arquitectura/1-vista-logica/08-diagrama-de-robustez/diagrama-de-robustez-flujo-01-atraccion-y-primer-contacto.png)
- **Qué destaca desde Seguridad:**
  - En **Secuencia**, el fragmento **`alt A3`** del Flujo 1 corta el proceso antes de abrir conversación si falla la firma HMAC; y el fragmento **`alt A1` (paso `14a`)** del Flujo 2 ubica con precisión el hallazgo **`H1`**.
  - En **Robustez**, se comprueba la **defensa por fronteras (BCE)**: ningún actor accede directo a entidades; toda entrada atraviesa un **Borde** (`WhatsApp`, `Widget` o `PanelCooperativa`) y pasa por el control coordinador `Atender mensaje`.

---

### 09 y 10 · Linaje de Datos y Modelo Físico / DDL (`Vista Lógica / Datos`)
- **Archivos:** [Linaje LIN-01](./Documentacion/Arquitectura/1-vista-logica/09-linaje-de-datos/linaje-de-datos-july.md) · [Modelo DAT-01](./Documentacion/Arquitectura/1-vista-logica/10-modelo-de-datos/modelo-de-datos-july.md) · [Script SQL DAT-02](./Documentacion/Arquitectura/1-vista-logica/10-modelo-de-datos/modelo-de-datos-july.sql) · [ER draw.io DAT-03](./Documentacion/Arquitectura/1-vista-logica/10-modelo-de-datos/modelo-de-datos-july.drawio)
- **Tres controles criptográficos y de integridad en base de datos:**
  1. **Confidencialidad y búsqueda a ciegas:** Columnas `*_cifrado` (`AES-256-GCM`) + índices ciegos `cedula_indice` y `telefono_indice` (`HMAC-SHA256`) para buscar sin descifrar.
  2. **Veracidad trazable (`B-01` / `H4`):** Columna obligatoria `*_origen` (`DECLARADO`, `CORE`, `VERIFICADO_AGENCIA`) e inmutabilidad de reglas (`fn_configuracion_inmutable`).
  3. **Bitácora inalterable (`evento`):** Tabla de solo inserción encadenada con huellas **`SHA-256`** (`tg_evento_encadenar`, `tg_evento_inalterable`, `fn_evento_verificar()`).

---

### Vista de Desarrollo (Componentes) y Vista Física (Despliegue)
- **Archivos:** [componentes-july.png](./Documentacion/Arquitectura/3-vista-de-desarrollo/imagenes/componentes-july.png) · [despliegue-july.png](./Documentacion/Arquitectura/4-vista-fisica/imagenes/despliegue-july.png) · [Stack Cooperativa SAD-05](./Documentacion/Arquitectura/3-vista-de-desarrollo/stack_tecnologico_PJL.md) · [Vista de Desarrollo SAD-06](./Documentacion/Arquitectura/3-vista-de-desarrollo/vista-de-desarrollo-july.md)

![Diagrama de Componentes por Capas](./Documentacion/Arquitectura/3-vista-de-desarrollo/imagenes/componentes-july.png)

![Diagrama de Despliegue](./Documentacion/Arquitectura/4-vista-fisica/imagenes/despliegue-july.png)

- **En Componentes:** Seguridad gobierna el bloque **`Transversal`** (**WSO2 Identity Server 7.3** con los 8 roles y **MFA FIDO2**, **HashiCorp Vault**, logs sin PII y **DevSecOps**) y aplica las reglas **`L1` a `L5`**: entrada única por `WSO2 API Manager / Traffic Manager` (`L1`), enmascaramiento por rol en el `BFF`, **`MS-03` aislando al LLM sin permisos de escritura** contra *prompt injection*, **`MS-14` auditando eventos**, reválida del JWT interno en cada servicio (`L5`), salidas controladas por `AI Gateway` y `Micro Integrator` (`mTLS + OAuth 2.0`, `L4`), y un esquema aislado por servicio (`L2`).
- **En Despliegue:** Aislamiento físico por zonas de confianza: **DMZ** (solo `WAF` y `WSO2 Universal Gateway`), **Clúster Kubernetes** aislado con `NetworkPolicy` e imágenes firmadas con **Cosign**, y **Red interna de Datos** separada con **HashiCorp Vault** en alta disponibilidad y **Oracle TDE / RMAN**.

---

## 5. 💻 Implementación de Seguridad y DevSecOps en el Monorrepositorio

| Componente en código | Ruta en el repositorio | Función verificable |
|---|---|---|
| **Cifrado `AES-256-GCM` + Índice ciego `HMAC-SHA256`** | [`src/BuildingBlocks/July.BuildingBlocks.Security/Cifrado/CifradorColumna.cs`](./src/BuildingBlocks/July.BuildingBlocks.Security/Cifrado/CifradorColumna.cs) | Cifra PII con versión de llave (1B) + *nonce* (12B) + etiqueta (16B) para soportar rotación desde Vault y genera el hash de búsqueda sin descifrar. |
| **Pruebas unitarias criptográficas (5 tests)** | [`tests/BuildingBlocks/July.BuildingBlocks.UnitTests/Security/CifradorColumnaTests.cs`](./tests/BuildingBlocks/July.BuildingBlocks.UnitTests/Security/CifradorColumnaTests.cs) | Comprueba cifrado/descifrado, aleatoriedad de *nonce*, rotación `v1`→`v2`, rechazo ante alteración de 1 bit e índice ciego normalizado. |
| **JWT Interno *Zero Trust* (Regla `L5`) y 8 Roles** | [`src/BuildingBlocks/July.BuildingBlocks.Security/Jwt/DependencyInjection.cs`](./src/BuildingBlocks/July.BuildingBlocks.Security/Jwt/DependencyInjection.cs) · [`RolesPanel.cs`](./src/Services/Shared/July.Services.Shared/Seguridad/RolesPanel.cs) | `AddJulyJwtInterno()` valida firma, emisor, audiencia y *claims* (`roles`, `agencia`, `azp`) en cada microservicio; `TokensPrueba.cs` prueba permisos RBAC/ABAC. |
| **Bloqueo de secretos y PII ecuatoriana** | [`.gitleaks.toml`](./.gitleaks.toml) · [`scripts/verificar-secretos.sh`](./scripts/verificar-secretos.sh) | Reglas personalizadas en `pre-commit` y CI que bloquean llaves fuera de Vault, **cédulas ecuatorianas** y **celulares ecuatorianos**. |
| **Pipeline DevSecOps y Red K8s** | [`Jenkinsfile`](./Jenkinsfile) · [`_networkpolicy.tpl`](./deployments/helm/july-servicio/templates/_networkpolicy.tpl) | Etapa paralela `4. Seguridad` (`Gitleaks`, `Semgrep`, `Trivy`, `SonarQube`), verificador automático [`verificar-trazabilidad.py`](./Documentacion/Complementarios/revisiones/verificar-trazabilidad.py) (`V1–V8` en `OK`) y aislamiento de red pod a pod. |
