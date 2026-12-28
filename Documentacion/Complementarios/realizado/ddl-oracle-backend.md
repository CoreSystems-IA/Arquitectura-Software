# REA-07 · Contraste del DDL de Backend con el modelo de July

| Campo | Valor |
|---|---|
| Versión y fecha | 1.1 · 2026-12-28 |
| Estado | Borrador de Base de Datos · SCRUM-49, BD-E1.H1 |
| Deriva de | DAT-01 v1.2 §7.5, DAT-02 v1.1, SAD-05 §6.2, PLA-02 y REA-06 |
| Relaciones | SAD-03, SAD-07 PO-04 y PO-09, PLA-06, PLA-07, SCRUM-50 y SCRUM-52 |

## Resultado actualizado · 1.1

Se repitió la instalación en un Oracle aislado con los mismos doce cambios de Backend. Se superaron ocho ensayos SQL y ocho pruebas del comparador. El inventario actual incluye **236 columnas, 18 FK locales, 121 índices válidos y 61 diferencias**. El detalle de la primera ejecución se conserva abajo para comparar.

- MS10 ya incluye FECHA_RECORDATORIO opcional con zona e índice. La restricción compara su instante UTC con FECHA_HORA, almacenada en UTC por FechaUtc. Se probó una sesión en +03:00 y un recordatorio en −05:00. Se aceptó el segundo anterior y se rechazó el instante de la cita. No se modificaron la clave de horario ni el conversor.
- MS02 conserva NUMBER(10) en los tres campos ORDEN de opciones y adjuntos. El límite superior de SMALLINT de DAT-02 se combina con la positividad de Backend. Las tres restricciones están habilitadas y validadas. Se probó 32767 y se rechazó 32768 en PLANTILLA_OPCION. Las diferencias físicas siguen visibles.
- El comparador falla si falta un importe o tasa NUMERIC, se altera su precisión o escala, o desaparece una relación interna. Para la agencia de una cita se acepta la FK directa o la ruta completa por HORARIO_AGENCIA. Se sigue informando el cambio estructural.

Quedan dos columnas ausentes de MS04, 14 adicionales, 3 tablas adicionales, 37 variaciones de tipo, 2 de nulabilidad y 3 diferencias de FK. No se dedujo la identidad del aviso a partir de VERSION_AVISO. Las decisiones compartidas del informe inicial siguen pendientes salvo la incorporación del recordatorio.

## Primera ejecución · 1.0

Se compararon los modelos de `origin/main@3019dda` con las 12 migraciones de `origin/SCRUM-9-backend-flujo-2@b7b11ce`. Esa rama incluye el flujo 1. La rama local `SCRUM-49-ddl-oracle-esquemas` parte de `SCRUM-50-referencias-entre-esquemas@882a4b9`. No se incorporó código de Backend a la rama de BD.

El [generador](../../../scripts/generar-ddl-backend.py) compila los nueve proyectos en una carpeta temporal con advertencias como errores. Obtiene el SQL mediante las fábricas de diseño y `dotnet ef migrations script`. Dos generaciones de los nueve archivos coincidieron byte a byte. El commit fijado hace reproducible el ensayo y debe revisarse cuando cambie Backend. Los SQL generados son descartables.

Oracle Free `23-slim` recibió el SQL como propietario de cada esquema. Se aplicaron después los [complementos de prueba](../../../deployments/configs/oracle/ddl/), fuera de la carpeta de inicialización. Ninguno se ejecuta durante el arranque normal. Para integrar estos cambios hay que trasladar los complementos aceptados a la vía elegida en PO-04 y retirar su aplicación separada. No ejecutar estos scripts sobre un volumen de desarrollo con migraciones ya aplicadas.

