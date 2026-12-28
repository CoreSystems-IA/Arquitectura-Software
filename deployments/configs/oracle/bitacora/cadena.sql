-- SCRUM-54. Complemento para la tabla vacía de SCRUM-49 en MS14.
-- Una entrega puede registrar varios atributos. ID_MENSAJE_ORIGEN es linaje.
ALTER TABLE evento ADD (
    id_entrega RAW(16) NOT NULL,
    CONSTRAINT uq_evento_entrega UNIQUE (id_entrega, entidad, id_entidad, atributo)
);

CREATE TABLE evento_cabeza (
    unica NUMBER(1) PRIMARY KEY CHECK (unica = 1),
    secuencia NUMBER(19) NOT NULL,
    ultimo_hash RAW(32)
);
INSERT INTO evento_cabeza (unica, secuencia) VALUES (1, 0);

-- La verificación lee eventos y cabecera con un único cursor y la misma instantánea.
CREATE OR REPLACE VIEW v_evento_cadena AS
    SELECT e.*, c.secuencia AS total, c.ultimo_hash
    FROM evento_cabeza c LEFT JOIN evento e ON 1 = 1;

CREATE OR REPLACE FUNCTION fn_evento_hash(e IN v_evento_cadena%ROWTYPE)
RETURN RAW AUTHID DEFINER IS
    texto VARCHAR2(4000);
    huella RAW(32);

    FUNCTION campo(valor VARCHAR2) RETURN VARCHAR2 IS
    BEGIN
        IF valor IS NULL THEN RETURN '-:'; END IF;
        RETURN TO_CHAR(UTL_RAW.LENGTH(UTL_I18N.STRING_TO_RAW(valor, 'AL32UTF8')), 'FM9990')
            || ':' || valor;
    END;
BEGIN
    -- El prefijo en bytes distingue nulos, separadores y caracteres multibyte.
    texto := 'JULY-54-v1:' || campo(RAWTOHEX(e.hash_anterior))
        || campo(TO_CHAR(e.secuencia, 'TM9')) || campo(TO_CHAR(e.id_evento, 'TM9'))
        || campo(TO_CHAR(SYS_EXTRACT_UTC(e.ocurrido_en), 'YYYY-MM-DD"T"HH24:MI:SS.FF6', 'NLS_CALENDAR=Gregorian'))
        || campo(e.entidad) || campo(RAWTOHEX(e.id_entidad)) || campo(e.atributo)
        || campo(DBMS_LOB.SUBSTR(e.valor_anterior, 64, 1))
        || campo(DBMS_LOB.SUBSTR(e.valor_nuevo, 64, 1))
        || campo(e.metodo) || campo(e.paso) || campo(e.capacidad) || campo(e.agente_tipo)
        || campo(RAWTOHEX(e.id_colaborador)) || campo(RAWTOHEX(e.id_mensaje_origen))
        || campo(RAWTOHEX(e.id_entrega));
    SELECT STANDARD_HASH(UTL_I18N.STRING_TO_RAW(texto, 'AL32UTF8'), 'SHA256')
        INTO huella FROM dual;
    RETURN huella;
END;
/

CREATE OR REPLACE TRIGGER tg_evento_encadenar
BEFORE INSERT ON evento FOR EACH ROW
DECLARE
    e v_evento_cadena%ROWTYPE;

    FUNCTION minimizar(atributo VARCHAR2, valor CLOB) RETURN VARCHAR2 IS
        estado VARCHAR2(64 CHAR);
    BEGIN
        IF valor IS NULL THEN RETURN NULL; END IF;
        IF UPPER(atributo) = 'ESTADO' AND DBMS_LOB.GETLENGTH(valor) <= 64 THEN
            estado := DBMS_LOB.SUBSTR(valor, 64, 1);
            IF estado IN ('NUEVO', 'ASIGNADO', 'CONFIRMADA', 'RESERVADA', 'CANCELADA') THEN
                RETURN estado;
            END IF;
        END IF;
        RETURN '[RESERVADO]';
    END;
