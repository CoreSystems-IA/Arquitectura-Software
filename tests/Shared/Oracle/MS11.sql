BEGIN
    INSERT INTO regla_negocio (tipo, version, vigente, publicado_por)
    VALUES ('PRIORIDAD', 'PRUEBA-1', TRUE, SYS_GUID());
    BEGIN
        INSERT INTO regla_negocio (tipo, version, vigente, publicado_por)
        VALUES ('PRIORIDAD', 'PRUEBA-2', TRUE, SYS_GUID());
        RAISE_APPLICATION_ERROR(-20006, 'Se aceptaron dos reglas vigentes');
    EXCEPTION WHEN DUP_VAL_ON_INDEX THEN NULL;
    END;
    ROLLBACK;
END;
/
