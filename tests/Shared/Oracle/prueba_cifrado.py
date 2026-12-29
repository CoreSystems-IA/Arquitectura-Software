"""Ensayo aislado de MS04 con TDE, Vault KV v2 y cifrado de la aplicación."""
import base64
from contextlib import ExitStack
import json
import os
from pathlib import Path
import re
import runpy
import secrets
import subprocess
import sys
import tempfile
import time

sys.path.insert(0, str(Path(__file__).resolve().parents[3] / "scripts"))
from ddl_oracle import DDL, RAIZ, ejecutar

SQL = DDL.parent / "cifrado"
PROYECTO = Path(__file__).parent / "Cifrado" / "July.Oracle.Cifrado.csproj"
IMAGEN = "gvenzl/oracle-free:23-slim"
ETIQUETA = "july.prueba=SCRUM-56"
RUTA = "secret/data/july/ms04/cifrado"


def docker(*args, entrada=None, entorno=None, limite=120):
    resultado = subprocess.run(
        ["docker", *args], input=entrada, capture_output=True, encoding="utf-8",
        errors="replace", env=entorno, timeout=limite, check=False,
    )
    if resultado.returncode:
        raise RuntimeError(f"Falló docker {args[0]} (código {resultado.returncode})")
    return resultado.stdout.strip()


def comprobar_aislamiento(db):
    if not re.fullmatch("[a-f0-9]{64}", db):
        raise ValueError("Se requiere el contenedor temporal completo")
    etiqueta = docker("inspect", "-f", '{{index .Config.Labels "july.prueba"}}', db)
    cartera = docker("inspect", "-f", '{{index .HostConfig.Tmpfs "/opt/oracle/wallet"}}', db)
    puerto = docker("port", db, "1521/tcp")
    if etiqueta != "SCRUM-56" or "mode=0700" not in cartera or not re.fullmatch(r"127\.0\.0\.1:\d+", puerto):
        raise ValueError("El Oracle no corresponde al entorno aislado de SCRUM-56")
    return int(puerto.rsplit(":", 1)[1])


def esperar_oracle(db):
    # El host puede suspenderse durante el reinicio. Acotar los intentos y volver a
    # consultar únicamente el estado de la PDB, sin repetir sentencias de instalación.
    for intento in range(180):
        try:
            if docker("inspect", "-f", "{{.State.Running}}", db) != "true":
                raise ChildProcessError("Oracle temporal se detuvo")
            docker("exec", db, "healthcheck.sh", limite=30)
            usuarios_listos = ejecutar(db, "inventario", """
                SELECT COUNT(*) FROM dba_users WHERE username IN ('MS04', 'QUARTZ');
            """)
            if usuarios_listos == ["2"]:
                return
        except (RuntimeError, subprocess.TimeoutExpired):
            if intento % 12 == 0:
                print("Esperando disponibilidad de FREEPDB1...", flush=True)
        time.sleep(5)
    raise TimeoutError("La PDB temporal no está disponible")


def oracle_temporal(recursos):
    red = docker("network", "create", "--label", ETIQUETA, "july-prueba-" + secrets.token_hex(8))
    recursos.callback(docker, "network", "rm", red)
    entorno = dict(os.environ, ORACLE_PASSWORD="J" + secrets.token_hex(14),
                   JULY_SCHEMA_PASSWORD="J" + secrets.token_hex(14))
    db = docker("run", "-d", "--network", red, "--label", ETIQUETA, "-p", "127.0.0.1::1521",
                "-e", "ORACLE_PASSWORD", "-e", "JULY_SCHEMA_PASSWORD",
                "--tmpfs", "/opt/oracle/wallet:rw,noexec,nosuid,nodev,size=16m,uid=54321,gid=54321,mode=0700",
                "--mount", f"type=bind,src={DDL.parent / 'init'},dst=/container-entrypoint-initdb.d,readonly",
                "--mount", "type=volume,dst=/opt/oracle/oradata", IMAGEN, entorno=entorno)
    recursos.callback(docker, "rm", "-v", db)
    recursos.callback(docker, "stop", "--timeout", "90", db, limite=150)
    comprobar_aislamiento(db)
    print("Preparando Oracle temporal y cartera separada en memoria...", flush=True)
    esperar_oracle(db)
    ejecutar(db, "inventario", """
        ALTER SESSION SET CONTAINER = CDB$ROOT;
        ALTER SYSTEM SET WALLET_ROOT = '/opt/oracle/wallet' SCOPE=SPFILE;
    """)
    docker("restart", "--timeout", "90", db, limite=160)
    esperar_oracle(db)
    comprobar_aislamiento(db)
    activar_tde(db)
    return db


