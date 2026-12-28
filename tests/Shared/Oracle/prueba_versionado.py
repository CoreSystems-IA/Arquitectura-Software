"""Pruebas de SCRUM-53 sobre las migraciones y los complementos de SCRUM-49."""

from concurrent.futures import ThreadPoolExecutor
from contextlib import contextmanager
from pathlib import Path
import subprocess
import sys
import time

sys.path.insert(0, str(Path(__file__).resolve().parents[3] / "scripts"))

from ddl_oracle import SESION, asegurar_aislamiento, ejecutar
from versionado_oracle import CONFIGURACIONES, instalar

TIPOS = {"MS09": "PRECALIFICACION", "MS11": "PRIORIDAD", "MS12": "ENRUTAMIENTO"}
INDICES = {"MS08": "UX_LINEA_VIGENTE", "MS02": "UX_PLANTILLA_VIGENTE"}
AUTOR = "HEXTORAW('A35BD5F8760A4B909B805CB134B3B065')"
LINEA = "HEXTORAW('BD02CF93AC1A4CA18B2FF68785A765FB')"
REGLA = "HEXTORAW('F4F783AEA02442BC955701CC0C6A110F')"


def alta(ms, version):
    """Dos publicaciones distintas para la misma clave de negocio."""
    inicial = version == "V1"
    if ms == "MS08":
        identificador = LINEA if inicial else "SYS_GUID()"
        tasa = "0.1234" if inicial else "0.1567"
        return f"""INSERT INTO linea_credito_version
            (id_linea_version, linea_codigo, nombre, tasa, monto_minimo, monto_maximo,
             seguro_tasa_mensual, cargos_fijos, publicado_en, version, vigente, publicado_por)
            VALUES ({identificador}, 'PRUEBA', 'PRUEBA', {tasa}, 1, 1000,
                    0, 0, SYSTIMESTAMP, '{version}', TRUE, {AUTOR});"""
    if ms == "MS02":
        return f"""INSERT INTO plantilla_mensaje
            (id_plantilla, tipo, clave, version, vigente, publicado_por, publicado_en, texto)
            VALUES (SYS_GUID(), 'MENU', NULL, '{version}', TRUE, {AUTOR}, SYSTIMESTAMP, 'Prueba {version}');"""
    identificador = REGLA if inicial else "SYS_GUID()"
    return f"""INSERT INTO regla_negocio
        (id_regla, tipo, publicado_en, version, vigente, publicado_por)
        VALUES ({identificador}, '{TIPOS[ms]}', SYSTIMESTAMP, '{version}', TRUE, {AUTOR});"""


def detalles(ms):
    if ms == "MS08":
        return [
            f"INSERT INTO linea_plazo (id_linea_version, plazo_meses) VALUES ({LINEA}, 12);",
            f"""INSERT INTO linea_requisito (id_linea_version, tipo, orden, descripcion)
                VALUES ({LINEA}, 'LINEA', 1, 'PRUEBA');""",
            f"INSERT INTO linea_palabra_clave (id_linea_version, palabra) VALUES ({LINEA}, 'PRUEBA');",
        ]
    if ms == "MS02":
        return ["""INSERT INTO plantilla_opcion (id_plantilla, orden, texto)
                   SELECT id_plantilla, 1, 'PRUEBA' FROM plantilla_mensaje WHERE version='V1';"""]
    return [f"INSERT INTO regla_parametro (id_regla, clave, valor) VALUES ({REGLA}, 'PRUEBA', 'A');"]


def exigir_error(sentencia, codigo, nombre=""):
    verificar = f"IF INSTR(SQLERRM, '{nombre}') = 0 THEN RAISE; END IF;" if nombre else "NULL;"
    return f"""
DECLARE
    esperado EXCEPTION;
    PRAGMA EXCEPTION_INIT(esperado, {codigo});
BEGIN
    {sentencia}
    RAISE_APPLICATION_ERROR(-20990, 'La operacion debio fallar');
EXCEPTION WHEN esperado THEN
    {verificar}
END;
/"""


def comprobar_bloqueos(contenedor, ms):
    config = CONFIGURACIONES[ms]
    tabla = config.tabla
    cambios = {"MS08": "tasa = 0.25", "MS02": "texto = 'ALTERADO'"}
    cambio = cambios.get(ms, "version = 'ALTERADA'")
    pruebas = [
        exigir_error(f"UPDATE {tabla} SET vigente = FALSE, {cambio};", -20053),
        exigir_error(f"DELETE FROM {tabla};", -20053),
    ]
    for hija, insercion in zip(config.detalles, detalles(ms), strict=True):
        pruebas.extend([
            exigir_error(f"DELETE FROM {hija};", -20054),
            exigir_error(f"UPDATE {hija} SET {config.clave} = {config.clave};", -20054),
            exigir_error(insercion, -20055),
        ])
    ejecutar(contenedor, ms, "\n".join(pruebas))


