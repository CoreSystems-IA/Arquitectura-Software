-- El consumidor enlaza los Guid como RAW de ODP.NET. Se contrasta la entrega
-- con el evento original persistido por Backend, sin aceptar JSON del llamante.
ALTER TABLE orden_retiro ADD (
    fecha_retiro TIMESTAMP(7) WITH TIME ZONE NOT NULL,
    CONSTRAINT uq_retiro_ms04 UNIQUE (id_evento)
);

CREATE OR REPLACE PROCEDURE aplicar_retiro(p_evento RAW, p_objeto RAW)
AUTHID DEFINER IS
    instante orden_retiro.fecha_retiro%TYPE;
    aviso prospecto.version_aviso%TYPE;
    origen prospecto.canal%TYPE;
    evento_hex VARCHAR2(32);
    prospecto_hex VARCHAR2(32);
    -- Guid.ToByteArray invierte los tres primeros componentes respecto al UUID del JSON.
    FUNCTION uuid_json(valor RAW) RETURN VARCHAR2 IS
    BEGIN
        RETURN LOWER(RAWTOHEX(UTL_RAW.CONCAT(
            UTL_RAW.REVERSE(UTL_RAW.SUBSTR(valor, 1, 4)),
            UTL_RAW.REVERSE(UTL_RAW.SUBSTR(valor, 5, 2)),
            UTL_RAW.REVERSE(UTL_RAW.SUBSTR(valor, 7, 2)),
            UTL_RAW.SUBSTR(valor, 9, 8))));
    END;
BEGIN
    IF NOT retiro_pendiente(p_evento, p_objeto) THEN RETURN; END IF;
    evento_hex := uuid_json(p_evento);
    prospecto_hex := uuid_json(p_objeto);
    SELECT r.fecha_retiro, JSON_VALUE(o."Contenido", '$.versionAviso'),
           JSON_VALUE(o."Contenido", '$.canal')
    INTO instante, aviso, origen
    FROM orden_retiro r JOIN outbox o ON o."Id" = r.id_evento
    WHERE r.id_evento = p_evento AND r.id_objeto = p_objeto
      AND o."ClaveEnrutamiento" = 'ms04.consentimiento-retirado'
      AND o."OcurridoEn" >= r.fecha_retiro
      AND o."Contenido" IS JSON STRICT WITH UNIQUE KEYS
      AND LOWER(REPLACE(JSON_VALUE(o."Contenido", '$.id'), '-')) = evento_hex
      AND LOWER(REPLACE(JSON_VALUE(o."Contenido", '$.idProspecto'), '-')) = prospecto_hex;

    -- Comparar la fecha exacta protege incluso frente a una nueva retirada del mismo aviso.
    UPDATE prospecto SET
        nombres_cifrado = NULL, nombres_origen = NULL, correo_cifrado = NULL, correo_origen = NULL,
        telefono_cifrado = NULL, telefono_origen = NULL, telefono_indice = NULL,
        cedula_cifrada = NULL, cedula_origen = NULL, cedula_indice = NULL,
        condicion_socio = 'POR_VERIFICAR', fecha_ingreso_socio = NULL,
        edad = NULL, actividad_registrada = NULL, socio_consultado_en = NULL
    WHERE id_prospecto = p_objeto AND consentimiento_aceptado = 0
      AND fecha_consentimiento = instante AND version_aviso = aviso AND canal = origen;
    IF SQL%ROWCOUNT <> 1 THEN
        RAISE_APPLICATION_ERROR(-20093, 'El retiro no coincide con el estado vigente');
    END IF;
    UPDATE orden_retiro SET aplicada_en = SYSTIMESTAMP WHERE id_evento = p_evento;
EXCEPTION WHEN NO_DATA_FOUND THEN
    RAISE_APPLICATION_ERROR(-20092, 'Sin evento de retiro concordante en el outbox');
END;
/
