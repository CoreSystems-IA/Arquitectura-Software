# REA-09 · Bitácora de eventos de MS14 en Oracle

| Campo | Valor |
|---|---|
| Versión y fecha | 1.0 · 2026-12-28 |
| Historia | [SCRUM-54](https://coresystems-ia.atlassian.net/browse/SCRUM-54) · BD-E2.H2 · Base de Datos |
| Estado | Borrador probado en Oracle Free 23-slim aislado. Pendiente de integración. |
| Referencias | DAT-01 B-03 y B-04, DAT-02 §8, SAD-03 MS14, PLA-02, [REA-07](ddl-oracle-backend.md) y [REA-08](versionado-oracle.md) |
| Rama | `SCRUM-54-bitacora-eventos` sobre `SCRUM-53-versionado-configuracion` |
| Commits | `383b61e` para SQL y permisos, `57eb942` para las pruebas y su automatización |

## Revisión de Backend

En las ramas Backend, SCRUM-8 y SCRUM-9 revisadas, [MS14](../../../src/Services/Ms14.Auditoria/README.md) solo tiene su definición de servicio. La revisión `b7b11ce` usa MessageId en Publicacion e IdempotentConsumer. Se reutiliza la [tabla EVENTO de SCRUM-49](../../../deployments/configs/oracle/ddl/MS14.sql) sin copiar migraciones, crear otro consumidor ni cambiar contratos de mensajería.

La propuesta agrega ID_ENTREGA (RAW de 16 bytes) para el identificador estable de entrega de la aplicación. El índice único combina entrega, entidad, identificador de entidad y atributo. Un mismo mensaje de origen puede causar varios cambios. Un reintento del mismo cambio recibe ORA-00001. Antes de integrar, acordar el mapeo de MessageId, la representación binaria de los UUID y si una entrega puede cambiar dos veces el mismo atributo. El consumidor debe distinguir el conflicto de UQ_EVENTO_ENTREGA de otros errores y verificar la entrega antes de reconocerla.

## Acceso e integridad

- [INGESTA](../../../deployments/configs/oracle/bitacora/ingesta.sql) concede a ROL_MS14_INGESTA solo EXECUTE en REGISTRAR_EVENTO. El consumidor controla la transacción. El procedimiento limita los metadatos a identificadores y el trigger sustituye los valores por `[RESERVADO]` salvo una lista reducida de estados de prueba. Los nulos se conservan. Validar el catálogo con Seguridad y Backend antes de ampliarlo. Los IDs de origen siguen siendo datos vinculables y requieren control de acceso y retención.
- [CADENA](../../../deployments/configs/oracle/bitacora/cadena.sql) rechaza UPDATE y DELETE en EVENTO y TRUNCATE de EVENTO o EVENTO_CABEZA. La fila única de cabecera serializa las inserciones hasta COMMIT o ROLLBACK. El contador de la cadena se revierte con la operación. La identidad de Oracle puede tener saltos.
- El trigger usa STANDARD_HASH con SHA256 sobre el prefijo `JULY-54-v1:` y los campos en el orden de FN_EVENTO_HASH. Cada valor lleva su longitud en bytes UTF-8 seguida de dos puntos. El nulo se codifica como `-:`. Los RAW se codifican en hexadecimal y la fecha en UTC con microsegundos y calendario gregoriano. Este formato de Oracle incluye también ID_EVENTO e ID_ENTREGA. No hay equivalencia binaria con el ejemplo PostgreSQL de DAT-02.
- ROL_MS14_VERIFICACION solo recibe EXECUTE en FN_EVENTO_VERIFICAR. La función recorre una instantánea de la cabecera y las filas ordenadas, compara posiciones, enlaces y huellas y comprueba el último elemento. Devuelve 0 si todo coincide o la primera posición sospechosa. La consulta de verificación es de solo lectura.

```sql
SELECT ms14.fn_evento_verificar() AS primera_inconsistencia FROM dual;
```

Una cadena almacenada con su cabecera en el mismo esquema tiene un límite. Un administrador capaz de cambiar ambos objetos puede reescribir el historial. Para obtener evidencia independiente se requiere custodiar puntos de control fuera del esquema. El propietario queda reservado para migraciones. El procedimiento y la función separan a los dos roles de las tablas y de los localizadores CLOB.

## Pruebas reproducibles

Con los [prerrequisitos de SCRUM-49](ddl-oracle-backend.md#repetición-local-y-controles), usar `make test-bitacora-oracle`. En PowerShell sin Make, ejecutar desde la raíz lo siguiente.

```powershell
py -B -X utf8 tests/Shared/Oracle/test_bitacora.py
if ($LASTEXITCODE) { throw 'Fallo en los controles de MS14' }
& 'C:/Program Files/Git/bin/bash.exe' scripts/probar-oracle.sh --bitacora
if ($LASTEXITCODE) { throw 'Fallo en la prueba integrada de Oracle' }
```

Este ensayo requiere una base desechable con EVENTO vacía. La [prueba de integración](../../../tests/Shared/Oracle/prueba_bitacora.py) crea dos cuentas de prueba sin contraseña para acceder por proxy. Los privilegios de creación de vistas, procedimientos y triggers se retiran después de instalar. El ensayo de corrupción deshabilita temporalmente el trigger de DML en la base aislada, revierte cada cambio, lo habilita en un bloque de limpieza y vuelve a comprobar el rechazo de DELETE. No ejecutar estas pruebas sobre datos persistentes.

| Criterio | Resultado observado en Oracle |
|---|---|
| Solo inserción | UPDATE y DELETE rechazados con ORA-20062. TRUNCATE rechazado con ORA-20063 en ambas tablas. Los roles no pudieron leer ni cambiar las tablas directamente. |
| SHA-256 y verificación | La primera huella coincidió con el cálculo independiente de Python. La verificación devolvió 0 con zona −05:00 y también al variar el calendario y los separadores numéricos. |
| Duplicados y minimización | Se rechazó el reintento. Un segundo atributo de la misma entrega fue aceptado con valores enmascarados. |
| Concurrencia | V$SESSION confirmó que un escritor esperaba al otro. Tras una reversión y dos altas concurrentes se observaron las posiciones 1, 2, 3 y 4 sin saltos. |
| Detección de alteraciones | Se detectaron en ensayos separados el cambio de método en 2, el enlace perdido en 3 y la pérdida de la última fila en 4. Tras revertir, la función volvió a devolver 0 y los tres triggers quedaron habilitados. |

## Propuesta de PR y dependencias

**SCRUM-54 · Proteger y verificar la bitácora de MS14 en Oracle.** Revisar sobre SCRUM-53, que aporta el ensayo de versionado y la sincronización de sesiones. SCRUM-49 aporta la tabla. El despliegue depende de PO-04, la definición de roles por el DBA, los acuerdos de mensajería y la política de minimización. Para una tabla con filas existentes se necesita una migración específica antes de exigir ID_ENTREGA. La prueba no cambia el arranque de July ni acredita la integración del consumidor con RabbitMQ.

La base de las ramas de BD reutiliza las cuatro líneas de `6ba7b77` de Backend en `3665ae7`. Se resolvió el bloqueo NU1903 registrado en REA-07 y REA-08. Pasaron la compilación estricta, las tres pruebas de dependencias, las 15 pruebas de .NET y las 21 pruebas unitarias de Python. El Jenkinsfile todavía anuncia SonarScanner como pendiente de PO-05. Falta una ejecución efectiva de SonarQube.
