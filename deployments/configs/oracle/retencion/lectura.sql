-- MS11, MS12 y MS14. Solo modelos de lectura de SCRUM-55.
-- El responsable local resuelve las claves afectadas antes de autorizar la orden.
CREATE INDEX ix_retiro_objeto ON orden_retiro(id_objeto, aplicada_en);

CREATE OR REPLACE FUNCTION lectura_retirada(p_objeto RAW, p_datos CLOB)
RETURN NUMBER AUTHID DEFINER IS
    bloqueos NUMBER;
BEGIN
    SELECT COUNT(*) INTO bloqueos FROM orden_retiro
    WHERE aplicada_en IS NOT NULL AND ROWNUM = 1 AND id_objeto IN (
        p_objeto,
        HEXTORAW(JSON_VALUE(p_datos, '$.idProspecto')),
        HEXTORAW(JSON_VALUE(p_datos, '$.idConversacion')),
        HEXTORAW(JSON_VALUE(p_datos, '$.idLead')),
        HEXTORAW(JSON_VALUE(p_datos, '$.idSolicitud')),
        HEXTORAW(JSON_VALUE(p_datos, '$.idSimulacion'))
    );
    RETURN bloqueos;
END;
/

-- También cubre eventos atrasados que llegan con un identificador de entrega nuevo.
CREATE OR REPLACE TRIGGER tg_lectura_retirada
BEFORE INSERT OR UPDATE ON lectura_evento FOR EACH ROW
BEGIN
    IF lectura_retirada(:NEW.id_objeto, :NEW.datos) = 1 THEN
        RAISE_APPLICATION_ERROR(-20094, 'Objeto retirado de la proyeccion');
    END IF;
END;
/

CREATE OR REPLACE PROCEDURE aplicar_retiro(p_evento RAW, p_objeto RAW)
AUTHID DEFINER IS
BEGIN
    IF NOT retiro_pendiente(p_evento, p_objeto) THEN RETURN; END IF;
    -- Mismo orden que reconstruir_lectura. No dejar una ventana para la reingesta.
    LOCK TABLE lectura_evento IN EXCLUSIVE MODE WAIT 30;
    UPDATE orden_retiro SET aplicada_en = SYSTIMESTAMP
    WHERE id_evento = p_evento AND id_objeto = p_objeto;

    DELETE FROM lectura_actual WHERE id_evento IN (
        SELECT id_evento FROM lectura_evento WHERE lectura_retirada(id_objeto, datos) = 1
    );
    DELETE FROM lectura_evento WHERE lectura_retirada(id_objeto, datos) = 1;
END;
/
