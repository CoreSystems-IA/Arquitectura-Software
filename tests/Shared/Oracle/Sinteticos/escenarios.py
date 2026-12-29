"""Adaptador al cálculo real de MS07 y MS09 sin cambiar de rama ni levantar las APIs."""

from dataclasses import dataclass
from decimal import Decimal
import json
from pathlib import Path
import re
import runpy
import shutil
import subprocess
import tempfile
from uuid import UUID

CARPETA = Path(__file__).resolve().parent
RAIZ = CARPETA.parents[3]
PROYECTO = "July.Oracle.Sinteticos"
RESULTADOS = ("APTO", "A_REVISAR", "NO_APTO")
PARAMETROS = {"porcentajeMaximoCuota": "0.15", "edadMinima": "18", "edadMaxima": "75", "umbralRevision": "0.9"}


@dataclass(frozen=True)
class Caso:
    base: int
    resultado: str
    monto: int
    cuota: Decimal
    intereses: Decimal
    total: Decimal
    capacidad: Decimal
    revision: str | None


def identificador(numero):
    return UUID(f"01a30001-0058-7000-8000-{numero:012x}")


def importe(valor):
    if type(valor) not in (int, Decimal):
        raise ValueError("Se esperaba un importe decimal")
    numero = Decimal(valor)
    if not numero.is_finite() or not 0 < numero < 100000 or numero.as_tuple().exponent < -2:
        raise ValueError("Importe fuera del dominio de la prueba")
    return numero


def validar(datos):
    linea = datos["linea"]
    if linea != dict(Codigo="DEMO", IdLineaVersion=str(identificador(8)), Version="v2",
                     Tasa=Decimal("0.12"), Plazos=[12], MontoMinimo=100, MontoMaximo=5000,
                     SeguroTasaMensual=0, CargosFijos=0) or datos["Parametros"] != PARAMETROS:
        raise ValueError("Catálogo o parámetros distintos a la configuración del ensayo")
    casos = []
    for i, (fila, resultado) in enumerate(zip(datos["escenarios"], RESULTADOS, strict=True), 1):
        base = 100 * i
        sim = fila["simulacion"]
        referencia = dict(IdSimulacion=str(identificador(base + 7)), IdSolicitud=str(identificador(base + 6)),
                          IdLineaVersion=linea["IdLineaVersion"], LineaCodigo="DEMO", LineaVersion="v2",
                          Origen="SOLICITADA", Monto=1750 + i * 250, Plazo=12, Tasa=linea["Tasa"],
                          Seguros=0, Cargos=0, CalculadaEn="2027-01-06T15:05:00+00:00")
        if any(sim[k] != v for k, v in referencia.items()):
            raise ValueError("La simulación no corresponde a la solicitud de prueba")
        if (fila["resultado"], fila["edad"], fila["ingresos"]) != (resultado, 35, 1400):
            raise ValueError("Escenario inesperado de MS09")
        revision = fila["NumeroCasoRevision"]
        if resultado == "A_REVISAR":
            if not re.fullmatch(r"REV-[0-9A-F]{10}", revision or ""):
                raise ValueError("Falta el expediente de revisión")
        elif revision is not None:
            raise ValueError("Expediente fuera de revisión")
        casos.append(Caso(base, resultado, referencia["Monto"], importe(sim["CuotaMensual"]),
                          importe(sim["Intereses"]), importe(sim["TotalPagar"]),
                          importe(fila["CapacidadPago"]), revision))
    return casos


def generar():
    ddl = runpy.run_path(str(RAIZ / "scripts/generar-ddl-backend.py"))
    with tempfile.TemporaryDirectory(prefix="j58-") as trabajo:
        raiz = Path(trabajo)
        ddl["extraer_fuente"](raiz)
        carpeta = raiz / "ensayo"
        carpeta.mkdir()
        proyecto = carpeta / f"{PROYECTO}.csproj"
        shutil.copyfile(CARPETA / f"{proyecto.name}.in", proyecto)
        shutil.copyfile(CARPETA / "Program.cs", carpeta / "Program.cs")
        subprocess.run(["dotnet", "build", str(proyecto), "-p:TreatWarningsAsErrors=true", "-v:q"],
                       cwd=raiz, check=True, timeout=600)
        dll = carpeta / "bin/Debug/net10.0" / f"{PROYECTO}.dll"
        salida = subprocess.check_output(["dotnet", str(dll)], cwd=raiz, timeout=60)
        repeticion = subprocess.check_output(["dotnet", str(dll)], cwd=raiz, timeout=60)
        if salida != repeticion:
            raise AssertionError("MS07 y MS09 produjeron escenarios distintos al repetir la entrada")
        return validar(json.loads(salida, parse_float=Decimal))
