DECLARE
    id RAW(16) := SYS_GUID();
    restriccion EXCEPTION;
    PRAGMA EXCEPTION_INIT(restriccion, -2290);
BEGIN
    INSERT INTO lead (id_lead, numero_seguimiento, id_prospecto, id_conversacion,
                      linea_codigo, necesidad, estado, fecha_registro)
    VALUES (id, 'PRUEBA-DDL', SYS_GUID(), SYS_GUID(), 'PRUEBA', 'Prueba de integridad', 'NUEVO', SYSTIMESTAMP);
    BEGIN
        UPDATE lead SET estado = 'ASIGNADO' WHERE id_lead = id;
        RAISE_APPLICATION_ERROR(-20001, 'Asignación sin asesor aceptada');
    EXCEPTION WHEN restriccion THEN NULL;
    END;
    UPDATE lead SET estado = 'ASIGNADO', id_asesor = SYS_GUID(),
        fecha_asignacion = SYSTIMESTAMP, id_regla_enrutamiento = SYS_GUID()
    WHERE id_lead = id;
    BEGIN
        UPDATE lead SET prioridad = 'TIBIO' WHERE id_lead = id;
        RAISE_APPLICATION_ERROR(-20002, 'Prioridad sin regla aceptada');
    EXCEPTION WHEN restriccion THEN NULL;
    END;
    ROLLBACK;
END;
/
