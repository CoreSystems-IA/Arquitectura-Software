-- Los detalles solo se agregan junto con la cabecera en la misma transacción.
CREATE OR REPLACE TRIGGER tg_version_{detalle}
BEFORE INSERT OR UPDATE OR DELETE ON {detalle}
FOR EACH ROW
DECLARE
    altas PLS_INTEGER;
BEGIN
    IF UPDATING OR DELETING THEN
        RAISE_APPLICATION_ERROR(-20054, 'El detalle publicado es inmutable');
    END IF;
    SELECT COUNT(*) INTO altas FROM version_en_alta WHERE id_version = :NEW.{id};
    IF altas = 0 THEN
        RAISE_APPLICATION_ERROR(-20055, 'El detalle debe pertenecer a una version en publicacion');
    END IF;
END;
/
