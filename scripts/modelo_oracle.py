"""Lectura del reparto DAT-01 §7.5 y del DDL lógico de DAT-02."""

from collections import defaultdict
from pathlib import Path
import re

DOCUMENTOS = Path(__file__).resolve().parents[1] / "Documentacion"
MODELO = DOCUMENTOS / "Arquitectura/1-vista-logica/10-modelo-de-datos/modelo-de-datos-july"
REGLAS = {
    "id_regla_prioridad": "MS11",
    "id_regla_enrutamiento": "MS12",
    "id_regla_precalificacion": "MS09",
}


def propietarios(documento):
    tablas = defaultdict(list)
    seccion = documento.split("### 7.5 ", 1)[1].split("**Claves foráneas", 1)[0]
    for fila in seccion.splitlines():
        if fila.startswith("| `ms"):
            campos = fila.split("|")
            esquema = campos[1].strip(" `").upper()
            for tabla in re.findall(r"`([a-z_]+)`", campos[3]):
                tablas[tabla].append(esquema)
    return dict(tablas)


def referencias(ddl):
    """DAT-02 usa REFERENCES en línea o tras FOREIGN KEY, incluso en ALTER TABLE."""
    limpio = re.sub(r"--[^\n]*", "", ddl)
    tabla = None
    for linea in re.sub(r"\s+REFERENCES\s+", " REFERENCES ", limpio).splitlines():
        if linea.startswith(("CREATE TABLE ", "ALTER TABLE ")):
            tabla = linea.split()[2]
        if " REFERENCES " not in linea:
            continue
        origen, destino = linea.split(" REFERENCES ")
        columnas = origen.split("FOREIGN KEY ", 1)[1] if "FOREIGN KEY " in origen else origen.split()[0]
        nombre, claves = destino.split("(", 1)
        yield tabla, columnas.strip("()"), nombre.strip(), claves.split(")", 1)[0]


def esquema_destino(tablas, esquema, destino, columnas):
    if destino == "regla_negocio":
        if columnas == "id_regla":
            return esquema
        return REGLAS[columnas.split(",")[0]]
    unico, = tablas[destino]
    return unico
