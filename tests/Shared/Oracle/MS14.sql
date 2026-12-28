DECLARE
    id NUMBER;
    restriccion EXCEPTION;
    PRAGMA EXCEPTION_INIT(restriccion, -2290);
BEGIN
    -- Solo se comprueba el esquema de evento. La prueba no certifica la cadena de SCRUM-54.
    INSERT INTO evento (secuencia, entidad, id_entidad, atributo, metodo, capacidad, agente_tipo, hash)
    VALUES (1, 'PRUEBA', SYS_GUID(), 'PRUEBA', 'PRUEBA', '1.1.1.1', 'JULY', STANDARD_HASH('PRUEBA', 'SHA256'))
    RETURNING id_evento INTO id;
    IF id IS NULL THEN RAISE_APPLICATION_ERROR(-20009, 'Falta identidad de evento'); END IF;
    BEGIN
        UPDATE evento SET agente_tipo = 'COLABORADOR' WHERE id_evento = id;
        RAISE_APPLICATION_ERROR(-20010, 'Falta control de autor de evento');
    EXCEPTION WHEN restriccion THEN NULL;
    END;
    ROLLBACK;
END;
/
