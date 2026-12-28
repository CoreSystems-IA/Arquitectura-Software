"""Sincroniza dos transacciones reales de SQL*Plus en un Oracle de prueba."""

from concurrent.futures import ThreadPoolExecutor
from contextlib import contextmanager
import subprocess
import time

from ddl_oracle import SESION, ejecutar


PRIMERA = """SELECT COUNT(*) FROM v$session
    WHERE module = 'JULY_PRUEBA' AND action = 'A' AND taddr IS NOT NULL;"""

# En una instancia única, una espera TX por el mismo recurso también confirma
# el bloqueo mientras Oracle actualiza BLOCKING_SESSION.
BLOQUEO = """
    SELECT COUNT(*) FROM v$session a CROSS JOIN v$session b
    WHERE a.module = 'JULY_PRUEBA' AND a.action = 'A'
      AND b.module = 'JULY_PRUEBA' AND b.action = 'B'
      AND (b.blocking_session = a.sid OR EXISTS (
          SELECT 1 FROM v$lock titular JOIN v$lock espera
            ON titular.id1 = espera.id1 AND titular.id2 = espera.id2
          WHERE titular.type = 'TX' AND espera.type = 'TX'
            AND titular.sid = a.sid AND titular.lmode > 0
            AND espera.sid = b.sid AND espera.request > 0
      ));
"""


def esperar_sesion(contenedor, consulta, segunda=None):
    # El límite queda por debajo de los 120 s del cliente de la segunda sesión.
    limite = time.monotonic() + 90
    while time.monotonic() < limite:
        if segunda is not None and segunda.done():
            segunda.result()
            raise AssertionError("La segunda sesión terminó sin esperar a la primera")
        filas = ejecutar(contenedor, "inventario", consulta)
        if int(filas[0]) == 1:
            return
        time.sleep(0.25)
    etapa = "el bloqueo del segundo escritor" if segunda is not None else "la primera transacción"
    raise TimeoutError(f"Oracle no confirmó {etapa}")


@contextmanager
def transaccion_abierta(contenedor, ms, sql):
    """Confirma la primera operación al salir del contexto o la revierte ante un error."""
    comando = ["docker", "exec", "-i", contenedor, "bash", "-c", SESION, "july", ms]
    with subprocess.Popen(comando, stdin=subprocess.PIPE, stdout=subprocess.PIPE,
                          stderr=subprocess.PIPE, encoding="utf-8") as primera:
        cierre = "ROLLBACK;\n"
        try:
            primera.stdin.write("\n".join([sql,
                "EXEC DBMS_APPLICATION_INFO.SET_MODULE('JULY_PRUEBA','A');", ""]))
            primera.stdin.flush()
            esperar_sesion(contenedor, PRIMERA)
            yield
            cierre = "COMMIT;\n"
        finally:
            try:
                salida, _ = primera.communicate(cierre, timeout=30)
            except subprocess.TimeoutExpired:
                primera.kill()
                raise
        if primera.returncode or not salida.strip().endswith("JULY_OK"):
            raise RuntimeError(f"{ms}: fallo al confirmar la transacción abierta")


def comprobar_bloqueo(contenedor, ms, primera_sql, segunda_sql):
    rival = "EXEC DBMS_APPLICATION_INFO.SET_MODULE('JULY_PRUEBA','B');\n" + segunda_sql
    with ThreadPoolExecutor(max_workers=1) as grupo:
        with transaccion_abierta(contenedor, ms, primera_sql):
            segunda = grupo.submit(ejecutar, contenedor, ms, rival)
            esperar_sesion(contenedor, BLOQUEO, segunda)
        segunda.result()