BEGIN
    -- El UPDATE toma el bloqueo de fila hasta que la aplicación confirme o revierta.
    UPDATE evento_cabeza SET secuencia = secuencia + 1 WHERE unica = 1
        RETURNING secuencia, ultimo_hash INTO e.secuencia, e.hash_anterior;
    IF SQL%ROWCOUNT <> 1 THEN
        RAISE_APPLICATION_ERROR(-20061, 'No existe la cabecera de auditoria');
    END IF;

    e.id_evento := :NEW.id_evento;
    e.ocurrido_en := :NEW.ocurrido_en;
    e.entidad := :NEW.entidad;
    e.id_entidad := :NEW.id_entidad;
    e.atributo := :NEW.atributo;
    e.valor_anterior := minimizar(e.atributo, :NEW.valor_anterior);
    e.valor_nuevo := minimizar(e.atributo, :NEW.valor_nuevo);
    e.metodo := :NEW.metodo;
    e.paso := :NEW.paso;
    e.capacidad := :NEW.capacidad;
    e.agente_tipo := :NEW.agente_tipo;
    e.id_colaborador := :NEW.id_colaborador;
    e.id_mensaje_origen := :NEW.id_mensaje_origen;
    e.id_entrega := :NEW.id_entrega;

    :NEW.valor_anterior := e.valor_anterior;
    :NEW.valor_nuevo := e.valor_nuevo;
    :NEW.secuencia := e.secuencia;
    :NEW.hash_anterior := e.hash_anterior;
    :NEW.hash := fn_evento_hash(e);
    UPDATE evento_cabeza SET ultimo_hash = :NEW.hash WHERE unica = 1;
END;
/

CREATE OR REPLACE TRIGGER tg_evento_inalterable
BEFORE UPDATE OR DELETE ON evento
BEGIN
    RAISE_APPLICATION_ERROR(-20062, 'La bitacora solo permite inserciones');
END;
/

CREATE OR REPLACE TRIGGER tg_evento_sin_truncate
BEFORE TRUNCATE ON SCHEMA
BEGIN
    IF ora_dict_obj_name IN ('EVENTO', 'EVENTO_CABEZA') THEN
        RAISE_APPLICATION_ERROR(-20063, 'No se permite vaciar la bitacora');
    END IF;
END;
/

-- Devuelve cero si coincide todo, en otro caso la primera posición sospechosa.
CREATE OR REPLACE FUNCTION fn_evento_verificar RETURN NUMBER AUTHID DEFINER IS
    anterior RAW(32);
    posicion NUMBER := 0;
    total NUMBER;
    ultimo RAW(32);
    CURSOR filas IS SELECT * FROM v_evento_cadena ORDER BY secuencia;
    e v_evento_cadena%ROWTYPE;
BEGIN
    OPEN filas;
    LOOP
        FETCH filas INTO e;
        EXIT WHEN filas%NOTFOUND;
        total := e.total;
        ultimo := e.ultimo_hash;
        EXIT WHEN e.id_evento IS NULL;
        posicion := posicion + 1;
        IF e.secuencia <> posicion OR posicion > total
           OR NVL(RAWTOHEX(e.hash_anterior), '-') <> NVL(RAWTOHEX(anterior), '-')
           OR DBMS_LOB.GETLENGTH(e.valor_anterior) > 64 OR DBMS_LOB.GETLENGTH(e.valor_nuevo) > 64
           OR e.hash <> fn_evento_hash(e) THEN
            RETURN posicion;
        END IF;
        anterior := e.hash;
    END LOOP;
    CLOSE filas;
    IF total IS NULL OR total <> posicion THEN RETURN posicion + 1; END IF;
    IF NVL(RAWTOHEX(ultimo), '-') <> NVL(RAWTOHEX(anterior), '-') THEN
        RETURN GREATEST(1, posicion);
    END IF;
    RETURN 0;
END;
/
