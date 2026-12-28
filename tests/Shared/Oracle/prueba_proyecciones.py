"""Ensayo local de contratos de Backend y reconstrucción de las vistas de SCRUM-55."""

import json
from pathlib import Path
import sys

sys.path.insert(0, str(Path(__file__).resolve().parents[3] / "scripts"))

from ddl_oracle import DDL, asegurar_aislamiento, ejecutar
from sesiones_oracle import comprobar_bloqueo

CARPETA = DDL.parent / "proyecciones"
VISTAS = {"MS11": "V_FICHA_LEAD", "MS12": "V_ASESOR_CARGA", "MS14": "V_EMBUDO_CAPTACION"}
ALTA = "ms05.lead-registrado"
RESULTADO = "ms05.lead-precalificado"
ACEPTADA = "ms12.asignacion-aceptada"
ELECCION = "ms06.escenario-elegido"
RESERVA = "ms10.cita-reservada"


def instalar(contenedor, esquema):
    asegurar_aislamiento(contenedor)
    vista = VISTAS[esquema]
    permisos = "CREATE VIEW, CREATE PROCEDURE"
    ejecutar(contenedor, "inventario", f"GRANT {permisos} TO {esquema};")
    try:
        for nombre in ("lectura", "aplicar_evento", esquema):
            ejecutar(contenedor, esquema, (CARPETA / f"{nombre}.sql").read_text(encoding="utf-8"))
    finally:
        ejecutar(contenedor, "inventario", f"REVOKE {permisos} FROM {esquema};")
    verificar(contenedor, esquema, f"""
        SELECT COUNT(*) FROM user_views WHERE view_name = '{vista}';
        SELECT COUNT(*) FROM user_objects WHERE status = 'INVALID';
        SELECT COUNT(*) FROM user_dependencies WHERE REGEXP_LIKE(referenced_owner, '^MS[0-9]{{2}}$')
            AND referenced_owner <> USER;
        SELECT COUNT(*) FROM user_sys_privs WHERE privilege IN ('CREATE VIEW', 'CREATE PROCEDURE');
    """, ["1", "0", "0", "0"])


def verificar(contenedor, esquema, sql, esperado):
    filas = [fila.strip() for fila in ejecutar(contenedor, esquema, sql)]
    if filas != esperado:
        raise AssertionError(f"{esquema}: esperado {esperado}, obtenido {filas}")


def uid(n):
    return f"019b613a-e100-7000-8000-{n:012x}"


def raw(n):
    return f"HEXTORAW('{uid(n).replace('-', '')}')"


def evento(n, ruta, segundo, **campos):
    """Solo datos de prueba. El consumidor usa enlaces de parámetros, sin concatenar SQL."""
    body = {"id": uid(n), "ocurridoEn": f"2026-12-28T10:00:{segundo:02d}.1234567Z", **campos}
    literal = json.dumps(body, separators=(",", ":")).replace("'", "''")
    return f"BEGIN aplicar_evento('{ruta}', '{literal}'); END;\n/\n"


def rechazo(contenedor, esquema, sql, codigo):
    try:
        ejecutar(contenedor, esquema, sql)
    except RuntimeError as exc:
        if codigo in str(exc):
            return
        raise
    raise AssertionError(f"{esquema}: faltó {codigo}")


LEAD = {"idLead": uid(1), "idProspecto": uid(2), "idConversacion": uid(3), "linea": "CONSUMO"}
REGISTRO = evento(101, ALTA, 1, **LEAD, estado="NUEVO", campoNoProyectado="OMITIR")
PRECALIFICADO = evento(102, RESULTADO, 8, **LEAD, resultado="APTO")
ELEGIDO = evento(103, ELECCION, 6, idLead=uid(1), idSolicitud=uid(4), idSimulacion=uid(5))
CITA = {"idLead": uid(1), "idCita": uid(6), "agencia": "001"}
RESERVADA = evento(104, RESERVA, 10, **CITA, fechaHora="2027-01-15T10:30:00-05:00")
ASIGNACION = evento(105, ACEPTADA, 16, idLead=uid(1), idConversacion=uid(3), idAsesor=uid(7))


