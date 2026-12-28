"""Instalación y pruebas de SCRUM-54 sobre la tabla de MS14 de SCRUM-49."""

from concurrent.futures import ThreadPoolExecutor
from hashlib import sha256
from pathlib import Path
import sys

sys.path.insert(0, str(Path(__file__).resolve().parents[3] / "scripts"))

from ddl_oracle import DDL, asegurar_aislamiento, ejecutar
from sesiones_oracle import esperar_sesion, transaccion_abierta

SQL = DDL.parent / "bitacora"
ESCRITOR = "MS14[PRUEBA_INGESTA]"
LECTOR = "MS14[PRUEBA_VERIFICACION]"


def instalar(contenedor):
    asegurar_aislamiento(contenedor)
    ejecutar(contenedor, "inventario", """
        CREATE ROLE rol_ms14_ingesta;
        CREATE ROLE rol_ms14_verificacion;
        CREATE USER prueba_ingesta NO AUTHENTICATION;
        CREATE USER prueba_verificacion NO AUTHENTICATION;
        GRANT CREATE SESSION, rol_ms14_ingesta TO prueba_ingesta;
        GRANT CREATE SESSION, rol_ms14_verificacion TO prueba_verificacion;
        ALTER USER prueba_ingesta GRANT CONNECT THROUGH ms14;
        ALTER USER prueba_verificacion GRANT CONNECT THROUGH ms14;
        GRANT CREATE VIEW, CREATE PROCEDURE, CREATE TRIGGER TO ms14;
    """)
    try:
        for archivo in ("cadena.sql", "ingesta.sql"):
            ejecutar(contenedor, "MS14", (SQL / archivo).read_text(encoding="utf-8"))
    finally:
        ejecutar(contenedor, "inventario",
                 "REVOKE CREATE VIEW, CREATE PROCEDURE, CREATE TRIGGER FROM ms14;")
    problemas = ejecutar(contenedor, "inventario", """
        SELECT object_name FROM dba_objects WHERE owner = 'MS14' AND status = 'INVALID'
        UNION ALL
        SELECT privilege FROM dba_sys_privs WHERE grantee = 'MS14'
            AND privilege NOT IN ('CREATE TABLE', 'CREATE SESSION')
        UNION ALL
        SELECT privilege FROM dba_tab_privs WHERE owner = 'MS14'
            AND grantee IN ('ROL_MS14_INGESTA', 'ROL_MS14_VERIFICACION')
            AND privilege <> 'EXECUTE';
    """)
    if problemas:
        raise AssertionError(f"Objetos o privilegios de MS14 inesperados: {problemas}")


ENTIDAD = "0000000000000000000000000000000A"
ORIGEN = "0000000000000000000000000000000B"
VERIFICAR = "SELECT ms14.fn_evento_verificar() FROM dual;"


def alta(numero, personal=False):
    # Solo literales sintéticos. Dos atributos pueden compartir entrega y mensaje.
    atributo = "contacto" if personal else "estado"
    anterior, nuevo = ("dato-anterior", "dato-nuevo") if personal else ("NUEVO", "ASIGNADO")
    return f"""BEGIN
        ms14.registrar_evento(HEXTORAW('{numero:032X}'), 'Lead', HEXTORAW('{ENTIDAD}'),
            '{atributo}', 'asignar', '1.1.1.1', 'JULY', HEXTORAW('{ORIGEN}'),
            NULL, '2.68', '{anterior}', '{nuevo}');
    END;
/"""


def exigir(contenedor, usuario, consulta, esperado):
    if ejecutar(contenedor, usuario, consulta) != [esperado]:
        raise AssertionError(f"Resultado inesperado de MS14 para {usuario}")


def exigir_rechazo(contenedor, usuario, sql, codigo):
    try:
        ejecutar(contenedor, usuario, sql)
    except RuntimeError as error:
        if codigo not in str(error):
            raise
        return
    raise AssertionError(f"Se esperaba {codigo} para {usuario}")


def campo(valor):
    if valor is None:
        return b"-:"
    datos = valor.encode("utf-8")
    return str(len(datos)).encode("ascii") + b":" + datos


def comprobar_huella(contenedor):
    fila, = ejecutar(contenedor, "MS14", """
        SELECT id_evento || '|' ||
            TO_CHAR(SYS_EXTRACT_UTC(ocurrido_en), 'YYYY-MM-DD"T"HH24:MI:SS.FF6') ||
            '|' || RAWTOHEX(hash) FROM evento WHERE secuencia = 1;
    """)
    identidad, instante, huella = fila.split("|")
    valores = (None, "1", identidad, instante, "Lead", ENTIDAD, "estado", "NUEVO",
               "ASIGNADO", "asignar", "2.68", "1.1.1.1", "JULY", None, ORIGEN, f"{1:032X}")
    contenido = b"JULY-54-v1:" + b"".join(map(campo, valores))
    if sha256(contenido).hexdigest().upper() != huella:
        raise AssertionError("La huella de Oracle no coincide con la calculada en Python")


