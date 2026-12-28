# REA-11 · Cifrado de identidad en MS04

| Campo | Valor |
|---|---|
| Versión y fecha | 1.0 · 2026-12-28 |
| Historia | [SCRUM-56](https://coresystems-ia.atlassian.net/browse/SCRUM-56) · BD-E3.H1 · Borrador probado en laboratorio |
| Rama propia | `SCRUM-56-cifrado-datos-personales` desde `origin/SCRUM-55-proyecciones-lectura@3da29f6` |
| Commits | `010afdf` para la interfaz de MS04 y los permisos de Vault, `c0d2454` para el ensayo de integración |
| Deriva de | SAD-02, INF-05, DAT-01, DAT-02, PLA-02 y [REA-07](ddl-oracle-backend.md) |

## Trabajo reutilizado

La rama de [Seguridad en 3cbcda3](https://github.com/CoreSystems-IA/Arquitectura-Software/blob/3cbcda3/Seguridad.md) define el cifrado por columna, la búsqueda por índice ciego y el uso de Vault. El [cifrador compartido](../../../src/BuildingBlocks/July.BuildingBlocks.Security/Cifrado/CifradorColumna.cs) coincide con el de Backend. Cada sobre contiene un byte de versión, 12 de nonce, 16 de etiqueta y el contenido cifrado. El proveedor de configuración existente exige llaves de 32 bytes.

[Backend en b7b11ce](https://github.com/CoreSystems-IA/Arquitectura-Software/tree/b7b11ceea09434e1842ff436177f25fb941e5f43/src/Services/Ms04.Prospectos) ya usa conversores de EF Core, calcula los índices al guardar y consulta el teléfono de WhatsApp por índice. La prueba genera su migración con el mecanismo de SCRUM-49. Reutiliza PROSPECTO, los índices de cédula y teléfono y las restricciones que vinculan el origen, el valor y el índice. El alcance de BD complementa la búsqueda de cédula y la renovación de identidad sin cambiar esos archivos.

## Interfaz y límites de acceso

El [complemento SQL](../../../deployments/configs/oracle/cifrado/MS04.sql) se instala con el propietario después de las migraciones en la base desechable. El ejecutor retira CREATE PROCEDURE y CREATE VIEW al terminar. Ninguna llave se almacena en PROSPECTO.

| Acceso propuesto | Permisos comprobados |
|---|---|
| ROL_MS04_BUSQUEDA | Solo EXECUTE en BUSCAR_POR_CEDULA. Recibe el HMAC en RAW(32) y devuelve un cursor de IDs y máscaras. La consulta admite más de una coincidencia. La cuenta no lee la tabla ni la vista de sobres. |
| ROL_MS04_IDENTIDAD | INSERT limitado por columnas, SELECT de ID y sobres en V_IDENTIDAD_CIFRADA y EXECUTE de RENOVAR_IDENTIDAD. La renovación compara los dos sobres leídos antes de actualizar. Una escritura obsoleta falla con ORA-20082. |
| Lector de Vault | La [política de prueba](../../../deployments/configs/oracle/cifrado/lectura-ms04.hcl) permite leer exclusivamente la ruta de cifrado de MS04 en KV v2. Se verificaron lectura en esa ruta y denegación en la de MS05. |

El cliente envía parámetros binarios enlazados. La aplicación calcula el HMAC-SHA256 con la normalización ya definida por Backend. La rutina de búsqueda utiliza CEDULA_INDICE y omite los sobres, las huellas y el texto personal en la respuesta. Las restricciones comprueban longitudes estructurales. La autenticidad del sobre y la correspondencia del índice con el dato se verifican en la aplicación.

## Evidencia y reproducción

Ejecutar `make test-cifrado-oracle` desde la raíz. En PowerShell sin Make se pueden ejecutar ambos comandos directamente.

```powershell
py -X utf8 -B tests/Shared/Oracle/test_cifrado.py
if ($LASTEXITCODE) { throw 'Fallaron los controles de aislamiento' }
py -X utf8 -B tests/Shared/Oracle/prueba_cifrado.py
if ($LASTEXITCODE) { throw 'Falló la prueba de MS04' }
```

Se necesita Docker Desktop, Python 3.13, Git con la revisión de Backend disponible, .NET 10 y dotnet-ef restaurado. El [ejecutor](../../../tests/Shared/Oracle/prueba_cifrado.py) crea una instancia de Oracle con volumen anónimo y puerto aleatorio de localhost. Separa la cartera TDE en memoria y usa Vault 1.20 de desarrollo sin red externa ni publicación de puertos. Los secretos son efímeros. El cliente recibe por entrada estándar la sección Cifrado leída con el token restringido. El ensayo usa un [cliente .NET](../../../tests/Shared/Oracle/Cifrado/Program.cs) con ODP.NET y las clases compartidas. El arranque normal de July queda intacto.

- Oracle AI Database 26ai Free 23.26.4.0.0, imagen `gvenzl/oracle-free:23-slim`. La cartera pasó de NOT_AVAILABLE a OPEN. Se creó JULY_MS04 cifrado antes de ejecutar la migración. Se verificaron AES256 y estado NORMAL en los segmentos de PROSPECTO, IX_PROSPECTO_CEDULA e IX_PROSPECTO_TELEFONO.
- El cliente escribió una identidad sintética con V1, leyó y descifró ambos campos. El HMAC normalizado devolvió el identificador correcto y solo máscaras. Una búsqueda diferente devolvió cero filas.
- La segunda versión de Vault conservó la llave de lectura anterior e incorporó V2. Se volvieron a cifrar ambos campos. Se comprobó el cambio de los sobres y la conservación de la búsqueda. La llave del índice permanece estable de acuerdo con IProveedorLlaves. Su sustitución requiere una reindexación coordinada.
- Se rechazaron la consulta con 31 bytes, el índice y el sobre truncados, la renovación obsoleta y los accesos directos del lector. El [ensayo SQL](../../../tests/Shared/Oracle/MS04_cifrado.sql) revierte los cambios de prueba.

El DBA puede contrastar las tres ubicaciones en la PDB sin consultar datos de clientes. La comprobación del ejecutor también exige una cartera abierta y los tres segmentos presentes.

```sql
SELECT s.segment_name, s.tablespace_name, t.encrypted, e.encryptionalg, e.status
FROM dba_segments s
JOIN dba_tablespaces t ON t.tablespace_name = s.tablespace_name
JOIN v$tablespace v ON v.name = t.tablespace_name
JOIN v$encrypted_tablespaces e ON e.ts# = v.ts# AND e.con_id = v.con_id
WHERE s.owner = 'MS04'
  AND s.segment_name IN ('PROSPECTO', 'IX_PROSPECTO_CEDULA', 'IX_PROSPECTO_TELEFONO');
```

## Propuesta de PR y dependencias

**SCRUM-56 · Validar la protección de identidad de MS04 con Vault y TDE.** Revisar como PR dependiente de SCRUM-55. Coordinar con Backend la llamada al procedimiento de consulta y la operación de renovación. Revisar con Seguridad la identidad de servicio, la entrega por Vault Agent, la recarga del proveedor singleton y la retirada de versiones anteriores. El cliente se reinicia entre versiones. El ensayo no prueba recarga en caliente ni el servicio HTTP completo.

El DBA debe validar la [edición y las condiciones de uso de TDE](https://docs.oracle.com/en/database/oracle/oracle-database/26/dblic/Licensing-Information.html), el mecanismo de PO-04, los datos históricos, la custodia y recuperación de la cartera y las copias de seguridad. La cartera efímera y Vault de desarrollo sirven solo para ensayos. En un entorno persistente, ensayar recuperación y conservación de llaves antes de migrar datos. Para cambios de versión consultar las [operaciones y el control de concurrencia de KV v2](https://developer.hashicorp.com/vault/api-docs/secret/kv/kv-v2). El resultado de SonarQube depende de la configuración de Jenkins y PO-05.
