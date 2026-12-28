"""Genera el DDL de prueba desde el commit revisado, sin cambiar de rama ni conectar a Oracle."""

from pathlib import Path
import shutil
import subprocess
import tarfile
import tempfile

from ddl_oracle import BACKEND, RAIZ, SALIDA

REVISION = "b7b11ceea09434e1842ff436177f25fb941e5f43"


def extraer_fuente(raiz):
    paquete = raiz / "backend.tar"
    subprocess.run(
        ["git", "archive", "--format=tar", "-o", str(paquete), REVISION, "--",
         "src", ".editorconfig", "Directory.Build.props", "Directory.Packages.props",
         "global.json", "version.json", "nuget.config"],
        cwd=RAIZ, check=True, timeout=60,
    )
    with tarfile.open(paquete) as archivo:
        archivo.extractall(raiz, filter="data")


def generar(raiz, esquema):
    servicios = raiz / "src/Services"
    fabrica, = servicios.glob(f"Ms{esquema[2:]}.*/*/Shared/Data/*DbContextFactory.cs")
    carpeta = fabrica.parents[2]
    proyecto = carpeta / f"{carpeta.name}.csproj"
    salida = raiz / f"{esquema}.sql"
    subprocess.run(
        ["dotnet", "build", str(proyecto), "-p:TreatWarningsAsErrors=true", "-v:q"],
        cwd=raiz, check=True, timeout=600,
    )
    subprocess.run(
        ["dotnet", "ef", "migrations", "script", "--no-build", "--project", str(proyecto),
         "--output", str(salida)],
        cwd=RAIZ, check=True, timeout=300,
    )


def main():
    SALIDA.mkdir(parents=True, exist_ok=True)
    # La ruta completa del repositorio en Windows puede superar MAX_PATH al anidar src.
    with tempfile.TemporaryDirectory(prefix="j49-") as temporal:
        raiz = Path(temporal)
        extraer_fuente(raiz)
        for esquema in BACKEND:
            print(f"Generando {esquema} desde {REVISION[:7]}", flush=True)
            generar(raiz, esquema)
        for esquema in BACKEND:
            archivo = raiz / f"{esquema}.sql"
            shutil.copyfile(archivo, SALIDA / archivo.name)


if __name__ == "__main__":
    main()
