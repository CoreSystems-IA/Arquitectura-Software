"""Ejecuta las migraciones solo en la instancia efímera creada por probar-oracle.sh."""

import re
import subprocess
import sys
from pathlib import Path

from comparar_oracle import COLUMNAS, RELACIONES, comparar

RAIZ = Path(__file__).resolve().parents[1]
DDL = RAIZ / "deployments/configs/oracle/ddl"
SALIDA = RAIZ / "artifacts/scrum-49"
BACKEND = ("MS01", "MS02", "MS04", "MS05", "MS06", "MS07", "MS08", "MS09", "MS10")
NUEVOS = ("MS11", "MS12", "MS14")

# SQL*Plus interpreta la salida de dotnet ef con separadores / y líneas vacías.
# La contraseña se lee únicamente dentro del contenedor y se envía por stdin.
SESION = r"""
set -euo pipefail
set +x

{
  echo 'whenever oserror exit failure rollback'
  echo 'whenever sqlerror exit failure rollback'
  echo 'set define off echo off verify off feedback off heading off pagesize 0 linesize 4000 sqlblanklines on'
  if [[ $1 == inventario ]]; then
    echo 'connect / as sysdba'
    echo 'alter session set container=FREEPDB1;'
  else
    printf 'connect %s/"%s"@//localhost:1521/FREEPDB1\n' "$1" "$JULY_SCHEMA_PASSWORD"
  fi
  cat
  echo 'prompt JULY_OK'
  echo 'exit success commit'
} | sqlplus -L -s /nolog
"""


def asegurar_aislamiento(contenedor):
    if not re.fullmatch("[0-9a-f]{64}", contenedor):
        raise ValueError("Se requiere el ID completo del contenedor de prueba")
    etiqueta = subprocess.check_output(
        ["docker", "inspect", "--format", '{{index .Config.Labels "july.prueba"}}', contenedor],
        text=True, timeout=20,
    )
    if etiqueta.strip() != "SCRUM-49":
        raise ValueError("Se requiere el Oracle efímero de SCRUM-49")


def esperar_sql(proceso, sql):
    # Comunicar una sola vez el SQL. Al reanudar el equipo solo se espera al mismo
    # proceso, sin lanzar de nuevo una migración ni duplicar una carga.
    for intento in range(12):
        try:
            return proceso.communicate(sql if intento == 0 else None, timeout=10)
        except subprocess.TimeoutExpired:
            if intento == 11:
                proceso.kill()
                proceso.communicate()
                raise TimeoutError("SQL*Plus agotó la espera de 12 sondeos") from None


def ejecutar(contenedor, esquema, sql):
    comando = ["docker", "exec", "-i", contenedor, "bash", "-c", SESION, "july", esquema]
    with subprocess.Popen(comando, stdin=subprocess.PIPE, stdout=subprocess.PIPE, stderr=subprocess.PIPE,
                          encoding="utf-8", errors="replace") as resultado:
        salida, _ = esperar_sql(resultado, sql.strip() + "\n")
    salida = salida.strip()
    errores = re.findall(r"(?:ORA|SP2|PLS|TNS)-\d+", salida)
    if resultado.returncode or errores or not salida.endswith("JULY_OK"):
        raise RuntimeError(f"{esquema}: SQL*Plus falló {errores}, código {resultado.returncode}")
    return salida.removesuffix("JULY_OK").strip().splitlines()


def aplicar(contenedor):
    for esquema in BACKEND:
        sql = (SALIDA / f"{esquema}.sql").read_text(encoding="utf-8-sig")
        ejecutar(contenedor, esquema, sql)
        print(f"{esquema} · Backend OK", flush=True)

    for esquema in ("MS02", "MS05", "MS06", "MS10", "MS11", "MS12"):
        if esquema in ("MS11", "MS12"):
            ejecutar(contenedor, esquema, (DDL / "reglas.sql").read_text(encoding="utf-8"))
        ejecutar(contenedor, esquema, (DDL / f"{esquema}.sql").read_text(encoding="utf-8"))

    crear_evento(contenedor)


