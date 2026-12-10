"""HER-01 · Servidor local de render.html: exporta un .drawio del repositorio a PNG sin instalar draw.io.

Sirve la raíz del repositorio y, en /drawio/, la aplicación web de draw.io que trae la extensión de VS Code
(hediet.vscode-drawio). Recibe por POST /save?name=<ruta> el PNG que arma render.html y lo guarda en esa ruta,
relativa a la raíz del repositorio. Solo escucha en 127.0.0.1.

Uso:
    python3 Documentacion/Complementarios/herramientas/servidor.py 8765
    abrir http://localhost:8765/Documentacion/Complementarios/herramientas/render.html y, en su consola:
    await render('Documentacion/Arquitectura/4-vista-fisica/diagrama-de-despliegue-july.drawio',
                 'Documentacion/Arquitectura/4-vista-fisica/imagenes/diagrama-de-despliegue-july.png', 1)
"""
import base64
import glob
import http.server
import os
import sys
import urllib.parse

RAIZ = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", ".."))
EXT = sorted(glob.glob(os.path.expanduser("~/.vscode/extensions/hediet.vscode-drawio-*")))
DRAWIO = os.environ.get("DRAWIO_WEBAPP") or (os.path.join(EXT[-1], "drawio", "src", "main", "webapp") if EXT else "")


def dentro_de(base, ruta):
    ruta = os.path.realpath(ruta)
    return ruta == base or ruta.startswith(os.path.realpath(base) + os.sep)


class Manejador(http.server.SimpleHTTPRequestHandler):
    def translate_path(self, path):
        p = urllib.parse.unquote(urllib.parse.urlparse(path).path)
        if p.startswith("/drawio/"):
            return os.path.join(DRAWIO, p[len("/drawio/"):])
        return os.path.join(RAIZ, p.lstrip("/"))

    def do_POST(self):
        q = urllib.parse.parse_qs(urllib.parse.urlparse(self.path).query)
        destino = os.path.join(RAIZ, q["name"][0])
        if not dentro_de(RAIZ, destino) or not destino.endswith(".png"):
            self.send_error(400, "solo PNG dentro del repositorio")
            return
        data = self.rfile.read(int(self.headers["Content-Length"]))
        if data.startswith(b"data:"):
            data = base64.b64decode(data.split(b",", 1)[1])
        os.makedirs(os.path.dirname(destino), exist_ok=True)
        with open(destino, "wb") as f:
            f.write(data)
        self.send_response(200)
        self.end_headers()
        self.wfile.write(b"ok")


if __name__ == "__main__":
    if not os.path.isdir(DRAWIO):
        sys.exit("No encuentro draw.io: instala la extensión hediet.vscode-drawio o define DRAWIO_WEBAPP.")
    puerto = int(sys.argv[1]) if len(sys.argv) > 1 else 8765
    print(f"Raíz: {RAIZ}\ndraw.io: {DRAWIO}\nhttp://localhost:{puerto}/Documentacion/Complementarios/herramientas/render.html")
    http.server.ThreadingHTTPServer(("127.0.0.1", puerto), Manejador).serve_forever()
