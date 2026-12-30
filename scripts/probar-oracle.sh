#!/usr/bin/env bash
# Pruebas de BD sin puertos. Solo la demostración interactiva publica en loopback.
set -euo pipefail
set +x
cd "$(dirname "$0")/.."
prueba=SCRUM-51
sinteticos=false
if [[ $# == 1 && ( $1 == --sinteticos || $1 == --demo-sinteticos ) ]]; then
  sinteticos=true
  if [[ $1 == --demo-sinteticos && ! -t 0 ]]; then
    echo 'La demostración necesita una terminal interactiva.' >&2
    exit 2
  fi
  case "$(docker context inspect --format '{{.Endpoints.docker.Host}}')" in
    unix://*|npipe://*) ;;
    *) echo 'Se requiere Docker local.' >&2; exit 2 ;;
  esac
  if [[ -n ${DOCKER_HOST:-} ]]; then
    echo 'Usar el contexto local sin sobrescribir DOCKER_HOST.' >&2
    exit 2
  fi
fi
if [[ $# == 1 && ( $1 == --ddl || $1 == --versionado || $1 == --bitacora || $1 == --proyecciones || $1 == --retencion || $sinteticos == true ) ]]; then
  prueba=SCRUM-49
  python=(python3)
  if command -v cygpath >/dev/null; then python=(py -X utf8); fi
  "${python[@]}" -B tests/Shared/Oracle/test_ddl.py
  if [[ $1 != --ddl ]]; then
    "${python[@]}" -B tests/Shared/Oracle/test_versionado.py
  fi
  "${python[@]}" -B scripts/generar-ddl-backend.py
elif (( $# != 0 )); then
  echo "Uso: bash scripts/probar-oracle.sh [--ddl|--versionado|--bitacora|--proyecciones|--retencion|--sinteticos|--demo-sinteticos]" >&2
  exit 2
fi
raiz=$(pwd)
if command -v cygpath >/dev/null; then
  raiz=$(cygpath -m "$raiz")
  export MSYS_NO_PATHCONV=1
fi

esperar_oracle() {
  # Contar sondeos activos evita agotar el tiempo de arranque si se suspende el equipo.
  local restantes=180
  until docker exec "$id" healthcheck.sh >/dev/null 2>&1 &&
        docker logs "$id" 2>&1 | grep 'DATABASE IS READY TO USE' >/dev/null; do
    if [[ $(docker inspect -f '{{.State.Running}}' "$id") != true || $restantes -le 0 ]]; then
      echo "Oracle de prueba no terminó de arrancar." >&2
      docker logs "$id" 2>&1 | grep -Eo 'ORA-[0-9]+|TNS-[0-9]+|SP2-[0-9]+|No se pudo inicializar July' | tail -10
      return 1
    fi
    restantes=$((restantes - 1))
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
opciones_red=(--internal)
opciones_db=()
if [[ $sinteticos == true ]]; then
  export JULY_ENSAYO_ID
  JULY_ENSAYO_ID=$(openssl rand -hex 16)
  opciones_db+=(--label "july.sinteticos=$JULY_ENSAYO_ID")
  if [[ $1 == --demo-sinteticos ]]; then
    opciones_red=()
    opciones_db+=(-p 127.0.0.1::1521)
  fi
fi
red=$(docker network create "${opciones_red[@]}" "july-prueba-$(openssl rand -hex 8)")
trap limpiar_prueba EXIT
id=$(docker run -d --network "$red" "${opciones_db[@]}" --label "july.prueba=$prueba" \
  -e ORACLE_PASSWORD -e JULY_SCHEMA_PASSWORD -e "JULY_PRUEBA_AISLADA=$prueba" \
  --mount "type=bind,src=$raiz/deployments/configs/oracle/init,dst=/container-entrypoint-initdb.d,readonly" \
  --mount type=volume,dst=/opt/oracle/oradata gvenzl/oracle-free:23-slim)
unset ORACLE_PASSWORD JULY_SCHEMA_PASSWORD
echo "Arranque aislado de Oracle Free 23-slim..."
esperar_oracle
if [[ $prueba == SCRUM-49 ]]; then
  docker exec -i "$id" bash -s < scripts/verificar-oracle.sh
  "${python[@]}" -B scripts/ddl_oracle.py "$id"
  if [[ $sinteticos == true ]]; then
    "${python[@]}" -B tests/Shared/Oracle/prueba_sinteticos.py "$id" "$1"
    exit 0
  fi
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
