#!/usr/bin/env bash
# Pruebas de BD. Contenedor nuevo, red interna y ningún puerto publicado.
set -euo pipefail
set +x
cd "$(dirname "$0")/.."
prueba=SCRUM-51
if [[ $# == 1 && ( $1 == --ddl || $1 == --versionado || $1 == --bitacora || $1 == --proyecciones || $1 == --retencion ) ]]; then
  prueba=SCRUM-49
  python=(python3)
  if command -v cygpath >/dev/null; then python=(py -X utf8); fi
  "${python[@]}" -B tests/Shared/Oracle/test_ddl.py
  if [[ $1 != --ddl ]]; then
    "${python[@]}" -B tests/Shared/Oracle/test_versionado.py
  fi
  "${python[@]}" -B scripts/generar-ddl-backend.py
elif (( $# != 0 )); then
  echo "Uso: bash scripts/probar-oracle.sh [--ddl|--versionado|--bitacora|--proyecciones|--retencion]" >&2
  exit 2
fi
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
    docker stop --timeout 60 "$id" >/dev/null && docker rm -v "$id" >/dev/null
  fi
  docker network rm "$red" >/dev/null
}

# Oracle Free necesita una interfaz además de loopback para arrancar.
id=''
red=$(docker network create --internal "july-prueba-$(openssl rand -hex 8)")
trap limpiar_prueba EXIT
id=$(docker run -d --network "$red" --label "july.prueba=$prueba" \
  -e ORACLE_PASSWORD -e JULY_SCHEMA_PASSWORD -e "JULY_PRUEBA_AISLADA=$prueba" \
  --mount "type=bind,src=$raiz/deployments/configs/oracle/init,dst=/container-entrypoint-initdb.d,readonly" \
  --mount type=volume,dst=/opt/oracle/oradata gvenzl/oracle-free:23-slim)
unset ORACLE_PASSWORD JULY_SCHEMA_PASSWORD
echo "Arranque aislado de Oracle Free 23-slim..."
esperar_oracle
if [[ $prueba == SCRUM-49 ]]; then
  docker exec -i "$id" bash -s < scripts/verificar-oracle.sh
  "${python[@]}" -B scripts/ddl_oracle.py "$id"
  if [[ $1 != --ddl ]]; then
    "${python[@]}" -B tests/Shared/Oracle/prueba_versionado.py "$id"
  fi
  if [[ $1 == --bitacora || $1 == --proyecciones || $1 == --retencion ]]; then
    "${python[@]}" -B tests/Shared/Oracle/prueba_bitacora.py "$id"
  fi
  if [[ $1 == --proyecciones || $1 == --retencion ]]; then
    "${python[@]}" -B tests/Shared/Oracle/prueba_proyecciones.py "$id"
  fi
  if [[ $1 == --retencion ]]; then
    "${python[@]}" -B tests/Shared/Oracle/prueba_retencion.py "$id"
  fi
else
  docker exec -i "$id" bash -s -- inicial < scripts/verificar-oracle.sh
  docker restart --timeout 60 "$id" >/dev/null
  esperar_oracle
  docker exec -i "$id" bash -s -- reinicio < scripts/verificar-oracle.sh
fi
