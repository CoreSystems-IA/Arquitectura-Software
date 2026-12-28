"""Contrasta PLA-07 con la sintaxis de DAT-02 y el reparto de DAT-01 §7.5."""

from collections import Counter
import re

from modelo_oracle import DOCUMENTOS, MODELO, esquema_destino, propietarios, referencias

MATRIZ = DOCUMENTOS / "Complementarios/planes/referencias-entre-esquemas.md"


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