| Medida | Resultado en FREEPDB1 temporal |
|---|---|
| Migraciones originales | 12 identificadores en 9 historiales, iguales a los generados |
| Modelo integrado en main | 26 tablas lógicas de DAT-02. Al distribuir las dos tablas de reglas en tres propietarios se obtienen 30 tablas físicas. Se encontraron las 30. |
| Objetos adicionales | 3 tablas de Backend, 18 de mensajería y 9 de historial. Total de 60 tablas con PK. MS03 no tiene cuenta. |
| Restricciones | 18 FK locales habilitadas y validadas, cero FK entre esquemas, 120 índices válidos. Sin objetos inválidos. |
| Comparación | 235 columnas de 33 tablas de aplicación frente a 207 esperadas en 30 tablas. Se excluyeron INBOX, OUTBOX e historial EF. |
| Operación | Red interna sin puertos publicados, credenciales efímeras y volumen anónimo propio. No se aplicó DDL a la instancia de desarrollo. |

## Hallazgos por propietario

| Servicio | Resultado y decisión pendiente |
|---|---|
| MS01 | Se reutilizó CAMPANA. El proveedor eligió NVARCHAR2 para código y nombre. |
| MS02 | Se reutilizaron las seis tablas previstas. PARAMETRO ya figura en las versiones DAT de Backend, todavía ausente de main. CONVERSACION agrega LINEA_PROPUESTA, NECESIDAD, NUMERO_SEGUIMIENTO, VERSION y VERSION_AVISO. MENSAJE.CONTENIDO y PLANTILLA_MENSAJE.CLAVE admiten nulos. Acordar cómo representar los valores vacíos de PostgreSQL y verificar las claves de plantilla antes de exigir NOT NULL. |
| MS04 | PROSPECTO recibe CANAL y VERSION_AVISO. Faltan ID_AVISO_PRIVACIDAD y TIPO_AVISO. El comando RegistrarConsentimiento recibe una versión. No inferir el UUID a partir de ese texto. Definir con MS02, MS04 y Seguridad la referencia inequívoca al aviso publicado y la transición de datos existentes. Se mantienen los índices sobre CEDULA_INDICE y TELEFONO_INDICE. No se verificó cifrado ni TDE. |
| MS05 | La inicial solo cubre ocho columnas. Se ensayaron las once restantes de LEAD para prioridad, asesor y asignación, reglas, reactivación, CRM y cierre. Se probaron restricciones y los índices de asesor y pendientes de CRM. Antes de integrar, comprobar filas históricas que no tengan asesor o motivo de cierre. |
| MS06 | Se reutilizaron Inicial, SimulacionElegida y Precalificacion. Se ensayaron SOLICITUD_DOCUMENTO con FK interna y TIPO_REGLA_PRECALIFICACION. Backend agrega ID_PROSPECTO, LINEA_CODIGO, SIMULACION_ELEGIDA_EN y VERSION_REGLAS. La relación compuesta de la simulación elegida sigue requiriendo validación por servicio según PLA-07. |
| MS07 | SIMULACION conserva la precisión de importes y tasa. Agrega LINEA_CODIGO y LINEA_VERSION. El ensayo verificó decimales, el instante UTC y el rechazo de un total incorrecto. No evalúa la fórmula financiera. |
| MS08 | Cinco tablas de catálogo, más LINEA_TASA. Conciliar esta última con el parámetro de tasa de MS02 y la tasa histórica antes de decidir la fuente de publicación. |
| MS09 | Se reutilizaron REGLA_NEGOCIO y REGLA_PARAMETRO de precalificación. Sin duplicar su migración. |
| MS10 | CITA agrega VERSION y carece de FECHA_RECORDATORIO. Su FK compuesta apunta a HORARIO_AGENCIA y de allí a AGENCIA. Se conserva la unicidad del horario. El conversor FechaUtc de Backend normaliza a UTC y guarda TIMESTAMP(7), sin el desplazamiento original. Acordar con Backend si se mantiene la normalización o se migra el par de columnas a TIMESTAMP WITH TIME ZONE. Actualizar ambas claves de forma coordinada. |
| MS11 y MS12 | Se ensayaron las dos copias locales de reglas, restringidas por tipo. MS12 también recibió COLABORADOR, ASESOR_COMERCIAL y ASESOR_LINEA. Se conserva la FK de autor de regla solo en MS12. Pendientes inmutabilidad, concurrencia y proyecciones. |
| MS14 | Se probó EVENTO con identidad, índices y restricciones básicas. El propietario de SCRUM-51 recibió ORA-01031. Conceder CREATE SEQUENCE solo durante la creación y revocarlo después permitió insertar y generar la identidad. La protección append-only y la cadena corresponden a SCRUM-54. |
| MS13 y QUARTZ | Fuera de las 26 tablas de referencia. Pendientes contrato de notificaciones y versión aprobada del almacén de Quartz. |