def probar_ficha(contenedor):
    # Orden invertido. La solicitud debe coincidir con la simulación elegida.
    cita = evento(106, "ms10.cita-reprogramada", 11, **CITA, fechaHora="2027-01-17T10:30:00-05:00")
    regla = evento(107, "ms09.precalificacion-emitida", 7, idLead=uid(1), idSolicitud=uid(4),
                   idSimulacion=uid(5), resultado="APTO", versionReglas="R1", capacidadPago=501.21,
                   resultadoCondicionado=False, factores=["PLAZO", "MONTO"])
    sim = evento(108, "ms07.simulacion-calculada", 5, idSolicitud=uid(4), idSimulacion=uid(5),
                 linea="CONSUMO", versionLinea="L1", monto=1000.05, plazo=12, cuotaMensual=93.47,
                 totalPagar=1121.64)
    canal = evento(109, "ms02.conversacion-iniciada", 0, idConversacion=uid(3),
                   idProspecto=uid(2), canal="WEB")
    socio = evento(110, "ms04.socio-reconocido", 2, idProspecto=uid(2), condicionSocio="SOCIO")
    verificar(contenedor, "MS11", cita + RESERVADA + regla + sim + ELEGIDO + PRECALIFICADO +
              "SELECT COUNT(*) FROM v_ficha_lead;", ["0"])
    verificar(contenedor, "MS11", REGISTRO + REGISTRO + canal + socio + """
        SELECT COUNT(*) FROM v_ficha_lead WHERE estado='PRECALIFICADO' AND canal='WEB'
            AND condicion_socio='SOCIO' AND monto=1000.05 AND plazo=12 AND cuota_mensual=93.47
            AND total_pagar=1121.64 AND version_linea='L1' AND version_reglas_precalificacion='R1'
            AND capacidad_pago=501.21 AND resultado='APTO' AND resultado_condicionado=FALSE
            AND JSON_VALUE(factores, '$[1]')='MONTO' AND datos_faltantes='[]'
            AND SYS_EXTRACT_UTC(proxima_cita) = TIMESTAMP '2027-01-17 15:30:00';
        SELECT COUNT(*) FROM lectura_evento WHERE DBMS_LOB.INSTR(datos,'OMITIR') > 0;
        SELECT COUNT(*) FROM lectura_evento;
        SELECT TO_CHAR(ocurrido_en,'FF7') FROM lectura_actual WHERE tema='ms05.lead-registrado';
    """, ["1", "0", "9", "1234567"])
    rechazo(contenedor, "MS11", REGISTRO.replace("CONSUMO", "OTRA"), "ORA-20071")
    rechazo(contenedor, "MS11", REGISTRO.replace("NUEVO", "PERDIDO"), "ORA-20079")
    rechazo(contenedor, "MS11", REGISTRO.replace(uid(1), "invalido"), "ORA-20073")
    rechazo(contenedor, "MS11", REGISTRO.replace(".1234567Z", ""), "ORA-20074")
    rechazo(contenedor, "MS11", sim.replace("1000.05", "1000.051"), "ORA-20075")
    rechazo(contenedor, "MS11", sim.replace('"plazo":12', '"plazo":1.5'), "ORA-20080")
    rechazo(contenedor, "MS11", ASIGNACION, "ORA-20076")
    cambio = evento(111, ELECCION, 12, idLead=uid(1), idSolicitud=uid(9), idSimulacion=uid(5))
    verificar(contenedor, "MS11", cambio + """
        SELECT COUNT(*) FROM v_ficha_lead WHERE monto IS NULL AND resultado IS NULL;
        ROLLBACK;
    """, ["1"])
    print("MS11: ficha, cifras, fechas, datos mínimos y duplicados OK", flush=True)


def carga(n, segundo, asesor, estado):
    return f"""BEGIN actualizar_carga({raw(n)}, '2026-12-28T10:00:{segundo:02d}Z',
        {raw(1)}, {raw(asesor)}, '{estado}'); END;
/
"""


