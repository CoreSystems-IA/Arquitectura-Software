# REA-06 · Oracle local y pruebas de aislamiento

| Campo | Valor |
|---|---|
| Versión y fecha | 1.0 · 2026-12-27 |
| Estado | Borrador de Base de Datos · SCRUM-51, BD-E1.H3 de PLA-02 |
| Deriva de | SAD-07 §10.1, SAD-05 L2, DAT-01 §7.5, INF-05 e INF-06 |
| Relaciones | SCRUM-26, SCRUM-27, SCRUM-49, SCRUM-50 y SCRUM-52 |

### Alcance

Trabajo local autorizado por el responsable de BD. La aprobación general de 0-B y 0-C sigue pendiente de Arquitectura. La revisión de Jira encontró SCRUM-49 a SCRUM-58 en «Por hacer». No se cambiaron estados. La base es `origin/main` en `3019dda`. La rama `origin/BaseDatos` conserva cinco commits propios frente a trece de main. No se ha fusionado.

### Arranque y permisos

Seguir el [procedimiento de Compose para Windows](../../../deployments/docker-compose/README.md#oracle-local--scrum-51). El override se mantiene local porque no se ha determinado la causa del archivo SYSAUX incompleto. Compose, Aspire y OracleFixture mantienen la imagen compartida. El override de Compose no se propaga a los otros dos. No usar esos lanzadores sobre esta instalación.

El script [01-usuarios.sh](../../../deployments/configs/oracle/init/01-usuarios.sh) se monta en solo lectura y se ejecuta al crear la base. Requiere una clave de una línea sin comillas dobles. Desactiva la sustitución de variables de SQL*Plus y evita imprimir la sentencia que contiene la clave. El healthcheck de la imagen se complementa con la conexión efectiva a FREEPDB1 de los 13 servicios con estado y QUARTZ. MS03 no tiene usuario.

| Identidad | Uso y límites |
|---|---|
| Propietario local nuevo | CREATE SESSION y CREATE TABLE, cuota de 100 MiB en USERS como límite inicial de desarrollo. Sin roles ni permisos sobre objetos de otro servicio. La prueba exige estos valores. |
| Propietario de migración | El DBA deberá revisar el DDL y habilitar solo los permisos adicionales necesarios por esquema, por ejemplo vistas, procedimientos y triggers. Controlar el acceso al propietario fuera del proceso del servicio. |
| Ejecución | Pendiente de PO-04 y del DDL. El DBA y Seguridad deben separar la identidad de ejecución, sin DDL, con permisos sobre objetos concretos, solo INSERT en la bitácora cuando corresponda. Vault entregará credenciales independientes. |

El secreto de esquema compartido de Compose se limita a desarrollo. Permite autenticarse como otro propietario si se conoce la clave. Las pruebas miden autorización SQL para una sesión autenticada. No certifican separación de secretos ni sustituyen pruebas con usuarios de ejecución. Cambiar el archivo de inicio o el .env no actualiza un volumen existente. No ejecutar manualmente el inicializador sobre él.

### Pruebas reproducibles desde la raíz

- Lectura en el contenedor existente desde Git Bash. Ejecutar `docker exec -i july-oracle-1 bash -s < scripts/verificar-oracle.sh`. Revisa estado y privilegios, conexiones, roles, permisos de objetos y FK entre esquemas. Informa permisos DDL adicionales heredados y cuotas ilimitadas.
- Instalación nueva con `make test-oracle` o `bash scripts/probar-oracle.sh` desde Git Bash con Docker y OpenSSL. Usa secretos efímeros y una instancia sin red externa, sin puertos y con un volumen anónimo. Cada usuario crea una tabla de prueba. Cada par dirigido debe rechazar SELECT e INSERT. Se reinicia únicamente ese contenedor y se verifican de nuevo filas, conexiones y permisos. Al terminar se retira únicamente la instancia temporal con su volumen.
- En DBeaver con SYSTEM sobre FREEPDB1 se puede repetir el inventario sin consultar datos personales.

```sql
SELECT u.username, u.account_status,
       (SELECT COUNT(*) FROM dba_tables t WHERE t.owner = u.username) tablas,
       (SELECT COUNT(*) FROM dba_constraints c WHERE c.owner = u.username) restricciones,
       (SELECT COUNT(*) FROM dba_sys_privs p WHERE p.grantee = u.username) privilegios
FROM dba_users u
WHERE REGEXP_LIKE(u.username, '^MS[0-9]{2}$|^QUARTZ$')
ORDER BY u.username;
```

### Evidencia y pendientes

- Prueba aislada superada con `23-slim`, una red Docker interna y un volumen anónimo. Sin interfaz de red externa al loopback el arranque falló con ORA-00600 y ORA-29701. Con la red interna se comprobaron 14 conexiones, 14 filas propias y 182 pares dirigidos con SELECT e INSERT denegados antes y después del reinicio (728 denegaciones en total). La prueba terminó con código 0 y retiró sus recursos.
- Volumen `july_oracle-datos`, imagen `23-slim`, PDB en READ WRITE. 14 cuentas OPEN y 14 conexiones válidas. Cero objetos, restricciones, roles y privilegios directos sobre objetos ajenos. Cada cuenta conserva los dos permisos base más CREATE SEQUENCE, CREATE VIEW, CREATE TRIGGER y CREATE PROCEDURE, con cuota ilimitada en USERS. La ausencia de FK en una base vacía no valida SCRUM-50.
- Redis respondió PONG y Vault estaba inicializado y sin sellar en modo de desarrollo. SAD-05 indica Redis 7 y Compose usa 8-alpine. Resolver con Arquitectura y Seguridad. Los puertos de la configuración actual escuchan en todas las interfaces, revisar el alcance con Seguridad antes de usar una red compartida.
- **Bloqueo del arranque conjunto.** RabbitMQ salió con código 1 al importar definiciones sin el virtual host `/`. El archivo `deployments/configs/rabbitmq/definitions.json` lo referencia sin declararlo. El responsable de infraestructura debe validar la creación del virtual host y los permisos del usuario, la carga de exchanges y cola, y repetir el arranque completo. El archivo y el contenedor se preservaron.
- Windows sin GNU Make. Se verificó Compose con override y se arrancó solo Oracle con `--no-recreate`. CSharpier revisó 50 archivos, se superaron las 15 pruebas .NET, las 3 específicas de dependencias y las reglas de trazabilidad disponibles. La compilación estricta falla por NU1903 en Microsoft.Bcl.Cryptography 10.0.2 y YamlDotNet 18.1.0. Elevar a los dueños de Seguridad y Aspire. El Jenkinsfile deja la ejecución del escáner SonarQube pendiente de PO-05. No consta resultado del servidor.

### Descripción propuesta del PR SCRUM-51

Limitar los privilegios iniciales en Oracle Free y verificar las conexiones al levantar la infraestructura. Añadir prueba aislada de persistencia y accesos denegados y un override opcional para Make. Revisar con Arquitectura y Seguridad el límite local, la separación de identidades y la compatibilidad de las migraciones antes de integrar. No reasigna permisos en instalaciones existentes.