def esperar_sesion(contenedor, condicion):
    limite = time.monotonic() + 40
    while time.monotonic() < limite:
        filas = ejecutar(contenedor, "inventario", f"SELECT COUNT(*) FROM v$session WHERE {condicion};")
        if int(filas[0]) == 1:
            return
        time.sleep(0.25)
    raise TimeoutError("Oracle no confirmó la sincronización entre las dos sesiones")


@contextmanager
def publicacion_pendiente(contenedor, ms):
    """Mantiene V1 abierta hasta observar el bloqueo real de la segunda sesión."""
    comando = ["docker", "exec", "-i", contenedor, "bash", "-c", SESION, "july", ms]
    with subprocess.Popen(comando, stdin=subprocess.PIPE, stdout=subprocess.PIPE,
                          stderr=subprocess.PIPE, encoding="utf-8") as primera:
        cierre = "ROLLBACK;\n"
        try:
            primera.stdin.write("\n".join([alta(ms, "V1"), *detalles(ms),
                "EXEC DBMS_APPLICATION_INFO.SET_MODULE('JULY53','V1');", ""]))
            primera.stdin.flush()
            esperar_sesion(contenedor, "module = 'JULY53' AND action = 'V1'")
            yield
            cierre = "COMMIT;\n"
        finally:
            try:
                salida, _ = primera.communicate(cierre, timeout=30)
            except subprocess.TimeoutExpired:
                primera.kill()
                raise
        if primera.returncode or not salida.strip().endswith("JULY_OK"):
            raise RuntimeError(f"{ms}: fallo al confirmar la primera publicación")


def probar_concurrencia(contenedor, ms):
    indice = INDICES.get(ms, "UX_REGLA_VIGENTE")
    rival = "EXEC DBMS_APPLICATION_INFO.SET_MODULE('JULY53','V2');\n"
    rival += exigir_error(alta(ms, "V2"), -1, indice)
    with ThreadPoolExecutor(max_workers=1) as grupo:
        with publicacion_pendiente(contenedor, ms):
            segunda = grupo.submit(ejecutar, contenedor, ms, rival)
            esperar_sesion(contenedor, """
                module = 'JULY53' AND action = 'V2' AND blocking_session IN
                (SELECT sid FROM v$session WHERE module = 'JULY53' AND action = 'V1')
            """)
        segunda.result()
    print(f"{ms}: bloqueo real y rechazo por {indice}", flush=True)


def preparar(contenedor):
    ejecutar(contenedor, "MS08", "INSERT INTO linea_credito (codigo) VALUES ('PRUEBA');")
    ejecutar(contenedor, "MS12", f"""
        INSERT INTO colaborador (id_colaborador, nombre, rol, correo)
        VALUES ({AUTOR}, 'PRUEBA', 'ADMINISTRADOR', 'autor@example.invalid');
    """)


SOLICITUD = "HEXTORAW('8633BE4FBF2E4D18B0D5AFF16660020B')"
SIMULACION = "HEXTORAW('6684A0B5063244E38BC248C3597CFA9A')"


def registrar_resultados(contenedor):
    # Mismos identificadores lógicos, conexiones separadas en cada servicio.
    ejecutar(contenedor, "MS07", f"""
        INSERT INTO simulacion (id_simulacion, id_solicitud, id_linea_version, linea_codigo, linea_version,
            origen, monto, plazo, tasa, cuota_mensual, intereses, seguros, cargos, total_pagar, calculada_en)
        VALUES ({SIMULACION}, {SOLICITUD}, {LINEA}, 'PRUEBA', 'V1',
            'SOLICITADA', 100.05, 12, 0.1234, 10, 1.01, 0, 0, 101.06, SYSTIMESTAMP);
    """)
    resultado = f"""UPDATE solicitud_credito SET resultado = 'APTO', capacidad_pago = 100,
        id_regla_precalificacion = {REGLA}, precalificado_en = SYSTIMESTAMP"""
    rechazo = exigir_error(resultado + f" WHERE id_solicitud = {SOLICITUD};", -2290, "CK_PRECALIFICACION_VERSION")
    ejecutar(contenedor, "MS06", f"""
        INSERT INTO solicitud_credito (id_solicitud, id_lead, id_prospecto, linea_codigo, estado, creada_en,
            id_simulacion_elegida, monto, plazo, destino, ingresos_mensuales, ingresos_origen,
            actividad_economica, actividad_origen)
        VALUES ({SOLICITUD}, SYS_GUID(), SYS_GUID(), 'PRUEBA', 'CONFIRMADA', SYSTIMESTAMP,
            {SIMULACION}, 100.05, 12, 'PRUEBA', 500, 'DECLARADO', 'PRUEBA', 'DECLARADO');
        {rechazo}
        {resultado}, version_reglas = 'V1' WHERE id_solicitud = {SOLICITUD};
    """)


