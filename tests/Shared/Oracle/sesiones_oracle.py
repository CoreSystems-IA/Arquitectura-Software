"""Sincroniza dos transacciones reales de SQL*Plus en un Oracle de prueba."""

from contextlib import contextmanager
import subprocess
import time

from ddl_oracle import SESION, ejecutar


def esperar_sesion(contenedor, condicion):
    limite = time.monotonic() + 40
    while time.monotonic() < limite:
        filas = ejecutar(contenedor, "inventario", f"SELECT COUNT(*) FROM v$session WHERE {condicion};")
        if int(filas[0]) == 1:
            return
        time.sleep(0.25)
    raise TimeoutError("Oracle no confirmó la sincronización entre las dos sesiones")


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
            esperar_sesion(contenedor, "module = 'JULY_PRUEBA' AND action = 'A'")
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
