-- SCRUM-55. Ejecutar localmente en cada propietario de lectura, sin enlaces de BD.
CREATE TABLE lectura_evento (
    id_evento RAW(16) PRIMARY KEY,
    tema VARCHAR2(48 CHAR) NOT NULL,
    id_objeto RAW(16) NOT NULL,
    ocurrido_en TIMESTAMP(7) WITH TIME ZONE NOT NULL,
    datos CLOB NOT NULL CHECK (datos IS JSON STRICT WITH UNIQUE KEYS)
);
CREATE INDEX ix_lectura_orden ON lectura_evento (tema, id_objeto, ocurrido_en, id_evento);

-- Una referencia por objeto permite consultar sin recorrer el historial.
CREATE TABLE lectura_actual (
    tema VARCHAR2(48 CHAR) NOT NULL,
    id_objeto RAW(16) NOT NULL,
    ocurrido_en TIMESTAMP(7) WITH TIME ZONE NOT NULL,
    id_evento RAW(16) NOT NULL REFERENCES lectura_evento (id_evento),
    PRIMARY KEY (tema, id_objeto),
    UNIQUE (id_evento)
);

CREATE OR REPLACE VIEW v_lectura_actual AS
SELECT a.tema, a.id_objeto, a.ocurrido_en, a.id_evento, e.datos
FROM lectura_actual a JOIN lectura_evento e ON e.id_evento = a.id_evento;

-- Uso interno del propietario. Sin COMMIT para compartir la transacción del inbox.
CREATE OR REPLACE PROCEDURE guardar_lectura (
    p_id RAW, p_tema VARCHAR2, p_objeto RAW, p_fecha VARCHAR2, p_datos CLOB
) AUTHID DEFINER IS
    iguales NUMBER;
    -- Un parámetro TIMESTAMP sin precisión explícita redondea el séptimo decimal de .NET.
    instante TIMESTAMP(7) WITH TIME ZONE;
BEGIN
    instante := TO_TIMESTAMP_TZ(REPLACE(p_fecha, 'Z', '+00:00'), 'YYYY-MM-DD"T"HH24:MI:SS.FFTZH:TZM');
    BEGIN
        INSERT INTO lectura_evento (id_evento, tema, id_objeto, ocurrido_en, datos)
        VALUES (p_id, p_tema, p_objeto, instante, p_datos);
    EXCEPTION WHEN DUP_VAL_ON_INDEX THEN
        SELECT COUNT(*) INTO iguales FROM lectura_evento
        WHERE id_evento = p_id AND tema = p_tema AND id_objeto = p_objeto
          AND ocurrido_en = instante AND JSON_EQUAL(datos, p_datos ERROR ON ERROR);
        IF iguales = 0 THEN
            RAISE_APPLICATION_ERROR(-20071, 'Identificador de evento reutilizado con datos distintos');
        END IF;
        RETURN;
    END;
    BEGIN
        INSERT INTO lectura_actual (tema, id_objeto, ocurrido_en, id_evento)
        VALUES (p_tema, p_objeto, instante, p_id);
    EXCEPTION WHEN DUP_VAL_ON_INDEX THEN
        -- También resuelve dos primeras entregas que compiten por el mismo objeto.
        UPDATE lectura_actual SET ocurrido_en = instante, id_evento = p_id
        WHERE tema = p_tema AND id_objeto = p_objeto
          AND (ocurrido_en < instante OR (ocurrido_en = instante AND id_evento < p_id));
    END;
END;
/

-- Mantenimiento exclusivo del propietario. Los lectores ven la versión anterior hasta el COMMIT.
CREATE OR REPLACE PROCEDURE reconstruir_lectura AUTHID DEFINER IS
BEGIN
    LOCK TABLE lectura_evento IN EXCLUSIVE MODE WAIT 30;
    DELETE FROM lectura_actual;
    INSERT INTO lectura_actual (tema, id_objeto, ocurrido_en, id_evento)
    SELECT tema, id_objeto, ocurrido_en, id_evento
    FROM (
        SELECT e.*, ROW_NUMBER() OVER (
            PARTITION BY tema, id_objeto ORDER BY ocurrido_en DESC, id_evento DESC
        ) AS posicion
        FROM lectura_evento e
    ) WHERE posicion = 1;
END;
/
