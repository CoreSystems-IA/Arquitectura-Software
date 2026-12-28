"""Contrasta PLA-07 con la sintaxis de DAT-02 y el reparto de DAT-01 §7.5."""

from collections import Counter, defaultdict
from pathlib import Path
import re

DOCUMENTOS = Path(__file__).resolve().parents[1] / "Documentacion"
MODELO = DOCUMENTOS / "Arquitectura/1-vista-logica/10-modelo-de-datos/modelo-de-datos-july"
MATRIZ = DOCUMENTOS / "Complementarios/planes/referencias-entre-esquemas.md"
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


def extremo(esquema, tabla, columnas):
    clave = f"({columnas})" if "," in columnas else columnas
    return f"{esquema} {tabla}.{clave}"


def inventario(tablas, relaciones):
    externas = Counter()
    internas = Counter()
    for origen, columnas, destino, claves in relaciones:
        for esquema in tablas[origen]:
            propietario = esquema_destino(tablas, esquema, destino, columnas)
            par = (extremo(esquema, origen, columnas), extremo(propietario, destino, claves))
            grupo = internas if propietario == esquema else externas
            grupo[par] += 1
    return externas, internas


def verificar(modelo, ddl, matriz):
    relaciones = list(referencias(ddl))
    externas, internas = inventario(propietarios(modelo), relaciones)
    filas = [fila.split("|") for fila in matriz.splitlines() if re.match(r"^\| \d+ \|", fila)]
    propuestas = Counter((fila[2].strip(), fila[3].strip()) for fila in filas)
    if propuestas != externas:
        raise ValueError(f"Faltan {externas - propuestas}. Sobran {propuestas - externas}.")
    totales = len(relaciones), sum(externas.values()), sum(internas.values())
    if totales != (39, 26, 17):
        raise ValueError(f"Revisar cambios en DAT-02, referencias y FK locales: {totales}")
    print(f"DAT-02: {totales[0]} FK. Reparto: {totales[1]} referencias y {totales[2]} FK locales.")


if __name__ == "__main__":
    verificar(
        MODELO.with_suffix(".md").read_text(encoding="utf-8"),
        MODELO.with_suffix(".sql").read_text(encoding="utf-8"),
        MATRIZ.read_text(encoding="utf-8"),
    )