def activar_tde(db):
    comprobar_aislamiento(db)
    raiz = 'ALTER SESSION SET CONTAINER = CDB$ROOT;\n'
    clave = 'J' + secrets.token_hex(14)
    pasos = [
        'ALTER SYSTEM SET TDE_CONFIGURATION = "KEYSTORE_CONFIGURATION=FILE" SCOPE=BOTH;',
        f'ADMINISTER KEY MANAGEMENT CREATE KEYSTORE IDENTIFIED BY "{clave}";',
        f'ADMINISTER KEY MANAGEMENT SET KEYSTORE OPEN IDENTIFIED BY "{clave}" CONTAINER=ALL;',
        f'ADMINISTER KEY MANAGEMENT SET KEY IDENTIFIED BY "{clave}" WITH BACKUP CONTAINER=ALL;',
    ]
    for numero, sentencia in enumerate(pasos, start=1):
        ejecutar(db, "inventario", raiz + sentencia)
        print(f"TDE: paso {numero} completado", flush=True)
    ejecutar(db, "inventario", """
        CREATE TABLESPACE july_ms04 DATAFILE '/opt/oracle/oradata/FREE/FREEPDB1/july_ms04.dbf'
            SIZE 48M ENCRYPTION USING 'AES256' DEFAULT STORAGE (ENCRYPT);
        ALTER USER ms04 DEFAULT TABLESPACE july_ms04 QUOTA 40M ON july_ms04 QUOTA 0 ON users;
    """)


def instalar(db, migracion):
    comprobar_aislamiento(db)
    ejecutar(db, "MS04", migracion)
    ejecutar(db, "inventario", """
        CREATE ROLE rol_ms04_identidad;
        CREATE ROLE rol_ms04_busqueda;
        GRANT CREATE VIEW, CREATE PROCEDURE TO ms04;
    """)
    try:
        ejecutar(db, "MS04", (SQL / "MS04.sql").read_text(encoding="utf-8"))
    finally:
        ejecutar(db, "inventario", "REVOKE CREATE VIEW, CREATE PROCEDURE FROM ms04;")
    if ejecutar(db, "MS04", "SELECT object_name FROM user_objects WHERE status = 'INVALID';"):
        raise RuntimeError("MS04 contiene objetos inválidos")


def usuarios(db):
    comprobar_aislamiento(db)
    # Las contraseñas de los clientes de prueba solo viajan por stdin.
    claves = {}
    for rol in ("IDENTIDAD", "BUSQUEDA"):
        usuario = "PRUEBA_" + rol
        claves[usuario] = "J" + secrets.token_hex(14)
        ejecutar(db, "inventario", f"""
            CREATE USER {usuario} IDENTIFIED BY "{claves[usuario]}";
            GRANT CREATE SESSION, ROL_MS04_{rol} TO {usuario};
        """)
    return claves


def verificar_tde(db):
    objetos = ejecutar(db, "inventario", """
        SELECT s.segment_name
        FROM dba_segments s JOIN dba_tablespaces t ON t.tablespace_name = s.tablespace_name
        JOIN v$tablespace v ON v.name = t.tablespace_name
        JOIN v$encrypted_tablespaces e ON e.ts# = v.ts# AND e.con_id = v.con_id
        WHERE s.owner = 'MS04' AND s.tablespace_name = 'JULY_MS04'
          AND s.segment_name IN ('PROSPECTO','IX_PROSPECTO_CEDULA','IX_PROSPECTO_TELEFONO')
          AND t.encrypted = 'YES' AND e.encryptionalg = 'AES256' AND e.status = 'NORMAL'
          AND EXISTS (SELECT 1 FROM v$encryption_wallet WHERE status = 'OPEN')
        ORDER BY s.segment_name;
    """)
    if objetos != ["IX_PROSPECTO_CEDULA", "IX_PROSPECTO_TELEFONO", "PROSPECTO"]:
        raise AssertionError("Falta verificar TDE en la tabla o sus dos índices")
    print("TDE AES256 comprobado en PROSPECTO y ambos índices. Cartera abierta.", flush=True)


def vault_cli(vault, token, *args, entrada=None):
    entorno = dict(os.environ, VAULT_TOKEN=token)
    return docker("exec", "-i", "-e", "VAULT_TOKEN", vault, "vault", *args, entrada=entrada, entorno=entorno)


def vault_temporal(recursos):
    admin = secrets.token_hex(24)
    entorno = dict(os.environ, VAULT_DEV_ROOT_TOKEN_ID=admin)
    vault = docker("run", "-d", "--network", "none", "--log-driver", "none", "--label", ETIQUETA,
                   "-e", "VAULT_DEV_ROOT_TOKEN_ID", "-e", "VAULT_ADDR=http://127.0.0.1:8200",
                   "hashicorp/vault:1.20", "server", "-dev", "-dev-no-store-token",
                   "-dev-listen-address=127.0.0.1:8200", entorno=entorno)
    recursos.callback(docker, "rm", "-v", vault)
    recursos.callback(docker, "stop", "--timeout", "15", vault)
    for _ in range(30):
        try:
            vault_cli(vault, admin, "status", "-format=json")
            break
        except RuntimeError:
            time.sleep(1)
    else:
        raise TimeoutError("Vault de prueba no arrancó")
    politica = (SQL / "lectura-ms04.hcl").read_text(encoding="utf-8")
    vault_cli(vault, admin, "policy", "write", "ms04-lectura", "-", entrada=politica)
    lector = vault_cli(vault, admin, "token", "create", "-policy=ms04-lectura", "-no-default-policy",
                       "-ttl=5m", "-field=token")
    permisos = vault_cli(vault, admin, "write", "-format=json", "sys/capabilities", "-",
                         entrada=json.dumps({"token": lector, "paths": [RUTA, "secret/data/july/ms05/cifrado"]}))
    derechos = json.loads(permisos)["data"]
    if derechos[RUTA] != ["read"] or derechos["secret/data/july/ms05/cifrado"] != ["deny"]:
        raise AssertionError("Permisos del lector de Vault incorrectos")
    return vault, admin, lector


