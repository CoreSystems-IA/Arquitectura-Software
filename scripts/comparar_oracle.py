"""Comparación reproducible del diccionario de FREEPDB1 con DAT-01 y DAT-02."""

from collections import defaultdict
import re

from modelo_oracle import MODELO, esquema_destino, propietarios, referencias

COLUMNAS = """
select owner||'.'||table_name||'|'||column_name||'|'||
       case when data_type='NUMBER' then 'NUMBER('||data_precision||','||data_scale||')'
            when data_type='RAW' then 'RAW('||data_length||')'
            when data_type like '%VARCHAR2' then data_type||'('||char_length||')'
            else data_type end||'|'||nullable
from dba_tab_columns
where regexp_like(owner,'^MS[0-9]{2}$')
  and table_name not in ('INBOX','OUTBOX','__EFMigrationsHistory')
order by owner,table_name,column_id;
"""

RELACIONES = """
select c.owner||'.'||c.table_name||'.'||listagg(a.column_name,',') within group(order by a.position)
       ||' -> '||p.owner||'.'||p.table_name||'.'||listagg(b.column_name,',') within group(order by a.position)
from dba_constraints c
join dba_constraints p on p.owner=c.r_owner and p.constraint_name=c.r_constraint_name
join dba_cons_columns a on a.owner=c.owner and a.constraint_name=c.constraint_name
join dba_cons_columns b on b.owner=p.owner and b.constraint_name=p.constraint_name and b.position=a.position
where c.constraint_type='R' and regexp_like(c.owner,'^MS[0-9]{2}$')
group by c.owner, c.table_name, c.constraint_name, p.owner, p.table_name;
"""


def leer_columnas(cuerpo):
    columnas = {}
    for linea in cuerpo.splitlines():
        partes = linea.split()
        if len(partes) < 2 or len(linea) - len(linea.lstrip()) != 4:
            continue
        if partes[0] not in ("CONSTRAINT", "PRIMARY", "UNIQUE", "CHECK"):
            obligatorio = "NOT NULL" in linea or "PRIMARY KEY" in linea
            columnas[partes[0].upper()] = (partes[1].rstrip(","), obligatorio)
    return columnas


def columnas_logicas(ddl, reparto):
    """DAT-02 declara una columna por línea y las PK compuestas al final de la tabla."""
    tablas = {}
    limpio = re.sub(r"--[^\n]*", "", ddl)
    for bloque in limpio.split("CREATE TABLE ")[1:]:
        nombre, cuerpo = bloque.split("(", 1)
        columnas = leer_columnas(cuerpo.split("\n);", 1)[0])
        tabla = nombre.strip()
        for esquema in reparto[tabla]:
            tablas[f"{esquema}.{tabla.upper()}"] = columnas
    return tablas


def relaciones_logicas(ddl, reparto):
    locales = set()
    for tabla, origen, destino, columnas in referencias(ddl):
        for ms in reparto[tabla]:
            if ms == esquema_destino(reparto, ms, destino, origen):
                par = f"{ms}.{tabla}.{origen.replace(' ', '')} -> {ms}.{destino}.{columnas.replace(' ', '')}"
                locales.add(par.upper())
    return locales


def validar_integridad_logica(esperado, fisico, locales, claves):
    """Falla si se pierden montos, tasas o una relación local de DAT-02."""
    faltantes = locales - set(claves)
    agenda = {
        "MS10.CITA.AGENCIA_CODIGO,FECHA_HORA -> MS10.HORARIO_AGENCIA.AGENCIA,FECHA_HORA",
        "MS10.HORARIO_AGENCIA.AGENCIA -> MS10.AGENCIA.CODIGO",
    }
    # La diferencia se sigue informando aunque el camino por horario sea válido.
    if agenda.issubset(claves):
        faltantes.discard("MS10.CITA.AGENCIA_CODIGO -> MS10.AGENCIA.CODIGO")
    if faltantes:
        raise ValueError(f"FK internas sin respaldo: {sorted(faltantes)}")

    for tabla, campos in esperado.items():
        for nombre, (tipo, _) in campos.items():
            if not tipo.startswith("NUMERIC("):
                continue
            real = fisico.get(tabla, {}).get(nombre)
            if not real or real[0] != tipo_oracle(tipo):
                raise ValueError(f"Falta el tipo financiero de {tabla}.{nombre}: {tipo}")


def tipo_oracle(tipo):
    if tipo.startswith("NUMERIC("):
        return tipo.replace("NUMERIC", "NUMBER")
    if tipo.startswith("VARCHAR("):
        return tipo.replace("VARCHAR", "VARCHAR2")
    return {
        "TIMESTAMPTZ": "TIMESTAMP WITH TIME ZONE", "DATE": "DATE",
        "BOOLEAN": "BOOLEAN", "UUID": "RAW(16)", "TEXT": "CLOB",
        "SMALLINT": "NUMBER(5,0)", "BIGINT": "NUMBER(19,0)",
    }.get(tipo)


def diferencias_columnas(tabla, esperado, actual):
    for campo in sorted(esperado.keys() - actual.keys()):
        yield f"FALTA {tabla}.{campo}"
    for campo in sorted(actual.keys() - esperado.keys()):
        yield f"EXTRA {tabla}.{campo}"
    for campo in sorted(esperado.keys() & actual.keys()):
        tipo, obligatorio = esperado[campo]
        fisico, permite_nulo = actual[campo]
        normalizado = re.sub(r"TIMESTAMP\(\d+\)", "TIMESTAMP", fisico)
        objetivo = tipo_oracle(tipo)
        if objetivo and objetivo != normalizado:
            yield f"TIPO {tabla}.{campo} {fisico} / {objetivo}"
        if obligatorio == permite_nulo:
            yield f"NULABILIDAD {tabla}.{campo} nullable={permite_nulo}"


def comparar(filas, claves):
    reparto = propietarios(MODELO.with_suffix(".md").read_text(encoding="utf-8"))
    ddl = MODELO.with_suffix(".sql").read_text(encoding="utf-8")
    esperado = columnas_logicas(ddl, reparto)
    locales = relaciones_logicas(ddl, reparto)
    fisico = defaultdict(dict)
    for fila in filas:
        tabla, columna, tipo, nullable = fila.strip().split("|")
        fisico[tabla][columna] = (tipo, nullable == "Y")
    for tabla in sorted(esperado.keys() - fisico.keys()):
        yield f"FALTA TABLA {tabla}"
    for tabla in sorted(fisico.keys() - esperado.keys()):
        yield f"EXTRA TABLA {tabla}"
    for tabla in sorted(esperado.keys() & fisico.keys()):
        yield from diferencias_columnas(tabla, esperado[tabla], fisico[tabla])
    for clave in sorted(locales - set(claves)):
        yield f"FALTA FK {clave}"
    for clave in sorted(set(claves) - locales):
        yield f"EXTRA FK {clave}"
    validar_integridad_logica(esperado, fisico, locales, claves)
