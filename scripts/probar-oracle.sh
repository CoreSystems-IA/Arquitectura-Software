#!/usr/bin/env bash
# SCRUM-51. Prueba exclusivamente sobre un contenedor nuevo, en una red interna sin puertos publicados.
set -euo pipefail
set +x
cd "$(dirname "$0")/.."
raiz=$(pwd)
if command -v cygpath >/dev/null; then
  raiz=$(cygpath -m "$raiz")
  export MSYS_NO_PATHCONV=1
fi

esperar_oracle() {
  local limite=$((SECONDS + 900))
  until docker exec "$id" healthcheck.sh >/dev/null 2>&1 &&
        docker logs "$id" 2>&1 | grep 'DATABASE IS READY TO USE' >/dev/null; do
    if [[ $(docker inspect -f '{{.State.Running}}' "$id") != true || $SECONDS -ge $limite ]]; then
      echo "Oracle de prueba no terminó de arrancar." >&2
      docker logs "$id" 2>&1 | grep -Eo 'ORA-[0-9]+|TNS-[0-9]+|SP2-[0-9]+|No se pudo inicializar July' | tail -10
      return 1
    fi
    sleep 5
  done
}

ORACLE_PASSWORD="J$(openssl rand -hex 14)"
JULY_SCHEMA_PASSWORD="J&$(openssl rand -hex 14)"
export ORACLE_PASSWORD JULY_SCHEMA_PASSWORD
limpiar_prueba() {
  if [[ -n ${id:-} ]]; then
    docker stop --time 60 "$id" >/dev/null && docker rm -v "$id" >/dev/null
  fi
  docker network rm "$red" >/dev/null
}

# Oracle Free necesita una interfaz además de loopback para arrancar.
id=''
red=$(docker network create --internal "july-prueba-$(openssl rand -hex 8)")
trap limpiar_prueba EXIT
id=$(docker run -d --network "$red" --label july.prueba=SCRUM-51 \
  -e ORACLE_PASSWORD -e JULY_SCHEMA_PASSWORD -e JULY_PRUEBA_AISLADA=SCRUM-51 \
  --mount "type=bind,src=$raiz/deployments/configs/oracle/init,dst=/container-entrypoint-initdb.d,readonly" \
  --mount type=volume,dst=/opt/oracle/oradata gvenzl/oracle-free:23-slim)
unset ORACLE_PASSWORD JULY_SCHEMA_PASSWORD
echo "Arranque aislado de Oracle Free 23-slim..."
esperar_oracle
docker exec -i "$id" bash -s -- inicial < scripts/verificar-oracle.sh
docker restart --time 60 "$id" >/dev/null
esperar_oracle
docker exec -i "$id" bash -s -- reinicio < scripts/verificar-oracle.sh
