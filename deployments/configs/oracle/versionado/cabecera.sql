-- Plantilla de instalación. Los identificadores proceden del catálogo fijo de SCRUM-53.
-- El marcador pertenece a la transacción que inserta la versión y desaparece al confirmar.
CREATE GLOBAL TEMPORARY TABLE version_en_alta (
    id_version RAW(16) PRIMARY KEY
) ON COMMIT DELETE ROWS;

CREATE OR REPLACE TRIGGER tg_version_publicada
BEFORE INSERT OR UPDATE OR DELETE ON {tabla}
FOR EACH ROW
BEGIN
    IF INSERTING THEN
        INSERT INTO version_en_alta (id_version) VALUES (:NEW.{id});
    ELSIF DELETING OR NOT UPDATING('VIGENTE') OR {cambio_contenido} THEN
        RAISE_APPLICATION_ERROR(-20053, 'Solo se permite cambiar la vigencia de la version publicada');
    END IF;
END;
/