## Interpretación del informe

Las **62 diferencias** se distribuyen en 37 de tipo, 14 columnas adicionales, 3 columnas ausentes, 2 diferencias de nulabilidad, 3 tablas adicionales y 3 diferencias de relaciones. De los 37 cambios de tipo, 31 son NVARCHAR2 o NCLOB frente a VARCHAR2 o CLOB. Las demás son anchura numérica, la representación de consentimiento y la fecha de cita. Evaluar juego de caracteres y semántica de longitud con el DBA antes de cambiar tipos.

El comparador contrasta nombres, propietarios, nulabilidad declarada, tipos básicos con mapeo y extremos de FK. No certifica equivalencia de todas las expresiones CHECK, valores predeterminados, longitud en bytes frente a caracteres, tipos de enumeraciones ni comportamiento de borrado. Los conteos de PLA-07 reflejan el modelo lógico. La ruta de cita por horario explica la FK local adicional en Oracle.

## Repetición local y controles

Desde la raíz con Docker Desktop, Git Bash, OpenSSL, Python 3.13, .NET 10, las herramientas restauradas y el commit de Backend disponible, ejecutar `make test-ddl-oracle`. En PowerShell sin Make usar el equivalente siguiente.

```powershell
& 'C:/Program Files/Git/bin/bash.exe' scripts/probar-oracle.sh --ddl
if ($LASTEXITCODE -ne 0) { throw 'Falló la prueba de SCRUM-49' }
Get-Content -Encoding utf8 artifacts/scrum-49/diferencias.txt
```

Para repetir solamente las pruebas unitarias del comparador usar `py -B -X utf8 tests/Shared/Oracle/test_ddl.py -v`. Los SQL y el informe se generan en `artifacts/scrum-49/`, ignorado por Git. El comando de prueba falla ante errores de ejecución, discrepancias de historial, tablas ausentes, objetos inválidos, FK cruzadas o fallos de las pruebas de integridad. Las diferencias de contrato quedan en el informe. **Una ejecución correcta no autoriza el despliegue**.

Los seis ensayos SQL se ejecutaron con datos ficticios y ROLLBACK. Pasaron las seis pruebas unitarias del comparador y las 15 pruebas .NET de la solución local previamente compilada. CSharpier revisó 50 archivos. La compilación estricta de la solución de main sigue bloqueada por NU1903 en Microsoft.Bcl.Cryptography 10.0.2 y YamlDotNet 18.1.0. Backend ya incluye ajustes para ambas referencias. Coordinar su integración en vez de replicar el cambio. El Jenkinsfile actual solo anuncia la configuración pendiente del escáner. No hay resultado de SonarQube acreditado.

El 2026-12-28 se repitió el flujo completo con Git Bash y `scripts/probar-oracle.sh --ddl` sobre una segunda instancia limpia. Terminó con código 0 y reprodujo las 235 columnas, 18 FK y 62 diferencias. La prueba no requiere iniciar RabbitMQ, Redis ni Vault. Los commits locales de implementación son `b473280` (DDL y pruebas SQL) y `dd61213` (generación y comparación).

## Descripción propuesta del PR

**SCRUM-49 · Ensayar el DDL de Oracle por servicio con las migraciones de Backend.** Genera los artefactos de la revisión fija, prueba los complementos y compara el diccionario con DAT-01 y DAT-02. Requiere revisión de Backend en MS02, MS04, MS05, MS06, MS08 y MS10, decisión del DBA en PO-04 y validación de Arquitectura y Seguridad. PR dependiente de SCRUM-50. Mantener abierta la historia hasta resolver las diferencias de contrato y verificar el mecanismo de migración aprobado.