def llave():
    return base64.b64encode(secrets.token_bytes(32)).decode("ascii")


def rotar(vault, admin, lector, version, anterior):
    # Reproducir la sección de configuración que espera MS04. La llave de índice permanece estable.
    nuevas = dict(anterior.get("Llaves", {}))
    nuevas[str(version)] = llave()
    datos = {"VersionVigente": version, "Llaves": nuevas,
             "LlaveIndice": anterior["LlaveIndice"] if anterior else llave()}
    cuerpo = json.dumps({"options": {"cas": version - 1}, "data": datos})
    vault_cli(vault, admin, "write", RUTA, "-", entrada=cuerpo)
    recibido = json.loads(vault_cli(vault, lector, "read", "-format=json", RUTA))["data"]
    if recibido["metadata"]["version"] != version or recibido["data"] != datos:
        raise AssertionError("El material leído no coincide con la versión de Vault")
    return recibido["data"]


def probar_aplicacion(db, cuentas, datos):
    entrada = json.dumps({"Cifrado": datos, "Puerto": comprobar_aislamiento(db), **cuentas})
    cliente = PROYECTO.parent / "bin" / "Debug" / "net10.0" / "July.Oracle.Cifrado.dll"
    resultado = subprocess.run(["dotnet", str(cliente)], input=entrada, capture_output=True,
                               encoding="utf-8", errors="replace", timeout=100, check=False)
    if resultado.returncode:
        codigos = re.findall(r"código (\d+)", resultado.stderr)
        raise RuntimeError(f"Error del cliente de prueba de MS04. Códigos Oracle: {codigos}")
    print(f"Vault KV v2: versión {datos['VersionVigente']}, cifrado y búsqueda en Oracle OK", flush=True)


def probar_identidad(db, vault, admin, lector, cuentas):
    datos = {}
    for version in (1, 2):
        datos = rotar(vault, admin, lector, version, datos)
        probar_aplicacion(db, cuentas, datos)
        verificar_tde(db)
    ejecutar(db, "MS04", Path(__file__).with_name("MS04_cifrado.sql").read_text(encoding="utf-8"))
    fallos = ejecutar(db, "inventario", """
        SELECT privilege FROM dba_sys_privs
        WHERE grantee IN ('MS04','PRUEBA_BUSQUEDA','PRUEBA_IDENTIDAD')
          AND NOT (privilege = 'CREATE SESSION' OR (grantee = 'MS04' AND privilege = 'CREATE TABLE'))
        UNION ALL
        SELECT privilege FROM dba_tab_privs WHERE owner = 'MS04' AND grantee = 'ROL_MS04_BUSQUEDA'
          AND NOT (table_name = 'BUSCAR_POR_CEDULA' AND privilege = 'EXECUTE')
        UNION ALL
        SELECT index_name FROM dba_indexes WHERE owner = 'MS04' AND status <> 'VALID';
    """)
    if fallos:
        raise AssertionError("Permisos o índices inesperados en MS04")
    print("Enmascaramiento, acceso mínimo, rechazo de renovación obsoleta y validación de formatos OK.", flush=True)


def generar_ms04():
    # Reutiliza la revisión de SCRUM-49 y genera únicamente el SQL del servicio MS04.
    generador = runpy.run_path(str(RAIZ / "scripts" / "generar-ddl-backend.py"))
    with tempfile.TemporaryDirectory(prefix="j56-") as temporal:
        raiz = Path(temporal)
        generador["extraer_fuente"](raiz)
        generador["generar"](raiz, "MS04")
        return (raiz / "MS04.sql").read_text(encoding="utf-8-sig")


def main():
    subprocess.run(["dotnet", "build", str(PROYECTO), "-p:TreatWarningsAsErrors=true", "-v:q"],
                   cwd=RAIZ, check=True, timeout=600)
    migracion = generar_ms04()
    with ExitStack() as recursos:
        db = oracle_temporal(recursos)
        instalar(db, migracion)
        cuentas = usuarios(db)
        vault, admin, lector = vault_temporal(recursos)
        probar_identidad(db, vault, admin, lector, cuentas)


if __name__ == "__main__":
    main()
