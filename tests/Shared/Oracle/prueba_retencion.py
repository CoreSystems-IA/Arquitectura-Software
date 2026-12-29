"""Ensayo de retiros locales sobre los datos sintéticos de SCRUM-54 y SCRUM-55."""

import json
import sys
from uuid import UUID

from prueba_proyecciones import (
    ASIGNACION, REGISTRO, VISTAS, raw, rechazo, uid, verificar,
)
from ddl_oracle import DDL, RAIZ, asegurar_aislamiento, ejecutar
from sesiones_oracle import comprobar_bloqueo

SQL = DDL.parent / "retencion"
MATRIZ = RAIZ / "Documentacion/Complementarios/realizado/retencion-oracle.md"
MS = "MS04"
CONSUMIDOR = "MS04[PRUEBA_RETIRO]"
RUTA = "ms04.consentimiento-retirado"
FECHA = "TO_TIMESTAMP_TZ('2026-12-28 10:00:00.1234567 +00:00','YYYY-MM-DD HH24:MI:SS.FF7 TZH:TZM')"


def guid(n):
    """Solo fixtures. ODP.NET usa Guid.ToByteArray y SCRUM-55 usa hex del UUID."""
    return f"HEXTORAW('{UUID(uid(n)).bytes_le.hex()}')"


EVENTO = guid(201)
PERSONA = guid(2)
RETIRAR = f"EXEC ms04.aplicar_retiro({EVENTO}, {PERSONA});\n"


def instalar(db, ms):
    asegurar_aislamiento(db)
    if ms not in (MS, *VISTAS):
        raise ValueError("Esquema sin procedimiento de retiro")
    permisos = "CREATE PROCEDURE" if ms == MS else "CREATE PROCEDURE, CREATE TRIGGER"
    ejecutar(db, "inventario", f"GRANT {permisos} TO {ms};")
    try:
        for archivo in ("orden", "MS04" if ms == MS else "lectura"):
            ejecutar(db, ms, (SQL / f"{archivo}.sql").read_text(encoding="utf-8"))
    finally:
        ejecutar(db, "inventario", f"REVOKE {permisos} FROM {ms};")
    errores = ejecutar(db, ms, "SELECT name || ':' || line || ':' || text FROM user_errors WHERE attribute='ERROR';")
    if errores:
        raise AssertionError(f"{ms} no compiló: {errores}")
    verificar(db, ms, """
        SELECT COUNT(*) FROM user_dependencies WHERE referenced_owner <> USER
            AND REGEXP_LIKE(referenced_owner,'^MS[0-9]{2}$');
    """, ["0"])


def insertar_persona(n):
    return f"""
        INSERT INTO prospecto (id_prospecto, canal, nombres_cifrado, nombres_origen,
            cedula_cifrada, cedula_origen, cedula_indice, telefono_cifrado, telefono_origen,
            telefono_indice, correo_cifrado, correo_origen, condicion_socio, edad, fecha_ingreso_socio,
            actividad_registrada, socio_consultado_en, consentimiento_aceptado, version_aviso,
            fecha_consentimiento, creado_en)
        VALUES ({guid(n)}, 'WEB', HEXTORAW('AA'), 'DECLARADO', HEXTORAW(RPAD('AA',64,'A')),
            'DECLARADO', HEXTORAW(RPAD('BB',64,'B')), HEXTORAW(RPAD('CC',64,'C')), 'DECLARADO',
            HEXTORAW(RPAD('DD',64,'D')), HEXTORAW('EE'), 'DECLARADO', 'SOCIO', 33, DATE '2020-01-01',
            'SINTETICO', {FECHA}, 0, 'V1', {FECHA}, {FECHA});
    """


def preparar(db):
    ejecutar(db, "inventario", """
        CREATE USER prueba_retiro NO AUTHENTICATION;
        GRANT CREATE SESSION TO prueba_retiro;
        ALTER USER prueba_retiro GRANT CONNECT THROUGH ms04;
        GRANT EXECUTE ON ms04.aplicar_retiro TO prueba_retiro;
    """)
    cuerpo = json.dumps({"id": uid(201), "idProspecto": uid(2), "canal": "WEB",
                         "versionAviso": "V1", "ocurridoEn": "2026-12-28T10:00:01Z"})
    ejecutar(db, MS, insertar_persona(2) + insertar_persona(12) + f"""
        INSERT INTO outbox ("Id","Tipo","ClaveEnrutamiento","Contenido","OcurridoEn","Intentos")
        VALUES ({EVENTO},'July.Services.Shared.Prospectos.ConsentimientoRetirado',
                '{RUTA}','{cuerpo}',{FECHA}+NUMTODSINTERVAL(0.8765433,'SECOND'),0);
    """)


