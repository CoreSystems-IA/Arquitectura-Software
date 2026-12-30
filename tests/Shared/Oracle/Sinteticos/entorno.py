"""Guardas de ejecución exclusivas del contenedor nuevo creado por probar-oracle.sh."""

import json
import os
import re
import subprocess

from ddl_oracle import asegurar_aislamiento


def validar(modo, marca, datos):
    if not re.fullmatch("[0-9a-f]{32}", marca) or datos["marca"] != marca:
        raise ValueError("Se requiere una instancia nueva del ensayo de SCRUM-58")
    if datos["imagen"] != "gvenzl/oracle-free:23-slim" or datos["compose"]:
        raise ValueError("El contenedor no pertenece al laboratorio")
    if not re.fullmatch(r"july-prueba-[a-f0-9]{16}", datos["red"]):
        raise ValueError("Red ajena al laboratorio")
    if not re.fullmatch("[0-9a-f]{64}", datos["volumen"]):
        raise ValueError("Se requiere el volumen anónimo del ensayo")
    puertos = {clave: valor for clave, valor in datos["puertos"].items() if valor}
    if modo == "--sinteticos" and not puertos:
        return None
    if modo == "--demo-sinteticos" and list(puertos) == ["1521/tcp"]:
        enlaces = puertos["1521/tcp"]
        if len(enlaces) == 1 and enlaces[0]["HostIp"] == "127.0.0.1":
            puerto = int(enlaces[0]["HostPort"])
            if 1024 <= puerto <= 65535:
                return puerto
    raise ValueError("Puerto o modo no autorizado")


def comprobar(db, modo):
    asegurar_aislamiento(db)
    # Evitar inspeccionar las variables de entorno que contienen secretos de Oracle.
    plantilla = """{"marca":{{json (index .Config.Labels "july.sinteticos")}},
        "compose":{{json (index .Config.Labels "com.docker.compose.project")}},
        "imagen":{{json .Config.Image}},"red":"{{range $nombre, $red := .NetworkSettings.Networks}}{{$nombre}}{{end}}",
        "puertos":{{json .NetworkSettings.Ports}},
        "volumen":"{{range .Mounts}}{{if eq .Destination "/opt/oracle/oradata"}}{{.Name}}{{end}}{{end}}"}"""
    salida = subprocess.check_output(["docker", "inspect", "-f", plantilla, db], timeout=30)
    return validar(modo, os.getenv("JULY_ENSAYO_ID", ""), json.loads(salida))
