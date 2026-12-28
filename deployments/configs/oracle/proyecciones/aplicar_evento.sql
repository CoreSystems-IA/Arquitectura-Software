-- Entrada para un consumidor que ya validó el contrato AsyncAPI de Backend.
-- Se conservan únicamente campos usados por la proyección de cada propietario.
CREATE OR REPLACE PROCEDURE aplicar_evento (p_ruta VARCHAR2, p_evento CLOB)
AUTHID DEFINER IS
    mensaje JSON_OBJECT_T;
    datos JSON_OBJECT_T := JSON_OBJECT_T();
    propietario CONSTANT VARCHAR2(128) := SYS_CONTEXT('USERENV', 'CURRENT_USER');
    tema VARCHAR2(48) := p_ruta;
    objeto RAW(16);
    instante VARCHAR2(40);
    valido NUMBER;

    FUNCTION texto(nombre VARCHAR2) RETURN VARCHAR2 IS
        valor VARCHAR2(4000);
    BEGIN
        valor := mensaje.get_string(nombre);
        IF TRIM(valor) IS NULL OR NOT mensaje.get(nombre).is_string THEN
            RAISE_APPLICATION_ERROR(-20072, 'Campo de texto requerido: ' || nombre);
        END IF;
        RETURN valor;
    END;

    FUNCTION uuid(nombre VARCHAR2) RETURN RAW IS
        valor VARCHAR2(4000) := texto(nombre);
    BEGIN
        IF NOT REGEXP_LIKE(valor, '^[[:xdigit:]]{8}(-[[:xdigit:]]{4}){3}-[[:xdigit:]]{12}$') THEN
            RAISE_APPLICATION_ERROR(-20073, 'UUID invalido: ' || nombre);
        END IF;
        RETURN HEXTORAW(REPLACE(valor, '-'));
    END;

    PROCEDURE referencia(nombre VARCHAR2) IS
    BEGIN
        datos.put(nombre, RAWTOHEX(uuid(nombre)));
    END;

    PROCEDURE copiar(nombre VARCHAR2) IS
    BEGIN
        IF mensaje.has(nombre) THEN
            datos.put(nombre, mensaje.get(nombre));
        END IF;
    END;

    FUNCTION fecha(nombre VARCHAR2) RETURN VARCHAR2 IS
        valor VARCHAR2(100) := REPLACE(texto(nombre), 'Z', '+00:00');
        convertido TIMESTAMP(7) WITH TIME ZONE;
    BEGIN
        IF NOT REGEXP_LIKE(valor, 'T[0-9]{2}:[0-9]{2}:[0-9]{2}([.][0-9]{1,7})?[+-][0-9]{2}:[0-9]{2}$') THEN
            RAISE_APPLICATION_ERROR(-20074, 'Instante sin zona o precision incorrecta');
        END IF;
        convertido := TO_TIMESTAMP_TZ(valor, 'YYYY-MM-DD"T"HH24:MI:SS.FFTZH:TZM');
        RETURN TO_CHAR(convertido, 'YYYY-MM-DD"T"HH24:MI:SS.FF7TZH:TZM');
    END;

    PROCEDURE importe(nombre VARCHAR2) IS
        valor NUMBER := mensaje.get_number(nombre);
    BEGIN
        IF valor IS NULL OR NOT mensaje.get(nombre).is_number OR valor < 0
            OR valor >= 1e12 OR valor <> ROUND(valor, 2) THEN
            RAISE_APPLICATION_ERROR(-20075, 'Importe invalido: ' || nombre);
        END IF;
        datos.put(nombre, valor);
    END;

    PROCEDURE ficha IS
        plazo NUMBER;
    BEGIN
        CASE
            WHEN tema IN ('ms05.lead-registrado', 'ms05.lead-precalificado') THEN
                objeto := uuid('idLead');
                referencia('idProspecto');
                referencia('idConversacion');
                datos.put('linea', texto('linea'));
                IF tema = 'ms05.lead-registrado' AND texto('estado') <> 'NUEVO' THEN
                    RAISE_APPLICATION_ERROR(-20079, 'Estado inicial de lead no reconocido');
                ELSIF tema = 'ms05.lead-precalificado' THEN
                    datos.put('resultado', texto('resultado'));
                END IF;
            WHEN tema = 'ms02.conversacion-iniciada' THEN
                objeto := uuid('idConversacion');
                referencia('idProspecto');
                datos.put('canal', texto('canal'));
            WHEN tema = 'ms04.socio-reconocido' THEN
                objeto := uuid('idProspecto');
                datos.put('condicionSocio', texto('condicionSocio'));
            WHEN tema = 'ms06.escenario-elegido' THEN
                objeto := uuid('idLead');
                referencia('idSolicitud');
                referencia('idSimulacion');
            WHEN tema = 'ms07.simulacion-calculada' THEN
                objeto := uuid('idSimulacion');
                referencia('idSolicitud');
                datos.put('versionLinea', texto('versionLinea'));
                datos.put('linea', texto('linea'));
                importe('monto');
                importe('cuotaMensual');
                importe('totalPagar');
                plazo := mensaje.get_number('plazo');
                IF plazo IS NULL OR plazo <> TRUNC(plazo) OR plazo NOT BETWEEN 1 AND 32767 THEN
                    RAISE_APPLICATION_ERROR(-20080, 'Plazo fuera de rango');
                END IF;
                datos.put('plazo', plazo);
            WHEN tema = 'ms09.precalificacion-emitida' THEN
                objeto := uuid('idLead');
                referencia('idSolicitud');
                IF mensaje.get_string('idSimulacion') IS NOT NULL THEN referencia('idSimulacion'); END IF;
                datos.put('resultado', texto('resultado'));
                datos.put('versionReglas', texto('versionReglas'));
                IF mensaje.get_number('capacidadPago') IS NOT NULL THEN importe('capacidadPago'); END IF;
                copiar('resultadoCondicionado');
                copiar('numeroCasoRevision');
                copiar('factores');
            WHEN tema IN ('ms10.cita-reservada', 'ms10.cita-reprogramada', 'ms10.cita-confirmada') THEN
                tema := 'cita';
                objeto := uuid('idCita');
                referencia('idLead');
                datos.put('fechaHora', fecha('fechaHora'));
            ELSE RAISE_APPLICATION_ERROR(-20076, 'Ruta sin proyeccion en MS11');
        END CASE;
    END;
BEGIN
    SELECT COUNT(*) INTO valido FROM dual WHERE p_evento IS JSON STRICT WITH UNIQUE KEYS;
    IF valido = 0 THEN
        RAISE_APPLICATION_ERROR(-20077, 'Evento JSON invalido');
    END IF;
    mensaje := JSON_OBJECT_T.parse(p_evento);
    instante := fecha('ocurridoEn');
    IF propietario = 'MS11' THEN
        ficha;
    ELSIF propietario = 'MS12' AND tema = 'ms12.asignacion-aceptada' THEN
        tema := 'carga';
        objeto := uuid('idLead');
        referencia('idAsesor');
        datos.put('estado', 'EN_GESTION');
    ELSIF propietario = 'MS14' AND tema IN (
        'ms05.lead-registrado', 'ms06.escenario-elegido', 'ms06.solicitud-confirmada',
        'ms05.lead-precalificado', 'ms10.cita-reservada', 'ms12.asignacion-aceptada'
    ) THEN
        objeto := uuid('idLead');
    ELSE
        RAISE_APPLICATION_ERROR(-20076, 'Ruta sin proyeccion local');
    END IF;
    guardar_lectura(uuid('id'), tema, objeto, instante, datos.to_clob());
END;
/