def probar_limites(db):
    rechazo(db, CONSUMIDOR, f"UPDATE ms04.orden_retiro SET suspendida=0 WHERE id_evento={EVENTO};", "ORA-00942")
    rechazo(db, CONSUMIDOR, RETIRAR, "ORA-20090")
    ejecutar(db, MS, f"""
        INSERT INTO orden_retiro(id_evento,id_objeto,id_decision,ejecutar_desde,fecha_retiro)
        VALUES ({EVENTO},{PERSONA},{guid(202)},SYSTIMESTAMP,{FECHA});
    """)
    rechazo(db, CONSUMIDOR, RETIRAR, "ORA-20091")
    ejecutar(db, MS, f"""
        UPDATE orden_retiro SET suspendida=0, ejecutar_desde=SYSTIMESTAMP+INTERVAL '1' DAY
        WHERE id_evento={EVENTO};
    """)
    rechazo(db, CONSUMIDOR, RETIRAR, "ORA-20091")
    ejecutar(db, MS, f"UPDATE orden_retiro SET ejecutar_desde=SYSTIMESTAMP WHERE id_evento={EVENTO};")
    # Cada error revierte el cambio sintético y la operación, como haría el consumidor.
    for cambio, codigo in (
        (f"""DELETE FROM outbox WHERE "Id"={EVENTO};""", "ORA-20092"),
        (f"""UPDATE outbox SET "ClaveEnrutamiento"='ms04.consentimiento-aceptado'
            WHERE "Id"={EVENTO};""", "ORA-20092"),
        (f"""UPDATE outbox SET "Contenido"=REPLACE("Contenido",'{uid(2)}','{uid(12)}')
            WHERE "Id"={EVENTO};""", "ORA-20092"),
        (f"UPDATE prospecto SET consentimiento_aceptado=1 WHERE id_prospecto={PERSONA};", "ORA-20093"),
        (f"UPDATE prospecto SET fecha_consentimiento={FECHA}+INTERVAL '1' SECOND WHERE id_prospecto={PERSONA};",
         "ORA-20093"),
        (f"UPDATE prospecto SET version_aviso='V2' WHERE id_prospecto={PERSONA};", "ORA-20093"),
    ):
        rechazo(db, MS, cambio + "\n" + RETIRAR, codigo)
    ejecutar(db, CONSUMIDOR, RETIRAR + "ROLLBACK;")
    verificar(db, MS, """
        SELECT COUNT(*) FROM prospecto WHERE telefono_indice IS NOT NULL;
        SELECT COUNT(*) FROM orden_retiro WHERE aplicada_en IS NOT NULL;
    """, ["2", "0"])


def probar_retiro(db):
    comprobar_bloqueo(db, CONSUMIDOR, RETIRAR, RETIRAR)
    ejecutar(db, CONSUMIDOR, RETIRAR)
    verificar(db, MS, f"""
        SELECT COUNT(*) FROM prospecto WHERE id_prospecto={PERSONA}
            AND nombres_cifrado IS NULL AND nombres_origen IS NULL
            AND cedula_cifrada IS NULL AND cedula_origen IS NULL AND cedula_indice IS NULL
            AND telefono_cifrado IS NULL AND telefono_origen IS NULL AND telefono_indice IS NULL
            AND correo_cifrado IS NULL AND correo_origen IS NULL AND edad IS NULL
            AND condicion_socio='POR_VERIFICAR' AND fecha_ingreso_socio IS NULL
            AND actividad_registrada IS NULL AND socio_consultado_en IS NULL
            AND consentimiento_aceptado=0 AND version_aviso='V1' AND fecha_consentimiento={FECHA};
        SELECT COUNT(*) FROM prospecto WHERE id_prospecto={guid(12)} AND telefono_indice IS NOT NULL;
        SELECT COUNT(*) FROM orden_retiro WHERE aplicada_en IS NOT NULL;
    """, ["1", "1", "1"])
    print("MS04: orden, excepciones, vigencia, rollback, concurrencia y supresión selectiva OK", flush=True)


def autorizar_lectura(n):
    return f"""
        INSERT INTO orden_retiro(id_evento,id_objeto,id_decision,ejecutar_desde,suspendida)
        VALUES ({EVENTO},{raw(n)},{guid(202)},SYSTIMESTAMP,0);
        EXEC aplicar_retiro({EVENTO}, {raw(n)});
    """


