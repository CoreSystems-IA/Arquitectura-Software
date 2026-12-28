DECLARE
    id RAW(16) := SYS_GUID();
    sin_padre EXCEPTION;
    PRAGMA EXCEPTION_INIT(sin_padre, -2291);
BEGIN
    BEGIN
        INSERT INTO regla_negocio (tipo, version, publicado_por)
        VALUES ('ENRUTAMIENTO', 'PRUEBA', id);
        RAISE_APPLICATION_ERROR(-20007, 'Se aceptó un publicador inexistente en MS12');
    EXCEPTION WHEN sin_padre THEN NULL;
    END;
    INSERT INTO colaborador (id_colaborador, nombre, rol, correo)
    VALUES (id, 'PRUEBA', 'ADMINISTRADOR', 'prueba@example.invalid');
    INSERT INTO regla_negocio (tipo, version, publicado_por)
    VALUES ('ENRUTAMIENTO', 'PRUEBA', id);
    BEGIN
        INSERT INTO asesor_comercial (id_colaborador) VALUES (id);
        RAISE_APPLICATION_ERROR(-20008, 'Se aceptó un asesor con otro rol');
    EXCEPTION WHEN sin_padre THEN NULL;
    END;
    ROLLBACK;
END;
/
