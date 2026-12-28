#!/bin/bash
# Usuarios de Oracle de July (SAD-07, paso 0-B.3): un esquema por microservicio con estado y uno para
# Quartz.NET. Cada servicio entra solo a su esquema y no recibe permisos sobre los demás (regla L2 de
# SAD-06). MS-03 (comprensión) no guarda estado y no tiene esquema.
#
# Lo ejecuta la imagen gvenzl/oracle-free la primera vez que crea la base (/container-entrypoint-initdb.d),
# tanto en docker-compose como en Aspire. La clave llega por la variable JULY_SCHEMA_PASSWORD; en
# Kubernetes los usuarios los crea el DBA y las credenciales las entrega Vault.
set -euo pipefail

set +x
: "${JULY_SCHEMA_PASSWORD:?Falta JULY_SCHEMA_PASSWORD (ver deployments/docker-compose/.env.sample)}"
PDB="${ORACLE_DATABASE:-FREEPDB1}"
ESQUEMAS="ms01 ms02 ms04 ms05 ms06 ms07 ms08 ms09 ms10 ms11 ms12 ms13 ms14 quartz"

# Solo identificadores simples y una contraseña que quepa en un literal de una línea.
if [[ ! $PDB =~ ^[A-Za-z][A-Za-z0-9_]{0,29}$ || $JULY_SCHEMA_PASSWORD == *['"'[:cntrl:]]* ]]; then
  echo "Nombre de PDB o contraseña de esquema incompatible con SQL*Plus." >&2
  exit 1
fi

{
  echo "WHENEVER OSERROR EXIT FAILURE"
  echo "WHENEVER SQLERROR EXIT FAILURE"
  echo "SET DEFINE OFF ECHO OFF VERIFY OFF"
  echo "ALTER SESSION SET CONTAINER = ${PDB};"
  for esquema in $ESQUEMAS; do
    # Propietario local. Los permisos adicionales se justifican con la migración que los necesite.
    cat <<SQL
CREATE USER ${esquema} IDENTIFIED BY "${JULY_SCHEMA_PASSWORD}" DEFAULT TABLESPACE users QUOTA 100M ON users;
GRANT CREATE SESSION, CREATE TABLE TO ${esquema};
SQL
  done
  echo "EXIT"
} | sqlplus -L -s / as sysdba > /dev/null || {
  # SQL*Plus puede repetir la sentencia CREATE USER completa en un error.
  echo "No se pudo inicializar July en ${PDB}. Revisar la PDB, los usuarios y la política de claves." >&2
  exit 1
}

echo "Esquemas de July creados en ${PDB}: ${ESQUEMAS}"