def crear_evento(contenedor):
    # La identidad de EVENTO requiere CREATE SEQUENCE durante el CREATE TABLE.
    ejecutar(contenedor, "inventario", "GRANT CREATE SEQUENCE TO MS14;")
    try:
        ejecutar(contenedor, "MS14", (DDL / "MS14.sql").read_text(encoding="utf-8"))
    finally:
        ejecutar(contenedor, "inventario", "REVOKE CREATE SEQUENCE FROM MS14;")


def verificar_historial(contenedor):
    esperado = set()
    consultas = []
    for esquema in BACKEND:
        sql = (SALIDA / f"{esquema}.sql").read_text(encoding="utf-8-sig")
        for version in re.findall(r"VALUES \(N'(\d{14}_\w+)'", sql):
            esperado.add(f"{esquema}.{version}")
        consultas.append(f"""select '{esquema}.'||"MigrationId" from {esquema}."__EFMigrationsHistory" """)
    aplicado = ejecutar(contenedor, "inventario", "\nunion all\n".join(consultas) + ";")
    if len(esperado) != 12 or set(aplicado) != esperado:
        raise ValueError(f"Historial distinto a las migraciones generadas: {esperado ^ set(aplicado)}")
    print("12 migraciones de Backend verificadas en nueve historiales.")


def verificar_integridad(contenedor):
    problemas = ejecutar(contenedor, "inventario", """
        select owner||'.'||constraint_name from dba_constraints
        where regexp_like(owner,'^MS[0-9]{2}$')
          and (status <> 'ENABLED' or validated <> 'VALIDATED' or (constraint_type='R' and r_owner<>owner))
        union all
        select t.owner||'.'||t.table_name from dba_tables t
        where regexp_like(t.owner,'^MS[0-9]{2}$') and not exists (
            select 1 from dba_constraints p
            where p.owner=t.owner and p.table_name=t.table_name and p.constraint_type='P')
        union all
        select owner||'.'||object_name from dba_objects
        where regexp_like(owner,'^MS[0-9]{2}$') and status='INVALID'
        union all
        select owner||'.'||index_name from dba_indexes
        where regexp_like(owner,'^MS[0-9]{2}$') and status <> 'VALID'
        union all
        select privilege from dba_sys_privs where grantee='MS14' and privilege='CREATE SEQUENCE';
    """)
    if problemas:
        raise ValueError(f"Objetos, restricciones o permisos inesperados: {problemas}")
    for esquema in ("MS02", "MS05", "MS06", "MS07", "MS10", *NUEVOS):
        prueba = RAIZ / "tests/Shared/Oracle" / f"{esquema}.sql"
        ejecutar(contenedor, esquema, prueba.read_text(encoding="utf-8"))
        print(f"{esquema} · Integridad OK", flush=True)


def contrastar(contenedor):
    columnas = ejecutar(contenedor, "inventario", COLUMNAS)
    claves = ejecutar(contenedor, "inventario", RELACIONES)
    diferencias = list(comparar(columnas, claves))
    informe = SALIDA / "diferencias.txt"
    informe.write_text("\n".join(diferencias) + "\n", encoding="utf-8")
    print(f"{len(columnas)} columnas, {len(claves)} FK. Diferencias con DAT: {len(diferencias)}. Ver {informe}")
    if any(linea.startswith("FALTA TABLA") for linea in diferencias):
        raise ValueError("Faltan tablas de DAT-01")
    if diferencias:
        print("PARIDAD PENDIENTE. No promover el DDL hasta revisar el informe.")


def main(contenedor):
    asegurar_aislamiento(contenedor)
    aplicar(contenedor)
    verificar_historial(contenedor)
    verificar_integridad(contenedor)
    contrastar(contenedor)


if __name__ == "__main__":
    main(sys.argv[1])
