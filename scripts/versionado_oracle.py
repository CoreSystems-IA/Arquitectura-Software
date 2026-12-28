"""SCRUM-53. Instala las protecciones sobre el DDL ensayado por SCRUM-49."""

from dataclasses import dataclass
import re

from ddl_oracle import DDL, asegurar_aislamiento, ejecutar

RUTA = DDL.parent / "versionado"


@dataclass(frozen=True)
class Configuracion:
    tabla: str
    clave: str
    detalles: tuple[str, ...]


REGLAS = Configuracion("REGLA_NEGOCIO", "ID_REGLA", ("REGLA_PARAMETRO",))
CONFIGURACIONES = {
    "MS02": Configuracion("PLANTILLA_MENSAJE", "ID_PLANTILLA", ("PLANTILLA_OPCION",)),
    "MS08": Configuracion(
        "LINEA_CREDITO_VERSION", "ID_LINEA_VERSION", ("LINEA_PLAZO", "LINEA_REQUISITO", "LINEA_PALABRA_CLAVE")
    ),
    "MS09": REGLAS,
    "MS11": REGLAS,
    "MS12": REGLAS,
}


def generar_triggers(config, columnas):
    # Incluir también las columnas nuevas del proveedor. Un UPDATE mixto debe fallar.
    if not {config.clave, "VERSION", "VIGENTE"}.issubset(columnas):
        raise ValueError(f"Configuración incompleta en {config.tabla}")
    if not all(re.fullmatch(r"[A-Z][A-Z0-9_]{0,127}", nombre) for nombre in columnas):
        raise ValueError("Identificador inesperado en el diccionario")
    campos = sorted(set(columnas) - {"VIGENTE"})
    predicado = "\n        OR ".join(f"UPDATING('{nombre}')" for nombre in campos)
    cabecera = (RUTA / "cabecera.sql").read_text(encoding="utf-8")
    detalle = (RUTA / "detalle.sql").read_text(encoding="utf-8")
    yield cabecera.format(tabla=config.tabla, id=config.clave, cambio_contenido=predicado)
    for tabla in config.detalles:
        yield detalle.format(detalle=tabla, id=config.clave)


def aplicar_triggers(contenedor, esquema, sql, cantidad):
    if esquema not in CONFIGURACIONES and esquema != "MS07":
        raise ValueError("Esquema ajeno a la instalación de SCRUM-53")
    ejecutar(contenedor, "inventario", f"GRANT CREATE TRIGGER TO {esquema};")
    try:
        ejecutar(contenedor, esquema, sql)
    finally:
        ejecutar(contenedor, "inventario", f"REVOKE CREATE TRIGGER FROM {esquema};")
    validos = ejecutar(contenedor, esquema, """
        SELECT COUNT(*) FROM user_triggers t JOIN user_objects o ON o.object_name = t.trigger_name
        WHERE o.object_type = 'TRIGGER' AND o.status = 'VALID' AND t.status = 'ENABLED'
          AND (t.trigger_name LIKE 'TG_VERSION_%' OR t.trigger_name = 'TG_SIMULACION_HISTORICA');
    """)
    if [int(n) for n in validos] != [cantidad]:
        raise ValueError(f"{esquema}: faltan triggers válidos y habilitados")


def instalar(contenedor):
    asegurar_aislamiento(contenedor)
    for esquema, config in CONFIGURACIONES.items():
        columnas = ejecutar(contenedor, esquema, (
            f"SELECT column_name FROM user_tab_columns WHERE table_name = '{config.tabla}';"
        ))
        sql = "\n".join(generar_triggers(config, [c.strip() for c in columnas]))
        aplicar_triggers(contenedor, esquema, sql, 1 + len(config.detalles))
        print(f"{esquema}: protección de {config.tabla} y detalles OK", flush=True)
    ejecutar(contenedor, "MS06", (RUTA / "MS06.sql").read_text(encoding="utf-8"))
    aplicar_triggers(contenedor, "MS07", (RUTA / "MS07.sql").read_text(encoding="utf-8"), 1)
    permisos = ejecutar(contenedor, "inventario", """
        SELECT grantee FROM dba_sys_privs
        WHERE privilege = 'CREATE TRIGGER' AND REGEXP_LIKE(grantee, '^MS[0-9]{2}$');
    """)
    if permisos:
        raise ValueError("No se retiraron todos los privilegios temporales")
