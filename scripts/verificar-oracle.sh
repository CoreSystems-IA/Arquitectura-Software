#!/usr/bin/env bash
# Dentro del contenedor de July. Sin argumentos solo lee el diccionario y comprueba conexiones.
set -euo pipefail
set +x
modo=${1:-lectura}
case "$modo" in
  lectura) ;;
  inicial|reinicio) [[ ${JULY_PRUEBA_AISLADA:-} == SCRUM-51 ]] || exit 2 ;;
  *) exit 2 ;;
esac
: "${JULY_SCHEMA_PASSWORD:?Falta la clave de los esquemas}"
[[ $JULY_SCHEMA_PASSWORD != *['"'[:cntrl:]]* ]] || exit 2
esquemas=(MS01 MS02 MS04 MS05 MS06 MS07 MS08 MS09 MS10 MS11 MS12 MS13 MS14 QUARTZ)

sqlplus -L -s / as sysdba <<SQL
whenever oserror exit failure
whenever sqlerror exit failure
set feedback off
alter session set container=FREEPDB1;
set serveroutput on
declare
  n number;
  filtro constant varchar2(40) := '^MS[0-9]{2}$|^QUARTZ$';
  procedure comprobar(actual number, esperado number, concepto varchar2) is
  begin
    if actual <> esperado then
      raise_application_error(-20001, concepto || ' esperado=' || esperado || ' actual=' || actual);
    end if;
  end;
begin
  select count(*) into n from dba_users where regexp_like(username, filtro);
  comprobar(n, 14, 'Usuarios');
  select count(*) into n from dba_users where regexp_like(username, filtro) and account_status = 'OPEN';
  comprobar(n, 14, 'Cuentas abiertas');
  select count(*) into n from dba_role_privs where regexp_like(grantee, filtro);
  comprobar(n, 0, 'Roles');
  select count(*) into n from dba_tab_privs
    where (regexp_like(grantee, filtro) and owner <> grantee)
       or (regexp_like(owner, filtro) and grantee = 'PUBLIC');
  comprobar(n, 0, 'Permisos sobre objetos ajenos o públicos');
  select count(*) into n from dba_constraints
    where constraint_type = 'R' and owner <> r_owner and regexp_like(owner, filtro);
  comprobar(n, 0, 'FK entre esquemas');
  select count(*) into n from dba_sys_privs where regexp_like(grantee, filtro)
    and (admin_option = 'YES' or privilege not in ('CREATE SESSION','CREATE TABLE',
      'CREATE TRIGGER','CREATE PROCEDURE','CREATE SEQUENCE','CREATE VIEW'));
  comprobar(n, 0, 'Privilegios inesperados');
  select count(*) into n from dba_sys_privs where regexp_like(grantee, filtro)
    and privilege in ('CREATE SESSION','CREATE TABLE');
  comprobar(n, 28, 'Privilegios de los propietarios');
  select count(*) into n from dba_sys_privs where regexp_like(grantee, filtro)
    and privilege not in ('CREATE SESSION','CREATE TABLE');
  if '$modo' = 'lectura' then
    dbms_output.put_line('Permisos DDL adicionales en el volumen existente: ' || n);
    select count(*) into n from dba_ts_quotas where regexp_like(username, filtro) and max_bytes = -1;
    dbms_output.put_line('Cuotas ilimitadas en el volumen existente: ' || n);
  else
    comprobar(n, 0, 'Permisos DDL adicionales');
    select count(*) into n from dba_ts_quotas where regexp_like(username, filtro)
      and tablespace_name = 'USERS' and max_bytes = 100 * 1024 * 1024;
    comprobar(n, 14, 'Cuotas locales');
  end if;
end;
/
exit
SQL

# La contraseña solo viaja por stdin. Nunca se muestra la salida de CONNECT si falla.
sesion() {
  local usuario=$1
  {
    printf '%s\n' 'whenever oserror exit failure' 'whenever sqlerror exit failure' \
      'set define off echo off verify off feedback off heading off pagesize 0'
    printf 'connect %s/"%s"@//localhost:1521/FREEPDB1\n' "$usuario" "$JULY_SCHEMA_PASSWORD"
    printf "select 1 / case when user = '%s' and sys_context('USERENV','CON_NAME') = 'FREEPDB1' then 1 else 0 end from dual;\n" "$usuario"
    cat
    echo "prompt JULY_OK"
    echo "exit"
  } | sqlplus -L -s /nolog | grep -x JULY_OK >/dev/null || {
    echo "Falló la verificación de $usuario ($modo)." >&2
    return 1
  }
}

for usuario in "${esquemas[@]}"; do
  if [[ $modo == inicial ]]; then
    sesion "$usuario" <<'SQL'
create table prueba_aislamiento (valor number primary key);
insert into prueba_aislamiento values (1);
commit;
SQL
  else
    sesion "$usuario" </dev/null
  fi
done
echo "14 conexiones correctas a FREEPDB1 ($modo)."
if [[ $modo == lectura ]]; then exit 0; fi

for usuario in "${esquemas[@]}"; do
  sesion "$usuario" <<'SQL'
declare
  n number;
  pares number := 0;
  procedure denegar(sentencia varchar2) is
  begin
    execute immediate sentencia into n;
    raise_application_error(-20002, 'Lectura cruzada permitida');
  exception
    when others then
      if sqlcode <> -942 then raise; end if;
  end;
begin
  select count(*) into n from prueba_aislamiento where valor = 1;
  if n <> 1 then raise_application_error(-20003, 'Dato propio ausente'); end if;
  for otro in (select username from all_users
               where regexp_like(username, '^MS[0-9]{2}$|^QUARTZ$') and username <> user) loop
    pares := pares + 1;
    denegar('select count(*) from ' || otro.username || '.prueba_aislamiento');
    begin
      execute immediate 'insert into ' || otro.username || '.prueba_aislamiento values (2)';
      raise_application_error(-20004, 'Escritura cruzada permitida');
    exception
      when others then
        if sqlcode not in (-942, -1031) then raise; end if;
    end;
  end loop;
  if pares <> 13 then raise_application_error(-20005, 'Cobertura incompleta'); end if;
end;
/
SQL
done
echo "Lecturas propias y denegación de lecturas e inserciones cruzadas correctas ($modo)."
