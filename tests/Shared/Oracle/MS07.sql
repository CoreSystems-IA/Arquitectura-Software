DECLARE
    id RAW(16) := SYS_GUID();
    filas NUMBER;
    restriccion EXCEPTION;
    PRAGMA EXCEPTION_INIT(restriccion, -2290);
BEGIN
    INSERT INTO simulacion (id_simulacion, id_solicitud, id_linea_version, linea_codigo, linea_version,
        origen, monto, plazo, tasa, cuota_mensual, intereses, seguros, cargos, total_pagar, calculada_en)
    VALUES (id, SYS_GUID(), SYS_GUID(), 'PRUEBA', '1', 'SOLICITADA',
        100.05, 1, 0.1234, 101.06, 1.01, 0, 0, 101.06, TIMESTAMP '2026-12-01 10:00:00 -05:00');
    SELECT COUNT(*) INTO filas FROM simulacion
    WHERE id_simulacion = id AND monto = 100.05 AND tasa = 0.1234
      AND SYS_EXTRACT_UTC(calculada_en) = TIMESTAMP '2026-12-01 15:00:00';
    IF filas <> 1 THEN RAISE_APPLICATION_ERROR(-20004, 'Pérdida de precisión o de zona'); END IF;
    BEGIN
        UPDATE simulacion SET total_pagar = 101.07 WHERE id_simulacion = id;
        RAISE_APPLICATION_ERROR(-20005, 'Total incorrecto aceptado');
    EXCEPTION WHEN restriccion THEN NULL;
    END;
    ROLLBACK;
END;
/
