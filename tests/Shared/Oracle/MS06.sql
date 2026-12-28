DECLARE
    sin_padre EXCEPTION;
    PRAGMA EXCEPTION_INIT(sin_padre, -2291);
BEGIN
    INSERT INTO solicitud_documento (id_solicitud, documento, registrado_por)
    VALUES (SYS_GUID(), 'PRUEBA', SYS_GUID());
    RAISE_APPLICATION_ERROR(-20003, 'Documento sin solicitud aceptado');
EXCEPTION WHEN sin_padre THEN ROLLBACK;
END;
/