def probar_lectura(db, ms):
    # Los identificadores de lectura son los del JSON de SCRUM-55. No usar los bytes de EF.
    objetos = (2, 1, 3, 4, 5, 6) if ms == "MS11" else (1,)
    ordenes = "".join(autorizar_lectura(n) for n in objetos)
    consulta = "SELECT COUNT(*) FROM lectura_evento;"
    antes = ejecutar(db, ms, consulta)
    if int(antes[0]) == 0:
        raise AssertionError("Faltan eventos de prueba")
    rechazo(db, ms, f"EXEC aplicar_retiro({EVENTO}, {raw(1)});", "ORA-20090")
    verificar(db, ms, ordenes + "\nROLLBACK;\n" + consulta, [antes[0].strip()])
    filas = "1" if ms == "MS14" else "0"
    verificar(db, ms, ordenes + f"""
        EXEC aplicar_retiro({EVENTO}, {raw(1)});
        EXEC reconstruir_lectura;
        SELECT COUNT(*) FROM lectura_evento;
        SELECT COUNT(*) FROM lectura_actual;
        SELECT COUNT(*) FROM lectura_actual WHERE id_objeto={raw(1)};
    """, [filas, filas, "0"])
    entrega = ASIGNACION if ms == "MS12" else REGISTRO
    rechazo(db, ms, entrega, "ORA-20094")
    if ms == "MS11":
        # Un lead distinto que aún refiere al prospecto retirado tampoco puede reaparecer.
        rechazo(db, ms, REGISTRO.replace(uid(1), uid(25)).replace(uid(3), uid(26)), "ORA-20094")
        verificar(db, ms, "SELECT COUNT(*) FROM v_ficha_lead;", ["0"])
    if ms == "MS14":
        verificar(db, ms, f"""
            SELECT COUNT(*) FROM lectura_actual WHERE id_objeto={raw(10)};
            SELECT fn_evento_verificar() FROM dual;
            SELECT COUNT(*) FROM evento WHERE atributo='contacto'
                AND DBMS_LOB.COMPARE(valor_nuevo, TO_CLOB('[RESERVADO]'))=0;
        """, ["1", "0", "1"])
    print(f"{ms}: retirada local, ensayo de reconstrucción y rechazo de reentrega OK", flush=True)


def leer_matriz(texto):
    tablas = set()
    for linea in texto.splitlines():
        if not linea.startswith("| MS"):
            continue
        columnas = [valor.strip() for valor in linea.strip("|").split("|")]
        if len(columnas) != 9 or not all(columnas):
            raise ValueError("Fila incompleta en la matriz de disposición")
        for ms in columnas[0].split(","):
            clave = f"{ms.strip()}.{columnas[1]}"
            if clave in tablas:
                raise ValueError(f"Tabla repetida en la matriz: {clave}")
            tablas.add(clave)
    if not tablas:
        raise ValueError("Matriz vacía")
    return tablas


def verificar_matriz(db):
    tablas = ejecutar(db, "inventario", """
        SELECT owner||'.'||table_name FROM dba_tables
        WHERE REGEXP_LIKE(owner, '^MS[0-9]{2}$') AND secondary='N' AND nested='NO';
    """)
    fisicas = {fila.strip() for fila in tablas}
    declaradas = leer_matriz(MATRIZ.read_text(encoding="utf-8"))
    if fisicas != declaradas:
        raise AssertionError(f"Sin clasificar: {fisicas - declaradas}. Sin tabla: {declaradas - fisicas}")
    verificar(db, "inventario", """
        SELECT COUNT(*) FROM dba_sys_privs
        WHERE grantee IN ('MS04','MS11','MS12','MS14') AND privilege IN ('CREATE PROCEDURE','CREATE TRIGGER');
        SELECT COUNT(*) FROM dba_tables WHERE table_name='VERSION_EN_ALTA'
            AND owner IN ('MS02','MS08','MS09','MS11','MS12') AND duration='SYS$TRANSACTION';
    """, ["0", "5"])
    print(f"Matriz contrastada con {len(fisicas)} tablas de Oracle", flush=True)


def main(db):
    asegurar_aislamiento(db)
    instalar(db, MS)
    preparar(db)
    probar_limites(db)
    probar_retiro(db)
    for ms in VISTAS:
        instalar(db, ms)
        probar_lectura(db, ms)
    verificar_matriz(db)


if __name__ == "__main__":
    main(sys.argv[1])
