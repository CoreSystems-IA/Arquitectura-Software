ALTER SESSION SET TIME_ZONE = '+03:00';
DECLARE
    id RAW(16) := SYS_GUID();
    hora CONSTANT TIMESTAMP := TIMESTAMP '2026-12-15 15:00:00';
    restriccion EXCEPTION;
    PRAGMA EXCEPTION_INIT(restriccion, -2290);
BEGIN
    INSERT INTO agencia (codigo, nombre, activa) VALUES ('PRUEBA', 'PRUEBA', TRUE);
    INSERT INTO horario_agencia (agencia, fecha_hora, publicado_por, publicado_en)
    VALUES ('PRUEBA', hora, SYS_GUID(), SYSTIMESTAMP);
    INSERT INTO cita (id_cita, id_lead, agencia_codigo, fecha_hora, estado, reservada_en, version)
    VALUES (id, SYS_GUID(), 'PRUEBA', hora, 'RESERVADA', SYSTIMESTAMP, 1);
    UPDATE cita SET fecha_recordatorio = TIMESTAMP '2026-12-15 09:59:59 -05:00' WHERE id_cita = id;
    BEGIN
        UPDATE cita SET fecha_recordatorio = TIMESTAMP '2026-12-15 10:00:00 -05:00' WHERE id_cita = id;
        RAISE_APPLICATION_ERROR(-20011, 'Se aceptó un recordatorio simultáneo a la cita');
    EXCEPTION WHEN restriccion THEN
        IF INSTR(SQLERRM, 'CK_CITA_RECORDATORIO') = 0 THEN RAISE; END IF;
    END;
    ROLLBACK;
END;
/
