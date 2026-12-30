"""Ejecuta SCRUM-58 solo dentro del laboratorio iniciado por probar-oracle.sh."""

from collections import defaultdict
from getpass import getpass
from pathlib import Path
import re
import sys

import prueba_bitacora
import prueba_proyecciones
import versionado_oracle
from ddl_oracle import ejecutar
from Sinteticos import carga, entorno, escenarios, lecturas

LECTOR = "MS04[DEMO_58]"
OBJETOS = (
    "ms02.conversacion", "ms02.mensaje", "ms04.prospecto", "ms05.lead",
    "ms06.solicitud_credito", "ms07.simulacion", "ms08.linea_credito_version",
    "ms09.regla_negocio", "ms10.agencia", "ms10.cita", "ms11.v_ficha_lead",
    "ms12.asesor_linea", "ms12.colaborador", "ms12.regla_negocio", "ms12.v_asesor_carga",
    "ms14.v_embudo_captacion", "ms14.evento",
)
CONSULTAS = Path(__file__).parent / "Sinteticos/verificar.sql"


def instalar(db):
    versionado_oracle.instalar(db)
    prueba_bitacora.instalar(db)
    for esquema in prueba_proyecciones.VISTAS:
        prueba_proyecciones.instalar(db, esquema)
    permisos = "\n".join(f"GRANT READ ON {objeto} TO demo_58;" for objeto in OBJETOS)
    ejecutar(db, "inventario", f"""
        CREATE USER demo_58 NO AUTHENTICATION;
        GRANT CREATE SESSION TO demo_58;
        GRANT EXECUTE ON ms14.fn_evento_verificar TO demo_58;
        ALTER USER demo_58 GRANT CONNECT THROUGH ms04;
        {permisos}
    """)


def cargar(db, casos):
    # Cada propietario confirma solo sus filas. Un error descarta la instancia completa.
    por_esquema = defaultdict(list)
    for esquema, sql in carga.lote(casos):
        por_esquema[esquema].append(sql)
    for caso in casos:
        for esquema, sql in lecturas.proyectar(caso):
            por_esquema[esquema].append(sql)
    for esquema, sentencias in por_esquema.items():
        ejecutar(db, esquema, "\n".join(sentencias))
        print(f"{esquema}: carga sintética OK", flush=True)
    ejecutar(db, prueba_bitacora.ESCRITOR, "\n".join(lecturas.bitacora(casos)))


def verificar(db, casos):
    resultados = list(escenarios.RESULTADOS)
    esperado = ["4", "4", "1", "3", *resultados, "1", *resultados, "0", "1", "3", "11", "0"]
    prueba_proyecciones.verificar(db, LECTOR, CONSULTAS.read_text(encoding="utf-8"), esperado)
    for caso in casos:
        prueba_proyecciones.verificar(db, LECTOR, f"""
            SELECT COUNT(*) FROM ms06.solicitud_credito s
            JOIN ms07.simulacion m ON m.id_simulacion=s.id_simulacion_elegida
            WHERE s.id_solicitud={carga.clave(caso.base + 6)} AND s.resultado='{caso.resultado}'
            AND m.cuota_mensual={caso.cuota} AND m.total_pagar={caso.total}
            AND s.capacidad_pago={caso.capacidad} AND m.intereses={caso.intereses};
            SELECT COUNT(*) FROM ms11.v_ficha_lead WHERE resultado='{caso.resultado}'
            AND cuota_mensual={caso.cuota} AND total_pagar={caso.total} AND capacidad_pago={caso.capacidad};
        """, ["1", "1"])
        print(f"{caso.resultado}: monto {caso.monto}, cuota {caso.cuota}, capacidad {caso.capacidad}", flush=True)
    prueba_proyecciones.verificar(db, "inventario", """
        SELECT COUNT(*) FROM dba_tab_privs WHERE grantee='DEMO_58'
        AND NOT (privilege='READ' OR (privilege='EXECUTE' AND owner='MS14' AND table_name='FN_EVENTO_VERIFICAR'));
        SELECT COUNT(*) FROM dba_sys_privs WHERE grantee='DEMO_58' AND privilege<>'CREATE SESSION';
        SELECT COUNT(*) FROM dba_role_privs WHERE grantee='DEMO_58';
        SELECT COUNT(*) FROM ms08.linea_credito_version WHERE vigente=FALSE AND version='v1';
        SELECT COUNT(*) FROM ms09.regla_negocio WHERE vigente=FALSE AND version='v1';
        SELECT COUNT(*) FROM ms10.cita;
    """, ["0", "0", "0", "1", "1", "1"])
    ejecutar(db, "inventario", "ALTER USER demo_58 REVOKE CONNECT THROUGH ms04;")
    print("Consultas de demostración, versiones, tres fichas y cadena de 11 eventos OK", flush=True)


def demostracion(db, puerto):
    if not sys.stdin.isatty():
        raise RuntimeError("Se necesita una terminal para la demostración")
    clave = getpass("Clave temporal nueva de 16 a 30 caracteres alfanuméricos, empezar con letra: ")
    if not re.fullmatch("[a-zA-Z][a-zA-Z0-9]{15,29}", clave):
        raise ValueError("Formato de clave temporal incorrecto")
    ejecutar(db, "inventario", f'ALTER USER demo_58 IDENTIFIED BY "{clave}";')
    print(f"DBeaver · 127.0.0.1 puerto {puerto} · servicio FREEPDB1 · usuario DEMO_58", flush=True)
    input("Pulsa Intro al terminar para retirar el contenedor y el volumen de ensayo. ")


def main(db, modo):
    puerto = entorno.comprobar(db, modo)
    casos = escenarios.generar()
    entorno.comprobar(db, modo)
    instalar(db)
    cargar(db, casos)
    verificar(db, casos)
    if puerto is not None:
        demostracion(db, puerto)


if __name__ == "__main__":
    main(*sys.argv[1:])