def comprobar_permisos(contenedor):
    for sentencia in ("UPDATE evento SET hash = hash;", "DELETE FROM evento;"):
        exigir_rechazo(contenedor, "MS14", sentencia, "ORA-20062")
    for tabla in ("evento", "evento_cabeza"):
        exigir_rechazo(contenedor, "MS14", f"TRUNCATE TABLE {tabla};", "ORA-20063")
    exigir_rechazo(contenedor, ESCRITOR, "DELETE FROM ms14.evento;", "ORA-00942")
    exigir_rechazo(contenedor, LECTOR, "SELECT * FROM ms14.evento;", "ORA-00942")
    exigir_rechazo(contenedor, LECTOR, alta(2), "PLS-00201")
    exigir_rechazo(contenedor, ESCRITOR, alta(1), "ORA-00001")
    print("MS14: permisos, inmutabilidad y entrega duplicada OK", flush=True)


def comprobar_concurrencia(contenedor):
    # La primera sesión mantiene el bloqueo hasta que se observa la espera de la segunda.
    with ThreadPoolExecutor(max_workers=1) as grupo:
        with transaccion_abierta(contenedor, ESCRITOR, alta(2)):
            segunda = grupo.submit(ejecutar, contenedor, ESCRITOR,
                                   "EXEC DBMS_APPLICATION_INFO.SET_MODULE('JULY54','B');\n" + alta(3))
            esperar_sesion(contenedor, """
                module = 'JULY54' AND action = 'B' AND blocking_session IN
                (SELECT sid FROM v$session WHERE module = 'JULY_PRUEBA' AND action = 'A')
            """)
        segunda.result()
    exigir(contenedor, "MS14", """
        SELECT LISTAGG(secuencia, ',') WITHIN GROUP (ORDER BY secuencia) FROM evento;
    """, "1,2,3,4")
    exigir(contenedor, LECTOR, VERIFICAR, "0")
    print("MS14: dos sesiones serializadas, cuatro posiciones consecutivas OK", flush=True)


def comprobar_corrupcion(contenedor):
    # Exclusivo de la instancia desechable. Cada alteración se revierte antes de la siguiente.
    asegurar_aislamiento(contenedor)
    ejecutar(contenedor, "MS14", "ALTER TRIGGER tg_evento_inalterable DISABLE;")
    try:
        casos = (
            ("UPDATE evento SET metodo = 'otro' WHERE secuencia = 2;", "2"),
            ("UPDATE evento SET hash_anterior = NULL WHERE secuencia = 3;", "3"),
            ("DELETE FROM evento WHERE secuencia = 4;", "4"),
        )
        for cambio, posicion in casos:
            exigir(contenedor, "MS14", f"{cambio}\n{VERIFICAR}\nROLLBACK;", posicion)
    finally:
        ejecutar(contenedor, "MS14", "ALTER TRIGGER tg_evento_inalterable ENABLE;")
    exigir_rechazo(contenedor, "MS14", "DELETE FROM evento;", "ORA-20062")
    exigir(contenedor, LECTOR, VERIFICAR, "0")
    print("MS14: se detectaron contenido alterado, enlace roto y pérdida del último evento", flush=True)


def probar(contenedor):
    comprobar_huella(contenedor)
    comprobar_permisos(contenedor)
    ejecutar(contenedor, ESCRITOR, alta(2) + "\nROLLBACK;")
    ejecutar(contenedor, ESCRITOR, alta(1, personal=True))
    exigir(contenedor, "MS14", """
        SELECT COUNT(*) FROM evento WHERE secuencia = 2 AND atributo = 'contacto'
        AND DBMS_LOB.COMPARE(valor_anterior, TO_CLOB('[RESERVADO]')) = 0
        AND DBMS_LOB.COMPARE(valor_nuevo, TO_CLOB('[RESERVADO]')) = 0;
    """, "1")
    exigir(contenedor, LECTOR, "ALTER SESSION SET TIME_ZONE = '-05:00';\n" + VERIFICAR, "0")
    comprobar_concurrencia(contenedor)
    comprobar_corrupcion(contenedor)


def main(contenedor):
    asegurar_aislamiento(contenedor)
    exigir(contenedor, "MS14", "SELECT COUNT(*) FROM evento;", "0")
    instalar(contenedor)
    exigir(contenedor, LECTOR, VERIFICAR, "0")
    ejecutar(contenedor, ESCRITOR, alta(1))
    probar(contenedor)


if __name__ == "__main__":
    main(sys.argv[1])
