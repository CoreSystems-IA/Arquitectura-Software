DECLARE
    id RAW(16) := SYS_GUID();
    restriccion EXCEPTION;
    PRAGMA EXCEPTION_INIT(restriccion, -2290);
BEGIN
    INSERT INTO plantilla_mensaje (id_plantilla, tipo, version, vigente, publicado_por, publicado_en, texto)
    VALUES (id, 'MENU', 'PRUEBA', TRUE, SYS_GUID(), SYSTIMESTAMP, 'PRUEBA');
    INSERT INTO plantilla_opcion (id_plantilla, orden, texto) VALUES (id, 32767, 'PRUEBA');
    BEGIN
        INSERT INTO plantilla_opcion (id_plantilla, orden, texto) VALUES (id, 32768, 'PRUEBA');
        RAISE_APPLICATION_ERROR(-20012, 'Se aceptó una posición fuera del rango SMALLINT');
    EXCEPTION WHEN restriccion THEN
        IF INSTR(SQLERRM, 'CK_PLANTILLA_OPCION_MAX') = 0 THEN RAISE; END IF;
    END;
    ROLLBACK;
END;
/