def comprobar_version_repetida(contenedor, ms):
    tabla = CONFIGURACIONES[ms].tabla
    indice = {"MS02": "UQ_PLANTILLA_VERSION", "MS08": "UQ_LINEA_VERSION"}.get(ms, "UQ_REGLA_VERSION")
    reactivar = f"UPDATE {tabla} SET vigente = TRUE WHERE version = 'V1';"
    vigencia = INDICES.get(ms, "UX_REGLA_VIGENTE")
    # Aislar la unicidad histórica de la restricción de vigencia.
    ejecutar(contenedor, ms, f"""
        {exigir_error(reactivar, -1, vigencia)}
        UPDATE {tabla} SET vigente = FALSE WHERE version = 'V2';
        {exigir_error(alta(ms, "V2"), -1, indice)}
        ROLLBACK;
    """)


def publicar_siguiente(contenedor, ms):
    tabla = CONFIGURACIONES[ms].tabla
    # En el esquema desechable hay una única clave de negocio por familia.
    cambio = f"""UPDATE {tabla} SET vigente = FALSE WHERE version = 'V1' AND vigente = TRUE;
        {alta(ms, 'V2')}"""
    ejecutar(contenedor, ms, f"""
        SAVEPOINT antes_de_publicar;
        {cambio}
        ROLLBACK TO antes_de_publicar;
        DECLARE
            activas NUMBER;
        BEGIN
            SELECT COUNT(*) INTO activas FROM {tabla} WHERE vigente = TRUE AND version = 'V1';
            IF activas <> 1 THEN RAISE_APPLICATION_ERROR(-20991, 'Se perdio V1 al revertir'); END IF;
        END;
        /
        {cambio}
    """)
    comprobar_version_repetida(contenedor, ms)
    filas = ejecutar(contenedor, ms, f"""
        SELECT version || CASE WHEN vigente THEN ':activa' ELSE ':historica' END
        FROM {tabla} ORDER BY version;
    """)
    if filas != ["V1:historica", "V2:activa"]:
        raise AssertionError(f"{ms}: fallo en historial o vigencia")
    print(f"{ms}: reversión y publicación atómica V1 -> V2 OK", flush=True)


def comprobar_historia(contenedor):
    pruebas = {
        "MS08": f"""SELECT COUNT(*) FROM linea_credito_version WHERE
            (id_linea_version = {LINEA} AND version = 'V1' AND tasa = 0.1234 AND vigente = FALSE)
            OR (version = 'V2' AND tasa = 0.1567 AND vigente = TRUE);""",
        "MS09": f"""SELECT COUNT(*) FROM regla_negocio
            WHERE id_regla = {REGLA} AND version = 'V1' AND vigente = FALSE;""",
        "MS06": f"""SELECT COUNT(*) FROM solicitud_credito WHERE id_solicitud = {SOLICITUD}
            AND resultado = 'APTO' AND id_simulacion_elegida = {SIMULACION}
            AND id_regla_precalificacion = {REGLA} AND version_reglas = 'V1';""",
        "MS07": f"""SELECT COUNT(*) FROM simulacion WHERE id_simulacion = {SIMULACION}
            AND id_linea_version = {LINEA} AND linea_version = 'V1'
            AND tasa = 0.1234 AND total_pagar = 101.06;""",
    }
    ejecutar(contenedor, "MS07", "\n".join([
        exigir_error("UPDATE simulacion SET linea_version = 'V2';", -20056),
        exigir_error("UPDATE simulacion SET tasa = 0.1567;", -20056),
    ]))
    for ms, consulta in pruebas.items():
        esperado = 2 if ms == "MS08" else 1
        if int(ejecutar(contenedor, ms, consulta)[0]) != esperado:
            raise AssertionError(f"{ms}: la evidencia histórica no coincide")
    print("Simulación y precalificación de V1 conservadas tras publicar V2.", flush=True)


def main(contenedor):
    asegurar_aislamiento(contenedor)
    instalar(contenedor)
    preparar(contenedor)
    for ms in CONFIGURACIONES:
        probar_concurrencia(contenedor, ms)
        comprobar_bloqueos(contenedor, ms)
    registrar_resultados(contenedor)
    for ms in CONFIGURACIONES:
        publicar_siguiente(contenedor, ms)
    comprobar_historia(contenedor)


if __name__ == "__main__":
    main(sys.argv[1])