def probar_carga(contenedor):
    for i in (7, 8):
        ejecutar(contenedor, "MS12", f"""
            INSERT INTO colaborador (id_colaborador, nombre, rol, agencia_codigo, correo)
            VALUES ({raw(i)}, 'Asesor {i}', 'ASESOR', '001', 'asesor{i}@example.invalid');
            INSERT INTO asesor_comercial (id_colaborador, disponible) VALUES ({raw(i)}, TRUE);
        """)
    consulta = "SELECT carga_actual FROM v_asesor_carga ORDER BY nombre;"
    verificar(contenedor, "MS12", consulta, ["0", "0"])
    verificar(contenedor, "MS12", ASIGNACION * 2 + carga(112, 14, 8, "ASIGNADO") + consulta, ["1", "0"])
    verificar(contenedor, "MS12", carga(113, 17, 8, "ASIGNADO") + consulta, ["0", "1"])
    verificar(contenedor, "MS12", carga(114, 18, 8, "PERDIDO") + consulta, ["0", "0"])
    # Los empates se resuelven por ID incluso si la entrega menor llega al final.
    verificar(contenedor, "MS12", carga(116, 19, 7, "EN_GESTION") +
              carga(115, 19, 8, "ASIGNADO") + consulta, ["1", "0"])
    print("MS12: carga cero, aceptación, reasignación, cierre y empate OK", flush=True)


def probar_embudo(contenedor):
    confirmada = evento(117, "ms06.solicitud-confirmada", 7, idLead=uid(1), idProspecto=uid(2),
                        idSolicitud=uid(4), linea="CONSUMO")
    segunda_cita = evento(118, RESERVA, 12, idLead=uid(1), idCita=uid(11),
                          agencia="001", fechaHora="2027-01-18T10:30:00-05:00")
    verificar(contenedor, "MS14", ASIGNACION + PRECALIFICADO + confirmada + ELEGIDO +
              segunda_cita + RESERVADA + "SELECT COUNT(*) FROM v_embudo_captacion;", ["0"])
    otro = evento(119, ALTA, 2, idLead=uid(10), idProspecto=uid(12), idConversacion=uid(13),
                  linea="CONSUMO", estado="NUEVO")
    verificar(contenedor, "MS14", REGISTRO * 2 + otro + f"""
        SELECT COUNT(*) FROM v_embudo_captacion WHERE total_leads = 1;
        SELECT total_leads FROM v_embudo_captacion WHERE etapa = '{ALTA}';
        SELECT COUNT(*) FROM lectura_evento WHERE NOT JSON_EQUAL(datos, '{{}}');
    """, ["5", "2", "0"])
    print("MS14: seis hitos, dos leads y una sola cuenta por etapa OK", flush=True)


def probar_concurrencia(contenedor):
    temprano = carga(120, 21, 7, "DESEMBOLSADO")
    tardio = carga(121, 20, 8, "ASIGNADO")
    comprobar_bloqueo(contenedor, "MS12", temprano, tardio)
    verificar(contenedor, "MS12", "SELECT SUM(carga_actual) FROM v_asesor_carga;", ["0"])
    print("MS12: el evento atrasado no reabrió el lead tras la espera concurrente", flush=True)


def probar_reconstruccion(contenedor, esquema):
    consulta = "SELECT RAWTOHEX(id_evento) FROM lectura_actual ORDER BY tema, id_objeto;"
    antes = [fila.strip() for fila in ejecutar(contenedor, esquema, consulta)]
    if not antes:
        raise AssertionError(f"{esquema}: sin datos para reconstruir")
    verificar(contenedor, esquema, "DELETE FROM lectura_actual;\nEXEC reconstruir_lectura;\n" + consulta, antes)
    print(f"{esquema}: reconstrucción idéntica de {len(antes)} claves", flush=True)


def main(contenedor):
    asegurar_aislamiento(contenedor)
    for esquema in VISTAS:
        instalar(contenedor, esquema)
    probar_ficha(contenedor)
    probar_carga(contenedor)
    probar_embudo(contenedor)
    probar_concurrencia(contenedor)
    for esquema in VISTAS:
        probar_reconstruccion(contenedor, esquema)
    verificar(contenedor, "MS14", "SELECT fn_evento_verificar() FROM dual;", ["0"])


if __name__ == "__main__":
    main(sys.argv[1])
