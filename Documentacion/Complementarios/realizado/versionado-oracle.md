# REA-08 · Versionado de configuración en Oracle

| Campo | Valor |
|---|---|
| Versión y fecha | 1.0 · 2026-12-28 |
| Estado | Borrador de Base de Datos · [SCRUM-53](https://coresystems-ia.atlassian.net/browse/SCRUM-53) · BD-E2.H1 |
| Deriva de | DAT-01 §7.5, DAT-02, CLS-01 Configuracion, PLA-02 y [REA-07](ddl-oracle-backend.md) |
| Rama local | `SCRUM-53-versionado-configuracion` sobre `SCRUM-49-ddl-oracle-esquemas@c250c41` |
| Alcance | Oracle Free 23-slim temporal, con las migraciones de Backend de `b7b11ce` y los complementos de SCRUM-49 |

## Qué protege la base

El [instalador](../../../scripts/versionado_oracle.py) usa los índices existentes de Backend y de SCRUM-49. Las expresiones CASE generan claves solo para las filas vigentes. Un segundo índice o restricción conserva la unicidad de la versión en la historia de cada clave.

| Propietario | Clave de negocio | Índices o restricciones de vigencia e historial | Detalles protegidos |
|---|---|---|---|
| MS02 | TIPO y CLAVE de plantilla, incluida CLAVE nula | UX_PLANTILLA_VIGENTE y UQ_PLANTILLA_VERSION | PLANTILLA_OPCION |
| MS08 | LINEA_CODIGO | UX_LINEA_VIGENTE y UQ_LINEA_VERSION | LINEA_PLAZO, LINEA_REQUISITO y LINEA_PALABRA_CLAVE |
| MS09, MS11, MS12 | TIPO de regla en su propio esquema | UX_REGLA_VIGENTE y UQ_REGLA_VERSION | REGLA_PARAMETRO de cada esquema |

Las [plantillas SQL](../../../deployments/configs/oracle/versionado/) aplican la regla de DAT-02. Una cabecera insertada solo admite UPDATE de VIGENTE. Se rechaza DELETE y cualquier UPDATE que incluya otra columna, incluso si le asigna su valor anterior. El instalador obtiene las columnas del diccionario en el momento de crear el trigger. Si cambia el modelo, hay que regenerarlo y volver a probarlo.

Cada propietario tiene su propia tabla temporal VERSION_EN_ALTA. El trigger de cabecera registra allí la clave nueva. Los detalles se pueden insertar en la misma transacción y quedan protegidos contra UPDATE y DELETE. Al confirmar se eliminan los marcadores. Una sesión distinta no comparte esos marcadores. Los cinco triggers de cabecera, siete de detalle y uno de simulación se crean con permiso temporal CREATE TRIGGER, que se revoca incluso si falla la instalación.

## Contrato de publicación

1. El servicio abre una transacción local y retira la vigencia de la versión anterior para la clave solicitada.
2. Inserta la nueva cabecera vigente y todos sus detalles en esa misma transacción.
3. Confirma el conjunto. Si hay conflicto de unicidad u otro error, revierte toda la transacción y vuelve a leer la versión vigente antes de decidir si reintenta.

El índice garantiza **como máximo una vigente**. La transacción completa mantiene una vigente al sustituir una versión. Un cambio aislado de VIGENTE a falso puede dejar la clave sin versión activa. DAT-02 permite ese cambio. El ensayo usa sesiones SQL independientes. Queda verificar con Backend el orden de sentencias de EF Core en MS08 y MS09, la transacción de MS02 y las rutas de MS11 y MS12 cuando estén disponibles.

MS07 conserva la referencia a la versión de línea y las condiciones del cálculo. El trigger rechaza reescribirlas. En MS06, CK_PRECALIFICACION_VERSION exige una versión con contenido cuando existe un resultado. El DDL de Backend ya exige el identificador de la regla. Una nueva evaluación de la solicitud puede reemplazar ambos datos. El ensayo cubre la conservación del resultado al publicar otra configuración, sin introducir un historial de reevaluaciones ni FK entre servicios.

## Reproducción y evidencia

Con los [prerrequisitos de SCRUM-49](ddl-oracle-backend.md#repetición-local-y-controles), ejecutar `make test-versionado-oracle` o usar Git Bash desde PowerShell en la raíz.

```powershell
& 'C:/Program Files/Git/bin/bash.exe' scripts/probar-oracle.sh --versionado
if ($LASTEXITCODE -ne 0) { throw 'Falló la prueba de SCRUM-53' }
Get-Content -Encoding utf8 artifacts/scrum-49/diferencias.txt
```

El [comando](../../../scripts/probar-oracle.sh) genera el SQL de Backend, inicia una base vacía sin publicar puertos y comprueba primero SCRUM-49. Después instala SCRUM-53 y carga datos ficticios. Al terminar retira el contenedor, su volumen anónimo y su red. La instalación está diseñada para una sola ejecución sobre una base desechable. El arranque compartido de July no ejecuta estos complementos.

| Criterio | Evidencia en Oracle |
|---|---|
| Concurrencia | En los cinco propietarios, una sesión dejó V1 sin confirmar. V$SESSION confirmó que la segunda esperaba a la primera. Al confirmar V1, el intento de publicar V2 recibió ORA-00001 del índice de vigencia esperado. |
| Inmutabilidad | Se rechazaron 10 operaciones de modificación mixta o borrado sobre cabeceras y 21 de modificación, borrado o alta tardía sobre detalles. Se comprobaron los códigos 20053, 20054 y 20055. |
| Sustitución e historial | En cada propietario, la reversión conservó V1 activa. Al confirmar el reemplazo quedaron V1 histórica y V2 vigente. Se rechazó reactivar V1 con V2 vigente. Con la vigencia retirada temporalmente, repetir V2 falló por la clave histórica. |
| Resultados | V2 modificó la tasa de línea de 0,1234 a 0,1567. MS07 mantuvo V1, la tasa original y el total sintético de 101,06. MS06 rechazó un resultado sin versión y conservó APTO con el identificador de regla y V1. La prueba verifica persistencia, sin evaluar la fórmula financiera. |
| Permisos | 13 triggers válidos y habilitados. Ningún usuario MS conservó CREATE TRIGGER. |

La [prueba de integración](../../../tests/Shared/Oracle/prueba_versionado.py) comprueba el bloqueo entre sesiones, los códigos Oracle y el estado de los datos. Las [seis pruebas unitarias](../../../tests/Shared/Oracle/test_versionado.py) cubren generación, validación de nombres y columnas, límite de propietarios, revocación ante fallo y detección de triggers inválidos.

El 2026-12-28, el comando completo terminó con código 0 sobre una instancia limpia. Se verificaron las 12 migraciones de nueve servicios, los ocho ensayos SQL de SCRUM-49 y las 61 diferencias de REA-07 v1.1. Se comprobó también el rechazo de cambios directos de versión y tasa en MS07. Los commits locales son `d1be145` para la instalación y `ebd7477` para la automatización.

## Límites y propuesta de PR

**SCRUM-53 · Proteger el contenido publicado y conservar las versiones usadas en resultados.** Revisar como PR dependiente de SCRUM-49. Incluir la prueba de concurrencia y la de reversión. El procedimiento de migración definitivo depende de PO-04 y del DBA. Mantener pendientes la revisión de las diferencias de REA-07 y la prueba de publicación desde los servicios.

La protección ensayada cubre el DML ordinario sobre las tablas de negocio. Antes del despliegue, separar al propietario de las cuentas de ejecución y restringir el acceso directo a VERSION_EN_ALTA, al DDL y a la escritura mediante localizadores LOB. Validar con Backend la fuente de tasas entre MS08.LINEA_TASA y MS02.PARAMETRO. Esas tablas adicionales quedan fuera del alcance de configuración de DAT-02.

Pasaron 14 pruebas de Python, 15 de .NET sobre los binarios existentes y CSharpier en 50 archivos. La compilación estricta de la solución local falla por NU1903 en Microsoft.Bcl.Cryptography 10.0.2 y YamlDotNet 18.1.0. Se mantienen los controles activos. El [Jenkinsfile](../../../Jenkinsfile) anuncia la configuración de SonarScanner pendiente de PO-05. Falta obtener el resultado del Quality Gate de SonarQube.
